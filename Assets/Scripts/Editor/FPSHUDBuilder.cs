using UnityEngine;
using UnityEngine.UI;
using TMPro;

#if UNITY_EDITOR
using UnityEditor;

/// <summary>
/// GameScene sahnesinde profesyonel FPS HUD Canvas ve alt elemanlarını (Can Barı, Crosshair, Cephanelik)
/// sıfırdan kurup ilgili componentları ve referansları bağlayan editör aracı.
/// </summary>
public static class FPSHUDBuilder
{
    [MenuItem("Tools/FPS Shooter/Setup HUD in Scene")]
    public static void BuildHUD()
    {
        // 1. Player nesnesini bul ve Health + Weapon sistemlerini ekle
        GameObject player = GameObject.Find("Player");
        if (player == null)
        {
            Debug.LogError("Player GameObject bulunamadı!");
            return;
        }

        FPSHealthSystem health = player.GetComponent<FPSHealthSystem>();
        if (health == null) health = Undo.AddComponent<FPSHealthSystem>(player);

        FPSWeaponSystem weapon = player.GetComponent<FPSWeaponSystem>();
        if (weapon == null) weapon = Undo.AddComponent<FPSWeaponSystem>(player);

        // 2. Sahnedeki eski HUD Canvas'ı temizle veya yenisini oluştur
        GameObject existingCanvas = GameObject.Find("PlayerHUD_Canvas");
        if (existingCanvas != null)
        {
            Undo.DestroyObjectImmediate(existingCanvas);
        }

        // 3. Canvas Oluştur
        GameObject canvasGO = new GameObject("PlayerHUD_Canvas");
        Undo.RegisterCreatedObjectUndo(canvasGO, "Create HUD Canvas");

        Canvas canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGO.AddComponent<GraphicRaycaster>();
        FPSHUDController hud = canvasGO.AddComponent<FPSHUDController>();

        // EventSystem var mı kontrol et
        if (Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<UnityEngine.EventSystems.EventSystem>();
            es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            Undo.RegisterCreatedObjectUndo(es, "Create EventSystem");
        }

        // 4. HASAR EFEKTİ (Vignette)
        GameObject vignetteGO = CreateUIElement("DamageVignette", canvasGO.transform);
        StretchToFill(vignetteGO.GetComponent<RectTransform>());
        Image vigImg = vignetteGO.AddComponent<Image>();
        vigImg.color = new Color(0.8f, 0.05f, 0.05f, 0.45f);
        CanvasGroup vigGroup = vignetteGO.AddComponent<CanvasGroup>();
        vigGroup.alpha = 0f;
        vigGroup.blocksRaycasts = false;

        // 5. CAN BARI (Sol Alt Köşe)
        GameObject healthRoot = CreateUIElement("HealthBar_Root", canvasGO.transform);
        RectTransform healthRootRT = healthRoot.GetComponent<RectTransform>();
        SetAnchor(healthRootRT, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(50, 50), new Vector2(360, 50));

        // Arka plan paneli
        GameObject healthBG = CreateUIElement("Health_Background", healthRoot.transform);
        StretchToFill(healthBG.GetComponent<RectTransform>());
        Image bgImg = healthBG.AddComponent<Image>();
        bgImg.color = new Color(0.08f, 0.1f, 0.14f, 0.85f);

        // Kırmızı hasar izi barı (Ghost Fill)
        GameObject healthGhost = CreateUIElement("Health_GhostFill", healthRoot.transform);
        StretchToFill(healthGhost.GetComponent<RectTransform>());
        Image ghostImg = healthGhost.AddComponent<Image>();
        ghostImg.color = new Color(0.9f, 0.25f, 0.25f, 0.9f);
        ghostImg.type = Image.Type.Filled;
        ghostImg.fillMethod = Image.FillMethod.Horizontal;
        ghostImg.fillOrigin = (int)Image.OriginHorizontal.Left;
        ghostImg.fillAmount = 1f;

        // Ana can barı (Primary Fill)
        GameObject healthPrimary = CreateUIElement("Health_PrimaryFill", healthRoot.transform);
        StretchToFill(healthPrimary.GetComponent<RectTransform>());
        Image primaryImg = healthPrimary.AddComponent<Image>();
        primaryImg.color = new Color(0.12f, 0.85f, 0.55f, 1f);
        primaryImg.type = Image.Type.Filled;
        primaryImg.fillMethod = Image.FillMethod.Horizontal;
        primaryImg.fillOrigin = (int)Image.OriginHorizontal.Left;
        primaryImg.fillAmount = 1f;

        // Can yazısı
        GameObject healthTextGO = CreateUIElement("Health_Text", healthRoot.transform);
        RectTransform htRT = healthTextGO.GetComponent<RectTransform>();
        htRT.anchorMin = new Vector2(0, 0);
        htRT.anchorMax = new Vector2(1, 1);
        htRT.offsetMin = new Vector2(20, 0);
        htRT.offsetMax = new Vector2(-20, 0);
        TextMeshProUGUI hpTMP = healthTextGO.AddComponent<TextMeshProUGUI>();
        hpTMP.text = "100";
        hpTMP.fontSize = 28;
        hpTMP.fontStyle = FontStyles.Bold;
        hpTMP.alignment = TextAlignmentOptions.MidlineLeft;
        hpTMP.color = Color.white;

        // 6. DİNAMİK CROSSHAIR (Ekran Merkezi)
        GameObject crossRoot = CreateUIElement("Crosshair_Root", canvasGO.transform);
        RectTransform crossRootRT = crossRoot.GetComponent<RectTransform>();
        SetAnchor(crossRootRT, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(100, 100));

        // Nokta
        GameObject dotGO = CreateUIElement("Dot", crossRoot.transform);
        RectTransform dotRT = dotGO.GetComponent<RectTransform>();
        SetAnchor(dotRT, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4, 4));
        Image dotImg = dotGO.AddComponent<Image>();
        dotImg.color = new Color(1f, 1f, 1f, 0.9f);

