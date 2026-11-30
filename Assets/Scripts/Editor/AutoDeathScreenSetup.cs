using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class RunDeathScreenSetupOnCompile
{
    static RunDeathScreenSetupOnCompile()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            string currentScene = EditorSceneManager.GetActiveScene().path;
            if (currentScene.Contains("GameScene"))
            {
                FPSDeathScreenBuilder.Setup();
                EditorSceneManager.SaveOpenScenes();
                Debug.Log("Death Screen setup automatically executed and scene saved.");
            }
        };
    }
}
