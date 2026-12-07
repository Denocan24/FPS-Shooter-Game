using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

/// <summary>
/// Duraklatma Menüsü Kontrolcüsü (Pause Menu).
/// GameScene'de Escape tuşuna basıldığında oyunu duraklatır (Time.timeScale = 0),
/// fare imlecini serbest bırakır ve Continue, Main Menu, Restart, Quit butonlarını sunar.
/// </summary>
public class FPSPauseMenuController : MonoBehaviour
{
    [Header("=== Sistem Referansları ===")]
    [SerializeField] private FPSHealthSystem healthSystem;

    [Header("=== Ayarlar ===")]
    [SerializeField] private KeyCode pauseKey = KeyCode.Escape;
    [SerializeField] private string gameSceneName = "GameScene";
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    [Header("=== UI Elemanları ===")]
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private Button continueButton;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private Button restartButton;
    [SerializeField] private Button quitButton;

    public bool IsPaused { get; private set; }

    private void Awake()
    {
        if (healthSystem == null)
        {
            healthSystem = FindAnyObjectByType<FPSHealthSystem>();
        }

        if (pausePanel == null)
        {
            BuildRuntimePausePanel();
        }

        if (pausePanel != null)
        {
            pausePanel.SetActive(false);
        }

        IsPaused = false;
    }

    private void Start()
    {
        if (continueButton != null) continueButton.onClick.AddListener(ResumeGame);
        if (mainMenuButton != null) mainMenuButton.onClick.AddListener(OnMainMenuClicked);
        if (restartButton != null) restartButton.onClick.AddListener(OnRestartClicked);
        if (quitButton != null) quitButton.onClick.AddListener(OnQuitClicked);
    }

    private void OnEnable()
    {
        if (healthSystem != null)
        {
            healthSystem.OnDeath += HandlePlayerDeath;
        }
    }

    private void OnDisable()
    {
        if (healthSystem != null)
        {
            healthSystem.OnDeath -= HandlePlayerDeath;
        }
    }

