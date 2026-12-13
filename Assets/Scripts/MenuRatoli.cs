using TMPro;
using UnityEngine;

public class MenuRatoli : MonoBehaviour
{
    [SerializeField] TextMeshProUGUI text;
    [SerializeField] GameObject locker;
    
    private void Start()
    {
        AudioManager.Instance.PlayAudio("soTrobarRatoli");
        if (NetworkManager.Instance.IsSurvival)
        {
            int words = DataManager.Instance.data.wordsNum;
            bool newRecord = words > DataManager.Instance.data.survivalRecord;
            if (newRecord) DataManager.Instance.data.survivalRecord = words;
            text.text = (newRecord ? "NOU R\u00C8CORD! " : "") + "HEU AGUANTAT " + words + " PARAULES. R\u00C8CORD: " + DataManager.Instance.data.survivalRecord + ". RATOLINS: " + DataManager.Instance.data.mouseNum + ".";
            text.fontSize = 65;
        }
        else if (NetworkManager.Instance.IsRace || NetworkManager.Instance.IsLetterDuel)
        {
            int me = DataManager.Instance.data.wordsNum;
            int rival = DataManager.Instance.data.rivalWordsNum;
            string verdict = me > rival ? "HAS GUANYAT!" : me < rival ? "HAS PERDUT..." : "EMPAT!";
            text.text = verdict + (NetworkManager.Instance.IsBomb ? "" : " " + me + " / " + rival + ".") + " RATOLINS: " + DataManager.Instance.data.mouseNum + ".";
            text.fontSize = 65;
        }
        else
        switch (DataManager.Instance.data.mode)
        {
            case 0:
                text.text = "FELICITATS! HAS TROBAT EL RATOLÍ.";
                text.fontSize = 80;
                break;
            
            case 1:
                text.text = "FELICITATS! HAS COMPLETAT " + DataManager.Instance.data.wordsNum + " PARAULES I TROBAT " + DataManager.Instance.data.mouseNum + " RATOLINS.";
                text.fontSize = 65;
                break;
        }
        DataManager.Instance.data.mouses += DataManager.Instance.data.mouseNum;
        DataManager.Instance.SaveData();
    }

    private void Update()
    {
        if (NetworkManager.Instance.isMultiplayer && NetworkManager.Instance.isServer)
            locker.SetActive(false);
        else if (NetworkManager.Instance.isMultiplayer && !NetworkManager.Instance.isServer)
            locker.SetActive(true);
        else locker.SetActive(false);
    }

    public void ChangeGameScene()
    {
        if (NetworkManager.Instance != null && NetworkManager.Instance.isServer)
        {
            NetworkManager.Instance.SendStart();
        }
        ScenesManager.Instance.ChangeScene("SampleScene");
    }
    public void ChangeMenuScene()
    {
        ScenesManager.Instance.ChangeScene("MainMenu");
    }
}
