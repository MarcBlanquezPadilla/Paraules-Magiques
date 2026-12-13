using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

public class NetworkManager : MonoBehaviour
{
    #region Singleton
    public static NetworkManager Instance { get; private set; }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            LoadPlayerName();
        }
        else
        {
            Destroy(gameObject);
        }
    }
    #endregion

    [Header("Network Configuration")]
    public bool isMultiplayer = false;
    public bool isServer = false;
    public string serverIP = "127.0.0.1";
    public int port = 9050;

    public enum NetMode { Coop, Race, Steal, Survival, Bomb }

    [Header("Game Mode")]
    public NetMode netMode = NetMode.Coop;
    public int gameSeed;
    public bool IsSharedBoard => isMultiplayer && netMode != NetMode.Race;
    public bool IsRace => isMultiplayer && netMode == NetMode.Race;
    public bool IsSteal => isMultiplayer && netMode == NetMode.Steal;
    public bool IsSurvival => isMultiplayer && netMode == NetMode.Survival;
    public bool IsBomb => isMultiplayer && netMode == NetMode.Bomb;
    public bool IsLetterDuel => IsSteal || IsBomb;

    [Header("Connection Status")]
    public bool isConnected = false;

    [Header("Player Info")]
    public string playerName = "Jugador";
    public string remotePlayerName = "Esperant...";

    [Header("Remote Player State")]
    public Vector2 remoteCursorPosition;
    public bool hasNewRemoteCursor = false;

    [Header("Connection Timeout")]
    [SerializeField] private float connectionTimeout = 3.0f;
    private float connectionTimer = 0f;
    private bool isConnecting = false;

    private Socket m_socket;
    private EndPoint m_remoteEP;
    private Thread m_listenThread;
    private volatile bool m_isRunning = false;

    private struct Packet
    {
        public byte[] data;
        public EndPoint from;
    }

    private readonly ConcurrentQueue<Packet> m_inbox = new ConcurrentQueue<Packet>();
    private readonly HashSet<EndPoint> m_clients = new HashSet<EndPoint>();

    [SerializeField] private float joinResendInterval = 0.5f;
    [SerializeField] private float pingInterval = 1.0f;
    [SerializeField] private float peerTimeout = 5.0f;

    public float rtt;

    private float joinResendTimer;
    private float pingTimer;
    private float lastPacketTime;
    private readonly Dictionary<EndPoint, float> m_lastSeen = new Dictionary<EndPoint, float>();

    [SerializeField] private float inputResendInterval = 0.1f;
    private readonly List<byte[]> m_pendingInputs = new List<byte[]>();
    private int nextInputSeq = 1;
    private float inputResendTimer;
    public int LastProcessedInput { get; private set; }

    private void LoadPlayerName()
    {
        if (PlayerPrefs.HasKey("PlayerName"))
        {
            playerName = PlayerPrefs.GetString("PlayerName");
        }
        else
        {
            int randomNumber = UnityEngine.Random.Range(1, 10000);
            playerName = "Jugador" + randomNumber.ToString("D4");
            PlayerPrefs.SetString("PlayerName", playerName);
            PlayerPrefs.Save();
        }
    }

    public void ChangePlayerName(string name)
    {
        playerName = name;
        PlayerPrefs.SetString("PlayerName", playerName);
        PlayerPrefs.Save();
    }

    public void StartHost()
    {
        isServer = true;
        StartNetwork();
    }

    public void StartClient(string ip)
    {
        isServer = false;
        serverIP = ip;
        isConnecting = true;
        connectionTimer = 0f;
        StartNetwork();
    }

    public void StopNetwork()
    {
        m_isRunning = false;
        if (m_socket != null)
        {
            try { m_socket.Close(); } catch { }
            m_socket = null;
        }

        if (m_listenThread != null && m_listenThread.IsAlive)
        {
            m_listenThread.Join(500);
            m_listenThread = null;
        }

        lock (m_clients)
        {
            m_clients.Clear();
        }

        ResetInputs();
        remotePlayerName = "Esperant...";
        isConnected = false;
        isMultiplayer = false;
    }

    private void StartNetwork()
    {
        StopNetwork();

        isMultiplayer = true;

        try
        {
            m_socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);

            if (isServer)
            {
                m_socket.Bind(new IPEndPoint(IPAddress.Any, port));
            }
            else
            {
                m_socket.Bind(new IPEndPoint(IPAddress.Any, 0));
                m_remoteEP = new IPEndPoint(IPAddress.Parse(serverIP), port);
            }

            m_isRunning = true;
            m_listenThread = new Thread(ListenLoop) { IsBackground = true };
            m_listenThread.Start();

            if (!isServer)
            {
                SendText("JOIN:" + playerName);
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"[NetworkManager] Error en el socket UDP: {e.Message}");
        }
    }

    public bool AreBothPlayersConnected
    {
        get
        {
            if (!isMultiplayer) return false;

            if (isServer)
            {
                lock (m_clients)
                {
                    return m_clients.Count > 0;
                }
            }
            else
            {
                return isConnected;
            }
        }
    }

    private void ListenLoop()
    {
        byte[] buffer = new byte[2048];

        while (m_isRunning)
        {
            try
            {
                EndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                int received = m_socket.ReceiveFrom(buffer, ref remote);

                if (received > 0)
                {
                    byte[] payload = new byte[received];
                    Array.Copy(buffer, payload, received);
                    m_inbox.Enqueue(new Packet { data = payload, from = remote });
                }
            }
            catch
            {
                if (!m_isRunning) break;
            }
        }
    }

    private void Update()
    {
        if (!isMultiplayer) return;

        if (!isServer && isConnecting && !isConnected) UpdateConnecting();

        Packet packet;
        while (m_inbox.TryDequeue(out packet))
        {
            ProcessPacket(packet.data, packet.from);
        }

        if (isMultiplayer && isConnected)
        {
            UpdatePing();
            ResendInputs();
            CheckTimeouts();
        }
    }

    private void ProcessPacket(byte[] data, EndPoint from)
    {
        if (data == null || data.Length < 1) return;

        isConnected = true;
        lastPacketTime = Time.unscaledTime;

        if (isServer)
        {
            lock (m_clients)
            {
                m_clients.Add(from);
                m_lastSeen[from] = Time.unscaledTime;
                m_remoteEP = from;
            }
        }

        MsgType type = (MsgType)data[0];
        byte[] body = new byte[data.Length - 1];
        Array.Copy(data, 1, body, 0, body.Length);

        switch (type)
        {
            case MsgType.Cursor:
                CursorDTO cursor = NetworkSerializer.DeserializeCursorDTO(body);
                remoteCursorPosition = new Vector2(cursor.x, cursor.y);
                hasNewRemoteCursor = true;
                break;

            case MsgType.WordState:
                WordStateDTO wordState = NetworkSerializer.DeserializeWordStateDTO(body);
                WordsManager wordsMgr = FindFirstObjectByType<WordsManager>();
                if (wordsMgr != null)
                {
                    wordsMgr.UpdateWordState(wordState);
                }
                break;

            case MsgType.LetterDrag:
                LetterDragDTO dragPos = NetworkSerializer.DeserializeLetterDragDTO(body);
                WordsManager wm = FindFirstObjectByType<WordsManager>();
                if (wm != null)
                {
                    wm.HandleRemoteDrag(dragPos);
                }
                break;

            case MsgType.LetterDragEnd:
                LetterDragDTO drag = NetworkSerializer.DeserializeLetterDragDTO(body);
                WordsManager wordm = FindFirstObjectByType<WordsManager>();
                if (wordm != null)
                {
                    wordm.HandleRemoteDragEnd(drag);
                }
                break;
            
            case MsgType.LetterDragCancel:
                LetterDragDTO dragC = NetworkSerializer.DeserializeLetterDragDTO(body);
                WordsManager wordmana = FindFirstObjectByType<WordsManager>();
                if (wordmana != null)
                {
                    wordmana.HandleDragCancel(dragC);
                }
                break;

            case MsgType.LetterMove:
                LetterMoveDTO move = NetworkSerializer.DeserializeLetterMoveDTO(body);
                if (isServer)
                {
                    WordsManager serverWordsMgr = FindFirstObjectByType<WordsManager>();
                    if (serverWordsMgr != null)
                    {
                        serverWordsMgr.MoveLetter(move);
                    }
                }
                break;

            case MsgType.Text:
                
                string text = Encoding.UTF8.GetString(body);

                if (text.StartsWith("JOIN"))
                {
                    if (isServer)
                    {
                        lock (m_clients)
                        {
                            if (!m_clients.Contains(from))
                            {
                                m_clients.Add(from);
                                Debug.Log($"[HOST] ¡Nuevo cliente registrado desde {from}! Total: {m_clients.Count}");
                            }
                            m_remoteEP = from;
                        }

                        string[] parts = text.Split(':');
                        if (parts.Length > 1 && !string.IsNullOrEmpty(parts[1]))
                        {
                            remotePlayerName = parts[1];
                        }
                        
                        SendText("WELCOME:" + playerName);
                        SendText("LOBBY:" + (int)netMode + ":" + DataManager.Instance.data.difficulty);
                    }
                }
                else if (text.StartsWith("WELCOME"))
                {
                    string[] parts = text.Split(':');
                    if (parts.Length > 1 && !string.IsNullOrEmpty(parts[1]))
                    {
                        remotePlayerName = parts[1];
                    }

                    isConnected = true;
                    isConnecting = false;

                    SendText("NAME_SYNC:" + playerName);
                }
                else if (text.StartsWith("NAME_SYNC") && isServer)
                {
                    string[] parts = text.Split(':');
                    if (parts.Length > 1 && !string.IsNullOrEmpty(parts[1]))
                    {
                        remotePlayerName = parts[1];
                    }
                }
                else if (text.StartsWith("START"))
                {
                    string[] p = text.Split(':');
                    if (p.Length >= 5 && int.TryParse(p[1], out int nm) && int.TryParse(p[2], out int seed) &&
                        int.TryParse(p[3], out int md) && int.TryParse(p[4], out int df)
                        && Enum.IsDefined(typeof(NetMode), nm) && df >= 0 && df <= 2)
                    {
                        netMode = (NetMode)nm;
                        if (seed != gameSeed) ResetInputs();
                        gameSeed = seed;
                        DataManager.Instance.data.mode = md;
                        DataManager.Instance.data.difficulty = df;
                    }
                    ScenesManager.Instance.ChangeScene("SampleScene");
                }
                else if (text.StartsWith("LOBBY:") && !isServer)
                {
                    string[] p = text.Split(':');
                    if (p.Length >= 3 && int.TryParse(p[1], out int nm) && int.TryParse(p[2], out int df)
                        && Enum.IsDefined(typeof(NetMode), nm) && df >= 0 && df <= 2)
                    {
                        netMode = (NetMode)nm;
                        DataManager.Instance.data.difficulty = df;
                    }
                }
                else if (text.StartsWith("RACE_"))
                {
                    if (GameManager.Instance != null) GameManager.Instance.OnRaceMessage(text);
                }
                else if (text == "DISCONNECT")
                {
                    HandlePeerLost();
                }
                break;

            case MsgType.Input:
                if (!isServer || body.Length < 9) break;
                if (BitConverter.ToInt32(body, 0) != gameSeed || BitConverter.ToInt32(body, 4) != LastProcessedInput + 1) break;
                LastProcessedInput++;
                byte[] inner = new byte[body.Length - 8];
                Array.Copy(body, 8, inner, 0, inner.Length);
                ProcessPacket(inner, from);
                break;

            case MsgType.Replication:
                if (!isServer && NetReplication.Instance != null)
                    NetReplication.Instance.ReadPacket(data);
                break;

            case MsgType.Ping:
                if (isServer) Reply(MsgType.Pong, body, from);
                break;

            case MsgType.Pong:
                if (!isServer && body.Length >= 4)
                    rtt = Time.unscaledTime - BitConverter.ToSingle(body, 0);
                break;
        }
    }

    #region Send Methods
    public void SendCursor(float x, float y)
    {
        if (!IsSharedBoard || m_socket == null) return;
        if (isServer && NetReplication.Instance != null)
        {
            NetReplication.Instance.SetHostCursor(x, y);
            return;
        }

        CursorDTO dto = new CursorDTO { x = x, y = y };
        byte[] body = NetworkSerializer.Serialize(dto);
        SendPacket(MsgType.Cursor, body);
    }

    public void SendLetterMove(int sourceIndex, int targetIndex, bool isFromMixed)
    {
        if (!IsSharedBoard || m_socket == null) return;

        LetterMoveDTO dto = new LetterMoveDTO { sourceIndex = sourceIndex, targetIndex = targetIndex, isFromMixed = isFromMixed };
        byte[] body = NetworkSerializer.Serialize(dto);
        SendReliable(MsgType.LetterMove, body);
    }


    public void SendLetterDrag(int index, bool isFromMixed, float x, float y)
    {
        if (!IsSharedBoard || m_socket == null) return;
        if (isServer && NetReplication.Instance != null)
        {
            NetReplication.Instance.MoveHostDrag(x, y);
            return;
        }
        LetterDragDTO dto = new LetterDragDTO { letterIndex = index, isFromMixed = isFromMixed, x = x, y = y };
        byte[] body = NetworkSerializer.Serialize(dto);
        SendPacket(MsgType.LetterDrag, body);
    }

    public void SendLetterDragEnd(int index, bool isFromMixed, float x, float y)
    {
        if (!IsSharedBoard || m_socket == null) return;
        if (isServer && NetReplication.Instance != null) return;
        LetterDragDTO dto = new LetterDragDTO { letterIndex = index, isFromMixed = isFromMixed, x = x, y = y };
        byte[] body = NetworkSerializer.Serialize(dto);
        SendPacket(MsgType.LetterDragEnd, body);
    }

    public void SendDragCancel(int index, bool isFromMixed)
    {
        if (!IsSharedBoard || m_socket == null) return;
        LetterDragDTO dto = new LetterDragDTO { letterIndex = index, isFromMixed = isFromMixed, x = 0, y = 0 };
        byte[] body = NetworkSerializer.Serialize(dto);
        SendPacket(MsgType.LetterDragCancel, body);
    }

    public void SendStart()
    {
        gameSeed = UnityEngine.Random.Range(1, int.MaxValue);
        ResetInputs();
        string msg = $"START:{(int)netMode}:{gameSeed}:{DataManager.Instance.data.mode}:{DataManager.Instance.data.difficulty}";
        for (int i = 0; i < 5; i++) SendText(msg);
    }

    public void SendText(string text)
    {
        if (!isMultiplayer || m_socket == null) return;

        byte[] body = Encoding.UTF8.GetBytes(text);
        SendPacket(MsgType.Text, body);
    }

    public void SendReliable(MsgType type, byte[] body)
    {
        if (!isMultiplayer || m_socket == null) return;
        byte[] message = new byte[10 + body.Length];
        message[0] = (byte)MsgType.Input;
        BitConverter.GetBytes(gameSeed).CopyTo(message, 1);
        BitConverter.GetBytes(nextInputSeq++).CopyTo(message, 5);
        message[9] = (byte)type;
        body.CopyTo(message, 10);
        m_pendingInputs.Add(message);
        SendRaw(message);
    }

    public void SendReliableText(string text)
    {
        SendReliable(MsgType.Text, Encoding.UTF8.GetBytes(text));
    }

    public void AckInputs(int seed, int ack)
    {
        if (seed != gameSeed) return;
        m_pendingInputs.RemoveAll(m => BitConverter.ToInt32(m, 5) <= ack);
    }

    private void ResendInputs()
    {
        if (isServer || m_pendingInputs.Count == 0) return;
        inputResendTimer += Time.unscaledDeltaTime;
        if (inputResendTimer < inputResendInterval) return;
        inputResendTimer = 0f;
        foreach (byte[] message in m_pendingInputs) SendRaw(message);
    }

    private void ResetInputs()
    {
        m_pendingInputs.Clear();
        nextInputSeq = 1;
        LastProcessedInput = 0;
    }

    private void SendPacket(MsgType type, byte[] body)
    {
        byte[] message = new byte[1 + body.Length];
        message[0] = (byte)type;
        body.CopyTo(message, 1);
        SendRaw(message);
    }

    public void SendRaw(byte[] message)
    {
        if (!isMultiplayer || m_socket == null) return;
        try
        {
            if (isServer)
            {
                lock (m_clients)
                    foreach (EndPoint clientEP in m_clients)
                        m_socket.SendTo(message, clientEP);
            }
            else if (m_remoteEP != null)
            {
                m_socket.SendTo(message, m_remoteEP);
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"[NetworkManager] Error al enviar paquete: {e.Message}");
        }
    }
    #endregion

    private void OnDestroy()
    {
        StopNetwork();
    }

    private void OnApplicationQuit()
    {
        if (isMultiplayer && m_socket != null)
        {
            SendText("DISCONNECT");
            StopNetwork();
        }
    }

    private void UpdateConnecting()
    {
        connectionTimer += Time.unscaledDeltaTime;
        joinResendTimer += Time.unscaledDeltaTime;

        if (joinResendTimer >= joinResendInterval)
        {
            joinResendTimer = 0f;
            SendText("JOIN:" + playerName);
        }

        if (connectionTimer > connectionTimeout)
        {
            StopNetwork();
            isConnecting = false;
        }
    }

    private void UpdatePing()
    {
        if (isServer) return;

        pingTimer += Time.unscaledDeltaTime;
        if (pingTimer < pingInterval) return;

        pingTimer = 0f;
        SendPacket(MsgType.Ping, BitConverter.GetBytes(Time.unscaledTime));
    }

    private void CheckTimeouts()
    {
        float now = Time.unscaledTime;

        if (!isServer)
        {
            if (now - lastPacketTime > peerTimeout) HandlePeerLost();
            return;
        }

        bool allClientsLost;
        lock (m_clients)
        {
            List<EndPoint> expired = new List<EndPoint>();
            foreach (EndPoint client in m_clients)
            {
                if (now - m_lastSeen[client] > peerTimeout) expired.Add(client);
            }

            foreach (EndPoint client in expired)
            {
                m_clients.Remove(client);
                m_lastSeen.Remove(client);
            }

            allClientsLost = expired.Count > 0 && m_clients.Count == 0;
        }

        if (allClientsLost) HandlePeerLost();
    }

    private void HandlePeerLost()
    {
        StopNetwork();

        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "MainMenu")
        {
            ScenesManager.Instance.ChangeScene("MainMenu");
        }
    }

    private void Reply(MsgType type, byte[] body, EndPoint target)
    {
        if (m_socket == null) return;

        byte[] message = new byte[1 + body.Length];
        message[0] = (byte)type;
        body.CopyTo(message, 1);

        try { m_socket.SendTo(message, target); }
        catch (Exception e) { Debug.LogError($"[NetworkManager] Error sending reply: {e.Message}"); }
    }
}