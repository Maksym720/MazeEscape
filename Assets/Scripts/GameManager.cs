using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public enum GameState
    {
        MainMenu,
        Playing,
        Paused,
        Won,
        Lost
    }

    public static GameManager Instance { get; private set; }

    private static int activeLevelNumber = 1;
    private static bool hasStartedSession;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticSessionState()
    {
        activeLevelNumber = 1;
        hasStartedSession = false;
    }

    [Header("Level Rules")]
    [SerializeField] private int totalKeys = 0;
    [SerializeField] private float levelTime = 60f;
    [SerializeField] private bool showMainMenuOnFirstLaunch = true;
    [SerializeField] private bool autoCreateMissingSystems = true;

    [Header("Scoring (Punktacja — GDD §9)")]
    [SerializeField] private int baseExitScore = 100;
    [SerializeField] private int timeBonusPerSecond = 10;
    [SerializeField] private int keyScoreValue = 25;

    [Header("HUD References")]
    [SerializeField] private TextMeshProUGUI keysText;
    [SerializeField] private TextMeshProUGUI timerText;
    [SerializeField] private TextMeshProUGUI scoreText;

    private GameState currentState = GameState.Playing;
    private int collectedKeys;
    private int currentScore;
    private float initialLevelTime;
    private bool doorsUnlockedNotified;

    public GameState CurrentState => currentState;
    public bool IsPlaying => currentState == GameState.Playing;
    public int CurrentLevelNumber => activeLevelNumber;
    public int TotalLevelsCount => MazeLevelGenerator.Instance != null ? MazeLevelGenerator.Instance.LevelCount : 3;
    public int CollectedKeys => collectedKeys;
    public int TotalKeys => totalKeys;
    public int CurrentScore => currentScore;
    public float RemainingTime => levelTime;
    public float ElapsedTime => Mathf.Max(0f, initialLevelTime - levelTime);

    public TextMeshProUGUI KeysText => keysText;
    public TextMeshProUGUI TimerText => timerText;
    public TextMeshProUGUI ScoreText
    {
        get => scoreText;
        set => scoreText = value;
    }

    public event Action OnKeysChanged;
    public event Action OnDoorsUnlocked;
    public event Action<GameState> OnStateChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        Time.timeScale = 1f;
        initialLevelTime = Mathf.Max(1f, levelTime);

        BootstrapSystemsIfNeeded();
    }

    private void Start()
    {
        if (MazeLevelGenerator.Instance != null)
        {
            MazeLevelGenerator.Instance.BuildLevel(activeLevelNumber);
        }
        else
        {
            int keysInScene = FindObjectsByType<KeyItem>().Length;
            if (keysInScene > 0 || totalKeys <= 0)
            {
                totalKeys = keysInScene;
            }
            initialLevelTime = Mathf.Max(1f, levelTime);
        }

        if (UIManager.Instance != null)
        {
            UIManager.Instance.EnsureInitialized(this);
        }

        UpdateUI();
        OnKeysChanged?.Invoke();

        if (CanExit())
        {
            doorsUnlockedNotified = true;
            OnDoorsUnlocked?.Invoke();
        }

        if (showMainMenuOnFirstLaunch && !hasStartedSession)
        {
            EnterMainMenuState();
        }
        else
        {
            hasStartedSession = true;
            EnterPlayingState();
        }
    }

    private void Update()
    {
        HandleHotkeys();

        if (currentState != GameState.Playing)
        {
            return;
        }

        if (levelTime > 0f)
        {
            levelTime = Mathf.Max(0f, levelTime - Time.deltaTime);
            UpdateUI();

            if (levelTime <= 0f)
            {
                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.PlayHazardHit();
                }

                GameOver("Czas");
            }
        }
        else
        {
            GameOver("Czas");
        }
    }

    private void BootstrapSystemsIfNeeded()
    {
        if (!autoCreateMissingSystems) return;

        if (FindAnyObjectByType<AudioManager>() == null)
        {
            new GameObject("AudioManager").AddComponent<AudioManager>();
        }

        if (FindAnyObjectByType<MazeLevelGenerator>() == null)
        {
            new GameObject("MazeLevelGenerator").AddComponent<MazeLevelGenerator>();
        }

        if (FindAnyObjectByType<UIManager>() == null)
        {
            new GameObject("UIManager").AddComponent<UIManager>();
        }

        Camera mainCam = Camera.main;
        if (mainCam != null && mainCam.GetComponent<TopDownCameraFollow>() == null)
        {
            mainCam.gameObject.AddComponent<TopDownCameraFollow>();
        }
    }

    private void HandleHotkeys()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame)
        {
            if (currentState == GameState.Playing)
            {
                PauseGame();
            }
            else if (currentState == GameState.Paused)
            {
                ResumeGame();
            }
        }
        else if (kb.rKey.wasPressedThisFrame && (currentState == GameState.Playing || currentState == GameState.Paused))
        {
            RestartCurrentLevel();
        }
    }

    public void ConfigureForLevel(int requiredKeys, float timeLimitSeconds)
    {
        totalKeys = Mathf.Max(0, requiredKeys);
        collectedKeys = 0;
        doorsUnlockedNotified = false;

        if (timeLimitSeconds > 1f)
        {
            levelTime = timeLimitSeconds;
            initialLevelTime = timeLimitSeconds;
        }

        UpdateUI();
        OnKeysChanged?.Invoke();
    }

    public void StartGameFromMenu()
    {
        hasStartedSession = true;
        EnterPlayingState();
    }

    public void SelectAndStartLevel(int levelNumber)
    {
        activeLevelNumber = Mathf.Clamp(levelNumber, 1, TotalLevelsCount);
        hasStartedSession = true;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void PauseGame()
    {
        if (currentState != GameState.Playing) return;

        SetState(GameState.Paused);
        Time.timeScale = 0f;

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SetPaused(true);
        }

        if (UIManager.Instance != null)
        {
            UIManager.Instance.ShowPause(true);
        }
    }

    public void ResumeGame()
    {
        if (currentState != GameState.Paused) return;

        Time.timeScale = 1f;
        SetState(GameState.Playing);

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SetPaused(false);
        }

        if (UIManager.Instance != null)
        {
            UIManager.Instance.ShowPause(false);
        }
    }

    public void RestartCurrentLevel()
    {
        hasStartedSession = true;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void LoadNextLevel()
    {
        hasStartedSession = true;
        Time.timeScale = 1f;

        int maxLevels = TotalLevelsCount;
        activeLevelNumber = activeLevelNumber >= maxLevels ? 1 : activeLevelNumber + 1;

        int currentBuildIndex = SceneManager.GetActiveScene().buildIndex;
        int sceneCount = SceneManager.sceneCountInBuildSettings;

        if (currentBuildIndex >= 0 && sceneCount > 1)
        {
            int nextSceneIndex = (currentBuildIndex + 1) % sceneCount;
            SceneManager.LoadScene(nextSceneIndex);
        }
        else
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }

    public void GoToMainMenu()
    {
        hasStartedSession = false;
        activeLevelNumber = 1;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void EnterMainMenuState()
    {
        SetState(GameState.MainMenu);
        Time.timeScale = 0f;

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SetPaused(true);
        }

        if (UIManager.Instance != null)
        {
            UIManager.Instance.ShowMainMenu();
        }
    }

    private void EnterPlayingState()
    {
        Time.timeScale = 1f;
        SetState(GameState.Playing);

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SetPaused(false);
        }

        if (UIManager.Instance != null)
        {
            UIManager.Instance.ShowHUD();
        }

        UpdateUI();
    }

    public void CollectKey(int customBonusPoints = -1)
    {
        if (currentState != GameState.Playing) return;

        collectedKeys++;
        int pointsToAdd = customBonusPoints >= 0 ? customBonusPoints : keyScoreValue;
        currentScore += Mathf.Max(0, pointsToAdd);

        UpdateUI();
        OnKeysChanged?.Invoke();

        if (!doorsUnlockedNotified && CanExit())
        {
            doorsUnlockedNotified = true;
            Debug.Log("Wszystkie klucze zebrane! Drzwi wyjściowe zostały otwarte.");
            OnDoorsUnlocked?.Invoke();
        }
    }

    public void AddScore(int points)
    {
        if (currentState != GameState.Playing || points <= 0) return;

        currentScore += points;
        UpdateUI();
    }

    public bool CanExit()
    {
        return collectedKeys >= totalKeys;
    }

    public void CompleteLevel()
    {
        if (currentState != GameState.Playing || !CanExit()) return;

        SetState(GameState.Won);

        int timeBonus = Mathf.CeilToInt(Mathf.Max(0f, levelTime)) * timeBonusPerSecond;
        currentScore += baseExitScore + timeBonus;
        UpdateUI();

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayWin();
            AudioManager.Instance.SetPaused(true);
        }

        float elapsed = ElapsedTime;
        Debug.Log($"Poziom {activeLevelNumber} ukończony! Wynik: {currentScore}, Czas: {elapsed:F1}s");

        if (UIManager.Instance != null)
        {
            UIManager.Instance.ShowWin(currentScore, elapsed, levelTime);
        }
        else
        {
            LoadNextLevel();
        }
    }

    public void GameOver(string reason)
    {
        if (currentState != GameState.Playing) return;

        SetState(GameState.Lost);

        string displayReason = string.IsNullOrWhiteSpace(reason) ? "Wróg" : reason;
        Debug.Log($"Przegrana! Powód porażki: {displayReason}");

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SetPaused(true);
        }

        if (UIManager.Instance != null)
        {
            UIManager.Instance.ShowLose(displayReason);
        }
        else
        {
            RestartCurrentLevel();
        }
    }

    private void SetState(GameState newState)
    {
        currentState = newState;
        OnStateChanged?.Invoke(currentState);
    }

    private void UpdateUI()
    {
        if (keysText != null)
        {
            keysText.text = $"Klucze: {collectedKeys}/{totalKeys}";
        }

        if (timerText != null)
        {
            timerText.text = $"Czas: {Mathf.CeilToInt(levelTime)}s";
        }

        if (scoreText != null)
        {
            scoreText.text = $"Wynik: {currentScore}";
        }

        if (UIManager.Instance != null)
        {
            UIManager.Instance.UpdateHUD(collectedKeys, totalKeys, levelTime, currentScore, activeLevelNumber);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }
}
