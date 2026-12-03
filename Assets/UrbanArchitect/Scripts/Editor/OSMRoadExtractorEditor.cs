#if UNITY_EDITOR

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace RickysSoftware
{
    public class OsmRoadExtractorEditor : EditorWindow
    {
        private TextAsset osmFile;
        private Transform centerTransform;
        public Vector3 centerPosition = Vector3.zero;

        private float unityUnitsPerMeter = 1f;

        private bool useCenterTransform = true;
        private bool generateLineRenderers = true;

        private Material roadMaterial;
        private float roadWidth = 2f;
        private string parentObjectName = "OSM Roads";

        private List<List<Vector3>> extractedRoads = new List<List<Vector3>>();
        private int roadCount;
        private int pointCount;

        public static void OpenWindow()
        {
            OsmRoadExtractorEditor window = GetWindow<OsmRoadExtractorEditor>();
            window.titleContent = new GUIContent("OSM Road Extractor");
            window.minSize = new Vector2(420f, 420f);
            window.Show();
        }

        private void OnGUI()
        {
            DrawHeader();
            DrawInputSection();
            DrawGenerationSection();
            DrawActionsSection();
            DrawResultsSection();
        }

        private void DrawHeader()
        {
            GUILayout.Space(8);

            EditorGUILayout.LabelField("OSM Road Extractor", EditorStyles.boldLabel);

            EditorGUILayout.HelpBox(
                "Assign an OSM XML file as a TextAsset, choose a Unity center position, then extract road Vector3 paths relative to that center.",
                MessageType.Info
            );

            GUILayout.Space(6);
        }

        private void DrawInputSection()
        {
            EditorGUILayout.LabelField("Input", EditorStyles.boldLabel);

            osmFile = (TextAsset)EditorGUILayout.ObjectField(
                "OSM File",
                osmFile,
                typeof(TextAsset),
                false
            );

            unityUnitsPerMeter = EditorGUILayout.FloatField(
                "Unity Units Per Meter",
                unityUnitsPerMeter
            );

            if (unityUnitsPerMeter <= 0f)
            {
                unityUnitsPerMeter = 0.01f;
            }

            GUILayout.Space(6);

            useCenterTransform = EditorGUILayout.Toggle(
                "Use Center Transform",
                useCenterTransform
            );

            if (useCenterTransform)
            {
                centerTransform = (Transform)EditorGUILayout.ObjectField(
                    "Center Transform",
                    centerTransform,
                    typeof(Transform),
                    true
                );

                using (new EditorGUI.DisabledScope(true))
                {
                    Vector3 displayedCenter = centerTransform != null
                        ? centerTransform.position
                        : centerPosition;

                    EditorGUILayout.Vector3Field("Center Position", displayedCenter);
                }
            }
            else
            {
                centerPosition = EditorGUILayout.Vector3Field(
                    "Center Position",
                    centerPosition
                );
            }

            GUILayout.Space(10);
        }

        private void DrawGenerationSection()
        {
            EditorGUILayout.LabelField("Scene Generation", EditorStyles.boldLabel);

            generateLineRenderers = EditorGUILayout.Toggle(
                "Generate Line Renderers",
                generateLineRenderers
            );

            if (generateLineRenderers)
            {
                parentObjectName = EditorGUILayout.TextField(
                    "Parent Object Name",
                    parentObjectName
                );

                roadMaterial = (Material)EditorGUILayout.ObjectField(
                    "Road Material",
                    roadMaterial,
                    typeof(Material),
                    false
                );

                roadWidth = EditorGUILayout.FloatField(
                    "Road Width",
                    roadWidth
                );

                if (roadWidth <= 0f)
                {
                    roadWidth = 0.01f;
                }
            }

            GUILayout.Space(10);
        }

        private void DrawActionsSection()
        {
            EditorGUILayout.LabelField("Actions", EditorStyles.boldLabel);

            using (new EditorGUI.DisabledScope(osmFile == null))
            {
                if (GUILayout.Button("Extract Roads", GUILayout.Height(32)))
                {
                    ExtractRoads();
                }

                if (GUILayout.Button("Extract Roads And Generate Scene Objects", GUILayout.Height(32)))
                {
                    ExtractRoads();

                    if (extractedRoads != null && extractedRoads.Count > 0)
                    {
                        GenerateRoadObjects();
                    }
                }
            }

            using (new EditorGUI.DisabledScope(extractedRoads == null || extractedRoads.Count == 0))
            {
                if (GUILayout.Button("Generate Scene Objects From Current Extracted Roads", GUILayout.Height(28)))
                {
                    GenerateRoadObjects();
                }
            }

            if (GUILayout.Button("Clear Generated OSM Road Objects", GUILayout.Height(28)))
            {
                ClearGeneratedRoadObjects();
            }

            GUILayout.Space(10);
        }

        private void DrawResultsSection()
        {
            EditorGUILayout.LabelField("Results", EditorStyles.boldLabel);

            EditorGUILayout.LabelField("Extracted Roads", roadCount.ToString());
            EditorGUILayout.LabelField("Extracted Points", pointCount.ToString());

            if (roadCount > 0)
            {
                EditorGUILayout.HelpBox(
                    "Roads are stored in this editor window as List<List<Vector3>>. Each inner list is one OSM road polyline.",
                    MessageType.None
                );
            }
        }

        private void ExtractRoads()
        {
            if (osmFile == null)
            {
                Debug.LogError("No OSM file assigned.");
                return;
            }

            Vector3 center = GetCenterPosition();

            extractedRoads = OsmRoadExtractor.ExtractRoadsRelativeToCenter(
                osmFile,
                center,
                unityUnitsPerMeter
            );

            roadCount = extractedRoads != null ? extractedRoads.Count : 0;
            pointCount = CountRoadPoints(extractedRoads);

        }

        private Vector3 GetCenterPosition()
        {
            if (useCenterTransform && centerTransform != null)
            {
                return centerTransform.position;
            }

            return centerPosition;
        }

        private void GenerateRoadObjects()
        {
            if (extractedRoads == null || extractedRoads.Count == 0)
            {
                return;
            }

            ClearGeneratedRoadObjects();

            GameObject parent = new GameObject(parentObjectName);
            Undo.RegisterCreatedObjectUndo(parent, "Create OSM Roads Parent");

            for (int i = 0; i < extractedRoads.Count; i++)
            {
                List<Vector3> roadPoints = extractedRoads[i];

                if (roadPoints == null || roadPoints.Count < 2)
                    continue;

                GameObject roadObject = new GameObject($"Road_{i}");
                Undo.RegisterCreatedObjectUndo(roadObject, "Create OSM Road");

                roadObject.transform.SetParent(parent.transform);

                LineRenderer lineRenderer = roadObject.AddComponent<LineRenderer>();

                lineRenderer.positionCount = roadPoints.Count;
                lineRenderer.useWorldSpace = true;
                lineRenderer.widthMultiplier = roadWidth;

                lineRenderer.numCapVertices = 2;
                lineRenderer.numCornerVertices = 2;

                lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lineRenderer.receiveShadows = false;

                if (roadMaterial != null)
                {
                    lineRenderer.sharedMaterial = roadMaterial;
                }
                else
                {
                    lineRenderer.sharedMaterial = GetDefaultLineMaterial();
                }

                for (int p = 0; p < roadPoints.Count; p++)
                {
                    lineRenderer.SetPosition(p, roadPoints[p]);
                }
            }

            Selection.activeGameObject = parent;

        }

        private void ClearGeneratedRoadObjects()
        {
            GameObject existingParent = GameObject.Find(parentObjectName);

            if (existingParent == null)
                return;

            Undo.DestroyObjectImmediate(existingParent);

        }

        private Material GetDefaultLineMaterial()
        {
            Material material = AssetDatabase.GetBuiltinExtraResource<Material>(
                "Default-Line.mat"
            );

            if (material != null)
                return material;

            Shader shader = Shader.Find("Sprites/Default");

            if (shader == null)
                shader = Shader.Find("Universal Render Pipeline/Unlit");

            if (shader == null)
                shader = Shader.Find("Standard");

            Material fallback = new Material(shader);
            fallback.color = Color.black;

            return fallback;
        }

        private int CountRoadPoints(List<List<Vector3>> roads)
        {
            if (roads == null)
                return 0;

            int count = 0;

            foreach (List<Vector3> road in roads)
            {
                if (road == null)
                    continue;

                count += road.Count;
            }

            return count;
        }
    }
}

#endif
