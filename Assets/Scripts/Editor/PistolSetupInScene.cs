using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class PistolSetupInScene
{
    static PistolSetupInScene()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            string currentScene = EditorSceneManager.GetActiveScene().path;
            if (!currentScene.Contains("GameScene")) return;

            GameObject holder = GameObject.Find("Player/Main Camera/WeaponHolder");
            if (holder != null && holder.transform.Find("pistol1") == null)
            {
                Setup();
                EditorSceneManager.SaveOpenScenes();
            }
        };
    }

    [MenuItem("Tools/FPS Shooter/Setup Pistol in Scene")]
    public static void Setup()
    {
        RuntimeAnimatorController pistolController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(PistolAnimationControllerCreator.ControllerPath);
        if (pistolController == null)
        {
            pistolController = PistolAnimationControllerCreator.CreateController();
        }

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

        // Varsa eski pistol1'i kaldır
        Transform existingPistol = holder.Find("pistol1");
        if (existingPistol != null)
        {
            Undo.DestroyObjectImmediate(existingPistol.gameObject);
        }

        string pistolPrefabPath = "Assets/Resources/GLASSOFCOINS - FPS low poly fps/pistol1/pistol1_prefab/pistol1_prefab.prefab";
        GameObject pistolPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(pistolPrefabPath);
        if (pistolPrefab == null)
        {
            Debug.LogError("Pistol prefab bulunamadı: " + pistolPrefabPath);
            return;
        }

        GameObject pistolGO = (GameObject)PrefabUtility.InstantiatePrefab(pistolPrefab, holder);
        Undo.RegisterCreatedObjectUndo(pistolGO, "Instantiate Pistol1");
        pistolGO.name = "pistol1";
        pistolGO.transform.localPosition = new Vector3(0.0f, -0.05f, 0.25f);
        pistolGO.transform.localRotation = Quaternion.identity;
        pistolGO.transform.localScale = Vector3.one;

        Animator animator = pistolGO.GetComponent<Animator>();
        if (animator == null) animator = Undo.AddComponent<Animator>(pistolGO);
        animator.runtimeAnimatorController = pistolController;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        AR1WeaponAnimator viewAnim = pistolGO.GetComponent<AR1WeaponAnimator>();
        if (viewAnim == null) viewAnim = Undo.AddComponent<AR1WeaponAnimator>(pistolGO);

        // Başlangıçta sadece slot 0 aktif, tabanca kapalı olsun
        pistolGO.SetActive(false);

        GameObject player = GameObject.Find("Player");
        if (player != null)
        {
            FPSWeaponSystem weaponSys = player.GetComponent<FPSWeaponSystem>();
            if (weaponSys != null)
            {
                SerializedObject so = new SerializedObject(weaponSys);
                SerializedProperty weaponsProp = so.FindProperty("weapons");
                if (weaponsProp.arraySize < 3)
                {
                    weaponsProp.arraySize = 3;
                }

                SerializedProperty slot2 = weaponsProp.GetArrayElementAtIndex(2);
                slot2.FindPropertyRelative("weaponName").stringValue = "Pistol";
                slot2.FindPropertyRelative("weaponType").enumValueIndex = (int)FPSWeaponSystem.WeaponType.Pistol;
                slot2.FindPropertyRelative("weaponModelObject").objectReferenceValue = pistolGO;
                slot2.FindPropertyRelative("magazineSize").intValue = 15;
                slot2.FindPropertyRelative("maxReserveAmmo").intValue = 75;
                slot2.FindPropertyRelative("fireRate").floatValue = 6.5f;
                slot2.FindPropertyRelative("isAutomatic").boolValue = false;
                slot2.FindPropertyRelative("pelletsPerShot").intValue = 1;
                slot2.FindPropertyRelative("pelletSpreadAngle").floatValue = 0f;
                slot2.FindPropertyRelative("zoomPelletSpreadMultiplier").floatValue = 0.5f;
                slot2.FindPropertyRelative("weaponRange").floatValue = 110f;
                slot2.FindPropertyRelative("crosshairSpreadAmount").floatValue = 18f;
                slot2.FindPropertyRelative("isShellByShellReload").boolValue = false;
                slot2.FindPropertyRelative("reloadTime").floatValue = 1.67f;
                slot2.FindPropertyRelative("pumpFinishTime").floatValue = 0f;

                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(weaponSys);
            }
            EditorUtility.SetDirty(player);
        }

        EditorUtility.SetDirty(pistolGO);
        EditorSceneManager.MarkSceneDirty(mainCamera.scene);
        Debug.Log("✅ Pistol1 sahneye eklendi, Animator Controller ve 3 tuşu silah geçiş sistemi bağlandı!");
    }
}
#endif
