using System.Collections.Generic;
using System.IO;
using Lab7;
using UnityEngine;

public class NetReplication : MonoBehaviour
{
    public static NetReplication Instance { get; private set; }

    [SerializeField] private List<GameObject> prefabs = new List<GameObject>();
    [SerializeField] private float ticksPerSecond = 20f;

    private const int WordType = 0;
    private const int CursorType = 1;
    private const int DragType = 2;
    private const int GameStateType = 3;
    
    private NetGameState gameState;

    private readonly LinkingContext linking = new LinkingContext();
    private ReplicationManagerServer server;
    private ReplicationManagerClient client;

    private NetWord word;
    private NetCursor cursor;
    private NetDrag drag;
    private float tickTimer;

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        NetworkManager network = NetworkManager.Instance;
        if (network == null || !network.isMultiplayer) return;

        if (network.isServer)
        {
            server = new ReplicationManagerServer(linking);
            word = (NetWord)Spawn(WordType);
            cursor = (NetCursor)Spawn(CursorType);
            server = new ReplicationManagerServer(linking);
            server.clock = () => Time.unscaledTime;
            word = (NetWord)Spawn(WordType);
            cursor = (NetCursor)Spawn(CursorType);
            gameState = (NetGameState)Spawn(GameStateType);
        }
        else
        {
            client = gameObject.AddComponent<ReplicationManagerClient>();
            client.Init(linking, prefabs);
        }
    }

    private void Update()
    {
        if (server == null) return;

        tickTimer += Time.unscaledDeltaTime;
        float interval = 1f / ticksPerSecond;
        if (tickTimer < interval) return;
        tickTimer -= interval;

        server.MarkUpdate(word.id);
        server.MarkUpdate(cursor.id);
        server.MarkUpdate(gameState.id);
        if (drag != null) server.MarkUpdate(drag.id);

        NetworkManager.Instance.SendRaw(server.WritePacket());
    }

    public void ReadPacket(byte[] data)
    {
        if (client == null || data.Length < 2) return;

        using (BinaryReader reader = new BinaryReader(new MemoryStream(data, 1, data.Length - 1)))
        {
            client.ReadPacket(reader);
        }
    }

    public void SetHostCursor(float x, float y)
    {
        if (cursor != null) cursor.position = new Vector2(x, y);
    }

    public void BeginHostDrag(int letterIndex, bool isFromMixed)
    {
        if (server == null) return;

        EndHostDrag();
        drag = (NetDrag)Spawn(DragType);
        drag.letterIndex = letterIndex;
        drag.isFromMixed = isFromMixed;
    }

    public void MoveHostDrag(float x, float y)
    {
        if (drag != null) drag.position = new Vector2(x, y);
    }

    public void EndHostDrag()
    {
        if (drag == null) return;

        Despawn(drag);
        drag = null;
    }

    private NetObject Spawn(int type)
    {
        GameObject go = Instantiate(prefabs[type]);
        NetObject netObject = go.GetComponent<NetObject>();
        netObject.type = (byte)type;
        netObject.id = linking.Register(go);
        server.MarkCreate(netObject.id);
        return netObject;
    }

    private void Despawn(NetObject netObject)
    {
        server.MarkDestroy(netObject.id);
        linking.Unregister(netObject.id);
        Destroy(netObject.gameObject);
    }
}
