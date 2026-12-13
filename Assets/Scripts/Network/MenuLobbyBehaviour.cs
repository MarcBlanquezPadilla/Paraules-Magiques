using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class MenuLobbyBehaviour : MonoBehaviour
{
    [SerializeField] TextMeshProUGUI ipText;

    [SerializeField] TextMeshProUGUI localName;
    [SerializeField] TextMeshProUGUI remoteName;

    [SerializeField] GameObject playLocker;
    [SerializeField] TextMeshProUGUI netModeText;
    [SerializeField] TextMeshProUGUI difficultyText;
    
    [SerializeField] GameObject joinCanvas;
    [SerializeField] GameObject multiplayerCanvas;

    private float lobbySyncTimer;

    private void Update()
    {
        string code = NetworkUtils.IpToCode(NetworkUtils.GetLocalIPAddress());
        if (ipText.text != code)
        {
            ipText.text = code;
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)ipText.transform.parent);
        }

        localName.text = NetworkManager.Instance.playerName + "(Tú)";
        remoteName.text = NetworkManager.Instance.remotePlayerName;

        lobbySyncTimer += Time.unscaledDeltaTime;
        if (NetworkManager.Instance.isServer && lobbySyncTimer > 0.5f)
        {
            lobbySyncTimer = 0f;
            NetworkManager.Instance.SendText("LOBBY:" + (int)NetworkManager.Instance.netMode + ":" + DataManager.Instance.data.difficulty);
        }

        playLocker.SetActive(!NetworkManager.Instance.AreBothPlayersConnected || !NetworkManager.Instance.isServer);
        if (netModeText != null) netModeText.text = new[] { "COOPERATIU", "CURSA", "ROBATORI", "SUPERVIVÈNCIA", "BOMBA" }[(int)NetworkManager.Instance.netMode];
        if (difficultyText != null) difficultyText.text = new[] { "FÀCIL", "NORMAL", "DIFÍCIL" }[DataManager.Instance.data.difficulty];

        if (NetworkManager.Instance == null || !NetworkManager.Instance.isMultiplayer)
        {
            ExitLobby();
            return;
        }
    }

    public void OnClickEnrere()
    {
        if (NetworkManager.Instance != null)
        {
            bool isHost = NetworkManager.Instance.isServer;

            if (isHost)
            {
                if (multiplayerCanvas != null) multiplayerCanvas.SetActive(true);
                if (joinCanvas != null) joinCanvas.SetActive(false);
            }
            else
            {
                if (multiplayerCanvas != null) multiplayerCanvas.SetActive(false);
                if (joinCanvas != null) joinCanvas.SetActive(true);
            }
            NetworkManager.Instance.SendText("DISCONNECT");
            NetworkManager.Instance.StopNetwork();
        }

        gameObject.SetActive(false);
    }
    
    public void OnClickJugar()
    {
        if (NetworkManager.Instance != null && NetworkManager.Instance.isServer)
        {
            NetworkManager.Instance.SendStart();
            ScenesManager.Instance.ChangeScene("SampleScene");
        }
    }
    
    public void OnClickNetMode(int mode)
    {
        if (!NetworkManager.Instance.isServer) return;
        NetworkManager.Instance.netMode = (NetworkManager.NetMode)mode;
    }

    public void OnClickNextNetMode()
    {
        if (!NetworkManager.Instance.isServer) return;
        int count = System.Enum.GetValues(typeof(NetworkManager.NetMode)).Length;
        NetworkManager.Instance.netMode = (NetworkManager.NetMode)(((int)NetworkManager.Instance.netMode + 1) % count);
    }

    public void OnClickNextDifficulty()
    {
        if (!NetworkManager.Instance.isServer) return;
        int count = System.Enum.GetValues(typeof(GameManager.Difficulty)).Length;
        DataManager.Instance.ChangeDifficulty((DataManager.Instance.data.difficulty + 1) % count);
    }

    public void ExitLobby()
    {
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.StopNetwork();
        }

        bool isHost = NetworkManager.Instance != null && NetworkManager.Instance.isServer;

        if (isHost)
        {
            if (multiplayerCanvas != null) multiplayerCanvas.SetActive(true);
            if (joinCanvas != null) joinCanvas.SetActive(false);
        }
        else
        {
            if (multiplayerCanvas != null) multiplayerCanvas.SetActive(false);
            if (joinCanvas != null) joinCanvas.SetActive(true);
        }

        gameObject.SetActive(false);
    }
}
