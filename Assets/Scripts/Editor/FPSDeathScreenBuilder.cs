using UnityEngine;
using UnityEngine.UI;
using TMPro;
#if UNITY_EDITOR
using UnityEditor;

public static class FPSDeathScreenBuilder
{
    [MenuItem("Tools/FPS Shooter/Setup Death Screen in Scene")]
    public static void Setup()
    {
        // 1. Canvas'ı bul veya oluştur
        GameObject canvasGO = GameObject.Find("PlayerHUD_Canvas");
        if (canvasGO == null)
        {
            Debug.LogError("PlayerHUD_Canvas bulunamadı! Önce HUD oluşturulmalı.");
            return;
        }

        // Varsa eski DeathScreen panelini temizle
        Transform oldPanel = canvasGO.transform.Find("DeathScreen_Panel");
        if (oldPanel != null)
        {
            Undo.DestroyObjectImmediate(oldPanel.gameObject);
        }

        // 2. Ölüm Ekranı Ana Paneli (Arka plan karartması)
        GameObject deathPanelGO = new GameObject("DeathScreen_Panel", typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(deathPanelGO, "Create DeathScreen Panel");
        deathPanelGO.transform.SetParent(canvasGO.transform, false);

        RectTransform panelRT = deathPanelGO.GetComponent<RectTransform>();
        panelRT.anchorMin = Vector2.zero;
        panelRT.anchorMax = Vector2.one;
        panelRT.offsetMin = Vector2.zero;
        panelRT.offsetMax = Vector2.zero;

        Image panelImg = deathPanelGO.AddComponent<Image>();
        panelImg.color = new Color(0.04f, 0.05f, 0.07f, 0.88f); // Koyu modern şeffaf arka plan

        // 3. İç Kutu (Container)
        GameObject container = new GameObject("Content_Container", typeof(RectTransform));
        container.transform.SetParent(deathPanelGO.transform, false);
        RectTransform contRT = container.GetComponent<RectTransform>();
        contRT.anchorMin = new Vector2(0.5f, 0.5f);
        contRT.anchorMax = new Vector2(0.5f, 0.5f);
        contRT.pivot = new Vector2(0.5f, 0.5f);
        contRT.anchoredPosition = Vector2.zero;
        contRT.sizeDelta = new Vector2(500f, 450f);

        // 4. "YOU DIED" Başlığı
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
        titleTMP.color = new Color(0.95f, 0.15f, 0.15f, 1f); // Kırmızı başlık

        // Alt açıklama çizgisi / text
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

        // 5. Butonlar: Restart, Main Menu, Quit
        Button restartBtn = CreateButton("Btn_Restart", container.transform, new Vector2(0f, -165f), "RESTART");
        Button mainMenuBtn = CreateButton("Btn_MainMenu", container.transform, new Vector2(0f, -240f), "MAIN MENU");
        Button quitBtn = CreateButton("Btn_Quit", container.transform, new Vector2(0f, -315f), "QUIT");

        // 6. FPSDeathScreenController bileşeni
        FPSDeathScreenController controller = canvasGO.GetComponent<FPSDeathScreenController>();
        if (controller == null)
        {
            controller = Undo.AddComponent<FPSDeathScreenController>(canvasGO);
        }

        GameObject player = GameObject.Find("Player");
        FPSHealthSystem health = player != null ? player.GetComponent<FPSHealthSystem>() : null;

        SerializedObject so = new SerializedObject(controller);
        so.FindProperty("healthSystem").objectReferenceValue = health;
        so.FindProperty("deathPanel").objectReferenceValue = deathPanelGO;
        so.FindProperty("restartButton").objectReferenceValue = restartBtn;
        so.FindProperty("mainMenuButton").objectReferenceValue = mainMenuBtn;
        so.FindProperty("quitButton").objectReferenceValue = quitBtn;
        so.FindProperty("gameSceneName").stringValue = "GameScene";
        so.FindProperty("mainMenuSceneName").stringValue = "MainMenu";
        so.ApplyModifiedProperties();

        // Başlangıçta paneli gizle
        deathPanelGO.SetActive(false);

        EditorUtility.SetDirty(canvasGO);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(canvasGO.scene);
        Debug.Log("✅ Profesyonel Ölüm Ekranı (Death Screen) başarıyla kuruldu ve bağlandı!");
    }

    private static Button CreateButton(string name, Transform parent, Vector2 pos, string label)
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
        btnImg.color = new Color(0.12f, 0.15f, 0.2f, 0.95f); // Koyu şık buton rengi

        Button btn = btnGO.AddComponent<Button>();
        ColorBlock colors = btn.colors;
        colors.normalColor = new Color(0.14f, 0.18f, 0.24f, 1f);
        colors.highlightedColor = new Color(0.85f, 0.2f, 0.2f, 1f); // Üzerine gelince kırmızı vurgu
        colors.pressedColor = new Color(0.6f, 0.1f, 0.1f, 1f);
        colors.selectedColor = colors.highlightedColor;
        btn.colors = colors;

        // Buton Yazısı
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