    private void OnDestroy()
    {
        if (IsPaused)
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }
    }

    private void Update()
    {
        if (Input.GetKeyDown(pauseKey))
        {
            // Oyuncu ölmüşse duraklatma menüsü açılmasın
            if (healthSystem != null && !healthSystem.IsAlive) return;

            if (IsPaused)
                ResumeGame();
            else
                PauseGame();
        }
    }

    public void PauseGame()
    {
        if (IsPaused) return;
        if (healthSystem != null && !healthSystem.IsAlive) return;

        IsPaused = true;
        Time.timeScale = 0f;
        AudioListener.pause = true;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (pausePanel != null)
        {
            pausePanel.SetActive(true);
            pausePanel.transform.SetAsLastSibling();
        }
    }

    public void ResumeGame()
    {
        if (!IsPaused) return;

        IsPaused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (pausePanel != null)
        {
            pausePanel.SetActive(false);
        }
    }

    public void OnMainMenuClicked()
    {
        IsPaused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        UnityEngine.SceneManagement.SceneManager.LoadScene(mainMenuSceneName);
    }

    public void OnRestartClicked()
    {
        IsPaused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        UnityEngine.SceneManagement.SceneManager.LoadScene(gameSceneName);
    }

    public void OnQuitClicked()
    {
        IsPaused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    private void HandlePlayerDeath()
    {
        IsPaused = false;
        AudioListener.pause = false;
        if (pausePanel != null)
        {
            pausePanel.SetActive(false);
        }
    }

    private void BuildRuntimePausePanel()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindAnyObjectByType<Canvas>();
        if (canvas == null) return;

        // Ana Karartma Paneli
        GameObject panelGO = new GameObject("PauseMenu_Panel", typeof(RectTransform));
        panelGO.transform.SetParent(canvas.transform, false);

        RectTransform pRT = panelGO.GetComponent<RectTransform>();
        pRT.anchorMin = Vector2.zero;
        pRT.anchorMax = Vector2.one;
        pRT.offsetMin = Vector2.zero;
        pRT.offsetMax = Vector2.zero;

        Image pImg = panelGO.AddComponent<Image>();
        pImg.color = new Color(0.04f, 0.05f, 0.08f, 0.86f);

        // İç Kutu (Container)
        GameObject container = new GameObject("Pause_Container", typeof(RectTransform));
        container.transform.SetParent(panelGO.transform, false);
        RectTransform contRT = container.GetComponent<RectTransform>();
        contRT.anchorMin = new Vector2(0.5f, 0.5f);
        contRT.anchorMax = new Vector2(0.5f, 0.5f);
        contRT.pivot = new Vector2(0.5f, 0.5f);
        contRT.anchoredPosition = Vector2.zero;
        contRT.sizeDelta = new Vector2(500f, 520f);

        // Başlık
        GameObject titleGO = new GameObject("Title_Text", typeof(RectTransform));
        titleGO.transform.SetParent(container.transform, false);
        RectTransform titleRT = titleGO.GetComponent<RectTransform>();
        titleRT.anchorMin = new Vector2(0.5f, 1f);
        titleRT.anchorMax = new Vector2(0.5f, 1f);
        titleRT.pivot = new Vector2(0.5f, 1f);
        titleRT.anchoredPosition = new Vector2(0f, -15f);
        titleRT.sizeDelta = new Vector2(480f, 65f);

        TextMeshProUGUI titleTMP = titleGO.AddComponent<TextMeshProUGUI>();
        titleTMP.text = "PAUSED";
        titleTMP.fontSize = 50f;
        titleTMP.fontStyle = FontStyles.Bold;
        titleTMP.alignment = TextAlignmentOptions.Center;
        titleTMP.color = new Color(0.25f, 0.85f, 1f, 1f);

        // Alt Başlık
        GameObject subGO = new GameObject("Subtitle_Text", typeof(RectTransform));
        subGO.transform.SetParent(container.transform, false);
        RectTransform subRT = subGO.GetComponent<RectTransform>();
        subRT.anchorMin = new Vector2(0.5f, 1f);
        subRT.anchorMax = new Vector2(0.5f, 1f);
        subRT.pivot = new Vector2(0.5f, 1f);
        subRT.anchoredPosition = new Vector2(0f, -85f);
        subRT.sizeDelta = new Vector2(440f, 28f);

        TextMeshProUGUI subTMP = subGO.AddComponent<TextMeshProUGUI>();
        subTMP.text = "Press ESC to Resume";
        subTMP.fontSize = 18f;
        subTMP.alignment = TextAlignmentOptions.Center;
        subTMP.color = new Color(0.72f, 0.76f, 0.82f, 0.85f);

        // Butonlar: Continue, Main Menu, Restart, Quit
        continueButton = CreateRuntimeButton("Btn_Continue", container.transform, new Vector2(0f, -150f), "CONTINUE", new Color(0.14f, 0.72f, 0.45f, 1f));
        mainMenuButton = CreateRuntimeButton("Btn_MainMenu", container.transform, new Vector2(0f, -225f), "MAIN MENU", new Color(0.2f, 0.65f, 0.95f, 1f));
        restartButton = CreateRuntimeButton("Btn_Restart", container.transform, new Vector2(0f, -300f), "RESTART", new Color(0.2f, 0.65f, 0.95f, 1f));
        quitButton = CreateRuntimeButton("Btn_Quit", container.transform, new Vector2(0f, -375f), "QUIT", new Color(0.85f, 0.2f, 0.2f, 1f));

        pausePanel = panelGO;
    }

    private Button CreateRuntimeButton(string name, Transform parent, Vector2 pos, string label, Color highlightColor)
    {
        GameObject btnGO = new GameObject(name, typeof(RectTransform));
        btnGO.transform.SetParent(parent, false);

        RectTransform rt = btnGO.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(320f, 52f);

        Image btnImg = btnGO.AddComponent<Image>();
        btnImg.color = new Color(0.12f, 0.15f, 0.2f, 0.95f);

        Button btn = btnGO.AddComponent<Button>();
        btn.navigation = new Navigation { mode = Navigation.Mode.None };

        ColorBlock colors = btn.colors;
        colors.normalColor = new Color(0.14f, 0.18f, 0.24f, 1f);
        colors.highlightedColor = highlightColor;
        colors.pressedColor = highlightColor * 0.75f;
        colors.selectedColor = colors.normalColor;
        btn.colors = colors;

        GameObject textGO = new GameObject("Text", typeof(RectTransform));
        textGO.transform.SetParent(btnGO.transform, false);
        RectTransform textRT = textGO.GetComponent<RectTransform>();
        textRT.anchorMin = Vector2.zero;
        textRT.anchorMax = Vector2.one;
        textRT.offsetMin = Vector2.zero;
        textRT.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = textGO.AddComponent<TextMeshProUGUI>();
        tmp.text = label;
        tmp.fontSize = 22f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;

        return btn;
    }
}
