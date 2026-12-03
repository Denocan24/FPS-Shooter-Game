using System.Linq;
using UnityEditor;
using UnityEngine;

namespace RickysSoftware
{
    [CustomEditor(typeof(UAPathNetwork))]
    public class UAPathNetworkEditor : Editor
    {
        private int selectedPathIndex;

        public override void OnInspectorGUI()
        {
            UAPathNetwork network = (UAPathNetwork)target;
            DrawDefaultInspector();

            EditorGUILayout.Space();
            UrbanArchitectGenerator generator = network.GetComponent<UrbanArchitectGenerator>();
            using (new EditorGUI.DisabledScope(generator == null))
            {
                if (GUILayout.Button("Generate From Current Roads"))
                {
                    Undo.RecordObject(network, "Generate Movement Paths");
                    network.RebuildFromGenerator(generator);
                    EditorUtility.SetDirty(network);
                }
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Add Vehicle Path")) AddPath(network, UAPathType.Vehicle);
            if (GUILayout.Button("Add Pedestrian Path")) AddPath(network, UAPathType.Pedestrian);
            if (GUILayout.Button("Add Custom Path")) AddPath(network, UAPathType.Custom);
            EditorGUILayout.EndHorizontal();

            EditorGUI.BeginChangeCheck();
            bool editPathPoints = EditorGUILayout.Toggle("Edit Path Points In Scene", network.editPathPointsInScene);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(network, "Toggle Path Point Editing");
                network.editPathPointsInScene = editPathPoints;
                EditorUtility.SetDirty(network);
                Tools.hidden = true;
                SceneView.RepaintAll();
            }

            if (GUILayout.Button("Clear Unedited Generated Paths"))
            {
                Undo.RecordObject(network, "Clear Generated Movement Paths");
                network.ClearGeneratedPaths();
                EditorUtility.SetDirty(network);
            }

            if (network.paths.Count == 0)
                return;

            selectedPathIndex = Mathf.Clamp(selectedPathIndex, 0, network.paths.Count - 1);
            string[] names = network.paths.Select((path, index) => index + ": " + (path?.name ?? "Missing Path")).ToArray();
            selectedPathIndex = EditorGUILayout.Popup("Editable Path", selectedPathIndex, names);
            UAPath selectedPath = network.paths[selectedPathIndex];
            if (selectedPath == null) return;

            EditorGUILayout.LabelField("Type", selectedPath.type.ToString());
            EditorGUILayout.LabelField("Source", selectedPath.generated ? "Generated" : "Manual");
            EditorGUILayout.LabelField("Points", selectedPath.points.Count.ToString());
            EditorGUILayout.LabelField("Connections", selectedPath.outgoingPathIds.Count.ToString());

            EditorGUI.BeginChangeCheck();
            UATrafficSignal signal = (UATrafficSignal)EditorGUILayout.ObjectField(
                "Traffic Signal", selectedPath.trafficSignal, typeof(UATrafficSignal), true);
            float stopDistance = EditorGUILayout.FloatField("Stop Distance", selectedPath.stopDistance);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(network, "Assign Path Traffic Signal");
                selectedPath.trafficSignal = signal;
                selectedPath.stopDistance = Mathf.Max(0f, stopDistance);
                EditorUtility.SetDirty(network);
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Add Point"))
            {
                Undo.RecordObject(network, "Add Path Point");
                Vector3 point = selectedPath.points.Count > 0 ? selectedPath.points[^1] + Vector3.forward * 5f : Vector3.zero;
                selectedPath.points.Add(point);
                selectedPath.userEdited = true;
                network.RebuildConnections();
                EditorUtility.SetDirty(network);
            }
            using (new EditorGUI.DisabledScope(selectedPath.points.Count <= 2))
            {
                if (GUILayout.Button("Remove Last Point"))
                {
                    Undo.RecordObject(network, "Remove Path Point");
                    selectedPath.points.RemoveAt(selectedPath.points.Count - 1);
                    selectedPath.userEdited = true;
                    network.RebuildConnections();
                    EditorUtility.SetDirty(network);
                }
            }
            EditorGUILayout.EndHorizontal();
        }

        private void OnSceneGUI()
        {
            UAPathNetwork network = (UAPathNetwork)target;
            if (!network.editPathPointsInScene || network.paths == null || network.paths.Count == 0)
                return;

            selectedPathIndex = Mathf.Clamp(selectedPathIndex, 0, network.paths.Count - 1);
            UAPath selectedPath = network.paths[selectedPathIndex];
            if (selectedPath?.points == null)
                return;

            Handles.color = selectedPath.color;
            for (int i = 1; i < selectedPath.points.Count; i++)
                Handles.DrawAAPolyLine(4f, network.GetWorldPoint(selectedPath, i - 1), network.GetWorldPoint(selectedPath, i));

            for (int i = 0; i < selectedPath.points.Count; i++)
            {
                Vector3 worldPoint = network.GetWorldPoint(selectedPath, i);
                EditorGUI.BeginChangeCheck();
                Vector3 movedPoint = Handles.PositionHandle(worldPoint, Quaternion.identity);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(network, "Move Path Point");
                    network.SetWorldPoint(selectedPath, i, movedPoint);
                    EditorUtility.SetDirty(network);
                }
            }
        }

        private static void AddPath(UAPathNetwork network, UAPathType type)
        {
            Undo.RecordObject(network, "Add Movement Path");
            network.AddManualPath(type);
            EditorUtility.SetDirty(network);
        }
    }

    [CustomEditor(typeof(UAPathSpawner))]
    public class UAPathSpawnerEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            UAPathSpawner spawner = (UAPathSpawner)target;
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Spawn Now")) spawner.Spawn();
            if (GUILayout.Button("Clear Spawned")) spawner.Clear();
            EditorGUILayout.EndHorizontal();
            if (GUILayout.Button("Refresh Camera Active Range")) spawner.RefreshActiveRange();
        }
    }

    [CustomEditor(typeof(UATrafficSignal))]
    public class UATrafficSignalEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            UATrafficSignal signal = (UATrafficSignal)target;
            UAPathNetwork network = FindFirstObjectByType<UAPathNetwork>();

            using (new EditorGUI.DisabledScope(network == null))
            {
                if (GUILayout.Button("Assign Nearby Incoming Vehicle Paths"))
                {
                    Undo.RecordObject(network, "Assign Traffic Signal Paths");
                    int count = signal.AssignNearbyVehiclePaths(network);
                    EditorUtility.SetDirty(network);
                    Debug.Log($"Assigned {count} vehicle paths to {signal.name}.", signal);
                }

                if (GUILayout.Button("Clear This Signal's Path Assignments"))
                {
                    Undo.RecordObject(network, "Clear Traffic Signal Paths");
                    signal.ClearPathAssignments(network);
                    EditorUtility.SetDirty(network);
                }
            }
        }
    }
}
