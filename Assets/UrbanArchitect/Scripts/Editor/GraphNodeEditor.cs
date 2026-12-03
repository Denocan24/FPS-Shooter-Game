using UnityEditor;
using UnityEngine;
using System.Collections.Generic;
using GraphModel;
using RickysSoftware;
using System.Linq;
using System.Runtime.CompilerServices;
using Szuszi;

/// <summary>
/// GraphNodeEditor - Enhanced to properly integrate manual node placement with automatic generation
/// 
/// KEY CHANGES FOR INTEGRATION:
/// 1. Added ForceRoadMeshUpdate() to ensure road meshes update after manual node changes
/// 2. Added MarkNodesAsManual() to flag manually placed nodes so they persist during auto-generation
/// 3. Enhanced CreateNodeAtPosition() to trigger immediate mesh updates
/// 4. Added UpdateRoadMeshesImmediate() for immediate visual feedback
/// 
/// USAGE:
/// - Ctrl+Click to create nodes and connect them
/// - Delete/Backspace to remove selected node
/// - C to toggle node type between major/minor
/// - Manual nodes are preserved when "Build Roads" is clicked
/// </summary>
namespace RickysSoftware
{

    [InitializeOnLoad]
    public static class GraphNodeEditor
    {
        sealed class NodeReferenceComparer : IEqualityComparer<Node>
        {
            public bool Equals(Node x, Node y) => ReferenceEquals(x, y);
            public int GetHashCode(Node obj) => RuntimeHelpers.GetHashCode(obj);
        }

        static readonly NodeReferenceComparer nodeReferenceComparer = new();
        static bool roadRefreshScheduled;
        static int sceneControlId;
        // Configuration
        const float NODE_SCREEN_RADIUS = 50f;
        const float NODE_SCREEN_RADIUS_SQR = NODE_SCREEN_RADIUS * NODE_SCREEN_RADIUS;
        const float HANDLE_SCALE = 0.15f;
        const float MAJOR_EDGE_THICKNESS = 5f;
        const float MINOR_EDGE_THICKNESS = 3f;

        // State
        static Graph graph;
        static Node selected;
        static Node lastCreatedNode;
        static Node movingNode;
        static bool moveUndoRecorded;
        static bool moveRefreshScheduled;
        static UrbanArchitectGenerator cachedGenerator;
        static CityGenerator cachedCityGenerator;
        static Terrain cachedTerrain;
        static bool needsRepaint = false;
        static readonly Dictionary<Node, Vector3> nodeWorldPosCache = new();
        static float lastCacheTime = 0f;
        const float CACHE_REFRESH_INTERVAL = 0.5f;

        // *** NEW: Track manually placed nodes to preserve them during auto-generation ***
        private static readonly HashSet<Node> manuallyPlacedNodes = new();
        static readonly Dictionary<Edge, UrbanCurve> editorCurveCache = new();
        static bool curvesDirty = true;
        const float CURVE_END_STRAIGHT_RATIO = 0.3f;
        const int EDITOR_CURVE_SEGMENTS = 20;

        static bool IsFinite(float f)
        {
            return !(float.IsNaN(f) || float.IsInfinity(f));
        }

        static bool IsFinite(Vector3 v)
        {
            return IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);
        }

        static bool IsValidNode(Node n)
        {
            return n != null;
        }

        static bool IsValidEdge(Edge e)
        {
            return e != null && IsValidNode(e.NodeA) && IsValidNode(e.NodeB) && e.NodeA != e.NodeB;
        }

        static UrbanCurve GetEditorCurve(Edge e)
        {
            if (!IsValidEdge(e)) return null;

            if (curvesDirty)
            {
                editorCurveCache.Clear();
                curvesDirty = false;
            }

            if (editorCurveCache.TryGetValue(e, out var c)) return c;

            c = UrbanCurveBuilder.BuildForEdge(e, NodeToWorld, EDITOR_CURVE_SEGMENTS);
            editorCurveCache[e] = c;
            return c;
        }

        static Vector3 ProjectToTerrain(Vector3 p)
        {
            if (!IsFinite(p))
                return p;

            if (cachedTerrain == null) cachedTerrain = Terrain.activeTerrain;
            if (cachedTerrain != null && cachedTerrain.terrainData != null)
            {
                float sampled = cachedTerrain.SampleHeight(p);
                if (IsFinite(sampled))
                    p.y = sampled + 0.3f;
            }
            return p;
        }

