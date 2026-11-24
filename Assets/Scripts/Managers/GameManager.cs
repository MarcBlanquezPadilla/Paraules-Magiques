using TMPro;
using UnityEngine;

public class GameManager : MonoBehaviour
{
    #region Instance

    private static GameManager _instance;
    public static GameManager Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<GameManager>();
            }
            return _instance;
        }
    }

    #endregion

    public enum Mode { Normal, Timed }
    public enum Difficulty { Easy, Normal, Hard }
    public enum WordResult : byte { None, Correct, Wrong }

    [SerializeField] private Mode mode;
    [SerializeField] private Difficulty difficulty;

    [SerializeField] private int wordsToWin;
    [SerializeField] private int timeToEnd;
    [SerializeField] private float timeCorrectWord;

    private WordsManager wordsManager;
    [SerializeField] private BruixaBehaviour _bruixa;
    [SerializeField] private GameObject pauseMenu;
    [SerializeField] private GameObject tutorialMenu;
    [SerializeField] private GameObject contadorRatoli;
    [SerializeField] private GameObject contador;

    private int wordCounter;
    private float endTimer;
    private float correctWordTimer;
    private float finishTimer;
    private bool changingWord;
    private bool leaving;
    private WordResult result;
    private WordResult shownResult;

    private bool IsHost => !NetworkManager.Instance.isMultiplayer || NetworkManager.Instance.isServer;

    public int WordCounter => wordCounter;
    public float ElapsedTime => endTimer;
    public byte Result => (byte)result;

    private void Awake()
    {
        difficulty = (Difficulty)DataManager.Instance.data.difficulty;
        mode = (Mode)DataManager.Instance.data.mode;
        wordsManager = GetComponent<WordsManager>();
        wordCounter = 0;
    }

    private void Start()
    {
        wordsManager.ChangeWord();

        contadorRatoli.GetComponentInChildren<TextMeshProUGUI>().text = DataManager.Instance.data.mouses.ToString();
        pauseMenu.SetActive(false);
        tutorialMenu.SetActive(false);
    }

    private void Update()
    {
        endTimer += Time.deltaTime;

        switch (mode)
        {
            case Mode.Normal:
                contador.GetComponentInChildren<TextMeshProUGUI>().text = wordCounter + " / " + wordsToWin;
                break;

            case Mode.Timed:
                contador.GetComponentInChildren<TextMeshProUGUI>().text = ((int)Mathf.Clamp(timeToEnd - endTimer, 0, int.MaxValue)).ToString();
                if (endTimer > timeToEnd)
                {
                    int divider = Mathf.Clamp(timeToEnd / 10, 1, int.MaxValue);
                    int mousesToSum = wordCounter / divider;
                    DataManager.Instance.data.mouseNum = mousesToSum;
                    DataManager.Instance.data.wordsNum = wordCounter;
                    ScenesManager.Instance.ChangeScene("MenuWin");
                }
                break;
        }

        if (mode == Mode.Normal && wordCounter >= wordsToWin)
        {
            finishTimer += Time.deltaTime;
            if (finishTimer > timeCorrectWord && !leaving)
            {
                leaving = true;
                DataManager.Instance.data.mouseNum = 1;
                ScenesManager.Instance.ChangeScene("MenuWin");
            }
            return;
        }

        if (changingWord && IsHost)
        {
            correctWordTimer += Time.deltaTime;

            if (correctWordTimer > timeCorrectWord)
            {
                if (result == WordResult.Correct) wordsManager.ChangeWord();
                else wordsManager.ReloadWord();
                result = WordResult.None;
                changingWord = false;
            }
        }
    }

    private void LateUpdate()
    {
        if (IsHost || result == shownResult) return;

        shownResult = result;
        if (result == WordResult.None) return;

        bool correct = result == WordResult.Correct;
        wordsManager.ShowResult(correct);
        if (correct) _bruixa.BruixaHappy();
        else _bruixa.BruixaSad();
    }

    public void Exit()
    {
        Application.Quit();
    }

    public void SetMode(Mode _mode) { mode = _mode; }
    public void SetDifficulty(Difficulty _difficulty) { difficulty = _difficulty; }
    public Mode GetMode() { return mode; }
    public Difficulty GetDifficulty() { return difficulty; }

    public void CompleteWord()
    {
        wordCounter++;
        correctWordTimer = 0;
        changingWord = true;
        result = WordResult.Correct;
        wordsManager.ShowCorrect(true);
        _bruixa.BruixaHappy();
    }

    public void FailWord()
    {
        correctWordTimer = 0;
        changingWord = true;
        result = WordResult.Wrong;
        wordsManager.ShowCorrect(false);
        _bruixa.BruixaSad();
    }

    public void ApplyReplicatedState(int counter, float elapsed, byte newResult)
    {
        wordCounter = counter;
        if (Mathf.Abs(endTimer - elapsed) > 0.5f) endTimer = elapsed;
        result = (WordResult)newResult;
    }

    public void ChangeScene(string s)
    {
        DataManager.Instance.SaveData();
        ScenesManager.Instance.ChangeScene(s);
    }
}