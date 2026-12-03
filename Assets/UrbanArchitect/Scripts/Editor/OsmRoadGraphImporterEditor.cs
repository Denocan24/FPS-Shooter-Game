#if UNITY_EDITOR

using UnityEditor;
using UnityEngine;
using System.Collections.Generic;
using System.IO;
using GraphModel;
using RickysSoftware;
using System.Linq;
using Szuszi;

namespace RickysSoftware
{
    public class OsmRoadGraphImporterEditor : EditorWindow
    {
        private enum OsmBuildingMode
        {
            Prefabs,
            Generated
        }

        private string osmFilePath = "";
        private Transform centerTransform;
        private Vector3 centerPosition = Vector3.zero;

        private float unityUnitsPerMeter = 1f;

        private bool useCenterTransform = true;
        private bool clearExistingRoads = false;
        private bool refreshRoadMeshesAfterImport = true;
        private bool renderDirectOsmRoadMeshes = true;
        private bool removeDuplicateNodesAfterImport = true;
        private bool includeServiceRoads;
        private bool includeLinkRoads;
        private bool includeGradeSeparatedRoads;
        private bool includeMotorways;
        private bool clipToDeclaredBounds;
        private bool mergeDividedHighways = false;
        private float dividedHighwayMergeDistance = 35f;
        // Reconnect synthetic endpoints created by clipping, simplification, and corridor merging.
        private float fallbackSnapDistance = 20f;
        private bool drawOsmTopologyDebug;

        private bool simplifyRoadPoints = false;
        private float minimumPointSpacing = 10f;
        private float maxSegmentLength = 100f;
        // Remove tiny straight connectors next to junctions without merging genuine nearby roads.
        private bool collapseShortJunctionNodes = true;
        private float maximumJunctionNodeDistance = 20f;
        private bool importBuildings = true;
        private OsmBuildingMode buildingMode = OsmBuildingMode.Prefabs;
        private bool clearExistingOsmBuildings = true;
        private bool generatedBuildingsUseHippedRoofs = true;
        private float buildingRoadClearance = 1f;
        private float buildingFootprintPadding = 0.5f;
        private float maximumBuildingScale = 1.2f;
        private int buildingTopFitChoices = 3;
        private int maximumConsecutiveBuildingRepeats = 2;

        private UrbanArchitectGenerator targetGenerator;
        private Graph targetGraph;

        private int lastImportedRoadCount = 0;
        private int lastImportedNodeCount = 0;
        private int lastImportedEdgeCount = 0;
        private int lastMergedRoadCount = 0;
        private int lastImportedBuildingCount = 0;
        private int lastExtractedBuildingCount = 0;

        private class BuildingCandidate
        {
            public GameObject Prefab;
            public BuildingType Type;
            public Quaternion Rotation;
            public float Scale;
            public float Score;
            public bool Fits;
        }

        [MenuItem("Tools/Urban Architect/Import OSM Roads To Graph")]
        public static void OpenWindow()
        {
            OsmRoadGraphImporterEditor window = GetWindow<OsmRoadGraphImporterEditor>();
            window.titleContent = new GUIContent("OSM To Graph");
            window.minSize = new Vector2(520f, 560f);
            window.Show();
        }

        private readonly List<Vector3> debugSharedNodes = new List<Vector3>();
        private readonly List<Vector3> debugAnchorPoints = new List<Vector3>();
        private readonly List<Vector3> debugSyntheticPoints = new List<Vector3>();
        private readonly List<Vector3> debugShapePoints = new List<Vector3>();

        private void OnEnable()
        {
            SceneView.duringSceneGui += OnSceneGuiDrawTopology;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGuiDrawTopology;
        }

        private void OnSceneGuiDrawTopology(SceneView sceneView)
        {
            if (!drawOsmTopologyDebug)
                return;

            DrawDebugMarkers(debugSharedNodes, new Color(0.15f, 0.9f, 0.25f), 1.6f);
            DrawDebugMarkers(debugAnchorPoints, new Color(1f, 0.85f, 0.1f), 1.4f);
            DrawDebugMarkers(debugSyntheticPoints, new Color(1f, 0.2f, 0.9f), 0.8f);
            DrawDebugMarkers(debugShapePoints, new Color(0.7f, 0.7f, 0.7f), 0.5f);
        }

        private static void DrawDebugMarkers(List<Vector3> positions, Color color, float radius)
        {
            if (positions == null || positions.Count == 0)
                return;

            Handles.color = color;
            foreach (Vector3 pos in positions)
            {
                Handles.DrawSolidDisc(pos, Vector3.up, radius);
            }
        }

        private void PopulateTopologyDebugLists(
            List<(Vector3 pos, long id)> points, Dictionary<long, int> idUsageCounts)
        {
            debugSharedNodes.Clear();
            debugAnchorPoints.Clear();
            debugSyntheticPoints.Clear();
            debugShapePoints.Clear();

            if (points == null)
                return;

            foreach ((Vector3 pos, long id) in points)
            {
                if (id < 0)
                    debugAnchorPoints.Add(pos);
                else if (id == 0)
                    debugSyntheticPoints.Add(pos);
                else if (idUsageCounts != null && idUsageCounts.TryGetValue(id, out int uses) && uses >= 2)
                    debugSharedNodes.Add(pos);
                else
                    debugShapePoints.Add(pos);
            }
        }

        private void OnGUI()
        {
            DrawHeader();
            DrawTargetSection();
            DrawOsmSection();
            DrawImportOptions();
            DrawActions();
            DrawResults();
        }

        private void DrawHeader()
        {
            GUILayout.Space(8);

            EditorGUILayout.LabelField("OSM Road Graph Importer", EditorStyles.boldLabel);

            EditorGUILayout.HelpBox(
                "Imports .osm road data into your existing GraphModel.Graph as nodes and edges. The OSM map center is placed at the Unity center position you choose. Divided highway-style parallel roads can optionally be merged into one centerline road.",
                MessageType.Info
            );

            GUILayout.Space(6);
        }

        private void DrawTargetSection()
        {
            EditorGUILayout.LabelField("Target", EditorStyles.boldLabel);

            targetGenerator = (UrbanArchitectGenerator)EditorGUILayout.ObjectField(
                "Urban Generator",
                targetGenerator,
                typeof(UrbanArchitectGenerator),
                true
            );

            if (targetGenerator == null && Selection.activeGameObject != null)
            {
                UrbanArchitectGenerator selectedGenerator =
                    Selection.activeGameObject.GetComponent<UrbanArchitectGenerator>();

                if (selectedGenerator != null)
                {
                    if (GUILayout.Button("Use Selected UrbanArchitectGenerator"))
                    {
                        targetGenerator = selectedGenerator;
                        targetGraph = GetOrCreateGraph(targetGenerator);
                    }
                }
            }

            if (targetGenerator != null)
            {
                targetGraph = GetOrCreateGraph(targetGenerator);

                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.ObjectField(
                        "Graph",
                        targetGraph,
                        typeof(Graph),
                        true
                    );
                }
            }

            GUILayout.Space(8);
        }

        private void DrawOsmSection()
        {
            EditorGUILayout.LabelField("OSM File", EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.TextField("Path", osmFilePath);

                if (GUILayout.Button("Browse", GUILayout.Width(80)))
                {
                    string selectedPath = EditorUtility.OpenFilePanel(
                        "Select OSM File",
                        Application.dataPath,
                        "osm"
                    );

                    if (!string.IsNullOrEmpty(selectedPath))
                    {
                        osmFilePath = selectedPath;
                    }
                }
            }

            if (!string.IsNullOrEmpty(osmFilePath) && !File.Exists(osmFilePath))
            {
                EditorGUILayout.HelpBox("Selected .osm file path does not exist.", MessageType.Warning);
            }

            GUILayout.Space(8);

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

            GUILayout.Space(8);
        }