        static void DrawTrimmedCurve(UrbanCurve curve, Vector3 posA, Vector3 posB, float thickness)
        {
            if (curve == null) return;
            if (!IsFinite(posA) || !IsFinite(posB)) return;
            if (thickness <= 0f || float.IsNaN(thickness) || float.IsInfinity(thickness)) return;

            float t0 = CURVE_END_STRAIGHT_RATIO;
            float t1 = 1f - t0;

            Vector3 cStart = ProjectToTerrain(curve.Evaluate(t0));
            Vector3 cEnd = ProjectToTerrain(curve.Evaluate(t1));

            if (IsFinite(cStart))
                Handles.DrawAAPolyLine(thickness, posA, cStart);

            var mid = curve.GetPolylineTrimmed(t0, t1);
            if (mid != null && mid.Count > 0)
            {
                for (int i = 1; i < mid.Count; i++)
                {
                    Vector3 a = ProjectToTerrain(mid[i - 1]);
                    Vector3 b = ProjectToTerrain(mid[i]);
                    if (IsFinite(a) && IsFinite(b))
                        Handles.DrawAAPolyLine(thickness, a, b);
                }
            }

            if (IsFinite(cEnd))
                Handles.DrawAAPolyLine(thickness, cEnd, posB);
        }

        // Static constructor - registers the callback
        static GraphNodeEditor()
        {
            SceneView.duringSceneGui += OnSceneGUI;
            EditorApplication.playModeStateChanged += _ => Deselect();
            Selection.selectionChanged += OnSelectionChanged;
            Undo.undoRedoPerformed += RestoreGraphAfterUndoRedo;
            UpdateGraphRef();
            Tools.hidden = ShouldShowEditor();
            AssemblyReloadEvents.beforeAssemblyReload += RestoreUnityTools;
            EditorApplication.quitting += RestoreUnityTools;
        }

        static void RestoreUnityTools()
        {
            Tools.hidden = false;
        }

        static void RecordGraphUndo(string action)
        {
            graph.CaptureUndoSnapshot();
            Undo.RecordObject(graph, action);
        }

        static void SaveGraphUndoSnapshot()
        {
            graph.CaptureUndoSnapshot();
            EditorUtility.SetDirty(graph);
        }

        static void RestoreGraphAfterUndoRedo()
        {
            if (graph == null)
                UpdateGraphRef();
            if (graph == null) return;

            graph.RestoreUndoSnapshot();
            graph.SaveGraph(graph);
            InvalidateCache();
            SceneView.RepaintAll();

            if (!roadRefreshScheduled)
            {
                roadRefreshScheduled = true;
                EditorApplication.delayCall += RefreshRoadsAfterUndoRedo;
            }
        }

        static void RefreshRoadsAfterUndoRedo()
        {
            roadRefreshScheduled = false;
            if (cachedGenerator == null)
                UpdateGraphRef();
            if (cachedGenerator != null)
                cachedGenerator.RefreshRoads(false, true);
        }

        public static void BeginGraphUndo(string action)
        {
            if (!EnsureGraph()) return;
            RecordGraphUndo(action);
        }

        public static void CommitGraphUndo()
        {
            if (graph == null) return;
            SaveGraphUndoSnapshot();
        }

        public static void CleanUpDuplicateNodes()
        {
            if (graph == null) return;
            RecordGraphUndo("Clean Up Duplicate Nodes");
            var allNodes = graph.MajorNodes.Concat(graph.MinorNodes).ToList();
            Dictionary<Node, Node> duplicateToCanonical = new(nodeReferenceComparer);
            foreach (var group in allNodes.Where(n => n != null).GroupBy(n => new
            {
                X = Mathf.RoundToInt(n.X * 1000f),
                Y = Mathf.RoundToInt(n.Y * 1000f)
            }))
            {
                Node canonical = group.First();
                foreach (Node duplicate in group.Skip(1))
                    duplicateToCanonical[duplicate] = canonical;
            }

            List<Edge> allEdges = graph.MajorEdges.Concat(graph.MinorEdges).ToList();
            foreach (Edge edge in allEdges)
            {
                if (edge == null) continue;

                Node nodeA = duplicateToCanonical.TryGetValue(edge.NodeA, out Node canonicalA)
                    ? canonicalA
                    : edge.NodeA;
                Node nodeB = duplicateToCanonical.TryGetValue(edge.NodeB, out Node canonicalB)
                    ? canonicalB
                    : edge.NodeB;
                edge.SetNodes(nodeA, nodeB);
            }

            HashSet<Node> removedNodes = new(duplicateToCanonical.Keys, nodeReferenceComparer);

            graph.MajorEdges.RemoveAll(edge => edge == null || edge.NodeA == null || edge.NodeB == null ||
                removedNodes.Contains(edge.NodeA) || removedNodes.Contains(edge.NodeB) ||
                ReferenceEquals(edge.NodeA, edge.NodeB));
            graph.MinorEdges.RemoveAll(edge => edge == null || edge.NodeA == null || edge.NodeB == null ||
                removedNodes.Contains(edge.NodeA) || removedNodes.Contains(edge.NodeB) ||
                ReferenceEquals(edge.NodeA, edge.NodeB));
            graph.MajorNodes.RemoveAll(n => n == null || removedNodes.Contains(n));
            graph.MinorNodes.RemoveAll(n => n == null || removedNodes.Contains(n));

            foreach (Node node in graph.MajorNodes.Concat(graph.MinorNodes))
                node.Edges.Clear();
            foreach (Edge edge in graph.MajorEdges.Concat(graph.MinorEdges).Distinct())
            {
                edge.NodeA.Edges.Add(edge);
                edge.NodeB.Edges.Add(edge);
            }
            EditorUtility.SetDirty(graph);
            SaveGraphUndoSnapshot();
            graph.SaveGraph(graph);
            InvalidateCache();
        }

