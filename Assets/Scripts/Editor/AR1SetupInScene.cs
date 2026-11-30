using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;

public static class AR1SetupInScene
{
    [MenuItem("Tools/FPS Shooter/Setup AR1 in Scene")]
    public static void Setup()
    {
        // 1. Animator Controller'ı oluştur veya al
        RuntimeAnimatorController animController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AR1AnimationControllerCreator.ControllerPath);
        if (animController == null)
        {
            animController = AR1AnimationControllerCreator.CreateController();
        }

        // 2. Main Camera nesnesini bul
        GameObject mainCamera = GameObject.Find("Player/Main Camera");
        if (mainCamera == null)
        {
            Debug.LogError("Player/Main Camera bulunamadı!");
            return;
        }

        // 3. Daha önceden eklenmiş silah yuvası (WeaponHolder) var mı kontrol et
        Transform existingHolder = mainCamera.transform.Find("WeaponHolder");
        if (existingHolder != null)
        {
            Undo.DestroyObjectImmediate(existingHolder.gameObject);
        }

        // 4. WeaponHolder GameObject oluştur
        GameObject holder = new GameObject("WeaponHolder");
        Undo.RegisterCreatedObjectUndo(holder, "Create WeaponHolder");
        holder.transform.SetParent(mainCamera.transform, false);
        holder.transform.localPosition = Vector3.zero;
        holder.transform.localRotation = Quaternion.identity;
        holder.transform.localScale = Vector3.one;

        // 5. ar1 prefab'ını yükle ve instantiate et
        string prefabPath = "Assets/Resources/GLASSOFCOINS - FPS low poly fps/ar1(automatic rifle)/ar2(automatic rifle)_prefab/ar1(automatic rifle)_prefab.prefab";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
        {
            Debug.LogError("AR1 Prefab bulunamadı: " + prefabPath);
            return;
        }

        GameObject ar1Instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder.transform);
        Undo.RegisterCreatedObjectUndo(ar1Instance, "Instantiate AR1");
        ar1Instance.name = "ar1(automatic rifle)";

        // Doğru FPS görüş açısı için lokal pozisyon ve rotasyon
        ar1Instance.transform.localPosition = new Vector3(0.0f, -0.05f, 0.25f);
        ar1Instance.transform.localRotation = Quaternion.identity;
        ar1Instance.transform.localScale = Vector3.one;

        // 6. Animator bileşenini ayarla
        Animator animator = ar1Instance.GetComponent<Animator>();
        if (animator == null)
        {
            animator = Undo.AddComponent<Animator>(ar1Instance);
        }
        animator.runtimeAnimatorController = animController;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        // 7. AR1WeaponAnimator bileşenini ekle ve bağla
        AR1WeaponAnimator weaponAnim = ar1Instance.GetComponent<AR1WeaponAnimator>();
        if (weaponAnim == null)
        {
            weaponAnim = Undo.AddComponent<AR1WeaponAnimator>(ar1Instance);
        }

        EditorUtility.SetDirty(ar1Instance);
        EditorUtility.SetDirty(holder);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(mainCamera.scene);

        Debug.Log("✅ AR1 Silah & El modeli Main Camera altına başarıyla yerleştirildi ve animasyon sistemi kuruldu!");
    }
}
#endif