        // 4 Parça (Üst, Alt, Sol, Sağ)
        GameObject topBar = CreateCrossBar("TopBar", crossRoot.transform, new Vector2(3, 10), new Vector2(0, 12));
        GameObject botBar = CreateCrossBar("BottomBar", crossRoot.transform, new Vector2(3, 10), new Vector2(0, -12));
        GameObject leftBar = CreateCrossBar("LeftBar", crossRoot.transform, new Vector2(10, 3), new Vector2(-12, 0));
        GameObject rightBar = CreateCrossBar("RightBar", crossRoot.transform, new Vector2(10, 3), new Vector2(12, 0));

        // 7. CEPHANELİK PANELİ (Sağ Alt Köşe)
        GameObject ammoRoot = CreateUIElement("Ammo_Root", canvasGO.transform);
        RectTransform ammoRootRT = ammoRoot.GetComponent<RectTransform>();
        SetAnchor(ammoRootRT, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-50, 50), new Vector2(240, 70));

        // Cephane arka plan paneli
        GameObject ammoBG = CreateUIElement("Ammo_Background", ammoRoot.transform);
        StretchToFill(ammoBG.GetComponent<RectTransform>());
        Image aBGImg = ammoBG.AddComponent<Image>();
        aBGImg.color = new Color(0.08f, 0.1f, 0.14f, 0.85f);

        // Mevcut mermi yazısı
        GameObject curAmmoGO = CreateUIElement("Current_Ammo_Text", ammoRoot.transform);
        RectTransform curAmmoRT = curAmmoGO.GetComponent<RectTransform>();
        curAmmoRT.anchorMin = new Vector2(0, 0);
        curAmmoRT.anchorMax = new Vector2(0.6f, 1);
        curAmmoRT.offsetMin = new Vector2(15, 0);
        curAmmoRT.offsetMax = Vector2.zero;
        TextMeshProUGUI curAmmoTMP = curAmmoGO.AddComponent<TextMeshProUGUI>();
        curAmmoTMP.text = "30";
        curAmmoTMP.fontSize = 42;
        curAmmoTMP.fontStyle = FontStyles.Bold;
        curAmmoTMP.alignment = TextAlignmentOptions.MidlineRight;
        curAmmoTMP.color = Color.white;

        // Yedek mermi yazısı
        GameObject resAmmoGO = CreateUIElement("Reserve_Ammo_Text", ammoRoot.transform);
        RectTransform resAmmoRT = resAmmoGO.GetComponent<RectTransform>();
        resAmmoRT.anchorMin = new Vector2(0.62f, 0);
        resAmmoRT.anchorMax = new Vector2(1, 1);
        resAmmoRT.offsetMin = Vector2.zero;
        resAmmoRT.offsetMax = new Vector2(-15, 0);
        TextMeshProUGUI resAmmoTMP = resAmmoGO.AddComponent<TextMeshProUGUI>();
        resAmmoTMP.text = "/ 120";
        resAmmoTMP.fontSize = 24;
        resAmmoTMP.alignment = TextAlignmentOptions.MidlineLeft;
        resAmmoTMP.color = new Color(0.7f, 0.75f, 0.8f, 0.9f);

        // Reload Progress Bar (Cephane panelinin hemen altında ince çizgi)
        GameObject reloadGroupGO = CreateUIElement("Reload_Group", ammoRoot.transform);
        RectTransform reloadGroupRT = reloadGroupGO.GetComponent<RectTransform>();
        SetAnchor(reloadGroupRT, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(0, 6));
        reloadGroupRT.offsetMin = new Vector2(0, reloadGroupRT.offsetMin.y);
        reloadGroupRT.offsetMax = new Vector2(0, reloadGroupRT.offsetMax.y);
        CanvasGroup reloadCG = reloadGroupGO.AddComponent<CanvasGroup>();
        reloadCG.alpha = 0f;

        GameObject reloadBarGO = CreateUIElement("Reload_Progress_Bar", reloadGroupGO.transform);
        StretchToFill(reloadBarGO.GetComponent<RectTransform>());
        Image reloadBarImg = reloadBarGO.AddComponent<Image>();
        reloadBarImg.color = new Color(0.2f, 0.75f, 1f, 1f);
        reloadBarImg.type = Image.Type.Filled;
        reloadBarImg.fillMethod = Image.FillMethod.Horizontal;
        reloadBarImg.fillOrigin = (int)Image.OriginHorizontal.Left;
        reloadBarImg.fillAmount = 0f;

        // Düşük Mermi Uyarısı
        GameObject lowAmmoGO = CreateUIElement("LowAmmo_Warning", ammoRoot.transform);
        RectTransform lowAmmoRT = lowAmmoGO.GetComponent<RectTransform>();
        SetAnchor(lowAmmoRT, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0), new Vector2(0, 20), new Vector2(200, 25));
        TextMeshProUGUI lowAmmoTMP = lowAmmoGO.AddComponent<TextMeshProUGUI>();
        lowAmmoTMP.text = "RELOAD!";
        lowAmmoTMP.fontSize = 20;
        lowAmmoTMP.fontStyle = FontStyles.Bold;
        lowAmmoTMP.alignment = TextAlignmentOptions.Center;
        lowAmmoTMP.color = new Color(1f, 0.25f, 0.2f, 1f);
        lowAmmoGO.SetActive(false);

        // 8. SCRIPT SERIALIZED FIELD REFERANSLARINI BAĞLA
        SerializedObject so = new SerializedObject(hud);
        so.FindProperty("healthSystem").objectReferenceValue = health;
        so.FindProperty("weaponSystem").objectReferenceValue = weapon;
        so.FindProperty("healthFillPrimary").objectReferenceValue = primaryImg;
        so.FindProperty("healthFillDamageGhost").objectReferenceValue = ghostImg;
        so.FindProperty("healthText").objectReferenceValue = hpTMP;
        so.FindProperty("damageVignette").objectReferenceValue = vigGroup;

        so.FindProperty("crossTop").objectReferenceValue = topBar.GetComponent<RectTransform>();
        so.FindProperty("crossBottom").objectReferenceValue = botBar.GetComponent<RectTransform>();
        so.FindProperty("crossLeft").objectReferenceValue = leftBar.GetComponent<RectTransform>();
        so.FindProperty("crossRight").objectReferenceValue = rightBar.GetComponent<RectTransform>();
        so.FindProperty("crossDot").objectReferenceValue = dotImg;

        so.FindProperty("currentAmmoText").objectReferenceValue = curAmmoTMP;
        so.FindProperty("reserveAmmoText").objectReferenceValue = resAmmoTMP;
        so.FindProperty("ammoContainer").objectReferenceValue = ammoRootRT;
        so.FindProperty("reloadProgressBar").objectReferenceValue = reloadBarImg;
        so.FindProperty("reloadGroup").objectReferenceValue = reloadCG;
        so.FindProperty("lowAmmoWarningText").objectReferenceValue = lowAmmoTMP;

        so.ApplyModifiedProperties();

        EditorUtility.SetDirty(canvasGO);
        EditorUtility.SetDirty(player);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(canvasGO.scene);

        Debug.Log("✅ Profesyonel FPS HUD Başarıyla Oluşturuldu ve Bağlandı!");
    }

    private static GameObject CreateUIElement(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(go, $"Create {name}");
        go.transform.SetParent(parent, false);
        return go;
    }

    private static GameObject CreateCrossBar(string name, Transform parent, Vector2 size, Vector2 pos)
    {
        GameObject bar = CreateUIElement(name, parent);
        RectTransform rt = bar.GetComponent<RectTransform>();
        SetAnchor(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
        Image img = bar.AddComponent<Image>();
        img.color = new Color(1f, 1f, 1f, 0.85f);
        return bar;
    }

    private static void StretchToFill(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static void SetAnchor(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }
}
#endif