        private void DrawImportOptions()
        {
            EditorGUILayout.LabelField("Import Options", EditorStyles.boldLabel);

            clearExistingRoads = EditorGUILayout.Toggle(
                "Clear Existing Roads First",
                clearExistingRoads
            );

            includeServiceRoads = EditorGUILayout.Toggle(
                "Include Service Roads",
                includeServiceRoads
            );
            includeLinkRoads = EditorGUILayout.Toggle(
                "Include Link Roads",
                includeLinkRoads
            );
            includeMotorways = EditorGUILayout.Toggle(
                "Include Motorways/Trunks",
                includeMotorways
            );
            includeGradeSeparatedRoads = EditorGUILayout.Toggle(
                "Include Bridges And Tunnels",
                includeGradeSeparatedRoads
            );
            clipToDeclaredBounds = EditorGUILayout.Toggle(
                "Clip To OSM Bounds",
                clipToDeclaredBounds
            );

            EditorGUILayout.LabelField("Overlapping Road Merge", EditorStyles.boldLabel);
            mergeDividedHighways = EditorGUILayout.Toggle(
                "Merge Divided Highways", mergeDividedHighways);
            if (mergeDividedHighways)
            {
                EditorGUI.indentLevel++;
                dividedHighwayMergeDistance = Mathf.Max(1f, EditorGUILayout.FloatField(
                    "Merge Distance", dividedHighwayMergeDistance));
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.LabelField("Fallback Repair", EditorStyles.boldLabel);
            fallbackSnapDistance = Mathf.Max(0f, EditorGUILayout.FloatField(
                "Repair Snap (0 = off)", fallbackSnapDistance));

            drawOsmTopologyDebug = EditorGUILayout.Toggle(
                "Draw OSM Topology Debug", drawOsmTopologyDebug);

            simplifyRoadPoints = EditorGUILayout.Toggle(
                "Simplify Road Points",
                simplifyRoadPoints
            );

            if (simplifyRoadPoints)
            {
                EditorGUI.indentLevel++;

                minimumPointSpacing = EditorGUILayout.FloatField(
                    "Minimum Point Spacing",
                    minimumPointSpacing
                );

                maxSegmentLength = EditorGUILayout.FloatField(
                    "Max Segment Length",
                    maxSegmentLength
                );

                if (minimumPointSpacing < 1f)
                    minimumPointSpacing = 1f;

                if (maxSegmentLength < minimumPointSpacing)
                    maxSegmentLength = minimumPointSpacing;

                EditorGUI.indentLevel--;
            }

            removeDuplicateNodesAfterImport = EditorGUILayout.Toggle(
                "Remove Duplicate Nodes",
                removeDuplicateNodesAfterImport
            );

            collapseShortJunctionNodes = EditorGUILayout.Toggle(
                "Collapse Short Junction Nodes",
                collapseShortJunctionNodes
            );
            if (collapseShortJunctionNodes)
            {
                EditorGUI.indentLevel++;
                maximumJunctionNodeDistance = Mathf.Max(0f, EditorGUILayout.FloatField(
                    "Maximum Node Distance", maximumJunctionNodeDistance));
                EditorGUI.indentLevel--;
            }

            refreshRoadMeshesAfterImport = EditorGUILayout.Toggle(
                "Refresh Road Meshes",
                refreshRoadMeshesAfterImport
            );
            renderDirectOsmRoadMeshes = EditorGUILayout.Toggle(
                "Render Direct OSM Meshes", renderDirectOsmRoadMeshes);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("OSM Buildings", EditorStyles.boldLabel);
            importBuildings = EditorGUILayout.Toggle("Import Buildings", importBuildings);
            if (importBuildings)
            {
                EditorGUI.indentLevel++;
                buildingMode = (OsmBuildingMode)EditorGUILayout.EnumPopup(
                    "Building Mode", buildingMode);
                clearExistingOsmBuildings = EditorGUILayout.Toggle(
                    "Replace Existing OSM Buildings", clearExistingOsmBuildings);
                buildingRoadClearance = Mathf.Max(0f, EditorGUILayout.FloatField(
                    "Road And Sidewalk Clearance", buildingRoadClearance));
                if (buildingMode == OsmBuildingMode.Prefabs)
                {
                    buildingFootprintPadding = Mathf.Max(0f, EditorGUILayout.FloatField(
                        "Footprint Padding", buildingFootprintPadding));
                    maximumBuildingScale = Mathf.Max(0.01f, EditorGUILayout.FloatField(
                        "Maximum Scale", maximumBuildingScale));
                    buildingTopFitChoices = Mathf.Max(1, EditorGUILayout.IntField(
                        "Top Fit Random Choices", buildingTopFitChoices));
                    maximumConsecutiveBuildingRepeats = Mathf.Max(1, EditorGUILayout.IntField(
                        "Force Variation After", maximumConsecutiveBuildingRepeats));
                }
                else
                {
                    generatedBuildingsUseHippedRoofs = EditorGUILayout.Toggle(
                        "Hipped Roofs", generatedBuildingsUseHippedRoofs);
                    EditorGUILayout.HelpBox(
                        "Generated buildings use the generator's procedural min/max height, procedural wall material list, and roof material.",
                        MessageType.None);
                }
                EditorGUI.indentLevel--;
            }

            GUILayout.Space(8);
        }

        private void DrawActions()
        {
            EditorGUILayout.LabelField("Actions", EditorStyles.boldLabel);

            bool canImport =
                targetGenerator != null &&
                targetGraph != null &&
                !string.IsNullOrEmpty(osmFilePath) &&
                File.Exists(osmFilePath);

            using (new EditorGUI.DisabledScope(!canImport))
            {
                if (GUILayout.Button("Import OSM Roads Into Graph", GUILayout.Height(36)))
                {
                    ImportOsmRoadsIntoGraph();
                }
            }

            if (!canImport)
            {
                EditorGUILayout.HelpBox(
                    "Choose a target UrbanArchitectGenerator and a valid .osm file before importing.",
                    MessageType.None
                );
            }

            GUILayout.Space(8);
        }

        private void DrawResults()
        {
            EditorGUILayout.LabelField("Last Import Result", EditorStyles.boldLabel);

            EditorGUILayout.LabelField("Imported Roads", lastImportedRoadCount.ToString());
            EditorGUILayout.LabelField("Imported Nodes", lastImportedNodeCount.ToString());
            EditorGUILayout.LabelField("Imported Edges", lastImportedEdgeCount.ToString());
            EditorGUILayout.LabelField("Merged Divided Roads", lastMergedRoadCount.ToString());
            EditorGUILayout.LabelField("Extracted Building Footprints", lastExtractedBuildingCount.ToString());
            EditorGUILayout.LabelField("Imported Buildings", lastImportedBuildingCount.ToString());
        }

        private void ImportOsmRoadsIntoGraph()
        {
            if (targetGenerator == null)
            {
                Debug.LogError("[OSM Importer] No UrbanArchitectGenerator selected.");
                return;
            }

            targetGraph = GetOrCreateGraph(targetGenerator);

            if (targetGraph == null)
            {
                Debug.LogError("[OSM Importer] Could not find or create Graph.");
                return;
            }

            if (string.IsNullOrEmpty(osmFilePath) || !File.Exists(osmFilePath))
            {
                Debug.LogError("[OSM Importer] Invalid OSM file path.");
                return;
            }

            string osmXml = File.ReadAllText(osmFilePath);
            Vector3 center = GetCenterPosition();

            OsmImportStats stats = new OsmImportStats();

            List<OsmRoadData> osmRoads = OsmRoadExtractor.ExtractRoadDataRelativeToCenter(
                osmXml,
                center,
                unityUnitsPerMeter,
                includeServiceRoads,
                includeLinkRoads,
                true,
                true,
                includeGradeSeparatedRoads,
                includeMotorways,
                clipToDeclaredBounds,
                stats
            );
            List<OsmBuildingFootprint> buildingFootprints = importBuildings
                ? OsmRoadExtractor.ExtractBuildingFootprintsRelativeToCenter(
                    osmXml, center, unityUnitsPerMeter, clipToDeclaredBounds)
                : new List<OsmBuildingFootprint>();
            lastExtractedBuildingCount = buildingFootprints.Count;

            bool hasBuildingFootprints = importBuildings && buildingFootprints.Count > 0;
            if ((osmRoads == null || osmRoads.Count == 0) && !hasBuildingFootprints)
            {
                return;
            }
            osmRoads ??= new List<OsmRoadData>();

            // Reference counts: an OSM node referenced by more than one selected
            // road way is a real intersection and must survive simplification.
            Dictionary<long, int> referenceCounts = ComputeNodeReferenceCounts(osmRoads);

            int roadCountBeforeMerge = osmRoads.Count;

            Dictionary<long, long> nodeIdRemap = new Dictionary<long, long>();
            Dictionary<long, Vector3> anchorPositions = new Dictionary<long, Vector3>();

            if (mergeDividedHighways)
            {
                osmRoads = MergeDividedHighways(
                    osmRoads,
                    dividedHighwayMergeDistance,
                    nodeIdRemap,
                    anchorPositions,
                    stats
                );
            }
            lastMergedRoadCount = Mathf.Max(0, roadCountBeforeMerge - osmRoads.Count);

            if (simplifyRoadPoints)
            {
                SimplifyOsmRoads(
                    osmRoads,
                    minimumPointSpacing,
                    maxSegmentLength,
                    referenceCounts,
                    stats
                );
            }

            if (fallbackSnapDistance > 0f && osmRoads.Count > 0)
            {
                RepairRoadEndpoints(osmRoads, fallbackSnapDistance, stats);
                RemovePlanarDegenerateRoads(osmRoads, stats);
            }

            if ((osmRoads == null || osmRoads.Count == 0) && !hasBuildingFootprints)
            {
                return;
            }

            Undo.RecordObject(targetGraph, "Import OSM Roads Into Graph");

            if (clearExistingRoads && osmRoads.Count > 0)
            {
                ClearGraph(targetGraph);
            }

            int importedNodeCount = 0;
            int importedEdgeCount = 0;
            HashSet<Edge> importedEdges = new HashSet<Edge>();

            // Connectivity comes from shared OSM node IDs. Position-based lookup
            // is only a fallback for synthetic points and for reusing nodes of a
            // pre-existing graph when Clear Existing Roads First is disabled.
            Dictionary<long, Node> graphNodeByOsmId = new Dictionary<long, Node>();
            Dictionary<Vector2Int, Node> nodeLookup = BuildExistingNodeLookup(targetGraph);

            HashSet<long> connectedPairs = new HashSet<long>();
            foreach (Edge edge in targetGraph.MajorEdges)
            {
                if (edge?.NodeA != null && edge?.NodeB != null)
                    connectedPairs.Add(EdgePairKey(edge.NodeA, edge.NodeB));
            }
            foreach (Edge edge in targetGraph.MinorEdges)
            {
                if (edge?.NodeA != null && edge?.NodeB != null)
                    connectedPairs.Add(EdgePairKey(edge.NodeA, edge.NodeB));
            }

            const float zeroLengthEpsilon = 0.05f;
            const float syntheticAnchorEdgeEpsilon = 2f;

            List<(Vector3 pos, long id)> debugPoints = drawOsmTopologyDebug
                ? new List<(Vector3, long)>()
                : null;
            Dictionary<long, int> debugIdUsage = drawOsmTopologyDebug
                ? new Dictionary<long, int>()
                : null;

            for (int roadIndex = 0; roadIndex < osmRoads.Count; roadIndex++)
            {
                OsmRoadData road = osmRoads[roadIndex];
                if (road == null || road.Points.Count < 2)
                    continue;

                Node previousNode = null;
                Vector3 previousWorld = Vector3.zero;
                HashSet<long> debugSeenInRoad = debugIdUsage != null ? new HashSet<long>() : null;

                for (int i = 0; i < road.Points.Count; i++)
                {
                    Vector3 worldPoint = road.Points[i];

                    if (Terrain.activeTerrain != null && Terrain.activeTerrain.terrainData != null)
                    {
                        worldPoint.y = Terrain.activeTerrain.SampleHeight(worldPoint);
                    }

                    long osmNodeId = i < road.NodeIds.Count ? road.NodeIds[i] : 0;
                    if (osmNodeId != 0 && nodeIdRemap.TryGetValue(osmNodeId, out long remapped))
                        osmNodeId = remapped;

                    if (debugPoints != null)
                    {
                        debugPoints.Add((worldPoint, osmNodeId));
                        if (osmNodeId != 0 && debugSeenInRoad.Add(osmNodeId))
                        {
                            debugIdUsage[osmNodeId] =
                                debugIdUsage.TryGetValue(osmNodeId, out int uses) ? uses + 1 : 1;
                        }
                    }

                    Node currentNode = GetOrCreateGraphNodeForOsmNode(
                        targetGraph,
                        graphNodeByOsmId,
                        nodeLookup,
                        osmNodeId,
                        worldPoint,
                        false,
                        stats,
                        ref importedNodeCount
                    );

                    if (previousNode != null && currentNode != null && previousNode != currentNode)
                    {
                        float segmentLength = FlatDistance(previousWorld, worldPoint);
                        bool syntheticAnchorSegment = osmNodeId < 0;
                        if (previousNode != null && i > 0 && i - 1 < road.NodeIds.Count)
                        {
                            long previousId = road.NodeIds[i - 1];
                            if (nodeIdRemap.TryGetValue(previousId, out long previousRemappedId))
                                previousId = previousRemappedId;
                            syntheticAnchorSegment |= previousId < 0;
                        }

                        if (segmentLength < zeroLengthEpsilon ||
                            (syntheticAnchorSegment && segmentLength < syntheticAnchorEdgeEpsilon))
                        {
                            stats.ZeroLengthEdgesSkipped++;
                        }
                        else
                        {
                            long pairKey = EdgePairKey(previousNode, currentNode);
                            if (connectedPairs.Contains(pairKey))
                            {
                                stats.DuplicateEdgesSkipped++;
                            }
                            else
                            {
                                Edge edge = new Edge(previousNode, currentNode);
                                edge.oneWay = false;
                                edge.osmLayer = road.Layer;
                                edge.osmBridge = road.IsBridge;
                                edge.osmTunnel = road.IsTunnel;
                                edge.osmImported = true;

                                targetGraph.MinorEdges.Add(edge);

                                importedEdges.Add(edge);
                                importedEdgeCount++;
                                connectedPairs.Add(pairKey);
                            }
                        }
                    }

                    previousNode = currentNode;
                    previousWorld = worldPoint;
                }
            }

            if (removeDuplicateNodesAfterImport)
            {
                RemoveDuplicateNodes(targetGraph);
            }

            if (collapseShortJunctionNodes)
                CollapseShortJunctionNodes(targetGraph, importedEdges, maximumJunctionNodeDistance);

            targetGraph.SaveGraph(targetGraph);

            EditorUtility.SetDirty(targetGraph);

            lastImportedRoadCount = osmRoads.Count;
            lastImportedNodeCount = importedNodeCount;
            lastImportedEdgeCount = importedEdgeCount;

            if (refreshRoadMeshesAfterImport)
            {
                if (renderDirectOsmRoadMeshes)
                {
                    Roader roader = targetGenerator.GetComponent<Roader>();
                    if (roader != null)
                    {
                        roader.ClearRoadVisualMeshes();
                        foreach (OsmRoadData road in osmRoads)
                        {
                            if (road?.Points == null || road.Points.Count < 2)
                                continue;
                            roader.GenerateOsmRoadMesh(road.Points, roader.minorRoadWidth,
                                road.WayId.ToString());
                        }
                    }
                }
                else
                {
                    targetGenerator.RefreshRoads(false, true);
                }
            }

            lastImportedBuildingCount = importBuildings
                ? SpawnOsmBuildings(buildingFootprints, osmRoads)
                : 0;

            Debug.Log(stats.BuildSummary());

            if (drawOsmTopologyDebug)
                PopulateTopologyDebugLists(debugPoints, debugIdUsage);

            SceneView.RepaintAll();

        }

        private Node GetOrCreateGraphNodeForOsmNode(
            Graph graph,
            Dictionary<long, Node> graphNodeByOsmId,
            Dictionary<Vector2Int, Node> nodeLookup,
            long osmNodeId,
            Vector3 worldPosition,
            bool asMajor,
            OsmImportStats stats,
            ref int importedNodeCount
        )
        {
            if (osmNodeId != 0)
            {
                if (graphNodeByOsmId.TryGetValue(osmNodeId, out Node existingByOsmId))
                {
                    stats.GraphNodesReusedByOsmId++;
                    return existingByOsmId;
                }
            }

            Node nodeCoords = WorldToNode(worldPosition);
            Vector2Int key = GetNodeKey(nodeCoords);

            if (nodeLookup.TryGetValue(key, out Node existingByPosition))
            {
                // Reuse an existing graph node at effectively the same location
                // (covers synthetic points and nodes of a pre-existing graph).
                if (osmNodeId != 0)
                    graphNodeByOsmId[osmNodeId] = existingByPosition;
                return existingByPosition;
            }

            Node newNode = new Node(nodeCoords.X, nodeCoords.Y);
            newNode.draw = true;
            newNode.isMajorNode = asMajor;

            if (asMajor)
            {
                graph.MajorNodes.Add(newNode);
            }
            else
            {
                graph.MinorNodes.Add(newNode);
            }

            nodeLookup.Add(key, newNode);
            if (osmNodeId != 0)
                graphNodeByOsmId[osmNodeId] = newNode;
            importedNodeCount++;

            return newNode;
        }


        private int SpawnOsmBuildings(List<OsmBuildingFootprint> footprints, List<OsmRoadData> roads)
        {
            if (targetGenerator == null)
                return 0;

            if (footprints == null || footprints.Count == 0)
                return 0;

            List<GameObject> prefabs = new List<GameObject>();
            if (buildingMode == OsmBuildingMode.Prefabs)
            {
                if (targetGenerator.Buildings == null)
                    return 0;
                prefabs = targetGenerator.Buildings
                    .Where(prefab => prefab != null && prefab.GetComponent<BuildingType>() != null)
                    .Distinct()
                    .ToList();
                if (prefabs.Count == 0)
                    return 0;
            }

            OsmBuildingContainer existingContainer = UnityEngine.Object
                .FindObjectsByType<OsmBuildingContainer>(FindObjectsSortMode.None)
                .FirstOrDefault(container => container.owner == targetGenerator);
            if (existingContainer == null)
            {
                existingContainer = targetGenerator.GetComponentsInChildren<OsmBuildingContainer>(true)
                    .FirstOrDefault();
                if (existingContainer != null)
                    existingContainer.owner = targetGenerator;
            }
            Transform parent = existingContainer != null ? existingContainer.transform : null;
            if (parent != null && parent.parent != null)
            {
                Undo.RecordObject(parent, "Unparent OSM Buildings");
                parent.SetParent(null, true);
            }
            bool replacingExisting = clearExistingOsmBuildings && parent != null;
            if (clearExistingOsmBuildings)
                parent = null;
            bool createdParent = false;

            if (parent == null)
            {
                GameObject parentObject = new GameObject(replacingExisting
                    ? "UA OSM Buildings Import"
                    : "UA OSM Buildings");
                parentObject.AddComponent<OsmBuildingContainer>().owner = targetGenerator;
                Undo.RegisterCreatedObjectUndo(parentObject, "Create OSM Buildings");
                parent = parentObject.transform;
                createdParent = true;
            }

            if (buildingMode == OsmBuildingMode.Generated)
            {
                int generatedCount = SpawnGeneratedOsmBuildings(footprints, parent);
                if (replacingExisting && generatedCount > 0)
                {
                    Undo.DestroyObjectImmediate(existingContainer.gameObject);
                    parent.name = "UA OSM Buildings";
                }
                else if (generatedCount == 0 && createdParent)
                {
                    Undo.DestroyObjectImmediate(parent.gameObject);
                }
                return generatedCount;
            }

            Dictionary<GameObject, int> useCounts = prefabs.ToDictionary(prefab => prefab, _ => 0);
            Queue<GameObject> recentPrefabs = new Queue<GameObject>();
            GameObject lastPrefab = null;
            int consecutiveRepeats = 0;
            int placed = 0;

            foreach (OsmBuildingFootprint footprint in footprints)
            {
                if (!TryGetFootprintFrame(footprint.Points, out Vector3 center,
                    out Vector3 axis, out Vector3 side, out float width, out float depth))
                    continue;

                Vector3 roadFacing = FindNearestRoadFacing(center, roads, side);
                float availableWidth = Mathf.Max(0.01f, width - buildingFootprintPadding * 2f);
                float availableDepth = Mathf.Max(0.01f, depth - buildingFootprintPadding * 2f);
                Vector3 surfacePosition = targetGenerator.GetPosHeightOnTerrain(center);
                List<BuildingCandidate> candidates = new List<BuildingCandidate>();
                foreach (GameObject prefab in prefabs)
                {
                    BuildingType type = prefab.GetComponent<BuildingType>();
                    Bounds prefabBounds = BoundsUtils.CalculateBounds(prefab);
                    Vector3 actualSize = prefabBounds.size;
                    if (actualSize.x < 0.01f || actualSize.z < 0.01f)
                        continue;
                    for (int orientation = 0; orientation < 1; orientation++)
                    {
                        bool swapped = orientation == 1;
                        float prefabWidth = swapped ? actualSize.z : actualSize.x;
                        float prefabDepth = swapped ? actualSize.x : actualSize.z;
                        float fitScale = Mathf.Min(availableWidth / prefabWidth, availableDepth / prefabDepth);
                        float scale = Mathf.Clamp(
                            Mathf.Min(fitScale, maximumBuildingScale), 0.9f, 1.1f);
                        Quaternion rotation = Quaternion.LookRotation(roadFacing, Vector3.up) *
                            Quaternion.Euler(0f, type.YRotationOffset + (swapped ? 90f : 0f), 0f) *
                            prefab.transform.rotation;
                        float placedWidth = prefabWidth * scale;
                        float placedDepth = prefabDepth * scale;
                        float footprintArea = Mathf.Max(0.01f, availableWidth * availableDepth);
                        float unusedArea = Mathf.Abs(footprintArea - placedWidth * placedDepth) / footprintArea;
                        float dimensionError = Mathf.Abs(availableWidth - placedWidth) / availableWidth +
                            Mathf.Abs(availableDepth - placedDepth) / availableDepth;
                        candidates.Add(new BuildingCandidate
                        {
                            Prefab = prefab,
                            Type = type,
                            Rotation = rotation,
                            Scale = scale,
                            Score = unusedArea + dimensionError,
                            Fits = true
                        });
                    }
                }

                List<BuildingCandidate> roadSafeCandidates = candidates
                    .Where(candidate => candidate.Scale > 0.0001f).ToList();
                List<BuildingCandidate> fitting = roadSafeCandidates
                    .Where(candidate => candidate.Fits).ToList();
                bool forceVariation = lastPrefab != null &&
                    consecutiveRepeats >= maximumConsecutiveBuildingRepeats &&
                    roadSafeCandidates.Any(candidate => candidate.Prefab != lastPrefab);
                List<BuildingCandidate> pool = forceVariation
                    ? roadSafeCandidates.Where(candidate => candidate.Prefab != lastPrefab).ToList()
                    : fitting;
                if (pool.Count == 0)
                    pool = roadSafeCandidates;
                if (pool.Count == 0)
                    continue;

                List<BuildingCandidate> nonRecent = pool
                    .Where(candidate => !recentPrefabs.Contains(candidate.Prefab)).ToList();
                if (nonRecent.Count > 0)
                    pool = nonRecent;

                List<BuildingCandidate> topChoices = pool
                    .OrderBy(candidate => useCounts[candidate.Prefab])
                    .ThenBy(candidate => candidate.Score)
                    .Take(buildingTopFitChoices)
                    .ToList();
                BuildingCandidate selected = topChoices[UnityEngine.Random.Range(0, topChoices.Count)];
                Vector3 selectedLocalCenter = selected.Type.Center;

                GameObject instance = PrefabUtility.InstantiatePrefab(selected.Prefab) as GameObject;
                if (instance == null) instance = UnityEngine.Object.Instantiate(selected.Prefab);
                Undo.RegisterCreatedObjectUndo(instance, "Place OSM Building");
                instance.transform.SetPositionAndRotation(surfacePosition, selected.Rotation);
                Vector3 prefabScale = instance.transform.localScale;
                instance.transform.localScale = new Vector3(
                    prefabScale.x * selected.Scale,
                    prefabScale.y,
                    prefabScale.z * selected.Scale);

                BuildingType instanceType = instance.GetComponentInChildren<BuildingType>(true);
                Vector3 buildingCenter = instanceType != null
                    ? instanceType.transform.TransformPoint(selectedLocalCenter)
                    : BoundsUtils.CalculateBounds(instance).center;
                if (instanceType != null) instanceType.Center = selectedLocalCenter;
                instance.transform.position += new Vector3(
                    surfacePosition.x - buildingCenter.x, 0f, surfacePosition.z - buildingCenter.z);
                Bounds bounds = BoundsUtils.CalculateBounds(instance);
                instance.transform.position += Vector3.up *
                    (surfacePosition.y + selected.Type.BuildingHeightOffset - bounds.min.y);
                instance.transform.SetParent(parent, true);

                useCounts[selected.Prefab]++;
                if (lastPrefab == selected.Prefab) consecutiveRepeats++;
                else
                {
                    lastPrefab = selected.Prefab;
                    consecutiveRepeats = 1;
                }
                if (targetGenerator.lotBuildingRepeatAvoidance > 0)
                {
                    recentPrefabs.Enqueue(selected.Prefab);
                    while (recentPrefabs.Count > targetGenerator.lotBuildingRepeatAvoidance)
                        recentPrefabs.Dequeue();
                }
                placed++;
            }

            if (replacingExisting && placed > 0)
            {
                Undo.DestroyObjectImmediate(existingContainer.gameObject);
                parent.name = "UA OSM Buildings";
            }
            else if (placed == 0 && createdParent)
            {
                Undo.DestroyObjectImmediate(parent.gameObject);
            }
            return placed;
        }

        private int SpawnGeneratedOsmBuildings(List<OsmBuildingFootprint> footprints, Transform parent)
        {
            int placed = 0;
            float minimumHeight = Mathf.Max(1f, targetGenerator.proceduralBuildingMinHeight);
            float maximumHeight = Mathf.Max(minimumHeight, targetGenerator.proceduralBuildingMaxHeight);
            Material lastWallMaterial = null;
            foreach (OsmBuildingFootprint footprint in footprints)
            {
                if (!TryGetFootprintFrame(footprint.Points, out Vector3 center,
                    out Vector3 axis, out Vector3 side, out float width, out float depth))
                    continue;

                Vector3 surfacePosition = targetGenerator.GetPosHeightOnTerrain(center);
                const float safeScale = 1f;

                float proportionalMaximumHeight = Mathf.Max(2.5f,
                    Mathf.Min(width, depth) * safeScale * 4f);
                float footprintMaximumHeight = Mathf.Min(maximumHeight, proportionalMaximumHeight);
                float footprintMinimumHeight = Mathf.Min(minimumHeight, footprintMaximumHeight);
                float height = UnityEngine.Random.Range(footprintMinimumHeight, footprintMaximumHeight);

                float baseHeight = surfacePosition.y;
                Vector3 buildingCenter = new(center.x, baseHeight, center.z);
                List<Vector3> points = footprint.Points
                    .Select(point =>
                    {
                        Vector3 scaled = center + (point - center) * safeScale;
                        return new Vector3(scaled.x, baseHeight + height, scaled.z);
                    }).ToList();
                GameObject building = targetGenerator.GenerateBuildingFootprint(
                    points, buildingCenter, height, false);
                if (building == null)
                {
                    Vector3 halfAxis = axis * (width * 0.5f);
                    Vector3 halfSide = side * (depth * 0.5f);
                    List<Vector3> fallbackPoints = new()
                    {
                        buildingCenter - halfAxis - halfSide + Vector3.up * height,
                        buildingCenter + halfAxis - halfSide + Vector3.up * height,
                        buildingCenter + halfAxis + halfSide + Vector3.up * height,
                        buildingCenter - halfAxis + halfSide + Vector3.up * height
                    };
                    building = targetGenerator.GenerateBuildingFootprint(
                        fallbackPoints, buildingCenter, height, false);
                }
                if (building == null)
                    continue;

                Material wallMaterial = GetRandomGeneratedWallMaterial(lastWallMaterial);
                targetGenerator.ExtrudeBuildingMesh(building, height, 0f, wallMaterial);
                lastWallMaterial = wallMaterial;
                building.name = "OSM Generated Building";
                building.transform.SetParent(parent, true);
                Undo.RegisterCreatedObjectUndo(building, "Place Generated OSM Building");
                placed++;
            }
            Debug.Log("[OSM Buildings] Generated " + placed + " of " + footprints.Count + " extracted footprints.");
            return placed;
        }

        private static Vector3 FindNearestRoadFacing(Vector3 buildingCenter,
            List<OsmRoadData> roads, Vector3 fallback)
        {
            Vector3 nearest = Vector3.zero;
            float nearestDistance = float.MaxValue;
            if (roads != null)
            {
                Vector2 point = new(buildingCenter.x, buildingCenter.z);
                foreach (OsmRoadData road in roads)
                {
                    if (road?.Points == null)
                        continue;
                    for (int i = 0; i + 1 < road.Points.Count; i++)
                    {
                        Vector2 a = new(road.Points[i].x, road.Points[i].z);
                        Vector2 b = new(road.Points[i + 1].x, road.Points[i + 1].z);
                        Vector2 segment = b - a;
                        float lengthSquared = segment.sqrMagnitude;
                        if (lengthSquared < 0.0001f)
                            continue;
                        float t = Mathf.Clamp01(Vector2.Dot(point - a, segment) / lengthSquared);
                        Vector2 closest = a + segment * t;
                        float distance = (closest - point).sqrMagnitude;
                        if (distance >= nearestDistance)
                            continue;
                        nearestDistance = distance;
                        nearest = new Vector3(closest.x - point.x, 0f, closest.y - point.y);
                    }
                }
            }

            fallback.y = 0f;
            return nearest.sqrMagnitude > 0.0001f
                ? -nearest.normalized
                : fallback.sqrMagnitude > 0.0001f ? -fallback.normalized : Vector3.back;
        }

        private Material GetRandomGeneratedWallMaterial(Material previous)
        {
            Material[] configured = targetGenerator.proceduralBuildingWallMaterials;
            if (configured == null || !configured.Any(material => material != null))
            {
                const string facadeFolder = "Assets/UrbanArchitect/Demo Materials/Facades";
                Material[] facadeMaterials = AssetDatabase.FindAssets("t:Material", new[] { facadeFolder })
                    .Select(AssetDatabase.GUIDToAssetPath)
                    .Select(AssetDatabase.LoadAssetAtPath<Material>)
                    .Where(material => material != null && material.name.EndsWith(" Wall"))
                    .OrderBy(material => material.name)
                    .ToArray();
                if (facadeMaterials.Length > 0)
                {
                    Undo.RecordObject(targetGenerator, "Assign Facade Wall Materials");
                    targetGenerator.proceduralBuildingWallMaterials = facadeMaterials;
                    EditorUtility.SetDirty(targetGenerator);
                    configured = facadeMaterials;
                }
            }
            if (configured != null)
            {
                List<Material> available = configured.Where(material => material != null).ToList();
                if (available.Count > 1)
                    available.RemoveAll(material => material == previous);
                if (available.Count > 0)
                    return available[UnityEngine.Random.Range(0, available.Count)];
            }
            return targetGenerator.BuildingWallMat;
        }

        private static bool TryGetFootprintFrame(List<Vector3> points, out Vector3 center,
            out Vector3 axis, out Vector3 side, out float width, out float depth)
        {
            center = Vector3.zero;
            axis = Vector3.right;
            side = Vector3.forward;
            width = 0f;
            depth = 0f;
            if (points == null || points.Count < 3)
                return false;

            float longestEdge = 0f;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 edge = points[(i + 1) % points.Count] - points[i];
                edge.y = 0f;
                if (edge.sqrMagnitude > longestEdge)
                {
                    longestEdge = edge.sqrMagnitude;
                    axis = edge.normalized;
                }
            }
            if (longestEdge < 0.0001f)
                return false;

            side = Vector3.Cross(Vector3.up, axis).normalized;
            float minAxis = float.MaxValue;
            float maxAxis = float.MinValue;
            float minSide = float.MaxValue;
            float maxSide = float.MinValue;
            foreach (Vector3 point in points)
            {
                float alongAxis = Vector3.Dot(point, axis);
                float alongSide = Vector3.Dot(point, side);
                minAxis = Mathf.Min(minAxis, alongAxis);
                maxAxis = Mathf.Max(maxAxis, alongAxis);
                minSide = Mathf.Min(minSide, alongSide);
                maxSide = Mathf.Max(maxSide, alongSide);
            }

            width = maxAxis - minAxis;
            depth = maxSide - minSide;
            center = axis * ((minAxis + maxAxis) * 0.5f) +
                side * ((minSide + maxSide) * 0.5f);
            return width > 0.01f && depth > 0.01f;
        }

