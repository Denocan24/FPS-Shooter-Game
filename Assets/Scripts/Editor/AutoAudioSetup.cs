using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class RunAudioSetupOnCompile
{
    static RunAudioSetupOnCompile()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            string currentScene = EditorSceneManager.GetActiveScene().path;
            if (currentScene.Contains("GameScene"))
            {
                FPSAudioSetup.Setup();
                EditorSceneManager.SaveOpenScenes();
                Debug.Log("Audio setup automatically executed and scene saved.");
            }
        };
    }
}
