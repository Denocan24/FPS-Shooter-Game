using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

/// <summary>
/// Ölüm Ekranı Kontrolcüsü (Death Screen).
/// Can 0 olduğunda oyunu duraklatır (Time.timeScale = 0), fare imlecini serbest bırakır
/// ve sade, şık bir ölüm ekranı gösterir (Restart, Main Menu, Quit).
/// </summary>
public class FPSDeathScreenController : MonoBehaviour
{
    [Header("=== Sistem Referansları ===")]
    [SerializeField] private FPSHealthSystem healthSystem;

    [Header("=== UI Elemanları ===")]
    [SerializeField] private GameObject deathPanel;
    [SerializeField] private Button restartButton;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private Button quitButton;

    [Header("=== Sahne İsimleri ===")]
    [SerializeField] private string gameSceneName = "GameScene";
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    private void Awake()
    {
        if (healthSystem == null)
        {
            healthSystem = FindFirstObjectByType<FPSHealthSystem>();
        }

        // Eğer sahne editörden henüz bağlanmamışsa arayüzü kodla otomatik inşa et
        if (deathPanel == null)
        {
            BuildRuntimeDeathPanel();
        }

        if (deathPanel != null)
        {
            deathPanel.SetActive(false);
        }
    }

    private void BuildRuntimeDeathPanel()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
        if (canvas == null) return;

        // Ana Karartma Paneli
        GameObject panelGO = new GameObject("DeathScreen_Panel", typeof(RectTransform));
        panelGO.transform.SetParent(canvas.transform, false);

        RectTransform pRT = panelGO.GetComponent<RectTransform>();
        pRT.anchorMin = Vector2.zero;
        pRT.anchorMax = Vector2.one;
        pRT.offsetMin = Vector2.zero;
        pRT.offsetMax = Vector2.zero;

        Image pImg = panelGO.AddComponent<Image>();
        pImg.color = new Color(0.04f, 0.05f, 0.07f, 0.88f);

        // İç Kutu (Container)
        GameObject container = new GameObject("Content_Container", typeof(RectTransform));
        container.transform.SetParent(panelGO.transform, false);
        RectTransform contRT = container.GetComponent<RectTransform>();
        contRT.anchorMin = new Vector2(0.5f, 0.5f);
        contRT.anchorMax = new Vector2(0.5f, 0.5f);
        contRT.pivot = new Vector2(0.5f, 0.5f);
        contRT.anchoredPosition = Vector2.zero;
        contRT.sizeDelta = new Vector2(500f, 450f);

        // Başlık
        GameObject titleGO = new GameObject("Title_Text", typeof(RectTransform));
        titleGO.transform.SetParent(container.transform, false);
        RectTransform titleRT = titleGO.GetComponent<RectTransform>();
        titleRT.anchorMin = new Vector2(0.5f, 1f);
        titleRT.anchorMax = new Vector2(0.5f, 1f);
        titleRT.pivot = new Vector2(0.5f, 1f);
        titleRT.anchoredPosition = new Vector2(0f, -20f);
        titleRT.sizeDelta = new Vector2(480f, 70f);

        TextMeshProUGUI titleTMP = titleGO.AddComponent<TextMeshProUGUI>();
        titleTMP.text = "YOU DIED";
        titleTMP.fontSize = 54f;
        titleTMP.fontStyle = FontStyles.Bold;
        titleTMP.alignment = TextAlignmentOptions.Center;
        titleTMP.color = new Color(0.95f, 0.15f, 0.15f, 1f);

        // Alt Başlık
        GameObject subGO = new GameObject("Subtitle_Text", typeof(RectTransform));
        subGO.transform.SetParent(container.transform, false);
        RectTransform subRT = subGO.GetComponent<RectTransform>();
        subRT.anchorMin = new Vector2(0.5f, 1f);
        subRT.anchorMax = new Vector2(0.5f, 1f);
        subRT.pivot = new Vector2(0.5f, 1f);
        subRT.anchoredPosition = new Vector2(0f, -95f);
        subRT.sizeDelta = new Vector2(400f, 30f);

        TextMeshProUGUI subTMP = subGO.AddComponent<TextMeshProUGUI>();
        subTMP.text = "Mission Failed";
        subTMP.fontSize = 20f;
        subTMP.alignment = TextAlignmentOptions.Center;
        subTMP.color = new Color(0.7f, 0.7f, 0.75f, 0.8f);

        // Butonlar
        restartButton = CreateRuntimeButton("Btn_Restart", container.transform, new Vector2(0f, -165f), "RESTART");
        mainMenuButton = CreateRuntimeButton("Btn_MainMenu", container.transform, new Vector2(0f, -240f), "MAIN MENU");
        quitButton = CreateRuntimeButton("Btn_Quit", container.transform, new Vector2(0f, -315f), "QUIT");

        deathPanel = panelGO;
    }

    private Button CreateRuntimeButton(string name, Transform parent, Vector2 pos, string label)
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
        ColorBlock colors = btn.colors;
        colors.normalColor = new Color(0.14f, 0.18f, 0.24f, 1f);
        colors.highlightedColor = new Color(0.85f, 0.2f, 0.2f, 1f);
        colors.pressedColor = new Color(0.6f, 0.1f, 0.1f, 1f);
        colors.selectedColor = colors.highlightedColor;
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

    private void Start()
    {
        // Buton dinleyicilerini bağla
        if (restartButton != null)
        {
            restartButton.onClick.AddListener(OnRestartClicked);
        }
        if (mainMenuButton != null)
        {
            mainMenuButton.onClick.AddListener(OnMainMenuClicked);
        }
        if (quitButton != null)
        {
            quitButton.onClick.AddListener(OnQuitClicked);
        }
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

    private void HandlePlayerDeath()
    {
        // Oyunu duraklat
        Time.timeScale = 0f;

        // Fare imlecini görünür yap ve serbest bırak
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Ölüm panelini aç
        if (deathPanel != null)
        {
            deathPanel.SetActive(true);
        }

        Debug.Log("<color=red>[GameOver]</color> Oyuncu öldü! Oyun durduruldu ve ölüm ekranı açıldı.");
    }

    public void OnRestartClicked()
    {
        // Zamanı normale döndür
        Time.timeScale = 1f;
        // GameScene sahnesini yeniden yükle
        UnityEngine.SceneManagement.SceneManager.LoadScene(gameSceneName);
    }

    public void OnMainMenuClicked()
    {
        // Zamanı normale döndür
        Time.timeScale = 1f;
        // MainMenu sahnesine dön
        UnityEngine.SceneManagement.SceneManager.LoadScene(mainMenuSceneName);
    }

    public void OnQuitClicked()
    {
        Debug.Log("Oyundan çıkılıyor...");
        Time.timeScale = 1f;
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}