        public static void ResetSelectedNode()
        {
            selected = null;
            lastCreatedNode = null;
            needsRepaint = true;
            // *** Clear manual node tracking when resetting ***
            manuallyPlacedNodes.Clear();
        }

        private static bool AddEditorConnection(Node first, Node second)
        {
            bool firstIsMajor = graph.MajorNodes.Contains(first);

            float width = 0f;
            if (cachedGenerator?.roader != null)
                width = firstIsMajor ? cachedGenerator.roader.majorRoadWidth : cachedGenerator.roader.minorRoadWidth;

            Edge edge = new(first, second) { generated = false, width = width };
            if (firstIsMajor)
                graph.MajorEdges.Add(edge);
            else
                graph.MinorEdges.Add(edge);
            return true;
        }

        /// <summary>
        /// *** NEW: Get all manually placed nodes - used by CityGenerator to preserve them ***
        /// </summary>
        public static HashSet<Node> GetManuallyPlacedNodes()
        {
            HashSet<Node> result = new(manuallyPlacedNodes);
            if (graph != null)
                foreach (Node node in graph.MajorNodes.Concat(graph.MinorNodes))
                    if (node != null && node.manual) result.Add(node);
            return result;
        }

        /// <summary>
        /// *** NEW: Check if a node was manually placed ***
        /// </summary>
        public static bool IsManuallyPlaced(Node node)
        {
            return node != null && (node.manual || manuallyPlacedNodes.Contains(node));
        }

        // Check if we should show the graph editor
        static bool ShouldShowEditor()
        {
            if (Selection.activeGameObject == null) return false;
            if (Selection.activeGameObject.GetComponent<UrbanArchitectGenerator>() == null)
                return false;

            UAPathNetwork pathNetwork = Selection.activeGameObject.GetComponent<UAPathNetwork>();
            return pathNetwork == null || !pathNetwork.editPathPointsInScene;
        }

        // Handle selection changes
        static void OnSelectionChanged()
        {
            var activeObject = Selection.activeGameObject;
            if (activeObject == null)
            {
                Tools.hidden = false;
                Deselect();
                movingNode = null;
                graph = null;
                cachedGenerator = null;
                cachedCityGenerator = null;
                cachedTerrain = null;
                needsRepaint = true;
                return;
            }

            cachedGenerator = activeObject.GetComponent<UrbanArchitectGenerator>();
            if (cachedGenerator == null)
            {
                Tools.hidden = false;
                Deselect();
                movingNode = null;
                graph = null;
                cachedCityGenerator = null;
                cachedTerrain = null;
                return;
            }

            UpdateGraphRef(cachedGenerator);
            Tools.hidden = ShouldShowEditor();

            if (graph != null)
            {
                cachedCityGenerator = cachedGenerator.GetComponent<CityGenerator>();
                cachedTerrain = Terrain.activeTerrain;
                needsRepaint = true;
            }
        }

        // Main scene GUI loop
        static void OnSceneGUI(SceneView sv)
        {
            if (!EnsureGraph() || !ShouldShowEditor() || cachedGenerator == null)
                return;

            Event e = Event.current;
            sceneControlId = GUIUtility.GetControlID("GraphNodeEditor".GetHashCode(), FocusType.Passive);
            if (e.type == EventType.Layout)
                HandleUtility.AddDefaultControl(sceneControlId);
            HandleInput(e, sv);

            DrawEdges();
            DrawNodes();
           

            DrawOverlayGUI();

            if (needsRepaint)
            {
               

                sv.Repaint();
                needsRepaint = false;
            }

        }

