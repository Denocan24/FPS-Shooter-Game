using GraphModel;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RickysSoftware
{
    [InitializeOnLoad]
    internal static class GraphReloadPersistence
    {
        private const string GeneratedRoadCleanupKey =
            "UrbanArchitect.UATester220.GeneratedRoadCleanup.20260730";

        static GraphReloadPersistence()
        {
            AssemblyReloadEvents.beforeAssemblyReload += SaveGraphsBeforeReload;
            if (!EditorPrefs.GetBool(GeneratedRoadCleanupKey, false))
                EditorApplication.delayCall += CleanupGeneratedRoadsOnce;
        }

        private static void SaveGraphsBeforeReload()
        {
            foreach (Graph graph in Object.FindObjectsByType<Graph>(FindObjectsSortMode.None))
            {
                if (graph == null) continue;

                graph.SaveGraph(graph);
            }
        }

        private static void CleanupGeneratedRoadsOnce()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            UnityEngine.SceneManagement.Scene scene =
                UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != "Assets/Game.unity")
                return;

            string[] generatedRootNames =
            {
                "Spline - Roads",
                "roads_P",
                "Blocks_P",
                "RoadNetworkData"
            };
            bool changed = false;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (System.Array.IndexOf(generatedRootNames, root.name) < 0)
                    continue;

                Object.DestroyImmediate(root);
                changed = true;
            }

            if (changed)
                EditorSceneManager.SaveScene(scene);

            EditorPrefs.SetBool(GeneratedRoadCleanupKey, true);
            Debug.Log(changed
                ? "Urban Architect removed generated road meshes from Game.unity for faster script reloads."
                : "Urban Architect generated-road cleanup found no matching scene roots.");
        }
    }
}
