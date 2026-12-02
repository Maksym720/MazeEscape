using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    [Header("HUD Elements")]
    [SerializeField] private GameObject hudContainer;
    [SerializeField] private TMP_Text hudLevelText;
    [SerializeField] private TMP_Text hudScoreText;

    [Header("Menu Główne (Main Menu — GDD §10)")]
    [SerializeField] private GameObject mainMenuPanel;
    [SerializeField] private UnityEngine.UI.Button startButton;
    [SerializeField] private UnityEngine.UI.Button levelSelectButton;
    [SerializeField] private UnityEngine.UI.Button authorButton;
    [SerializeField] private UnityEngine.UI.Button quitButton;
    [SerializeField] private GameObject levelSelectPanel;

    [Header("Ekran Autora (Author Info)")]
    [SerializeField] private GameObject authorPanel;
    [SerializeField] private TMP_Text authorInfoText;
    [SerializeField] private UnityEngine.UI.Button authorBackButton;

    [Header("Pauza (Pause Screen)")]
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private UnityEngine.UI.Button resumeButton;
    [SerializeField] private UnityEngine.UI.Button pauseRestartButton;
    [SerializeField] private UnityEngine.UI.Button pauseMainMenuButton;

    [Header("Ekran Wygranej (Win Screen — GDD §10)")]
    [SerializeField] private GameObject winPanel;
    [SerializeField] private TMP_Text winScoreText;
    [SerializeField] private TMP_Text winTimeText;
    [SerializeField] private UnityEngine.UI.Button nextLevelButton;

    [Header("Ekran Przegranej (Lose Screen — GDD §10)")]
    [SerializeField] private GameObject losePanel;
    [SerializeField] private TMP_Text loseReasonText;
    [SerializeField] private TMP_Text loseScoreText;
    [SerializeField] private UnityEngine.UI.Button retryButton;

    [Header("Nawigacja (Navigation)")]
    [SerializeField] private UnityEngine.UI.Button returnMenuButton;
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    private Canvas rootCanvas;
    private bool isInitialized;

    private static readonly Color ScrimColor = new Color(0.06f, 0.09f, 0.14f, 0.88f);
    private static readonly Color CardColor = new Color(0.11f, 0.16f, 0.24f, 0.96f);
    private static readonly Color PrimaryButtonColor = new Color(0.18f, 0.68f, 0.38f, 1f);
    private static readonly Color SecondaryButtonColor = new Color(0.22f, 0.45f, 0.78f, 1f);
    private static readonly Color DangerButtonColor = new Color(0.78f, 0.24f, 0.24f, 1f);
    private static readonly Color AccentGoldColor = new Color(1f, 0.84f, 0.25f, 1f);

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void Start()
    {
        if (GameManager.Instance != null)
        {
            EnsureInitialized(GameManager.Instance);
        }
    }

    public void EnsureInitialized(GameManager manager)
    {
        if (isInitialized) return;
        isInitialized = true;

        EnsureCanvasAndEventSystem();
        ConfigureHudLayout(manager);
        BuildMissingScreens();
        WireInspectorButtons();
    }

    private void EnsureCanvasAndEventSystem()
    {
        rootCanvas = FindAnyObjectByType<Canvas>();
        if (rootCanvas == null)
        {
            GameObject canvasGo = new GameObject("Canvas");
            rootCanvas = canvasGo.AddComponent<Canvas>();
            rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;

            UnityEngine.UI.CanvasScaler scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();
        }
        else if (rootCanvas.transform.parent != null && rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
        {
            rootCanvas.transform.SetParent(null, false);
        }

        if (FindAnyObjectByType<EventSystem>() == null)
        {
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();
        }
    }

    private void ConfigureHudLayout(GameManager manager)
    {
        if (rootCanvas == null) return;

        if (hudContainer == null)
        {
            GameObject bar = new GameObject("HUD_TopBar");
            RectTransform barRect = bar.AddComponent<RectTransform>();
            barRect.SetParent(rootCanvas.transform, false);
            barRect.anchorMin = new Vector2(0f, 1f);
            barRect.anchorMax = new Vector2(1f, 1f);
            barRect.pivot = new Vector2(0.5f, 1f);
            barRect.anchoredPosition = Vector2.zero;
            barRect.sizeDelta = new Vector2(0f, 68f);

            UnityEngine.UI.Image bg = bar.AddComponent<UnityEngine.UI.Image>();
            bg.color = new Color(0.05f, 0.08f, 0.13f, 0.72f);
            bg.raycastTarget = false;

            hudContainer = bar;

            if (manager != null && manager.KeysText != null)
            {
                StyleHudText(manager.KeysText, barRect, new Vector2(0f, 0.5f), new Vector2(28f, 0f), TextAlignmentOptions.MidlineLeft);
            }

            if (manager != null && manager.TimerText != null)
            {
                StyleHudText(manager.TimerText, barRect, new Vector2(0.28f, 0.5f), Vector2.zero, TextAlignmentOptions.MidlineLeft);
            }

            if (hudScoreText == null)
            {
                if (manager != null && manager.ScoreText != null)
                {
                    hudScoreText = manager.ScoreText;
                    StyleHudText(hudScoreText, barRect, new Vector2(0.54f, 0.5f), Vector2.zero, TextAlignmentOptions.MidlineLeft);
                }
                else
                {
                    TextMeshProUGUI createdScore = CreateHudLabel("ScoreText", barRect, new Vector2(0.54f, 0.5f), Vector2.zero, "Wynik: 0", TextAlignmentOptions.MidlineLeft);
                    hudScoreText = createdScore;
                    if (manager != null)
                    {
                        manager.ScoreText = createdScore;
                    }
                }
            }

            if (hudLevelText == null)
            {
                hudLevelText = CreateHudLabel("LevelAndHintText", barRect, new Vector2(1f, 0.5f), new Vector2(-28f, 0f), "Poziom 1  |  [Esc] Pauza  [R] Restart", TextAlignmentOptions.MidlineRight);
            }
        }
    }

    private static void StyleHudText(TMP_Text textComp, RectTransform parent, Vector2 anchor, Vector2 anchoredPos, TextAlignmentOptions align)
    {
        RectTransform rt = textComp.rectTransform;
        rt.SetParent(parent, false);
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = new Vector2(380f, 56f);

        textComp.fontSize = 32f;
        textComp.fontStyle = FontStyles.Bold;
        textComp.alignment = align;
        textComp.textWrappingMode = TextWrappingModes.NoWrap;
        textComp.raycastTarget = false;
    }

    private static TextMeshProUGUI CreateHudLabel(string name, RectTransform parent, Vector2 anchor, Vector2 pos, string initialText, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(480f, 56f);

        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        if (TMP_Settings.defaultFontAsset != null)
        {
            tmp.font = TMP_Settings.defaultFontAsset;
        }
        tmp.text = initialText;
        tmp.fontSize = 30f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = Color.white;
        tmp.alignment = align;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        return tmp;
    }

    public const string DefaultAuthorCredits =
        "Autor: Maksym Pastukh\n" +
        "Nr albumu (ID): 430638\n" +
        "Wydział Matematyki i Informatyki, Uniwersytet Łódzki";

    private void BuildMissingScreens()
    {
        if (rootCanvas == null) return;

        if (mainMenuPanel == null)
        {
            mainMenuPanel = CreateOverlayCard("MainMenuPanel", "MAZE ESCAPE", "Zbierz wszystkie klucze i ucieknij z labiryntu przed upływem czasu!", AccentGoldColor, out RectTransform content);
            startButton = CreateStyledButton(content, "StartButton", "Start", PrimaryButtonColor, StartFromMenu);
            levelSelectButton = CreateStyledButton(content, "LevelSelectButton", "Wybór Poziomu", SecondaryButtonColor, OpenLevelSelect);
            authorButton = CreateStyledButton(content, "AuthorButton", "Autor", SecondaryButtonColor, OpenAuthorScreen);
            quitButton = CreateStyledButton(content, "QuitButton", "Wyjście", DangerButtonColor, QuitGame);
            mainMenuPanel.SetActive(false);
        }
        else if (authorButton == null)
        {
            Transform cardTr = mainMenuPanel.transform.Find("Card");
            RectTransform menuCard = (cardTr != null ? cardTr : mainMenuPanel.transform) as RectTransform;
            if (menuCard != null)
            {
                menuCard.sizeDelta = new Vector2(Mathf.Max(720f, menuCard.sizeDelta.x), Mathf.Max(660f, menuCard.sizeDelta.y));
                Transform existingAuthorBtn = menuCard.Find("AuthorButton");
                if (existingAuthorBtn != null)
                {
                    authorButton = existingAuthorBtn.GetComponent<UnityEngine.UI.Button>();
                }
                else
                {
                    authorButton = CreateStyledButton(menuCard, "AuthorButton", "Autor", SecondaryButtonColor, OpenAuthorScreen);
                    if (levelSelectButton != null && levelSelectButton.transform.parent == menuCard)
                    {
                        authorButton.transform.SetSiblingIndex(levelSelectButton.transform.GetSiblingIndex() + 1);
                    }
                    else if (quitButton != null && quitButton.transform.parent == menuCard)
                    {
                        authorButton.transform.SetSiblingIndex(quitButton.transform.GetSiblingIndex());
                    }
                }
            }
        }

        if (levelSelectPanel == null)
        {
            levelSelectPanel = CreateOverlayCard("LevelSelectPanel", "WYBÓR POZIOMU", "Wybierz poziom trudności labiryntu:", AccentGoldColor, out RectTransform content);
            int count = GameManager.Instance != null ? GameManager.Instance.TotalLevelsCount : 3;
            for (int i = 1; i <= count; i++)
            {
                int capturedLevel = i;
                string label = MazeLevelGenerator.Instance != null
                    ? MazeLevelGenerator.Instance.GetLevelTitle(i)
                    : $"Poziom {i}";
                CreateStyledButton(content, $"Level_{i}_Button", label, SecondaryButtonColor, () => SelectLevelByNumber(capturedLevel));
            }
            CreateStyledButton(content, "BackToMenuButton", "Powrót", DangerButtonColor, CloseLevelSelect);
            levelSelectPanel.SetActive(false);
        }

        if (authorPanel == null)
        {
            Transform existingAuthor = rootCanvas.transform.Find("AuthorPanel");
            if (existingAuthor != null)
            {
                authorPanel = existingAuthor.gameObject;
            }
            else
            {
                authorPanel = CreateOverlayCard("AuthorPanel", "AUTOR", null, AccentGoldColor, out RectTransform content);
                content.sizeDelta = new Vector2(760f, 470f);

                authorInfoText = CreateBodyLabel(content, "AuthorInfoText", DefaultAuthorCredits, 28f);
                authorInfoText.textWrappingMode = TextWrappingModes.Normal;
                authorInfoText.lineSpacing = 18f;
                authorInfoText.rectTransform.sizeDelta = new Vector2(660f, 185f);

                authorBackButton = CreateStyledButton(content, "AuthorBackButton", "Powrót", DangerButtonColor, CloseAuthorScreen);
                authorPanel.SetActive(false);
            }
        }
        else if (authorInfoText != null && string.IsNullOrWhiteSpace(authorInfoText.text))
        {
            authorInfoText.text = DefaultAuthorCredits;
        }

        if (pausePanel == null)
        {
            pausePanel = CreateOverlayCard("PausePanel", "PAUZA", "Gra wstrzymana", Color.white, out RectTransform content);
            resumeButton = CreateStyledButton(content, "ResumeButton", "Wznów", PrimaryButtonColor, ResumeFromPause);
            pauseRestartButton = CreateStyledButton(content, "PauseRestartButton", "Spróbuj Ponownie", SecondaryButtonColor, RestartLevel);
            pauseMainMenuButton = CreateStyledButton(content, "PauseMenuButton", "Menu Główne", DangerButtonColor, ReturnToMainMenu);
            pausePanel.SetActive(false);
        }

        if (winPanel == null)
        {
            winPanel = CreateOverlayCard("WinPanel", "ZWYCIĘSTWO!", "Udało Ci się wydostać z labiryntu!", new Color(0.25f, 0.95f, 0.45f, 1f), out RectTransform content);
            winScoreText = CreateBodyLabel(content, "WinScoreText", "Wynik: 0", 36f);
            winTimeText = CreateBodyLabel(content, "WinTimeText", "Czas: 0s", 30f);
            nextLevelButton = CreateStyledButton(content, "NextLevelButton", "Następny Poziom", PrimaryButtonColor, NextLevel);
            CreateStyledButton(content, "WinMenuButton", "Menu Główne", SecondaryButtonColor, ReturnToMainMenu);
            winPanel.SetActive(false);
        }

        if (losePanel == null)
        {
            losePanel = CreateOverlayCard("LosePanel", "PRZEGRANA!", "Nie udało się ukończyć poziomu.", new Color(1f, 0.35f, 0.35f, 1f), out RectTransform content);
            loseReasonText = CreateBodyLabel(content, "LoseReasonText", "Powód porażki: Wróg", 34f);
            loseScoreText = CreateBodyLabel(content, "LoseScoreText", "Wynik: 0", 28f);
            retryButton = CreateStyledButton(content, "RetryButton", "Spróbuj Ponownie", PrimaryButtonColor, RestartLevel);
            CreateStyledButton(content, "LoseMenuButton", "Menu Główne", SecondaryButtonColor, ReturnToMainMenu);
            losePanel.SetActive(false);
        }
    }

    private GameObject CreateOverlayCard(string panelName, string title, string subtitle, Color titleColor, out RectTransform cardContent)
    {
        GameObject overlay = new GameObject(panelName);
        RectTransform overlayRect = overlay.AddComponent<RectTransform>();
        overlayRect.SetParent(rootCanvas.transform, false);
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;

        UnityEngine.UI.Image scrim = overlay.AddComponent<UnityEngine.UI.Image>();
        scrim.color = ScrimColor;
        scrim.raycastTarget = true;

        GameObject card = new GameObject("Card");
        cardContent = card.AddComponent<RectTransform>();
        cardContent.SetParent(overlayRect, false);
        cardContent.anchorMin = new Vector2(0.5f, 0.5f);
        cardContent.anchorMax = new Vector2(0.5f, 0.5f);
        cardContent.pivot = new Vector2(0.5f, 0.5f);
        cardContent.sizeDelta = new Vector2(720f, 660f);

        UnityEngine.UI.Image cardBg = card.AddComponent<UnityEngine.UI.Image>();
        cardBg.color = CardColor;

        UnityEngine.UI.VerticalLayoutGroup layout = card.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
        layout.padding = new RectOffset(44, 44, 34, 34);
        layout.spacing = 16f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        TMP_Text header = CreateBodyLabel(cardContent, "HeaderTitle", title, 52f);
        header.fontStyle = FontStyles.Bold;
        header.color = titleColor;
        header.rectTransform.sizeDelta = new Vector2(580f, 68f);

        if (!string.IsNullOrEmpty(subtitle))
        {
            TMP_Text sub = CreateBodyLabel(cardContent, "Subtitle", subtitle, 24f);
            sub.color = new Color(0.82f, 0.87f, 0.94f, 0.9f);
            sub.textWrappingMode = TextWrappingModes.Normal;
            sub.rectTransform.sizeDelta = new Vector2(580f, 58f);
        }

        return overlay;
    }

    private static TMP_Text CreateBodyLabel(RectTransform parent, string name, string text, float fontSize)
    {
        GameObject go = new GameObject(name);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.sizeDelta = new Vector2(560f, 48f);

        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        if (TMP_Settings.defaultFontAsset != null)
        {
            tmp.font = TMP_Settings.defaultFontAsset;
        }
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static UnityEngine.UI.Button CreateStyledButton(RectTransform parent, string name, string label, Color bgColor, UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnGo = new GameObject(name);
        RectTransform rt = btnGo.AddComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.sizeDelta = new Vector2(460f, 70f);

        UnityEngine.UI.Image img = btnGo.AddComponent<UnityEngine.UI.Image>();
        img.color = bgColor;
        img.raycastTarget = true;

        UnityEngine.UI.Button btn = btnGo.AddComponent<UnityEngine.UI.Button>();
        btn.targetGraphic = img;

        UnityEngine.UI.ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1f, 1f, 1f, 0.9f);
        cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        btn.colors = cb;

        if (onClick != null)
        {
            btn.onClick.AddListener(onClick);
        }

        GameObject txtGo = new GameObject("Label");
        RectTransform txtRt = txtGo.AddComponent<RectTransform>();
        txtRt.SetParent(rt, false);
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = Vector2.zero;
        txtRt.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = txtGo.AddComponent<TextMeshProUGUI>();
        if (TMP_Settings.defaultFontAsset != null)
        {
            tmp.font = TMP_Settings.defaultFontAsset;
        }
        tmp.text = label;
        tmp.fontSize = 30f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;

        return btn;
    }

    private void WireInspectorButtons()
    {
        BindButtonSafe(startButton, StartFromMenu);
        BindButtonSafe(levelSelectButton, OpenLevelSelect);
        BindButtonSafe(authorButton, OpenAuthorScreen);
        BindButtonSafe(authorBackButton, CloseAuthorScreen);
        BindButtonSafe(quitButton, QuitGame);
        BindButtonSafe(resumeButton, ResumeFromPause);
        BindButtonSafe(pauseRestartButton, RestartLevel);
        BindButtonSafe(pauseMainMenuButton, ReturnToMainMenu);
        BindButtonSafe(nextLevelButton, NextLevel);
        BindButtonSafe(retryButton, RestartLevel);
        BindButtonSafe(returnMenuButton, ReturnToMainMenu);
    }

    private static void BindButtonSafe(UnityEngine.UI.Button button, UnityEngine.Events.UnityAction action)
    {
        if (button == null || button.onClick.GetPersistentEventCount() > 0) return;
        button.onClick.RemoveListener(action);
        button.onClick.AddListener(action);
    }

    private static void PlayClickSfx()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayUIClick();
        }
    }

    public void UpdateHUD(int collectedKeys, int totalKeys, float remainingTime, int score, int levelNumber)
    {
        if (hudScoreText != null)
        {
            hudScoreText.text = $"Wynik: {score}";
        }

        if (hudLevelText != null)
        {
            hudLevelText.text = $"Poziom {levelNumber}  |  [Esc] Pauza  [R] Restart";
        }
    }

    public void ShowMainMenu()
    {
        HideAllOverlays();
        if (hudContainer != null) hudContainer.SetActive(false);
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
    }

    public void ShowHUD()
    {
        HideAllOverlays();
        if (hudContainer != null) hudContainer.SetActive(true);
    }

    public void ShowPause(bool paused)
    {
        if (pausePanel != null)
        {
            pausePanel.SetActive(paused);
        }
    }

    public void ShowWin(int score)
    {
        float elapsed = GameManager.Instance != null ? GameManager.Instance.ElapsedTime : 0f;
        float remaining = GameManager.Instance != null ? GameManager.Instance.RemainingTime : 0f;
        ShowWin(score, elapsed, remaining);
    }

    public void ShowWin(int score, float elapsedTime, float remainingTime)
    {
        HideAllOverlays();

        if (winPanel == null)
        {
            NextLevel();
            return;
        }

        if (winScoreText != null)
        {
            winScoreText.text = winTimeText != null
                ? $"Wynik: {score}"
                : $"Wynik: {score}\nCzas: {Mathf.CeilToInt(elapsedTime)}s";
        }

        if (winTimeText != null)
        {
            winTimeText.text = $"Czas: {Mathf.CeilToInt(elapsedTime)}s (pozostało: {Mathf.CeilToInt(remainingTime)}s)";
        }

        winPanel.SetActive(true);
        Time.timeScale = 0f;
    }

    public void ShowLose(string reason)
    {
        HideAllOverlays();

        string displayReason = string.IsNullOrWhiteSpace(reason) ? "Wróg" : reason;

        if (losePanel == null)
        {
            RestartLevel();
            return;
        }

        if (loseReasonText != null)
        {
            loseReasonText.text = $"Powód porażki: {displayReason}";
        }

        if (loseScoreText != null && GameManager.Instance != null)
        {
            loseScoreText.text = $"Wynik: {GameManager.Instance.CurrentScore}";
        }

        losePanel.SetActive(true);
        Time.timeScale = 0f;
    }

    private void HideAllOverlays()
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (levelSelectPanel != null) levelSelectPanel.SetActive(false);
        if (authorPanel != null) authorPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (winPanel != null) winPanel.SetActive(false);
        if (losePanel != null) losePanel.SetActive(false);
    }

    public void StartFromMenu()
    {
        PlayClickSfx();
        if (GameManager.Instance != null)
        {
            GameManager.Instance.StartGameFromMenu();
        }
    }

    public void OpenLevelSelect()
    {
        PlayClickSfx();
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (authorPanel != null) authorPanel.SetActive(false);
        if (levelSelectPanel != null) levelSelectPanel.SetActive(true);
    }

    public void CloseLevelSelect()
    {
        PlayClickSfx();
        if (levelSelectPanel != null) levelSelectPanel.SetActive(false);
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
    }

    public void OpenAuthorScreen()
    {
        PlayClickSfx();
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (levelSelectPanel != null) levelSelectPanel.SetActive(false);
        if (authorPanel != null) authorPanel.SetActive(true);
    }

    public void CloseAuthorScreen()
    {
        PlayClickSfx();
        if (authorPanel != null) authorPanel.SetActive(false);
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
    }

    public void SelectLevel1() => SelectLevelByNumber(1);
    public void SelectLevel2() => SelectLevelByNumber(2);
    public void SelectLevel3() => SelectLevelByNumber(3);

    public void SelectLevelByNumber(int levelNumber)
    {
        PlayClickSfx();
        if (GameManager.Instance != null)
        {
            GameManager.Instance.SelectAndStartLevel(levelNumber);
        }
    }

    public void ResumeFromPause()
    {
        PlayClickSfx();
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ResumeGame();
        }
    }

    public void RestartLevel()
    {
        PlayClickSfx();
        if (GameManager.Instance != null)
        {
            GameManager.Instance.RestartCurrentLevel();
        }
        else
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }

    public void NextLevel()
    {
        PlayClickSfx();
        if (GameManager.Instance != null)
        {
            GameManager.Instance.LoadNextLevel();
        }
        else
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }

    public void ReturnToMainMenu()
    {
        PlayClickSfx();
        Time.timeScale = 1f;

        if (!string.IsNullOrEmpty(mainMenuSceneName) && Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
        {
            SceneManager.LoadScene(mainMenuSceneName);
        }
        else if (GameManager.Instance != null)
        {
            GameManager.Instance.GoToMainMenu();
        }
        else
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }

    public void QuitGame()
    {
        PlayClickSfx();
        Time.timeScale = 1f;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }
}