        public static void UpdateGraph()
        {
            if (graph == null) return;

            RecordGraphUndo("Update Graph");

            // Use RemoveAll for better performance
            graph.MajorNodes.RemoveAll(n => n == null);
            graph.MinorNodes.RemoveAll(n => n == null);

            graph.editGraph(graph);
            SaveGraphUndoSnapshot();
            InvalidateCache();
        }

        // Input handling
        static void HandleInput(Event e, SceneView sv)
        {
            if (graph == null) return;

            if (movingNode != null && e.rawType == EventType.MouseUp)
            {
                SaveGraphUndoSnapshot();
                movingNode = null;
                moveUndoRecorded = false;

                if (!moveRefreshScheduled)
                {
                    moveRefreshScheduled = true;
                    EditorApplication.delayCall += () =>
                    {
                        moveRefreshScheduled = false;
                        ForceRoadMeshUpdate(false);
                    };
                }
            }

            bool createModifierHeld = IsAddModifier(e);

            // Let Unity's position-handle controls consume clicks on their arrows.
            if (selected != null && e.type == EventType.MouseDown && e.button == 0 &&
                HandleUtility.nearestControl != 0 && HandleUtility.nearestControl != sceneControlId)
                return;

            // Left click to select or create/connect nodes (with Ctrl/Cmd)
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                Node hit = PickNode(e.mousePosition);
                if (hit != null)
                {
                    if (createModifierHeld && selected != null && selected != hit)
                    {
                        // Ctrl+Click on another node while a node is selected: connect them if not already connected
                        if (!AreNodesConnected(selected, hit))
                        {
                            RecordGraphUndo("Connect Nodes");
                            if (AddEditorConnection(selected, hit))
                            {
                                EditorUtility.SetDirty(graph);
                                SaveGraphUndoSnapshot();
                                ForceRoadMeshUpdate(false);
                            }
                        }
                        // Select the node you just clicked
                        Select(hit);
                        lastCreatedNode = hit;
                        e.Use();
                        needsRepaint = true;
                        return;
                    }
                    else
                    {
                        // Just select the node
                        Select(hit);
                        lastCreatedNode = hit;
                        e.Use();
                        needsRepaint = true;
                        return;
                    }
                }
                else if (createModifierHeld)
                {
                    // Ctrl+Click empty space: create new node and connect if there is a selected node
                    Vector3? worldPos = MouseToTerrain(e.mousePosition, sv.camera);
                    if (worldPos.HasValue)
                    {
                        CreateNodeAtPosition(worldPos.Value);
                        e.Use();
                        needsRepaint = true;
                        return;
                    }
                }
                else
                {
                    // Deselect if clicking empty space without Ctrl
                    Deselect();
                    needsRepaint = true;
                    return;
                }
            }

            // Keyboard input when node is selected
            if (selected != null && e.type == EventType.KeyDown)
            {
                if (e.keyCode == KeyCode.Delete || e.keyCode == KeyCode.Backspace)
                {
                    RecordGraphUndo("Delete Node");

                    // *** Remove from manual tracking ***
                    manuallyPlacedNodes.Remove(selected);

                    graph.DeleteNode(selected);
                    if (lastCreatedNode == selected) lastCreatedNode = null;
                    Deselect();
                    EditorUtility.SetDirty(graph);
                    SaveGraphUndoSnapshot();

                    // *** CHANGE: Force mesh update after deleting node ***
                    ForceRoadMeshUpdate(false);

                    e.Use();
                    needsRepaint = true;
                    return;
                }

                if (e.keyCode == KeyCode.C)
                {
                    ToggleNodeType(selected);
                    // *** CHANGE: Force mesh update after toggling type ***
                    //ForceRoadMeshUpdate(false);
                    e.Use();
                    needsRepaint = true;
                    return;
                }
            }

