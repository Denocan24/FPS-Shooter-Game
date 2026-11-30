using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;

public static class FPSAudioSetup
{
    [MenuItem("Tools/FPS Shooter/Setup Audio in Scene")]
    public static void Setup()
    {
        GameObject player = GameObject.Find("Player");
        if (player == null)
        {
            Debug.LogError("Player GameObject bulunamadı!");
            return;
        }

        FPSPlayerAudio audioManager = player.GetComponent<FPSPlayerAudio>();
        if (audioManager == null)
        {
            audioManager = Undo.AddComponent<FPSPlayerAudio>(player);
        }

        // Ses dosyalarını yükle
        string path = "Assets/Audio/";
        AudioClip gunshot = AssetDatabase.LoadAssetAtPath<AudioClip>(path + "gunshot.wav");
        AudioClip reload = AssetDatabase.LoadAssetAtPath<AudioClip>(path + "reload.wav");
        AudioClip hurt = AssetDatabase.LoadAssetAtPath<AudioClip>(path + "hurt.wav");
        AudioClip landSoft = AssetDatabase.LoadAssetAtPath<AudioClip>(path + "land_soft.wav");
        AudioClip landHard = AssetDatabase.LoadAssetAtPath<AudioClip>(path + "land_hard.wav");
        AudioClip crouchDown = AssetDatabase.LoadAssetAtPath<AudioClip>(path + "crouch_down.wav");
        AudioClip crouchUp = AssetDatabase.LoadAssetAtPath<AudioClip>(path + "crouch_up.wav");

        AudioClip[] steps = new AudioClip[]
        {
            AssetDatabase.LoadAssetAtPath<AudioClip>(path + "footstep_1.wav"),
            AssetDatabase.LoadAssetAtPath<AudioClip>(path + "footstep_2.wav"),
            AssetDatabase.LoadAssetAtPath<AudioClip>(path + "footstep_3.wav"),
            AssetDatabase.LoadAssetAtPath<AudioClip>(path + "footstep_4.wav")
        };

        SerializedObject so = new SerializedObject(audioManager);
        so.FindProperty("gunshotClip").objectReferenceValue = gunshot;
        so.FindProperty("reloadClip").objectReferenceValue = reload;
        so.FindProperty("hurtClip").objectReferenceValue = hurt;
        so.FindProperty("landSoftClip").objectReferenceValue = landSoft;
        so.FindProperty("landHardClip").objectReferenceValue = landHard;
        so.FindProperty("crouchDownClip").objectReferenceValue = crouchDown;
        so.FindProperty("crouchUpClip").objectReferenceValue = crouchUp;

        SerializedProperty stepsProp = so.FindProperty("footstepClips");
        stepsProp.arraySize = steps.Length;
        for (int i = 0; i < steps.Length; i++)
        {
            stepsProp.GetArrayElementAtIndex(i).objectReferenceValue = steps[i];
        }

        so.ApplyModifiedProperties();

        EditorUtility.SetDirty(player);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(player.scene);
        Debug.Log("✅ FPS Ses Sistemi ve tüm ses efektleri Player'a başarıyla bağlandı!");
    }
}
#endif