        private static float FindLargestContainedScale(Vector3 center, Vector3 axis, Vector3 side,
            float prefabWidth, float prefabDepth, float maximumScale, List<Vector3> footprint)
        {
            if (maximumScale <= 0f || !IsPointInsideFootprint(center, footprint))
                return 0f;
            if (IsRectangleInsideFootprint(center, axis, side, prefabWidth * maximumScale,
                prefabDepth * maximumScale, footprint))
                return maximumScale;

            float low = 0f;
            float high = maximumScale;
            for (int i = 0; i < 12; i++)
            {
                float test = (low + high) * 0.5f;
                if (IsRectangleInsideFootprint(center, axis, side, prefabWidth * test,
                    prefabDepth * test, footprint))
                    low = test;
                else
                    high = test;
            }
            return low;
        }

        private float FindRoadSafeScale(Vector3 center, Quaternion rotation,
            float width, float depth, float maximumScale)
        {
            if (maximumScale <= 0f)
                return 0f;

            Physics.SyncTransforms();
            bool IsClear(float scale)
            {
                Vector3 halfExtents = new Vector3(
                    width * scale * 0.5f + buildingRoadClearance,
                    100f,
                    depth * scale * 0.5f + buildingRoadClearance);
                Collider[] hits = Physics.OverlapBox(center, halfExtents,
                    rotation, ~0, QueryTriggerInteraction.Collide);
                for (int i = 0; i < hits.Length; i++)
                {
                    if (IsRoadSidewalkOrIntersection(hits[i]))
                        return false;
                }
                return true;
            }

            if (IsClear(maximumScale))
                return maximumScale;
            if (!IsClear(0f))
                return 0f;

            float low = 0f;
            float high = maximumScale;
            for (int i = 0; i < 12; i++)
            {
                float test = (low + high) * 0.5f;
                if (IsClear(test)) low = test;
                else high = test;
            }
            return low;
        }