            // Escape to deselect
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
            {
                Deselect();
                e.Use();
                needsRepaint = true;
            }
        }

        /// <summary>
        /// *** NEW: Force road mesh update - called after any manual node change ***
        /// This ensures immediate visual feedback when nodes are added, removed, or modified
        /// </summary>
        static void ForceRoadMeshUpdate(bool randomClearnce)
        {
            if (cachedGenerator == null) return;

            // Save the graph state first
            if (graph != null)
            {
                graph.SaveGraph(graph);
            }
            cachedGenerator.cityGenerator.roadGraph.SaveGraph(cachedGenerator.cityGenerator.roadGraph);
            cachedGenerator.UpdateNodeDrawMode();
            GraphNodeEditor.CleanUpDuplicateNodes();
            cachedGenerator.ClearRoadsOnly();
            cachedGenerator.cityGenerator.roadGraph.LoadGraph();
            // Call RefreshRoads which handles mesh regeneration
            cachedGenerator.RefreshRoads(randomClearnce);

        }
       
        

        // Create a new node at the specified world position
        static void CreateNodeAtPosition(Vector3 worldPos)
        {
            if (graph == null) return;
            if (!IsFinite(worldPos)) return;

            // Don't create a new node if one is already very close to this spot.
            if (TryGetNodeNearWorldPosition(worldPos, out Node existingNode))
            {
                Select(existingNode);
                lastCreatedNode = existingNode;
                needsRepaint = true;
                return;
            }

            RecordGraphUndo("Create Node");

            // Convert world position to node coordinates
            Node newNode = WorldToNode(worldPos);
            newNode.draw = true;
            newNode.manual = true;
            newNode.StartXSet = true;
            newNode.StartYSet = true;

            // Mark this node as manually placed
            manuallyPlacedNodes.Add(newNode);

            if (cachedGenerator != null && cachedGenerator.cityGenerator != null)
            {
                BoundsBools boolBounds = new() { sideWalks = cachedGenerator.roader.SideWalks, bounds = new Bounds { center = new Vector3(worldPos.x, 0, worldPos.z), size = new Vector3(5, 11000f, 5) } };
                cachedGenerator.cityGenerator.boundsHistory.Add(boolBounds);
            }

            // Determine if this should be a major or minor node
            bool isMajor = false;
            if (selected != null)
            {
                isMajor = graph.MajorNodes.Contains(selected);
            }

            if (lastCreatedNode == null)
            {
                isMajor = false;
            }

            newNode.isMajorNode = isMajor;

            // Add the node to the appropriate list
            if (isMajor)
                graph.MajorNodes.Add(newNode);
            else
                graph.MinorNodes.Add(newNode);

            // Connect to the last created node if it exists
            if (lastCreatedNode != null)
            {
                Edge edge = new(lastCreatedNode, newNode) { generated = false };
                if (isMajor)
                    graph.MajorEdges.Add(edge);
                else
                    graph.MinorEdges.Add(edge);
            }

            Select(newNode);
            lastCreatedNode = newNode;
            EditorUtility.SetDirty(graph);
            SaveGraphUndoSnapshot();

            ForceRoadMeshUpdate(false);
            InvalidateCache();

        }

        // Toggle node type between major and minor
        static void ToggleNodeType(Node node)
        {
            if (graph == null || node == null) return;

            RecordGraphUndo("Toggle Node Type");

            bool wasMajor = graph.MajorNodes.Contains(node);

            if (wasMajor)
            {
                graph.MajorNodes.Remove(node);
                graph.MinorNodes.Add(node);
                node.isMajorNode = false;
            }
            else
            {
                graph.MinorNodes.Remove(node);
                graph.MajorNodes.Add(node);
                node.isMajorNode = true;
            }

            EditorUtility.SetDirty(graph);
            SaveGraphUndoSnapshot();
            InvalidateCache();
        }

        // Convert all edges connected to a node between major/minor
        static void ConvertConnectedEdges(Node node, bool majorToMinor)
        {
            if (graph == null || node == null) return;

            if (majorToMinor)
            {
                // Use LINQ for cleaner code
                var edgesToMove = graph.MajorEdges.Where(e => e != null && (e.NodeA == node || e.NodeB == node)).ToList();
                foreach (var edge in edgesToMove)
                {
                    graph.MajorEdges.Remove(edge);
                    graph.MinorEdges.Add(edge);
                }
            }
            else
            {
                var edgesToMove = graph.MinorEdges.Where(e => e != null && (e.NodeA == node || e.NodeB == node)).ToList();
                foreach (var edge in edgesToMove)
                {
                    graph.MinorEdges.Remove(edge);
                    graph.MajorEdges.Add(edge);
                }
            }
        }

        // Project mouse position to terrain surface
        static Vector3? MouseToTerrain(Vector2 mousePos, Camera _)
        {
            Ray ray = HandleUtility.GUIPointToWorldRay(mousePos);

            // Cache terrain reference
            if (cachedTerrain == null)
                cachedTerrain = Terrain.activeTerrain;

            // Try terrain first
            if (cachedTerrain != null)
            {
                Collider terrainCollider = cachedTerrain.GetComponent<Collider>();
                if (terrainCollider != null && terrainCollider.Raycast(ray, out RaycastHit hit, 10000f) && IsFinite(hit.point))
                    return hit.point;
            }

            // Fallback to any collider
            if (Physics.Raycast(ray, out RaycastHit anyHit, 10000f) && IsFinite(anyHit.point))
                return anyHit.point;

            // Final fallback to XZ plane at y=0
            if (Mathf.Abs(ray.direction.y) > 1e-5f)
            {
                float t = -ray.origin.y / ray.direction.y;
                if (t >= 0)
                {
                    Vector3 p = ray.origin + ray.direction * t;
                    if (IsFinite(p))
                        return p;
                }
            }

            return null;
        }

        // Draw all nodes
        static void DrawNodes()
        {
            if (graph == null) return;

            DrawNodeList(graph.MajorNodes, Color.yellow);
            DrawNodeList(graph.MinorNodes, Color.cyan);
        }

        // Draw a list of nodes with specified color
        static void DrawNodeList(List<Node> list, Color normalColor)
        {
            if (graph == null || list == null) return;

            // Update cache if needed
            UpdateNodeWorldPosCache();

            for (int i = 0; i < list.Count; i++)
            {
                Node n = list[i];
                if (!IsValidNode(n) || (!n.draw && !n.manual)) continue;

                if (!nodeWorldPosCache.TryGetValue(n, out Vector3 p))
                {
                    p = NodeToWorld(n);
                    if (!IsFinite(p))
                        continue;
                    nodeWorldPosCache[n] = p;
                }

                if (!IsFinite(p))
                    continue;

                float size = HandleUtility.GetHandleSize(p) * HANDLE_SCALE;
                if (!IsFinite(size) || size <= 0f)
                    continue;

                // *** NEW: Draw manual nodes with a different indicator ***
                if (n.manual || manuallyPlacedNodes.Contains(n))
                {
                    // Manual nodes have a green outline
                    Handles.color = Color.green;
                    Handles.DrawWireDisc(p, Vector3.up, size * 1.5f);
                }

                Handles.color = normalColor;
                Handles.SphereHandleCap(0, p, Quaternion.identity, size, EventType.Repaint);

                if (n == selected)
                {
                    Handles.color = Color.red;
                    Handles.SphereHandleCap(0, p, Quaternion.identity, size * 2f, EventType.Repaint);
                }

                if (n == selected)
                {
                    EditorGUI.BeginChangeCheck();
                    Vector3 newPos = Handles.PositionHandle(p, Quaternion.identity);

                    if (EditorGUI.EndChangeCheck())
                    {
                        if (!moveUndoRecorded)
                        {
                            RecordGraphUndo("Move Node");
                            moveUndoRecorded = true;
                            movingNode = n;
                        }

                        // Graph nodes store XZ coordinates; keep the visual handle on terrain.
                        if (cachedTerrain != null && cachedTerrain.terrainData != null)
                        {
                            float sampled = cachedTerrain.SampleHeight(newPos);
                            if (IsFinite(sampled))
                                newPos.y = sampled;
                        }

                        if (!IsFinite(newPos))
                            continue;

                        Node nodeCoords = WorldToNode(newPos);
                        n.X = nodeCoords.X;
                        n.Y = nodeCoords.Y;
                        n.StartXSet = true;
                        n.StartYSet = true;

                        EditorUtility.SetDirty(graph);
                        InvalidateCache();

                        needsRepaint = true;
                    }
                }
            }
        }

        // Draw all edges
        static void DrawEdges()
        {
            if (graph == null || cachedCityGenerator == null) return;

            if (cachedCityGenerator.genDone || cachedCityGenerator.genReady) return;

            Handles.color = Color.grey;

            // Update cache if needed
            UpdateNodeWorldPosCache();

            // Draw major edges
            for (int i = 0; i < graph.MajorEdges.Count; i++)
            {
                var e = graph.MajorEdges[i];
                if (!IsValidEdge(e) || !e.NodeA.draw || !e.NodeB.draw)
                    continue;

                if (nodeWorldPosCache.TryGetValue(e.NodeA, out Vector3 posA) &&
                    nodeWorldPosCache.TryGetValue(e.NodeB, out Vector3 posB) &&
                    IsFinite(posA) && IsFinite(posB))
                {
                    UrbanCurve curve = GetEditorCurve(e);
                    if (curve != null && e.generated == false)
                        DrawTrimmedCurve(curve, posA, posB, MAJOR_EDGE_THICKNESS); // MINOR_EDGE_THICKNESS for minor loop
                    else
                        Handles.DrawAAPolyLine(MAJOR_EDGE_THICKNESS, posA, posB);
                }
            }

            Handles.color = Color.gray;

            // Draw minor edges
            for (int i = 0; i < graph.MinorEdges.Count; i++)
            {
                var e = graph.MinorEdges[i];
                if (!IsValidEdge(e) || !e.NodeA.draw || !e.NodeB.draw)
                    continue;

                if (nodeWorldPosCache.TryGetValue(e.NodeA, out Vector3 posA) &&
                    nodeWorldPosCache.TryGetValue(e.NodeB, out Vector3 posB) &&
                    IsFinite(posA) && IsFinite(posB))
                {
                    UrbanCurve curve = GetEditorCurve(e);
                    if (curve != null && e.generated == false)
                        DrawTrimmedCurve(curve, posA, posB, MINOR_EDGE_THICKNESS);
                    else
                        Handles.DrawAAPolyLine(MINOR_EDGE_THICKNESS, posA, posB);
                }
            }
        }

        // Draw overlay GUI instructions
        static void DrawOverlayGUI()
        {
            Handles.BeginGUI();
            GUILayout.BeginArea(new Rect(10, 10, 450, 90), GUI.skin.box);

            if (selected != null)
            {
                GUILayout.Label("C: Toggle road type   Delete: Remove node");
                GUILayout.Label("Use the position arrows to move the selected node.");
                GUILayout.Label("Ctrl+Click to create new node and connect");
                // *** NEW: Show if selected node is manually placed ***
                if (selected.manual || manuallyPlacedNodes.Contains(selected))
                {
                    GUILayout.Label("Selected: MANUAL node (will persist during auto-gen)");
                }
            }
            else
            {
                GUILayout.Label("Click to select nodes. Ctrl+Click to create nodes.");
                GUILayout.Label("Manual nodes (green ring) persist during auto-generation.");
            }

            GUILayout.EndArea();
            Handles.EndGUI();
        }

        // Pick node under mouse cursor
        static Node PickNode(Vector2 mousePos)
        {
            if (graph == null) return null;

            Node best = null;
            float bestDistanceSqr = float.MaxValue;

            // Update cache if needed
            UpdateNodeWorldPosCache();

            void CheckList(List<Node> list)
            {
                if (list == null) return;

                foreach (Node n in list)
                {
                    if (!IsValidNode(n) || (!n.draw && !n.manual)) continue;

                    if (!nodeWorldPosCache.TryGetValue(n, out Vector3 worldPos) || !IsFinite(worldPos))
                        continue;

                    Vector2 screenPos = HandleUtility.WorldToGUIPoint(worldPos);
                    if (!IsFinite(screenPos.x) || !IsFinite(screenPos.y))
                        continue;

                    float distanceSqr = (mousePos - screenPos).sqrMagnitude;

                    if (distanceSqr < NODE_SCREEN_RADIUS_SQR && distanceSqr < bestDistanceSqr)
                    {
                        best = n;
                        bestDistanceSqr = distanceSqr;
                    }
                }
            }

            CheckList(graph.MajorNodes);
            CheckList(graph.MinorNodes);
            return best;
        }

        // Selection helpers
        static void Select(Node n)
        {
            selected = n;
            needsRepaint = true;
        }

        static void Deselect()
        {
            selected = null;
            lastCreatedNode = null;
            needsRepaint = true;
        }

        // Utility functions - Convert node coordinates to world space
        static Vector3 NodeToWorld(Node n)
        {
            if (!IsValidNode(n)) return Vector3.zero;

            float x = n.X * 10f;
            float z = n.Y * 10f;
            float y = 0f;

            if (cachedTerrain == null)
                cachedTerrain = Terrain.activeTerrain;

            if (cachedTerrain != null && cachedTerrain.terrainData != null)
            {
                float sampled = cachedTerrain.SampleHeight(new Vector3(x, 0, z));
                if (IsFinite(sampled))
                    y = sampled;
            }

            Vector3 world = new(x, y, z);
            if (!IsFinite(world))
                return Vector3.zero;

            return world;
        }

        // Convert world position to node coordinates
        static Node WorldToNode(Vector3 world)
        {
            if (!IsFinite(world))
                return new Node(0f, 0f);

            // NodeToWorld multiplies graph coordinates by 10, so placement must divide by 10.
            float nodeX = world.x * 0.1f;
            float nodeY = world.z * 0.1f;

            if (!IsFinite(nodeX) || !IsFinite(nodeY))
                return new Node(0f, 0f);

            return new Node(nodeX, nodeY);
        }

        static bool AreNodesConnected(Node a, Node b)
        {
            if (!IsValidNode(a) || !IsValidNode(b)) return false;

            // Check major edges
            foreach (var edge in graph.MajorEdges)
                if (edge != null && ((edge.NodeA == a && edge.NodeB == b) || (edge.NodeA == b && edge.NodeB == a)))
                    return true;

            // Check minor edges
            foreach (var edge in graph.MinorEdges)
                if (edge != null && ((edge.NodeA == a && edge.NodeB == b) || (edge.NodeA == b && edge.NodeB == a)))
                    return true;

            return false;
        }

        static bool IsAddModifier(Event e)
        {
            if (e == null) return false;
            return e.control || e.command;
        }

        static bool EnsureGraph()
        {
            if (graph != null) return true;
            UpdateGraphRef();
            return graph != null;
        }

        static void UpdateGraphRef(UrbanArchitectGenerator preferredGenerator = null)
        {
            graph = null;
            cachedGenerator = preferredGenerator;

            if (cachedGenerator == null)
            {
                var activeObject = Selection.activeGameObject;
                if (activeObject != null)
                {
                    cachedGenerator = activeObject.GetComponent<UrbanArchitectGenerator>();
                }
            }

            if (cachedGenerator != null)
            {
                graph = cachedGenerator.GetComponent<Graph>();
                if (graph == null)
                {
                    graph = cachedGenerator.gameObject.GetComponent<Graph>(); if (graph == null) graph = cachedGenerator.gameObject.AddComponent<Graph>();
                }

                cachedCityGenerator = cachedGenerator.GetComponent<CityGenerator>();
                cachedTerrain = Terrain.activeTerrain;
            }

            if (graph == null)
            {
                graph = (Graph)Object.FindAnyObjectByType(typeof(Graph));
            }

            InvalidateCache();
        }
        const float NODE_CREATE_TOLERANCE = 2f; // world units, gives a little room for error
        static bool TryGetNodeNearWorldPosition(Vector3 worldPos, out Node foundNode)
        {
            foundNode = null;
            if (graph == null || !IsFinite(worldPos)) return false;

            float tolSqr = NODE_CREATE_TOLERANCE * NODE_CREATE_TOLERANCE;
            Vector2 target = new(worldPos.x, worldPos.z);

            for (int i = 0; i < graph.MajorNodes.Count; i++)
            {
                Node n = graph.MajorNodes[i];
                if (!IsValidNode(n)) continue;

                Vector3 p = NodeToWorld(n);
                if (!IsFinite(p)) continue;

                Vector2 nodePos = new(p.x, p.z);

                if ((target - nodePos).sqrMagnitude <= tolSqr)
                {
                    foundNode = n;
                    return true;
                }
            }

            for (int i = 0; i < graph.MinorNodes.Count; i++)
            {
                Node n = graph.MinorNodes[i];
                if (!IsValidNode(n)) continue;

                Vector3 p = NodeToWorld(n);
                if (!IsFinite(p)) continue;

Vector2 nodePos = new(p.x, p.z);
 
                if ((target - nodePos).sqrMagnitude <= tolSqr)
                {
                    foundNode = n;
                    return true;
                }
            }
 
            return false;
        }

        // Cache management
        static void UpdateNodeWorldPosCache()
        {
            if (graph == null) return;

            // Only refresh cache periodically
            if (Time.realtimeSinceStartup - lastCacheTime < CACHE_REFRESH_INTERVAL && nodeWorldPosCache.Count > 0)
                return;

            nodeWorldPosCache.Clear();

            // Cache all visible major nodes using for loop
            for (int i = 0; i < graph.MajorNodes.Count; i++)
            {
                Node node = graph.MajorNodes[i];
                if (IsValidNode(node) && (node.draw || node.manual))
                {
                    Vector3 world = NodeToWorld(node);
                    if (IsFinite(world))
                        nodeWorldPosCache[node] = world;
                }
            }

            // Cache all visible minor nodes using for loop
            for (int i = 0; i < graph.MinorNodes.Count; i++)
            {
                Node node = graph.MinorNodes[i];
                if (IsValidNode(node) && (node.draw || node.manual))
                {
                    Vector3 world = NodeToWorld(node);
                    if (IsFinite(world))
                        nodeWorldPosCache[node] = world;
                }
            }

            lastCacheTime = Time.realtimeSinceStartup;
        }

        static void InvalidateCache()
        {
            curvesDirty = true;
            nodeWorldPosCache.Clear();
            needsRepaint = true;
        }

    }
}
