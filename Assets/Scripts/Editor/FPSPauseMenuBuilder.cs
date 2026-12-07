using UnityEngine;
using UnityEngine.UI;
using TMPro;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class FPSPauseMenuBuilder
{
    static FPSPauseMenuBuilder()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            string currentScene = EditorSceneManager.GetActiveScene().path;
            if (!currentScene.Contains("GameScene")) return;

            GameObject canvasGO = GameObject.Find("PlayerHUD_Canvas");
            if (canvasGO != null && canvasGO.transform.Find("PauseMenu_Panel") == null)
            {
                Setup();
                EditorSceneManager.SaveOpenScenes();
            }
        };
    }

    [MenuItem("Tools/FPS Shooter/Setup Pause Menu in Scene")]
    public static void Setup()
    {
        GameObject canvasGO = GameObject.Find("PlayerHUD_Canvas");
        if (canvasGO == null)
        {
            Debug.LogError("PlayerHUD_Canvas bulunamadı! Önce HUD oluşturulmalı.");
            return;
        }

        Transform oldPanel = canvasGO.transform.Find("PauseMenu_Panel");
        if (oldPanel != null)
        {
            Undo.DestroyObjectImmediate(oldPanel.gameObject);
        }

        // Ana Karartma Paneli
        GameObject pausePanelGO = new GameObject("PauseMenu_Panel", typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(pausePanelGO, "Create PauseMenu Panel");
        pausePanelGO.transform.SetParent(canvasGO.transform, false);

        RectTransform panelRT = pausePanelGO.GetComponent<RectTransform>();
        panelRT.anchorMin = Vector2.zero;
        panelRT.anchorMax = Vector2.one;
        panelRT.offsetMin = Vector2.zero;
        panelRT.offsetMax = Vector2.zero;

        Image panelImg = pausePanelGO.AddComponent<Image>();
        panelImg.color = new Color(0.04f, 0.05f, 0.08f, 0.86f);

        // İç Kutu (Container)
        GameObject container = new GameObject("Pause_Container", typeof(RectTransform));
        container.transform.SetParent(pausePanelGO.transform, false);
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
        Button continueBtn = CreateButton("Btn_Continue", container.transform, new Vector2(0f, -150f), "CONTINUE", new Color(0.14f, 0.72f, 0.45f, 1f));
        Button mainMenuBtn = CreateButton("Btn_MainMenu", container.transform, new Vector2(0f, -225f), "MAIN MENU", new Color(0.2f, 0.65f, 0.95f, 1f));
        Button restartBtn = CreateButton("Btn_Restart", container.transform, new Vector2(0f, -300f), "RESTART", new Color(0.2f, 0.65f, 0.95f, 1f));
        Button quitBtn = CreateButton("Btn_Quit", container.transform, new Vector2(0f, -375f), "QUIT", new Color(0.85f, 0.2f, 0.2f, 1f));

        // FPSPauseMenuController bileşeni
        FPSPauseMenuController controller = canvasGO.GetComponent<FPSPauseMenuController>();
        if (controller == null)
        {
            controller = Undo.AddComponent<FPSPauseMenuController>(canvasGO);
        }

        GameObject player = GameObject.Find("Player");
        FPSHealthSystem health = player != null ? player.GetComponent<FPSHealthSystem>() : null;

        SerializedObject so = new SerializedObject(controller);
        so.FindProperty("healthSystem").objectReferenceValue = health;
        so.FindProperty("pausePanel").objectReferenceValue = pausePanelGO;
        so.FindProperty("continueButton").objectReferenceValue = continueBtn;
        so.FindProperty("mainMenuButton").objectReferenceValue = mainMenuBtn;
        so.FindProperty("restartButton").objectReferenceValue = restartBtn;
        so.FindProperty("quitButton").objectReferenceValue = quitBtn;
        so.FindProperty("gameSceneName").stringValue = "GameScene";
        so.FindProperty("mainMenuSceneName").stringValue = "MainMenu";
        so.ApplyModifiedProperties();

        pausePanelGO.SetActive(false);

        EditorUtility.SetDirty(canvasGO);
        EditorSceneManager.MarkSceneDirty(canvasGO.scene);
        Debug.Log("✅ Duraklatma Menüsü (Pause Menu) başarıyla kuruldu ve bağlandı!");
    }

    private static Button CreateButton(string name, Transform parent, Vector2 pos, string label, Color highlightColor)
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
#endif