        private static bool IsRoadSidewalkOrIntersection(Collider collider)
        {
            if (collider == null)
                return false;
            if (collider.GetComponentInParent<UrbanSpline>() != null ||
                collider.GetComponentInParent<UrbanArchitectRoad>() != null)
                return true;

            for (Transform current = collider.transform; current != null; current = current.parent)
            {
                string objectName = current.name;
                if (objectName.IndexOf("road", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    objectName.IndexOf("sidewalk", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    objectName.IndexOf("intersection", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    objectName.IndexOf("crosswalk", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static bool IsRectangleInsideFootprint(Vector3 center, Vector3 axis, Vector3 side,
            float width, float depth, List<Vector3> footprint)
        {
            Vector3 halfAxis = axis * (width * 0.5f);
            Vector3 halfSide = side * (depth * 0.5f);
            Vector3[] corners =
            {
                center + halfAxis + halfSide,
                center + halfAxis - halfSide,
                center - halfAxis - halfSide,
                center - halfAxis + halfSide
            };
            if (corners.Any(corner => !IsPointInsideFootprint(corner, footprint)))
                return false;

            for (int rectangleEdge = 0; rectangleEdge < corners.Length; rectangleEdge++)
            {
                Vector3 rectangleA = corners[rectangleEdge];
                Vector3 rectangleB = corners[(rectangleEdge + 1) % corners.Length];
                for (int footprintEdge = 0; footprintEdge < footprint.Count; footprintEdge++)
                {
                    Vector3 footprintA = footprint[footprintEdge];
                    Vector3 footprintB = footprint[(footprintEdge + 1) % footprint.Count];
                    if (SegmentsCrossXZ(rectangleA, rectangleB, footprintA, footprintB))
                        return false;
                }
            }
            return true;
        }

        private static bool SegmentsCrossXZ(Vector3 a3, Vector3 b3, Vector3 c3, Vector3 d3)
        {
            Vector2 a = new Vector2(a3.x, a3.z);
            Vector2 b = new Vector2(b3.x, b3.z);
            Vector2 c = new Vector2(c3.x, c3.z);
            Vector2 d = new Vector2(d3.x, d3.z);
            Vector2 r = b - a;
            Vector2 s = d - c;
            float denominator = r.x * s.y - r.y * s.x;
            if (Mathf.Abs(denominator) < 0.000001f)
                return false;

            Vector2 offset = c - a;
            float t = (offset.x * s.y - offset.y * s.x) / denominator;
            float u = (offset.x * r.y - offset.y * r.x) / denominator;
            const float epsilon = 0.0001f;
            return t > epsilon && t < 1f - epsilon && u > epsilon && u < 1f - epsilon;
        }

        private static bool IsPointInsideFootprint(Vector3 point, List<Vector3> footprint)
        {
            bool inside = false;
            for (int i = 0, j = footprint.Count - 1; i < footprint.Count; j = i++)
            {
                Vector3 a = footprint[i];
                Vector3 b = footprint[j];
                bool crosses = (a.z > point.z) != (b.z > point.z) &&
                    point.x < (b.x - a.x) * (point.z - a.z) /
                    (b.z - a.z) + a.x;
                if (crosses)
                    inside = !inside;
            }
            return inside;
        }

        private Vector3 GetCenterPosition()
        {
            if (useCenterTransform && centerTransform != null)
            {
                return centerTransform.position;
            }

            return centerPosition;
        }

        private static Graph GetOrCreateGraph(UrbanArchitectGenerator generator)
        {
            if (generator == null)
                return null;

            Graph graph = generator.GetComponent<Graph>();

            if (graph == null)
            {
                graph = generator.gameObject.AddComponent<Graph>();
                EditorUtility.SetDirty(generator.gameObject);
            }

            return graph;
        }

        private static void ClearGraph(Graph graph)
        {
            if (graph == null)
                return;

            graph.MajorNodes.Clear();
            graph.MinorNodes.Clear();
            graph.MajorEdges.Clear();
            graph.MinorEdges.Clear();
        }

        private static Dictionary<Vector2Int, Node> BuildExistingNodeLookup(Graph graph)
        {
            Dictionary<Vector2Int, Node> lookup = new Dictionary<Vector2Int, Node>();

            foreach (Node node in graph.MajorNodes)
            {
                if (node == null)
                    continue;

                Vector2Int key = GetNodeKey(node);

                if (!lookup.ContainsKey(key))
                    lookup.Add(key, node);
            }

            foreach (Node node in graph.MinorNodes)
            {
                if (node == null)
                    continue;

                Vector2Int key = GetNodeKey(node);

                if (!lookup.ContainsKey(key))
                    lookup.Add(key, node);
            }

            return lookup;
        }

        private static Vector2Int GetNodeKey(Node node)
        {
            const float precision = 100f;

            int x = Mathf.RoundToInt(node.X * precision);
            int y = Mathf.RoundToInt(node.Y * precision);

            return new Vector2Int(x, y);
        }

        private static long EdgePairKey(Node a, Node b)
        {
            Vector2Int ka = GetNodeKey(a);
            Vector2Int kb = GetNodeKey(b);
            long lo = ((long)Mathf.Min(ka.x, kb.x) << 32) | (uint)Mathf.Min(ka.y, kb.y);
            long hi = ((long)Mathf.Max(ka.x, kb.x) << 32) | (uint)Mathf.Max(ka.y, kb.y);
            return lo ^ (hi * 0x517cc1b727220a95L);
        }

        private static Node WorldToNode(Vector3 world)
        {
            // UrbanArchitectGenerator converts graph coordinates back with
            // node * 10 everywhere it builds roads, blocks, and buildings.
            // Import with that same scale so OSM graph and footprint world
            // positions remain aligned.
            const float graphToWorldScale = 10f;
            float nodeX = world.x / graphToWorldScale;
            float nodeY = world.z / graphToWorldScale;

            return new Node(nodeX, nodeY);
        }

        private static bool AreNodesConnected(Graph graph, Node a, Node b)
        {
            foreach (Edge edge in graph.MajorEdges)
            {
                if (edge == null)
                    continue;

                if ((edge.NodeA == a && edge.NodeB == b) || (edge.NodeA == b && edge.NodeB == a))
                    return true;
            }

            foreach (Edge edge in graph.MinorEdges)
            {
                if (edge == null)
                    continue;

                if ((edge.NodeA == a && edge.NodeB == b) || (edge.NodeA == b && edge.NodeB == a))
                    return true;
            }

            return false;
        }

        private static void RemoveDuplicateNodes(Graph graph)
        {
            if (graph == null)
                return;

            List<Node> allNodes = graph.MajorNodes.Concat(graph.MinorNodes).ToList();

            Dictionary<Vector2Int, Node> uniqueNodes = new Dictionary<Vector2Int, Node>();
            Dictionary<Node, Node> replacementMap = new Dictionary<Node, Node>();

            foreach (Node node in allNodes)
            {
                if (node == null)
                    continue;

                Vector2Int key = GetNodeKey(node);

                if (uniqueNodes.TryGetValue(key, out Node existing))
                {
                    replacementMap[node] = existing;
                    node.draw = false;
                }
                else
                {
                    uniqueNodes[key] = node;
                }
            }

            ReplaceDuplicateEdges(graph.MajorEdges, replacementMap);
            ReplaceDuplicateEdges(graph.MinorEdges, replacementMap);

            graph.MajorNodes.RemoveAll(n => n == null || replacementMap.ContainsKey(n));
            graph.MinorNodes.RemoveAll(n => n == null || replacementMap.ContainsKey(n));

            RemoveDuplicateEdges(graph.MajorEdges);
            RemoveDuplicateEdges(graph.MinorEdges);

            RebuildNodeEdgeLists(graph);
        }

        private static void RebuildNodeEdgeLists(Graph graph)
        {
            if (graph == null)
                return;

            foreach (Node node in graph.MajorNodes.Concat(graph.MinorNodes))
            {
                if (node != null)
                    node.Edges.Clear();
            }

            foreach (Edge edge in graph.MajorEdges.Concat(graph.MinorEdges))
            {
                if (edge?.NodeA == null || edge?.NodeB == null)
                    continue;
                edge.NodeA.AddEdge(edge);
                edge.NodeB.AddEdge(edge);
            }
        }

        private static void ReplaceDuplicateEdges(
            List<Edge> edges,
            Dictionary<Node, Node> replacementMap
        )
        {
            if (edges == null)
                return;

            foreach (Edge edge in edges)
            {
                if (edge == null)
                    continue;

                Node nodeA = edge.NodeA != null && replacementMap.TryGetValue(edge.NodeA, out Node replacementA)
                    ? replacementA
                    : edge.NodeA;
                Node nodeB = edge.NodeB != null && replacementMap.TryGetValue(edge.NodeB, out Node replacementB)
                    ? replacementB
                    : edge.NodeB;
                if (nodeA != null && nodeB != null)
                    edge.SetNodes(nodeA, nodeB);
            }
        }

        private static void RemoveDuplicateEdges(List<Edge> edges)
        {
            if (edges == null)
                return;

            HashSet<string> seen = new HashSet<string>();

            edges.RemoveAll(edge =>
            {
                if (edge == null || edge.NodeA == null || edge.NodeB == null)
                    return true;

                if (edge.NodeA == edge.NodeB)
                    return true;

                Vector2Int a = GetNodeKey(edge.NodeA);
                Vector2Int b = GetNodeKey(edge.NodeB);

                string keyA = $"{a.x},{a.y}";
                string keyB = $"{b.x},{b.y}";

                string edgeKey = string.CompareOrdinal(keyA, keyB) < 0
                    ? $"{keyA}|{keyB}"
                    : $"{keyB}|{keyA}";

                if (seen.Contains(edgeKey))
                    return true;

                seen.Add(edgeKey);
                return false;
            });
        }

        private static void CollapseShortJunctionNodes(
            Graph graph, HashSet<Edge> importedEdges, float maximumWorldDistance)
        {
            if (graph == null || importedEdges == null || importedEdges.Count == 0 || maximumWorldDistance <= 0f)
                return;

            int remainingCollapses = 10000;
            while (remainingCollapses-- > 0)
            {
                List<Node> allNodes = graph.MajorNodes.Concat(graph.MinorNodes)
                    .Where(node => node != null).ToList();
                List<Edge> allEdges = graph.MajorEdges.Concat(graph.MinorEdges)
                    .Where(edge => edge?.NodeA != null && edge.NodeB != null).ToList();
                Dictionary<Node, List<Edge>> adjacency = new Dictionary<Node, List<Edge>>();
                foreach (Node node in allNodes)
                {
                    if (!adjacency.ContainsKey(node))
                        adjacency.Add(node, new List<Edge>());
                }
                foreach (Edge edge in allEdges)
                {
                    if (!adjacency.TryGetValue(edge.NodeA, out List<Edge> edgesAtA))
                        adjacency[edge.NodeA] = edgesAtA = new List<Edge>();
                    if (!adjacency.TryGetValue(edge.NodeB, out List<Edge> edgesAtB))
                        adjacency[edge.NodeB] = edgesAtB = new List<Edge>();
                    edgesAtA.Add(edge);
                    edgesAtB.Add(edge);
                }

                Node nodeToCollapse = null;
                Edge junctionEdge = null;
                Edge continuationEdge = null;
                Node junction = null;
                Node continuation = null;
                foreach (Node node in allNodes)
                {
                    if (!adjacency.TryGetValue(node, out List<Edge> incident) || incident.Count != 2 ||
                        !importedEdges.Contains(incident[0]) || !importedEdges.Contains(incident[1]))
                        continue;

                    for (int i = 0; i < 2; i++)
                    {
                        Edge candidateJunctionEdge = incident[i];
                        Node candidateJunction = ReferenceEquals(candidateJunctionEdge.NodeA, node)
                            ? candidateJunctionEdge.NodeB
                            : candidateJunctionEdge.NodeA;
                        if (!adjacency.TryGetValue(candidateJunction, out List<Edge> junctionEdges) ||
                            junctionEdges.Count < 3)
                            continue;

                        float distance = Vector2.Distance(new Vector2(node.X, node.Y),
                            new Vector2(candidateJunction.X, candidateJunction.Y)) * 15f;
                        if (distance > maximumWorldDistance)
                            continue;

                        Edge candidateContinuationEdge = incident[1 - i];
                        Node candidateContinuation = ReferenceEquals(candidateContinuationEdge.NodeA, node)
                            ? candidateContinuationEdge.NodeB
                            : candidateContinuationEdge.NodeA;
                        if (ReferenceEquals(candidateJunction, candidateContinuation))
                            continue;
                        Vector2 junctionDirection = new Vector2(
                            candidateJunction.X - node.X, candidateJunction.Y - node.Y).normalized;
                        Vector2 continuationDirection = new Vector2(
                            candidateContinuation.X - node.X, candidateContinuation.Y - node.Y).normalized;
                        if (Vector2.Dot(junctionDirection, continuationDirection) > -0.985f)
                            continue;

                        nodeToCollapse = node;
                        junctionEdge = candidateJunctionEdge;
                        continuationEdge = candidateContinuationEdge;
                        junction = candidateJunction;
                        continuation = candidateContinuation;
                        break;
                    }
                    if (nodeToCollapse != null)
                        break;
                }

                if (nodeToCollapse == null)
                    break;

                bool major = graph.MajorEdges.Contains(junctionEdge) || graph.MajorEdges.Contains(continuationEdge);
                float width = Mathf.Max(junctionEdge.width, continuationEdge.width);
                float widthA = Mathf.Max(junctionEdge.widthA, continuationEdge.widthA);
                float widthB = Mathf.Max(junctionEdge.widthB, continuationEdge.widthB);
                graph.MajorEdges.Remove(junctionEdge);
                graph.MajorEdges.Remove(continuationEdge);
                graph.MinorEdges.Remove(junctionEdge);
                graph.MinorEdges.Remove(continuationEdge);
                importedEdges.Remove(junctionEdge);
                importedEdges.Remove(continuationEdge);
                graph.MajorNodes.Remove(nodeToCollapse);
                graph.MinorNodes.Remove(nodeToCollapse);

                if (!AreNodesConnected(graph, junction, continuation))
                {
                    Edge replacement = new Edge(junction, continuation)
                    {
                        width = width,
                        widthA = widthA,
                        widthB = widthB,
                        oneWay = junctionEdge.oneWay && continuationEdge.oneWay
                    };
                    if (major) graph.MajorEdges.Add(replacement);
                    else graph.MinorEdges.Add(replacement);
                    importedEdges.Add(replacement);
                }
            }

            foreach (Node node in graph.MajorNodes.Concat(graph.MinorNodes))
                node.Edges.Clear();
            foreach (Edge edge in graph.MajorEdges.Concat(graph.MinorEdges))
            {
                if (edge?.NodeA == null || edge.NodeB == null)
                    continue;
                edge.NodeA.Edges.Add(edge);
                edge.NodeB.Edges.Add(edge);
            }
        }

        private static List<OsmRoadData> MergeDividedHighways(
            List<OsmRoadData> roads,
            float mergeDistance,
            Dictionary<long, long> nodeIdRemap,
            Dictionary<long, Vector3> anchorPositions,
            OsmImportStats stats
        )
        {
            if (roads == null)
                return new List<OsmRoadData>();

            int count = roads.Count;
            int[] parent = new int[count];
            for (int i = 0; i < count; i++) parent[i] = i;

            int Find(int x)
            {
                while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; }
                return x;
            }
            void Union(int a, int b)
            {
                a = Find(a); b = Find(b);
                if (a != b) parent[a] = b;
            }

            // Union-find over all candidate pairs: mutually parallel, close, same
            // grade (layer/bridge/tunnel) and of comparable length. Corridors of
            // 3-4 parallel ways (carriageways, links, frontage roads) group whole.
            for (int i = 0; i < count; i++)
            {
                OsmRoadData roadA = roads[i];
                if (roadA == null || roadA.Points.Count < 2)
                    continue;

                for (int j = i + 1; j < count; j++)
                {
                    if (Find(i) == Find(j))
                        continue;

                    OsmRoadData roadB = roads[j];
                    if (roadB == null || roadB.Points.Count < 2)
                        continue;

                    // Never merge across grade separation or layers.
                    if (roadA.Layer != roadB.Layer ||
                        roadA.IsBridge != roadB.IsBridge ||
                        roadA.IsTunnel != roadB.IsTunnel)
                        continue;

                    float lengthA = GetRoadLength(roadA.Points);
                    float lengthB = GetRoadLength(roadB.Points);
                    if (lengthA < 1f || lengthB < 1f)
                        continue;
                    float lengthRatio = Mathf.Min(lengthA, lengthB) / Mathf.Max(lengthA, lengthB);
                    if (lengthRatio < 0.3f)
                        continue;

                    float score = ComputeMergeScore(roadA.Points, roadB.Points, mergeDistance,
                        out float avgDist);

                    if (score >= 0.50f && avgDist <= mergeDistance)
                        Union(i, j);
                }
            }

            Dictionary<int, List<int>> groups = new Dictionary<int, List<int>>();
            for (int i = 0; i < count; i++)
            {
                if (roads[i] == null || roads[i].Points.Count < 2)
                    continue;
                int root = Find(i);
                if (!groups.TryGetValue(root, out List<int> members))
                {
                    members = new List<int>();
                    groups[root] = members;
                }
                members.Add(i);
            }

            // Map each real node id to the roads referencing it, so junction
            // nodes connecting a corridor to the outside network can be found.
            Dictionary<long, List<int>> roadIndicesByNodeId = new Dictionary<long, List<int>>();
            for (int i = 0; i < count; i++)
            {
                if (roads[i] == null)
                    continue;
                foreach (long id in roads[i].NodeIds)
                {
                    if (id <= 0)
                        continue;
                    if (!roadIndicesByNodeId.TryGetValue(id, out List<int> list))
                    {
                        list = new List<int>();
                        roadIndicesByNodeId[id] = list;
                    }
                    if (list.Count == 0 || list[list.Count - 1] != i)
                        list.Add(i);
                }
            }

            long nextAnchorId = -1;
            List<OsmRoadData> mergedRoads = new List<OsmRoadData>();

            foreach (List<int> members in groups.Values)
            {
                if (members.Count == 1)
                {
                    mergedRoads.Add(roads[members[0]]);
                    continue;
                }

                HashSet<int> memberSet = new HashSet<int>(members);
                List<OsmRoadData> memberRoads = members.Select(idx => roads[idx]).ToList();
                OsmRoadData centerline = MergeCorridorCenterline(
                    memberRoads, mergeDistance, memberSet, roadIndicesByNodeId,
                    nodeIdRemap, anchorPositions, ref nextAnchorId, stats);

                if (centerline != null && centerline.Points.Count >= 2)
                {
                    mergedRoads.Add(centerline);
                    if (stats != null)
                    {
                        stats.CorridorsMerged++;
                        stats.CorridorWaysConsumed += memberRoads.Count;
                    }
                }
                else
                {
                    mergedRoads.AddRange(memberRoads);
                }
            }

            // Cross streets referencing consumed carriageway nodes are moved to
            // the junction anchor positions so connectivity stays deliberate.
            foreach (OsmRoadData road in mergedRoads)
            {
                for (int i = 0; i < road.Points.Count; i++)
                {
                    long id = i < road.NodeIds.Count ? road.NodeIds[i] : 0;
                    if (id > 0 && nodeIdRemap.TryGetValue(id, out long anchorId) &&
                        anchorPositions.TryGetValue(anchorId, out Vector3 anchorPos))
                    {
                        road.Points[i] = anchorPos;
                    }
                }
            }

            return mergedRoads;
        }

        private static OsmRoadData MergeCorridorCenterline(
            List<OsmRoadData> members,
            float mergeDistance,
            HashSet<int> memberRoadIndices,
            Dictionary<long, List<int>> roadIndicesByNodeId,
            Dictionary<long, long> nodeIdRemap,
            Dictionary<long, Vector3> anchorPositions,
            ref long nextAnchorId,
            OsmImportStats stats)
        {
            members = members.Where(m => m != null && m.Points.Count >= 2).ToList();
            if (members.Count == 0)
                return null;
            if (members.Count == 1)
                return members[0];

            OsmRoadData reference = members.OrderByDescending(m => GetRoadLength(m.Points)).First();
            List<OsmRoadData> others = members.Where(m => !ReferenceEquals(m, reference)).ToList();

            float refLength = GetRoadLength(reference.Points);
            int sampleCount = Mathf.Max(12, Mathf.CeilToInt(refLength / 2f));
            float maxOffset = mergeDistance * 1.5f;

            List<float> xs = new List<float>(members.Count);
            List<float> ys = new List<float>(members.Count);
            List<float> zs = new List<float>(members.Count);

            OsmRoadData centerline = new OsmRoadData
            {
                WayId = 0,
                Highway = reference.Highway,
                Name = reference.Name,
                Junction = reference.Junction,
                IsOneWay = false,
                IsBridge = reference.IsBridge,
                IsTunnel = reference.IsTunnel,
                Layer = reference.Layer
            };

            for (int i = 0; i < sampleCount; i++)
            {
                float t = sampleCount == 1 ? 0f : (float)i / (sampleCount - 1);
                Vector3 p = GetPointAlongRoad(reference.Points, t);

                xs.Clear(); ys.Clear(); zs.Clear();
                xs.Add(p.x); ys.Add(p.y); zs.Add(p.z);

                foreach (OsmRoadData other in others)
                {
                    Vector3 q = GetClosestPointOnRoad(p, other.Points);
                    if (FlatDistance(p, q) <= maxOffset)
                    {
                        xs.Add(q.x);
                        ys.Add(q.y);
                        zs.Add(q.z);
                    }
                }

                // All centerline shape points are synthetic: NodeId 0.
                centerline.Points.Add(new Vector3(Median(xs), Median(ys), Median(zs)));
                centerline.NodeIds.Add(0);
            }

            // Junction anchoring: member nodes that are also referenced by roads
            // OUTSIDE this corridor are real intersections. Each cluster of such
            // nodes along the corridor becomes one anchor point on the centerline
            // with a unique synthetic ID, and the original node IDs are remapped
            // to it, so external roads reconnect deliberately — never by proximity.
            List<(long nodeId, Vector3 pos)> externalJunctions =
                new List<(long, Vector3)>();

            foreach (OsmRoadData member in members)
            {
                for (int i = 0; i < member.Points.Count; i++)
                {
                    long id = i < member.NodeIds.Count ? member.NodeIds[i] : 0;
                    if (id <= 0 || nodeIdRemap.ContainsKey(id))
                        continue;
                    if (!roadIndicesByNodeId.TryGetValue(id, out List<int> referencing))
                        continue;

                    bool referencedExternally = false;
                    foreach (int roadIndex in referencing)
                    {
                        if (!memberRoadIndices.Contains(roadIndex))
                        {
                            referencedExternally = true;
                            break;
                        }
                    }

                    if (referencedExternally)
                        externalJunctions.Add((id, member.Points[i]));
                }
            }

            if (externalJunctions.Count > 0)
            {
                // Deduplicate by node id (a node can appear in several members).
                Dictionary<long, Vector3> uniqueJunctions = new Dictionary<long, Vector3>();
                foreach ((long nodeId, Vector3 pos) in externalJunctions)
                {
                    if (!uniqueJunctions.ContainsKey(nodeId))
                        uniqueJunctions[nodeId] = pos;
                }

                // Project onto the centerline and sort along its arc length.
                List<(long nodeId, float arcPos, Vector3 projected)> projected =
                    new List<(long, float, Vector3)>();
                foreach (KeyValuePair<long, Vector3> kvp in uniqueJunctions)
                {
                    Vector3 q = GetClosestPointOnRoad(kvp.Value, centerline.Points);
                    float arc = GetArcLengthAtPoint(centerline.Points, q);
                    projected.Add((kvp.Key, arc, q));
                }
                projected.Sort((a, b) => a.arcPos.CompareTo(b.arcPos));

                // Cluster consecutive projections along the arc.
                // Multiple carriageways can contribute slightly different OSM
                // junction positions. Keep one graph anchor for that junction,
                // rather than creating a chain of short anchor-to-anchor edges.
                float clusterGap = Mathf.Max(mergeDistance, 25f);
                List<List<(long nodeId, float arcPos, Vector3 projected)>> clusters =
                    new List<List<(long, float, Vector3)>>();
                List<(long nodeId, float arcPos, Vector3 projected)> currentCluster = null;
                float lastArc = float.MinValue;

                foreach ((long nodeId, float arcPos, Vector3 proj) in projected)
                {
                    if (currentCluster == null || arcPos - lastArc > clusterGap)
                    {
                        currentCluster = new List<(long, float, Vector3)>();
                        clusters.Add(currentCluster);
                    }
                    currentCluster.Add((nodeId, arcPos, proj));
                    lastArc = arcPos;
                }

                // Create one anchor per cluster, inserted into the centerline.
                foreach (List<(long nodeId, float arcPos, Vector3 projected)> cluster in clusters)
                {
                    float meanArc = 0f;
                    foreach ((_, float arcPos, _) in cluster)
                        meanArc += arcPos;
                    meanArc /= cluster.Count;

                    float centerlineLength = GetRoadLength(centerline.Points);
                    float t = centerlineLength > 0.001f ? meanArc / centerlineLength : 0f;
                    Vector3 anchorPos = GetPointAlongRoad(centerline.Points, t);

                    long anchorId = nextAnchorId--;
                    anchorPositions[anchorId] = anchorPos;
                    foreach ((long nodeId, _, _) in cluster)
                        nodeIdRemap[nodeId] = anchorId;

                    InsertPointIntoRoad(centerline, anchorPos, anchorId, 1f);
                    if (stats != null) stats.JunctionAnchorsCreated++;
                }
            }

            if (centerline.Points.Count >= 2)
                SimplifySingleRoadProtected(centerline, 5f, null);

            return centerline;
        }

        private static float GetArcLengthAtPoint(List<Vector3> road, Vector3 point)
        {
            if (road == null || road.Count < 2)
                return 0f;

            float bestDist = float.MaxValue;
            float bestArc = 0f;
            float arc = 0f;

            for (int i = 1; i < road.Count; i++)
            {
                Vector3 a = road[i - 1];
                Vector3 b = road[i];
                float segLen = FlatDistance(a, b);

                Vector3 q = GetClosestPointOnSegmentFlat(point, a, b);
                float d = FlatDistance(point, q);
                if (d < bestDist)
                {
                    bestDist = d;
                    float segT = segLen > 0.001f ? FlatDistance(a, q) / segLen : 0f;
                    bestArc = arc + segLen * Mathf.Clamp01(segT);
                }
                arc += segLen;
            }

            return bestArc;
        }

        private static void InsertPointIntoRoad(OsmRoadData road, Vector3 point, long nodeId,
            float endpointSnapDistance)
        {
            if (road.Points.Count < 2)
                return;

            // Snap to an existing endpoint when close enough instead of inserting.
            if (FlatDistance(point, road.Points[0]) <= endpointSnapDistance)
            {
                road.Points[0] = point;
                road.NodeIds[0] = nodeId;
                return;
            }
            int last = road.Points.Count - 1;
            if (FlatDistance(point, road.Points[last]) <= endpointSnapDistance)
            {
                road.Points[last] = point;
                road.NodeIds[last] = nodeId;
                return;
            }

            float bestDist = float.MaxValue;
            int bestSeg = -1;
            for (int s = 1; s < road.Points.Count; s++)
            {
                Vector3 q = GetClosestPointOnSegmentFlat(point, road.Points[s - 1], road.Points[s]);
                float d = FlatDistance(point, q);
                if (d < bestDist)
                {
                    bestDist = d;
                    bestSeg = s;
                }
            }

            if (bestSeg < 0)
                return;

            if (FlatDistance(point, road.Points[bestSeg - 1]) <= endpointSnapDistance)
            {
                road.Points[bestSeg - 1] = point;
                road.NodeIds[bestSeg - 1] = nodeId;
                return;
            }
            if (FlatDistance(point, road.Points[bestSeg]) <= endpointSnapDistance)
            {
                road.Points[bestSeg] = point;
                road.NodeIds[bestSeg] = nodeId;
                return;
            }

            road.Points.Insert(bestSeg, point);
            road.NodeIds.Insert(bestSeg, nodeId);
        }

        private static float Median(List<float> values)
        {
            values.Sort();
            int mid = values.Count / 2;
            return values.Count % 2 == 1
                ? values[mid]
                : (values[mid - 1] + values[mid]) * 0.5f;
        }

        private static Dictionary<long, int> ComputeNodeReferenceCounts(List<OsmRoadData> roads)
        {
            Dictionary<long, int> counts = new Dictionary<long, int>();
            if (roads == null)
                return counts;

            foreach (OsmRoadData road in roads)
            {
                if (road == null)
                    continue;

                // Count each way once per node id, even if the id appears twice
                // in the same way (closed roundabouts, for example).
                HashSet<long> seenInRoad = new HashSet<long>();
                foreach (long id in road.NodeIds)
                {
                    if (id <= 0 || !seenInRoad.Add(id))
                        continue;
                    counts[id] = counts.TryGetValue(id, out int c) ? c + 1 : 1;
                }
            }

            return counts;
        }

        private static float ComputeMergeScore(
            List<Vector3> roadA, List<Vector3> roadB, float mergeDistance,
            out float averageDistance)
        {
            averageDistance = float.MaxValue;
            if (roadA == null || roadA.Count < 2 || roadB == null || roadB.Count < 2)
                return 0f;

            float scoreAtoB = SampleMergeScore(roadA, roadB, mergeDistance,
                out float distAtoB);
            float scoreBtoA = SampleMergeScore(roadB, roadA, mergeDistance,
                out float distBtoA);

            averageDistance = Mathf.Max(distAtoB, distBtoA);
            return Mathf.Min(scoreAtoB, scoreBtoA);
        }

        private static float SampleMergeScore(
            List<Vector3> samples, List<Vector3> targets, float mergeDistance,
            out float averageDistance)
        {
            float roadLength = GetRoadLength(samples);
            if (roadLength < 1f)
            {
                averageDistance = float.MaxValue;
                return 0f;
            }

            int sampleCount = Mathf.Max(12, Mathf.CeilToInt(roadLength / 2f));
            float totalDistance = 0f;
            int closeCount = 0;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = sampleCount == 1 ? 0f : (float)i / (sampleCount - 1);
                Vector3 point = GetPointAlongRoad(samples, t);
                Vector3 closest = GetClosestPointOnRoad(point, targets);
                float dist = FlatDistance(point, closest);

                totalDistance += dist;
                if (dist <= mergeDistance)
                    closeCount++;
            }

            averageDistance = totalDistance / sampleCount;
            return (float)closeCount / sampleCount;
        }

        private static Vector3 GetPointAlongRoad(
            List<Vector3> road,
            float t
        )
        {
            if (road == null || road.Count == 0)
                return Vector3.zero;

            if (road.Count == 1)
                return road[0];

            t = Mathf.Clamp01(t);

            float totalLength = GetRoadLength(road);

            if (totalLength <= 0.001f)
                return road[0];

            float targetDistance = totalLength * t;
            float traveled = 0f;

            for (int i = 1; i < road.Count; i++)
            {
                Vector3 previous = road[i - 1];
                Vector3 current = road[i];

                float segmentLength = FlatDistance(previous, current);

                if (segmentLength <= 0.001f)
                    continue;

                if (traveled + segmentLength >= targetDistance)
                {
                    float segmentT = (targetDistance - traveled) / segmentLength;
                    return Vector3.Lerp(previous, current, segmentT);
                }

                traveled += segmentLength;
            }

            return road[road.Count - 1];
        }

        private static float GetRoadLength(List<Vector3> road)
        {
            if (road == null || road.Count < 2)
                return 0f;

            float length = 0f;

            for (int i = 1; i < road.Count; i++)
            {
                length += FlatDistance(road[i - 1], road[i]);
            }

            return length;
        }

        private static Vector3 GetClosestPointOnRoad(
            Vector3 point,
            List<Vector3> road
        )
        {
            if (road == null || road.Count == 0)
                return point;

            if (road.Count == 1)
                return road[0];

            Vector3 closestPoint = road[0];
            float closestDistanceSqr = float.MaxValue;

            for (int i = 1; i < road.Count; i++)
            {
                Vector3 a = road[i - 1];
                Vector3 b = road[i];

                Vector3 candidate = GetClosestPointOnSegmentFlat(point, a, b);

                float dx = point.x - candidate.x;
                float dz = point.z - candidate.z;
                float distanceSqr = dx * dx + dz * dz;

                if (distanceSqr < closestDistanceSqr)
                {
                    closestDistanceSqr = distanceSqr;
                    closestPoint = candidate;
                }
            }

            return closestPoint;
        }

        private static Vector3 GetClosestPointOnSegmentFlat(
            Vector3 point,
            Vector3 a,
            Vector3 b
        )
        {
            Vector2 p = new Vector2(point.x, point.z);
            Vector2 a2 = new Vector2(a.x, a.z);
            Vector2 b2 = new Vector2(b.x, b.z);

            Vector2 ab = b2 - a2;
            float abLengthSqr = ab.sqrMagnitude;

            if (abLengthSqr <= 0.0001f)
                return a;

            float t = Vector2.Dot(p - a2, ab) / abLengthSqr;
            t = Mathf.Clamp01(t);

            Vector2 closest = a2 + ab * t;

            return new Vector3(
                closest.x,
                Mathf.Lerp(a.y, b.y, t),
                closest.y
            );
        }

        private static void SimplifyOsmRoads(
            List<OsmRoadData> roads,
            float minimumPointSpacing,
            float maxSegmentLength,
            Dictionary<long, int> referenceCounts,
            OsmImportStats stats
        )
        {
            if (roads == null)
                return;

            for (int r = roads.Count - 1; r >= 0; r--)
            {
                OsmRoadData road = roads[r];
                if (road == null || road.Points.Count < 2)
                {
                    roads.RemoveAt(r);
                    continue;
                }

                DouglasPeuckerProtected(road, minimumPointSpacing * 0.5f, referenceCounts);

                SimplifySingleRoadProtected(road, minimumPointSpacing, referenceCounts);

                SubdivideLongSegmentsStructured(road, maxSegmentLength, stats);

                if (road.Points.Count < 2)
                    roads.RemoveAt(r);
            }

            if (stats != null)
            {
                foreach (OsmRoadData road in roads)
                    stats.PointsAfterSimplify += road.Points.Count;
            }
        }

        private static bool IsProtectedPoint(OsmRoadData road, int index,
            Dictionary<long, int> referenceCounts)
        {
            if (index <= 0 || index >= road.Points.Count - 1)
                return true;

            long id = index < road.NodeIds.Count ? road.NodeIds[index] : 0;
            if (id == 0)
                return false;

            // Synthetic junction anchors are always protected.
            if (id < 0)
                return true;

            return referenceCounts != null &&
                referenceCounts.TryGetValue(id, out int refs) && refs >= 2;
        }

        private static void DouglasPeuckerProtected(
            OsmRoadData road, float tolerance, Dictionary<long, int> referenceCounts)
        {
            List<Vector3> points = road.Points;
            if (points.Count <= 2 || tolerance <= 0f)
                return;

            bool[] keep = new bool[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                if (IsProtectedPoint(road, i, referenceCounts))
                    keep[i] = true;
            }
            keep[0] = true;
            keep[points.Count - 1] = true;

            DouglasPeuckerRecurse(points, 0, points.Count - 1, tolerance, keep);

            for (int i = points.Count - 1; i >= 0; i--)
            {
                if (!keep[i])
                {
                    points.RemoveAt(i);
                    road.NodeIds.RemoveAt(i);
                }
            }
        }

        private static void DouglasPeuckerRecurse(
            List<Vector3> road, int start, int end, float tolerance, bool[] keep)
        {
            if (end - start < 2)
                return;

            float maxDist = 0f;
            int maxIndex = start;

            Vector3 lineStart = road[start];
            Vector3 lineEnd = road[end];

            for (int i = start + 1; i < end; i++)
            {
                if (keep[i])
                    continue;

                float dist = PerpendicularDistanceFlat(road[i], lineStart, lineEnd);
                if (dist > maxDist)
                {
                    maxDist = dist;
                    maxIndex = i;
                }
            }

            if (maxDist > tolerance)
            {
                keep[maxIndex] = true;
                DouglasPeuckerRecurse(road, start, maxIndex, tolerance, keep);
                DouglasPeuckerRecurse(road, maxIndex, end, tolerance, keep);
            }
        }

        private static float PerpendicularDistanceFlat(Vector3 point, Vector3 lineA, Vector3 lineB)
        {
            float dx = lineB.x - lineA.x;
            float dz = lineB.z - lineA.z;
            float lengthSqr = dx * dx + dz * dz;

            if (lengthSqr < 0.0001f)
                return FlatDistance(point, lineA);

            float t = ((point.x - lineA.x) * dx + (point.z - lineA.z) * dz) / lengthSqr;
            t = Mathf.Clamp01(t);

            float closestX = lineA.x + dx * t;
            float closestZ = lineA.z + dz * t;

            float ex = point.x - closestX;
            float ez = point.z - closestZ;
            return Mathf.Sqrt(ex * ex + ez * ez);
        }

        private static void SimplifySingleRoadProtected(
            OsmRoadData road,
            float minimumPointSpacing,
            Dictionary<long, int> referenceCounts
        )
        {
            if (road == null || road.Points.Count < 2)
                return;

            List<Vector3> points = road.Points;
            List<long> ids = road.NodeIds;

            for (int i = points.Count - 2; i >= 1; i--)
            {
                if (IsProtectedPoint(road, i, referenceCounts))
                    continue;

                float distanceFromPreviousKept = FlatDistance(points[i - 1], points[i]);

                if (distanceFromPreviousKept < minimumPointSpacing)
                {
                    points.RemoveAt(i);
                    ids.RemoveAt(i);
                }
            }
        }

        private static void SubdivideLongSegmentsStructured(
            OsmRoadData road,
            float maxSegmentLength,
            OsmImportStats stats
        )
        {
            if (road == null || road.Points.Count < 2)
                return;

            for (int i = road.Points.Count - 1; i >= 1; i--)
            {
                Vector3 previous = road.Points[i - 1];
                Vector3 current = road.Points[i];

                float distance = FlatDistance(previous, current);

                if (distance > maxSegmentLength)
                {
                    int extraPointCount = Mathf.FloorToInt(distance / maxSegmentLength);

                    for (int p = extraPointCount; p >= 1; p--)
                    {
                        float t = (float)p / (extraPointCount + 1);
                        Vector3 inserted = Vector3.Lerp(previous, current, t);
                        // Interpolated points are synthetic: no real OSM node id.
                        road.Points.Insert(i, inserted);
                        road.NodeIds.Insert(i, 0);
                        if (stats != null) stats.SyntheticPointsCreated++;
                    }
                }
            }
        }

        private class SpatialGrid
        {
            private readonly float cellSize;
            private readonly Dictionary<Vector2Int, List<int>> cells = new Dictionary<Vector2Int, List<int>>();

            public SpatialGrid(float cellSize)
            {
                this.cellSize = Mathf.Max(0.001f, cellSize);
            }

            private Vector2Int CellFor(Vector3 p)
            {
                return new Vector2Int(
                    Mathf.FloorToInt(p.x / cellSize),
                    Mathf.FloorToInt(p.z / cellSize));
            }

            public void Add(int index, Vector3 min, Vector3 max)
            {
                int x0 = Mathf.FloorToInt(min.x / cellSize);
                int x1 = Mathf.FloorToInt(max.x / cellSize);
                int z0 = Mathf.FloorToInt(min.z / cellSize);
                int z1 = Mathf.FloorToInt(max.z / cellSize);

                for (int x = x0; x <= x1; x++)
                {
                    for (int z = z0; z <= z1; z++)
                    {
                        Vector2Int key = new Vector2Int(x, z);
                        if (!cells.TryGetValue(key, out List<int> list))
                        {
                            list = new List<int>();
                            cells[key] = list;
                        }
                        list.Add(index);
                    }
                }
            }

            public IEnumerable<int> QueryNearby(Vector3 p)
            {
                Vector2Int c = CellFor(p);
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        Vector2Int key = new Vector2Int(c.x + dx, c.y + dz);
                        if (cells.TryGetValue(key, out List<int> list))
                        {
                            foreach (int i in list)
                                yield return i;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Conservative fallback repair for malformed or clipped data. Disabled by
        /// default (snap distance 0). Only synthetic endpoints (NodeId 0, produced
        /// by bounds clipping or subdivision) may be moved. A compact same-grade
        /// cluster of three or more real endpoints is also treated as a malformed
        /// junction, while pairs of real endpoints remain separate. Clustering is
        /// complete-linkage: a candidate must be within the snap distance of every
        /// existing cluster member, so cluster diameter can never exceed the snap
        /// distance (no transitive chaining). Members are snapped to an existing
        /// endpoint anchor, never to a computed centroid. Grade separation
        /// (layer/bridge/tunnel) must match across a cluster.
        /// </summary>
        internal static void RepairRoadEndpoints(
            List<OsmRoadData> roads, float snapDistance, OsmImportStats stats)
        {
            if (roads == null || roads.Count == 0 || snapDistance <= 0f)
                return;

            List<int> endRoad = new List<int>();
            List<int> endIndex = new List<int>();
            List<Vector3> endPos = new List<Vector3>();
            List<long> endNodeId = new List<long>();

            for (int r = 0; r < roads.Count; r++)
            {
                OsmRoadData road = roads[r];
                if (road == null || road.Points.Count < 2)
                    continue;
                endRoad.Add(r); endIndex.Add(0); endPos.Add(road.Points[0]);
                endNodeId.Add(road.NodeIds.Count > 0 ? road.NodeIds[0] : 0);
                int last = road.Points.Count - 1;
                endRoad.Add(r); endIndex.Add(1); endPos.Add(road.Points[last]);
                endNodeId.Add(road.NodeIds.Count > last ? road.NodeIds[last] : 0);
            }

            int n = endPos.Count;
            int[] assignment = new int[n];
            for (int i = 0; i < n; i++) assignment[i] = -1;

            List<List<int>> clusters = new List<List<int>>();
            SpatialGrid endpointGrid = new SpatialGrid(snapDistance);

            for (int i = 0; i < n; i++)
            {
                int bestCluster = -1;
                float bestDist = float.MaxValue;

                foreach (int j in endpointGrid.QueryNearby(endPos[i]))
                {
                    int c = assignment[j];
                    if (c < 0)
                        continue;

                    bool gradeCompatible =
                        roads[endRoad[i]].Layer == roads[endRoad[j]].Layer &&
                        roads[endRoad[i]].IsBridge == roads[endRoad[j]].IsBridge &&
                        roads[endRoad[i]].IsTunnel == roads[endRoad[j]].IsTunnel;
                    if (!gradeCompatible)
                        continue;

                    // A compact loop or short connector may expose both of its
                    // endpoints within the repair radius. Never place both into
                    // one junction cluster: snapping them to one anchor would
                    // erase that road and leave a missing mesh.
                    if (clusters[c].Any(member => endRoad[member] == endRoad[i]))
                        continue;

                    // Complete linkage: must be close to EVERY cluster member.
                    bool allClose = true;
                    float farthest = 0f;
                    foreach (int member in clusters[c])
                    {
                        float d = FlatDistance(endPos[i], endPos[member]);
                        if (d > snapDistance)
                        {
                            allClose = false;
                            break;
                        }
                        if (d > farthest)
                            farthest = d;
                    }

                    if (allClose && farthest < bestDist)
                    {
                        bestDist = farthest;
                        bestCluster = c;
                    }
                }

                if (bestCluster >= 0)
                {
                    clusters[bestCluster].Add(i);
                    assignment[i] = bestCluster;
                }
                else
                {
                    assignment[i] = clusters.Count;
                    clusters.Add(new List<int> { i });
                }

                endpointGrid.Add(i, endPos[i], endPos[i]);
            }

            foreach (List<int> cluster in clusters)
            {
                if (cluster.Count < 2)
                    continue;

                // Real endpoint pairs are commonly divided carriageways or closely
                // parallel streets. Three or more endpoints at one location are a
                // junction cluster that must be connected for Urban Architect to
                // build a single intersection.
                int syntheticCount = 0;
                foreach (int i in cluster)
                {
                    if (endNodeId[i] <= 0)
                        syntheticCount++;
                }

                bool realJunctionCluster = syntheticCount == 0 && cluster.Count >= 3;
                if (syntheticCount == 0 && !realJunctionCluster)
                {
                    if (stats != null) stats.FallbackSnapsRejected += cluster.Count - 1;
                    continue;
                }

                // Anchor to an existing endpoint: prefer a real-identity endpoint,
                // otherwise the endpoint closest to the others. No centroid moves.
                int anchor = -1;
                foreach (int i in cluster)
                {
                    if (endNodeId[i] > 0 && !realJunctionCluster)
                    {
                        anchor = i;
                        break;
                    }
                }
                if (anchor < 0)
                {
                    float bestSpread = float.MaxValue;
                    foreach (int i in cluster)
                    {
                        float spread = 0f;
                        foreach (int j in cluster)
                        {
                            if (i != j)
                                spread += FlatDistance(endPos[i], endPos[j]);
                        }
                        if (spread < bestSpread)
                        {
                            bestSpread = spread;
                            anchor = i;
                        }
                    }
                }

                Vector3 anchorPos = endPos[anchor];
                long anchorNodeId = endNodeId[anchor];
                foreach (int i in cluster)
                {
                    if (i == anchor)
                        continue;
                    if (endNodeId[i] > 0 && !realJunctionCluster)
                    {
                        // Never move an endpoint that has a real OSM identity.
                        if (stats != null) stats.FallbackSnapsRejected++;
                        continue;
                    }

                    OsmRoadData road = roads[endRoad[i]];
                    int pointIndex = endIndex[i] == 0 ? 0 : road.Points.Count - 1;
                    road.Points[pointIndex] = anchorPos;
                    if (realJunctionCluster)
                        road.NodeIds[pointIndex] = anchorNodeId;
                    if (stats != null) stats.FallbackSnapsPerformed++;
                }
            }
        }

        internal static void RemovePlanarDegenerateRoads(List<OsmRoadData> roads, OsmImportStats stats)
        {
            if (roads == null)
                return;

            for (int i = roads.Count - 1; i >= 0; i--)
            {
                OsmRoadData road = roads[i];
                if (road == null || road.Points.Count < 2)
                {
                    roads.RemoveAt(i);
                    continue;
                }

                Vector3 first = road.Points[0];
                bool hasPlanarSpan = road.Points.Any(point =>
                {
                    float dx = point.x - first.x;
                    float dz = point.z - first.z;
                    return dx * dx + dz * dz > 0.0001f;
                });
                if (!hasPlanarSpan)
                {
                    roads.RemoveAt(i);
                    if (stats != null) stats.ZeroLengthEdgesSkipped++;
                }
            }
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;

            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}

#endif
