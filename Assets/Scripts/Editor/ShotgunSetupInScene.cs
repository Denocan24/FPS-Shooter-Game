using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;

public static class ShotgunSetupInScene
{
    [MenuItem("Tools/FPS Shooter/Setup Shotgun in Scene")]
    public static void Setup()
    {
        // 1. AR1 ve Shotgun Animator Controller'larını oluştur/güncelle
        RuntimeAnimatorController ar1Controller = AR1AnimationControllerCreator.CreateController();
        RuntimeAnimatorController shotgunController = ShotgunAnimationControllerCreator.CreateController();

        GameObject mainCamera = GameObject.Find("Player/Main Camera");
        if (mainCamera == null)
        {
            Debug.LogError("Player/Main Camera bulunamadı!");
            return;
        }

        Transform holder = mainCamera.transform.Find("WeaponHolder");
        if (holder == null)
        {
            Debug.LogError("WeaponHolder bulunamadı!");
            return;
        }

        // AR1 controller referansını güncelle
        Transform ar1Transform = holder.Find("ar1(automatic rifle)");
        GameObject ar1GO = ar1Transform != null ? ar1Transform.gameObject : null;
        if (ar1GO != null)
        {
            Animator ar1Anim = ar1GO.GetComponent<Animator>();
            if (ar1Anim != null)
            {
                ar1Anim.runtimeAnimatorController = ar1Controller;
                EditorUtility.SetDirty(ar1Anim);
            }
        }

        // Varsa eski shotgun1'i kaldır
        Transform existingShotgun = holder.Find("shotgun1");
        if (existingShotgun != null)
        {
            Undo.DestroyObjectImmediate(existingShotgun.gameObject);
        }

        // Shotgun prefab'ını yükle
        string shotgunPrefabPath = "Assets/Resources/GLASSOFCOINS - FPS low poly fps/shotgun1/shotgun1_prefab/shotgun1_prefab.prefab";
        GameObject shotgunPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(shotgunPrefabPath);
        if (shotgunPrefab == null)
        {
            Debug.LogError("Shotgun prefab bulunamadı: " + shotgunPrefabPath);
            return;
        }

        GameObject shotgunGO = (GameObject)PrefabUtility.InstantiatePrefab(shotgunPrefab, holder);
        Undo.RegisterCreatedObjectUndo(shotgunGO, "Instantiate Shotgun1");
        shotgunGO.name = "shotgun1";
        shotgunGO.transform.localPosition = new Vector3(0.0f, -0.05f, 0.25f);
        shotgunGO.transform.localRotation = Quaternion.identity;
        shotgunGO.transform.localScale = Vector3.one;

        Animator sgAnimator = shotgunGO.GetComponent<Animator>();
        if (sgAnimator == null) sgAnimator = Undo.AddComponent<Animator>(shotgunGO);
        sgAnimator.runtimeAnimatorController = shotgunController;
        sgAnimator.applyRootMotion = false;
        sgAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        AR1WeaponAnimator sgViewAnim = shotgunGO.GetComponent<AR1WeaponAnimator>();
        if (sgViewAnim == null) sgViewAnim = Undo.AddComponent<AR1WeaponAnimator>(shotgunGO);

        // Başlangıçta AK-47 aktif, Pompalı kapalı olsun
        if (ar1GO != null) ar1GO.SetActive(true);
        shotgunGO.SetActive(false);

        // FPSWeaponSystem üzerindeki weapons listesini bağla
        GameObject player = GameObject.Find("Player");
        if (player != null)
        {
            FPSWeaponSystem weaponSys = player.GetComponent<FPSWeaponSystem>();
            if (weaponSys != null)
            {
                SerializedObject so = new SerializedObject(weaponSys);
                SerializedProperty weaponsProp = so.FindProperty("weapons");
                weaponsProp.arraySize = 2;

                // Slot 0: AK-47
                SerializedProperty slot0 = weaponsProp.GetArrayElementAtIndex(0);
                slot0.FindPropertyRelative("weaponName").stringValue = "AK-47";
                slot0.FindPropertyRelative("weaponType").enumValueIndex = (int)FPSWeaponSystem.WeaponType.AutomaticRifle;
                slot0.FindPropertyRelative("weaponModelObject").objectReferenceValue = ar1GO;
                slot0.FindPropertyRelative("magazineSize").intValue = 30;
                slot0.FindPropertyRelative("maxReserveAmmo").intValue = 120;
                slot0.FindPropertyRelative("fireRate").floatValue = 10f;
                slot0.FindPropertyRelative("isAutomatic").boolValue = true;
                slot0.FindPropertyRelative("pelletsPerShot").intValue = 1;
                slot0.FindPropertyRelative("pelletSpreadAngle").floatValue = 0f;
                slot0.FindPropertyRelative("zoomPelletSpreadMultiplier").floatValue = 0.5f;
                slot0.FindPropertyRelative("weaponRange").floatValue = 150f;
                slot0.FindPropertyRelative("crosshairSpreadAmount").floatValue = 25f;
                slot0.FindPropertyRelative("isShellByShellReload").boolValue = false;
                slot0.FindPropertyRelative("reloadTime").floatValue = 1.8f;
                slot0.FindPropertyRelative("pumpFinishTime").floatValue = 0f;

                // Slot 1: Shotgun
                SerializedProperty slot1 = weaponsProp.GetArrayElementAtIndex(1);
                slot1.FindPropertyRelative("weaponName").stringValue = "Shotgun";
                slot1.FindPropertyRelative("weaponType").enumValueIndex = (int)FPSWeaponSystem.WeaponType.Shotgun;
                slot1.FindPropertyRelative("weaponModelObject").objectReferenceValue = shotgunGO;
                slot1.FindPropertyRelative("magazineSize").intValue = 8;
                slot1.FindPropertyRelative("maxReserveAmmo").intValue = 32;
                slot1.FindPropertyRelative("fireRate").floatValue = 1.15f;
                slot1.FindPropertyRelative("isAutomatic").boolValue = false;
                slot1.FindPropertyRelative("pelletsPerShot").intValue = 8;
                slot1.FindPropertyRelative("pelletSpreadAngle").floatValue = 5.5f;
                slot1.FindPropertyRelative("zoomPelletSpreadMultiplier").floatValue = 0.65f;
                slot1.FindPropertyRelative("weaponRange").floatValue = 65f;
                slot1.FindPropertyRelative("crosshairSpreadAmount").floatValue = 55f;
                slot1.FindPropertyRelative("isShellByShellReload").boolValue = true;
                slot1.FindPropertyRelative("reloadTime").floatValue = 0.55f;
                slot1.FindPropertyRelative("pumpFinishTime").floatValue = 0.38f;

                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(weaponSys);
            }
            EditorUtility.SetDirty(player);
        }

        EditorUtility.SetDirty(shotgunGO);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(mainCamera.scene);
        Debug.Log("✅ Shotgun1 sahneye eklendi, Animator Controller ve 1/2 silah geçiş sistemi bağlandı!");
    }
}
#endif
