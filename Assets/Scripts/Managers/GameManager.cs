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
    public enum WordResult : byte { None, Correct, Wrong, Lost }

    [SerializeField] private Mode mode;
    [SerializeField] private Difficulty difficulty;

    [SerializeField] private int wordsToWin;
    [SerializeField] private int timeToEnd;
    [SerializeField] private float survivalBonus = 10f;
    [SerializeField] private float survivalBonusStep = 0.5f;
    [SerializeField] private float survivalMinBonus = 2f;
    [SerializeField] private float survivalPenalty = 5f;
    [SerializeField] private float bombStart = 8f;
    [SerializeField] private float bombStep = 0.25f;
    [SerializeField] private float bombMin = 3f;
    [SerializeField] private float wrongLetterPenalty = 1f;
    [SerializeField] private Color bombWarningColor = Color.red;
    [SerializeField] private float timeCorrectWord;

    private WordsManager wordsManager;
    [SerializeField] private BruixaBehaviour _bruixa;
    [SerializeField] private GameObject pauseMenu;
    [SerializeField] private GameObject tutorialMenu;
    [SerializeField] private GameObject contadorRatoli;
    [SerializeField] private GameObject contador;

    private int wordCounter;
    private float endTimer;
    private float bonusTime;
    private float correctWordTimer;
    private float finishTimer;
    private bool changingWord;
    private bool leaving;
    private WordResult result;
    private WordResult shownResult;

    private bool IsHost => !NetworkManager.Instance.IsSharedBoard || NetworkManager.Instance.isServer;

    public bool IsChangingWord => changingWord;

    private int hostScore;
    private int clientScore;
    public int HostScore => hostScore;
    public int ClientScore => clientScore;

    private bool turnHost = true;
    private float bombTimer;
    private int bombPasses;
    private bool clockPlaying;
    private bool shownTurn = true;
    private Color contadorColor;
    public bool TurnHost => turnHost;
    public float BombTimer => bombTimer;
    public bool IsMyTurn => !NetworkManager.Instance.IsBomb || turnHost == NetworkManager.Instance.isServer;

    private int MyScore => !NetworkManager.Instance.IsLetterDuel ? wordCounter : NetworkManager.Instance.isServer ? hostScore : clientScore;
    private int RivalScore => !NetworkManager.Instance.IsLetterDuel ? rivalCounter : NetworkManager.Instance.isServer ? clientScore : hostScore;
    public int WordCounter => wordCounter;
    public float ElapsedTime => endTimer;
    public float BonusTime => bonusTime;
    public byte Result => (byte)result;

    private void Awake()
    {
        difficulty = (Difficulty)DataManager.Instance.data.difficulty;
        mode = (Mode)DataManager.Instance.data.mode;
        if (NetworkManager.Instance.IsSurvival) mode = Mode.Timed;
        if (NetworkManager.Instance.IsBomb)
        {
            mode = Mode.Normal;
            hostScore = clientScore = 1;
            bombTimer = bombStart;
        }
        wordsManager = GetComponent<WordsManager>();
        wordCounter = 0;
    }

    private void Start()
    {
        wordsManager.ChangeWord();

        contadorRatoli.GetComponentInChildren<TextMeshProUGUI>().text = DataManager.Instance.data.mouses.ToString();
        pauseMenu.SetActive(false);
        contadorColor = contador.GetComponentInChildren<TextMeshProUGUI>().color;
        tutorialMenu.SetActive(false);
        if (rivalText != null) rivalText.gameObject.SetActive(NetworkManager.Instance.IsRace);
    }

    private void Update()
    {
        endTimer += Time.deltaTime;
        if (NetworkManager.Instance.IsRace) UpdateRace();
        if (NetworkManager.Instance.IsBomb) UpdateBomb();

        switch (mode)
        {
            case Mode.Normal:
                contador.GetComponentInChildren<TextMeshProUGUI>().text = NetworkManager.Instance.IsBomb ? BombText()
                    : NetworkManager.Instance.IsRace || NetworkManager.Instance.IsSteal
                    ? MyScore + " / " + RivalScore
                    : wordCounter + " / " + wordsToWin;
                break;

            case Mode.Timed:
                contador.GetComponentInChildren<TextMeshProUGUI>().text = ((int)Mathf.Clamp(timeToEnd + bonusTime - endTimer, 0, int.MaxValue)).ToString();
                if (endTimer > timeToEnd + bonusTime)
                {
                    int divider = Mathf.Clamp(timeToEnd / 10, 1, int.MaxValue);
                    int mousesToSum = MyScore < RivalScore ? 0 : wordCounter / divider;
                    DataManager.Instance.data.rivalWordsNum = RivalScore;
                    DataManager.Instance.data.mouseNum = mousesToSum;
                    DataManager.Instance.data.wordsNum = MyScore;
                    ScenesManager.Instance.ChangeScene("MenuWin");
                }
                break;
        }

        if (NetworkManager.Instance.IsBomb ? hostScore <= 0 || clientScore <= 0 : mode == Mode.Normal && (wordCounter >= wordsToWin || rivalCounter >= wordsToWin))
        {
            finishTimer += Time.deltaTime;
            if (finishTimer > timeCorrectWord && !leaving)
            {
                leaving = true;
                DataManager.Instance.data.mouseNum = MyScore >= RivalScore ? 1 : 0;
                DataManager.Instance.data.wordsNum = MyScore;
                DataManager.Instance.data.rivalWordsNum = RivalScore;
                ScenesManager.Instance.ChangeScene("MenuWin");
            }
            return;
        }

        if (changingWord && IsHost)
        {
            correctWordTimer += Time.deltaTime;

            if (correctWordTimer > timeCorrectWord)
            {
                if (result == WordResult.Correct || result == WordResult.Lost) wordsManager.ChangeWord();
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

        if (NetworkManager.Instance.IsBomb) StopClock();
        bool correct = result == WordResult.Correct || (result == WordResult.Lost && NetworkManager.Instance.IsBomb && clientScore > 0);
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
        if (NetworkManager.Instance.IsSurvival) bonusTime += Mathf.Max(survivalMinBonus, survivalBonus - (wordCounter - 1) * survivalBonusStep);
        correctWordTimer = 0;
        changingWord = true;
        result = WordResult.Correct;
        wordsManager.ShowCorrect(true);
        _bruixa.BruixaHappy();
    }

    public void FailWord()
    {
        if (NetworkManager.Instance.IsSurvival) bonusTime -= survivalPenalty;
        correctWordTimer = 0;
        changingWord = true;
        result = WordResult.Wrong;
        wordsManager.ShowCorrect(false);
        _bruixa.BruixaSad();
    }

    private string BombText()
    {
        return IsMyTurn ? Mathf.CeilToInt(Mathf.Max(0f, bombTimer)).ToString() : "ESPERA";
    }

    private void UpdateBomb()
    {
        if (NetworkManager.Instance.isServer && !changingWord && hostScore > 0 && clientScore > 0)
        {
            bombTimer -= Time.deltaTime;
            if (bombTimer <= 0f) ExplodeBomb();
        }

        bool clock = IsMyTurn && !changingWord && bombTimer > 0f && bombTimer <= 3f;
        if (clock && !clockPlaying)
        {
            clockPlaying = true;
            AudioManager.Instance.PlayAudio("soRellotge");
        }
        else if (!clock && clockPlaying) StopClock();

        contador.GetComponentInChildren<TextMeshProUGUI>().color = IsMyTurn && bombTimer <= 2f ? bombWarningColor : contadorColor;

        if (IsMyTurn != shownTurn)
        {
            shownTurn = IsMyTurn;
            wordsManager.UpdateDisplay();
        }
    }

    private void StopClock()
    {
        clockPlaying = false;
        AudioManager.Instance.StopAudio("soRellotge");
    }

    private void OnDestroy()
    {
        if (clockPlaying && AudioManager.Instance != null) AudioManager.Instance.StopAudio("soRellotge");
    }

    private float NextBombTime()
    {
        return Mathf.Ceil(Mathf.Max(bombMin, bombStart - bombPasses * bombStep));
    }

    public void PassBomb()
    {
        turnHost = !turnHost;
        if (!NetworkManager.Instance.isServer) return;
        bombPasses++;
        bombTimer = NextBombTime();
    }

    public void BombPenalty()
    {
        if (!changingWord) bombTimer -= wrongLetterPenalty;
    }

    private void ExplodeBomb()
    {
        StopClock();
        bool hostExploded = turnHost;
        if (hostExploded) hostScore--;
        else clientScore--;
        wordsManager.CancelCurrentDrag();
        turnHost = !turnHost;
        bombTimer = NextBombTime();
        correctWordTimer = 0;
        changingWord = true;
        result = WordResult.Lost;
        wordsManager.ShowResult(!hostExploded);
        if (hostExploded) _bruixa.BruixaSad();
        else _bruixa.BruixaHappy();
    }

    public void ApplyBombState(bool newTurnHost, float newBombTimer)
    {
        turnHost = newTurnHost;
        bombTimer = newBombTimer;
    }

    public void ApplyReplicatedState(int counter, float elapsed, float newBonusTime, byte newResult, int newHostScore, int newClientScore)
    {
        bonusTime = newBonusTime;
        if (Mathf.Abs(endTimer - elapsed) > 0.5f) endTimer = elapsed;
        if (NetworkManager.Instance.IsBomb && (newHostScore < hostScore || newClientScore < clientScore)) wordsManager.CancelCurrentDrag();
        if (NetworkManager.Instance.IsRace) return;
        hostScore = newHostScore;
        clientScore = newClientScore;
        wordCounter = counter;
        result = (WordResult)newResult;
    }


    [SerializeField] private TextMeshProUGUI rivalText;

    private int rivalCounter;
    private int raceWordIndex;
    private int rivalProgress;
    private int sentProgress = -1;
    private bool lastRaceWinnerHost;

    public int RaceWordIndex => raceWordIndex;
    public bool LastRaceWinnerHost => lastRaceWinnerHost;
    public int RaceProgress => wordsManager.PlacedLetters();

    public void ClaimRaceWord()
    {
        if (NetworkManager.Instance.isServer) ResolveRaceWord(raceWordIndex, true);
        else NetworkManager.Instance.SendReliableText("RACE_CLAIM:" + raceWordIndex);
    }

    private void ResolveRaceWord(int index, bool hostWon)
    {
        if (index != raceWordIndex) return;
        ApplyRaceWin(index, hostWon);
    }

    private void ApplyRaceWin(int index, bool hostWon)
    {
        if (index != raceWordIndex) return;
        raceWordIndex++;
        lastRaceWinnerHost = hostWon;
        rivalProgress = 0;
        wordsManager.MarkWordDone();

        if (hostWon == NetworkManager.Instance.isServer)
        {
            CompleteWord();
            AudioManager.Instance.PlayAudio("soCorrecte");
            return;
        }

        rivalCounter++;
        correctWordTimer = 0;
        changingWord = true;
        result = WordResult.Lost;
        wordsManager.CancelCurrentDrag();
        wordsManager.ShowCorrect(false);
        _bruixa.BruixaSad();
        AudioManager.Instance.PlayAudio("soIncorrecte", 0.7f);
    }

    public void OnRaceMessage(string text)
    {
        string[] p = text.Split(':');
        if (p.Length < 2 || !int.TryParse(p[1], out int index)) return;

        switch (p[0])
        {
            case "RACE_CLAIM":
                if (NetworkManager.Instance.isServer) ResolveRaceWord(index, false);
                break;
            case "RACE_PROGRESS":
                if (index == raceWordIndex && p.Length > 2 && int.TryParse(p[2], out int placed)) rivalProgress = placed;
                break;
        }
    }

    private void UpdateRace()
    {
        int placed = wordsManager.PlacedLetters();
        if (!NetworkManager.Instance.isServer && placed != sentProgress)
        {
            sentProgress = placed;
            NetworkManager.Instance.SendReliableText("RACE_PROGRESS:" + raceWordIndex + ":" + placed);
        }

        if (rivalText != null)
            rivalText.text = NetworkManager.Instance.remotePlayerName + ": " + rivalCounter + "  (" + rivalProgress + "/" + wordsManager.HiddenLetters() + ")";
    }

    public void ApplyRaceState(int index, bool lastWinnerHost, int hostProgress)
    {
        while (raceWordIndex < index) ApplyRaceWin(raceWordIndex, lastWinnerHost);
        if (index == raceWordIndex) rivalProgress = hostProgress;
    }


    public void AddStealScores(int host, int client)
    {
        hostScore += host;
        clientScore += client;
    }

    public void ChangeScene(string s)
    {
        DataManager.Instance.SaveData();
        ScenesManager.Instance.ChangeScene(s);
    }
}