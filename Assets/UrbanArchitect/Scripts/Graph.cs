using System.Collections.Generic;
using UnityEngine;
using Szuszi;
using RickysSoftware;

namespace GraphModel
{
    public class Graph : MonoBehaviour
    {
        [SerializeField, HideInInspector] private string undoSnapshot;
        [SerializeField, HideInInspector] private string serializedGraphSnapshot;
        private List<Node> majorNodes;
        private List<Node> minorNodes;
        private List<Edge> majorEdges;
        private List<Edge> minorEdges;

        public List<Node> MajorNodes
        {
            get
            {
                EnsureCollections();
                return majorNodes;
            }
            set
            {
                majorNodes = value ?? new List<Node>();
            }
        }

        public List<Edge> MajorEdges
        {
            get
            {
                EnsureCollections();
                return majorEdges;
            }
            set
            {
                majorEdges = value ?? new List<Edge>();
            }
        }

        public List<Node> MinorNodes
        {
            get
            {
                EnsureCollections();
                return minorNodes;
            }
            set
            {
                minorNodes = value ?? new List<Node>();
            }
        }

        public List<Edge> MinorEdges
        {
            get
            {
                EnsureCollections();
                return minorEdges;
            }
            set
            {
                minorEdges = value ?? new List<Edge>();
            }
        }

        private void Awake()
        {
            EnsureCollections();
            RestoreSerializedSnapshot();
        }

        private void OnEnable()
        {
            EnsureCollections();
            RestoreSerializedSnapshot();
        }
        //save graph before editing
        public void editGraph(Graph graph)
        {
            SaveGraph(graph != null ? graph : this);






        }


#if UNITY_EDITOR
        private void OnValidate()
        {
            EnsureCollections();
        }
#endif

        public Graph()
        {
            EnsureCollections();
        }

        public void EnsureCollections()
        {
            majorNodes ??= new List<Node>();
            minorNodes ??= new List<Node>();
            majorEdges ??= new List<Edge>();
            minorEdges ??= new List<Edge>();
        }

        public void CaptureUndoSnapshot()
        {
            EnsureCollections();
            GraphData graphData = new()
            {
                majorNodes = new List<NodeData>(),
                minorNodes = new List<NodeData>(),
                majorEdges = new List<EdgeData>(),
                minorEdges = new List<EdgeData>()
            };

            foreach (Node node in MajorNodes)
                graphData.majorNodes.Add(new NodeData { x = node.X, y = node.Y, draw = node.draw });
            foreach (Node node in MinorNodes)
                graphData.minorNodes.Add(new NodeData { x = node.X, y = node.Y, draw = node.draw });
            foreach (Edge edge in MajorEdges)
                graphData.majorEdges.Add(CreateEdgeData(edge));
            foreach (Edge edge in MinorEdges)
                graphData.minorEdges.Add(CreateEdgeData(edge));

            undoSnapshot = JsonUtility.ToJson(graphData);
        }

        public void RestoreUndoSnapshot()
        {
            if (string.IsNullOrWhiteSpace(undoSnapshot)) return;

            GraphData graphData = JsonUtility.FromJson<GraphData>(undoSnapshot);
            ClearGraphData();
            if (!IsGraphDataEmpty(graphData))
                LoadGraphData(graphData);
        }

        private void DetachEdges(List<Edge> edges)
        {
            if (edges == null)
            {
                return;
            }

            for (int i = edges.Count - 1; i >= 0; i--)
            {
                Edge edge = edges[i];
                if (edge == null)
                {
                    continue;
                }

                DetachEdgeFromNode(edge.NodeA, edge);
                DetachEdgeFromNode(edge.NodeB, edge);
            }
        }

        private static void DetachEdgeFromNode(Node node, Edge edge)
        {
            if (node?.Edges == null || edge == null)
            {
                return;
            }

            node.Edges.Remove(edge);
        }

        public void ClearGraphEdges(bool includeMajor = true, bool includeMinor = true)
        {
            EnsureCollections();

            if (includeMajor)
            {
                DetachEdges(majorEdges);
                majorEdges.Clear();
            }

            if (includeMinor)
            {
                DetachEdges(minorEdges);
                minorEdges.Clear();
            }
        }


        [System.Serializable]
        private class GraphData
        {
            public List<NodeData> majorNodes;
            public List<NodeData> minorNodes;
            public List<EdgeData> majorEdges;
            public List<EdgeData> minorEdges;
        }

        [System.Serializable]
        private class NodeData
        {
            public float x;
            public float y;
            public bool draw;
            public bool manual;
        }

        [System.Serializable]
        private class EdgeData
        {
            public int nodeAIndex;
            public int nodeBIndex;
            public bool hasTypedEndpoints;
            public bool nodeAIsMajor;
            public bool nodeBIsMajor;
            public bool generated = true;
            public float width;
            public bool oneWay;
            public int osmLayer;
            public bool osmBridge;
            public bool osmTunnel;
            public bool osmImported;
        }

        private EdgeData CreateEdgeData(Edge edge)
        {
            bool nodeAIsMajor = MajorNodes.Contains(edge.NodeA);
            bool nodeBIsMajor = MajorNodes.Contains(edge.NodeB);
            return new EdgeData
            {
                nodeAIndex = nodeAIsMajor ? MajorNodes.IndexOf(edge.NodeA) : MinorNodes.IndexOf(edge.NodeA),
                nodeBIndex = nodeBIsMajor ? MajorNodes.IndexOf(edge.NodeB) : MinorNodes.IndexOf(edge.NodeB),
                hasTypedEndpoints = true,
                nodeAIsMajor = nodeAIsMajor,
                nodeBIsMajor = nodeBIsMajor,
                generated = edge.generated,
                width = edge.width,
                oneWay = edge.oneWay,
                osmLayer = edge.osmLayer,
                osmBridge = edge.osmBridge,
                osmTunnel = edge.osmTunnel,
                osmImported = edge.osmImported
            };
        }


        public void SaveGraph(Graph graph)
        {
            if (graph == null)
            {
                return;
            }

            EnsureCollections();
            graph.EnsureCollections();

            GraphData graphData = new GraphData
            {
                majorNodes = new List<NodeData>(),
                minorNodes = new List<NodeData>(),
                majorEdges = new List<EdgeData>(),
                minorEdges = new List<EdgeData>()
            };

            foreach (var node in graph.MajorNodes)
            {
                graphData.majorNodes.Add(new NodeData { x = node.X, y = node.Y, draw = node.draw, manual = node.manual });
            }

            foreach (var node in graph.MinorNodes)
            {
                graphData.minorNodes.Add(new NodeData { x = node.X, y = node.Y, draw = node.draw, manual = node.manual });
            }

            foreach (var edge in graph.MajorEdges)
            {
                graphData.majorEdges.Add(CreateEdgeData(edge));
            }

            foreach (var edge in graph.MinorEdges)
            {
                graphData.minorEdges.Add(CreateEdgeData(edge));
            }

            serializedGraphSnapshot = JsonUtility.ToJson(graphData);
        }

       
        public void LoadGraph()
        {
            EnsureCollections();
            
            RestoreSerializedSnapshot();
        }

        public void ClearGraphData()
        {
            EnsureCollections();

            ClearGraphEdges();

            foreach (var node in MajorNodes)
            {
                node?.Edges?.Clear();
                node?.BlockNodes?.Clear();
            }

            foreach (var node in MinorNodes)
            {
                node?.Edges?.Clear();
                node?.BlockNodes?.Clear();
            }

            MajorNodes.Clear();
            MinorNodes.Clear();
        }

        private void EnsureGraphComponent(CityGenerator cityGenerator)
        {
            if (cityGenerator.roadGraph == null)
            {
                cityGenerator.roadGraph = cityGenerator.gameObject.GetComponent<Graph>() ??
                cityGenerator.gameObject.AddComponent<Graph>();
            }
        }

        private bool IsGraphDataEmpty(GraphData graphData)
        {
            if (graphData == null)
            {
                return true;
            }

            bool hasMajorNodes = graphData.majorNodes != null && graphData.majorNodes.Count > 0;
            bool hasMinorNodes = graphData.minorNodes != null && graphData.minorNodes.Count > 0;
            bool hasMajorEdges = graphData.majorEdges != null && graphData.majorEdges.Count > 0;
            bool hasMinorEdges = graphData.minorEdges != null && graphData.minorEdges.Count > 0;

            return !(hasMajorNodes || hasMinorNodes || hasMajorEdges || hasMinorEdges);
        }

        private void LoadGraphData(GraphData graphData)
        {
            EnsureCollections();

            if (graphData.majorNodes != null)
            {
                foreach (var nodeData in graphData.majorNodes)
                {
                    Node newNode = new Node(nodeData.x, nodeData.y);
                    newNode.draw = nodeData.draw;
                    newNode.manual = nodeData.manual;
                    newNode.isMajorNode = true;
                    MajorNodes.Add(newNode);
                }
            }

            if (graphData.minorNodes != null)
            {
                foreach (var nodeData in graphData.minorNodes)
                {
                    Node newNode = new Node(nodeData.x, nodeData.y);
                    newNode.draw = nodeData.draw;
                    newNode.manual = nodeData.manual;
                    newNode.isMajorNode = false;
                    MinorNodes.Add(newNode);
                }
            }

            LoadEdges(graphData.majorEdges, MajorNodes, MajorEdges);
            LoadEdges(graphData.minorEdges, MinorNodes, MinorEdges);
        }

        private void RestoreSerializedSnapshot()
        {
            if (!string.IsNullOrWhiteSpace(serializedGraphSnapshot) ||
                MajorNodes.Count > 0 || MinorNodes.Count > 0 || MajorEdges.Count > 0 || MinorEdges.Count > 0)
            {
                if (string.IsNullOrWhiteSpace(serializedGraphSnapshot))
                    return;

                GraphData graphData = JsonUtility.FromJson<GraphData>(serializedGraphSnapshot);
                if (graphData == null)
                    return;

                ClearGraphData();
                if (!IsGraphDataEmpty(graphData))
                    LoadGraphData(graphData);
            }
        }

        private void LoadEdges(List<EdgeData> edgeDataList, List<Node> legacyNodes, List<Edge> edges)
        {
            if (edgeDataList == null || legacyNodes == null || edges == null)
            {
                return;
            }

            foreach (var edgeData in edgeDataList)
            {
                if (edgeData == null)
                    continue;

                List<Node> nodeAList = edgeData.hasTypedEndpoints
                    ? (edgeData.nodeAIsMajor ? MajorNodes : MinorNodes)
                    : legacyNodes;
                List<Node> nodeBList = edgeData.hasTypedEndpoints
                    ? (edgeData.nodeBIsMajor ? MajorNodes : MinorNodes)
                    : legacyNodes;
                if (IsValidEdgeIndex(edgeData.nodeAIndex, nodeAList.Count) &&
                    IsValidEdgeIndex(edgeData.nodeBIndex, nodeBList.Count))
                {
                    Node nodeA = nodeAList[edgeData.nodeAIndex];
                    Node nodeB = nodeBList[edgeData.nodeBIndex];
                    Edge edge0 = new Edge(nodeA, nodeB);
                    edge0.generated = edgeData.generated;
                    edge0.width = edgeData.width;
                    edge0.oneWay = edgeData.oneWay;
                    edge0.osmLayer = edgeData.osmLayer;
                    edge0.osmBridge = edgeData.osmBridge;
                    edge0.osmTunnel = edgeData.osmTunnel;
                    edge0.osmImported = edgeData.osmImported;
                    edges.Add(edge0);
                }
                else
                {
                }
            }
        }

        private bool IsValidEdgeIndex(int index, int nodeCount)
        {
            return index >= 0 && index < nodeCount;
        }

        /// <summary>
        /// Adds a new node to the specified road type
        /// </summary>
        /// <param name="x">X coordinate of the node</param>
        /// <param name="y">Y coordinate of the node</param>
        /// <param name="isMajorRoad">True for major road, false for minor road</param>
        /// <returns>The created node</returns>
        public Node AddNode(float x, float y, bool isMajorRoad = true)
        {
            EnsureCollections();

            Node newNode = new Node(x, y);
            newNode.isMajorNode = isMajorRoad;

            if (isMajorRoad)
            {
                MajorNodes.Add(newNode);
            }
            else
            {
                MinorNodes.Add(newNode);
            }
            newNode.draw = true;
            return newNode;
        }

        /// <summary>
        /// Adds an existing node to the specified road type
        /// </summary>
        /// <param name="node">The node to add</param>
        /// <param name="isMajorRoad">True for major road, false for minor road</param>
        public void AddNode(Node node, bool isMajorRoad = true)
        {
            EnsureCollections();

            if (node == null)
            {
                return;
            }

            node.isMajorNode = isMajorRoad;

            if (isMajorRoad)
            {
                if (!MajorNodes.Contains(node))
                {
                    MajorNodes.Add(node);
                }
                else
                {
                }
            }
            else
            {
                if (!MinorNodes.Contains(node))
                {
                    MinorNodes.Add(node);
                }
                else
                {
                }
            }
        }

        /// <summary>
        /// Deletes a node and all connected edges
        /// </summary>
        /// <param name="node">The node to delete</param>
        /// <returns>True if node was found and deleted, false otherwise</returns>
        public bool DeleteNode(Node node)
        {
            if (node == null)
            {
                return false;
            }

            bool wasDeleted = false;

            // Check and remove from major nodes
            if (MajorNodes.Contains(node))
            {
                // Remove all edges connected to this node
                RemoveEdgesConnectedToNode(node, MajorEdges);

                // Remove the node
                MajorNodes.Remove(node);
                wasDeleted = true;
            }

            // Check and remove from minor nodes
            if (MinorNodes.Contains(node))
            {
                // Remove all edges connected to this node
                RemoveEdgesConnectedToNode(node, MinorEdges);

                // Remove the node
                MinorNodes.Remove(node);
                wasDeleted = true;
            }

            if (!wasDeleted)
            {
            }

            return wasDeleted;
        }

        /// <summary>
        /// Deletes a node by its coordinates
        /// </summary>
        /// <param name="x">X coordinate</param>
        /// <param name="y">Y coordinate</param>
        /// <param name="isMajorRoad">True to search in major roads, false for minor roads</param>
        /// <param name="tolerance">Tolerance for coordinate matching (default: 0.01f)</param>
        /// <returns>True if node was found and deleted, false otherwise</returns>
        public bool DeleteNode(float x, float y, bool isMajorRoad = true, float tolerance = 0.01f)
        {
            List<Node> targetNodes = isMajorRoad ? MajorNodes : MinorNodes;

            Node nodeToDelete = targetNodes.Find(node =>
            Mathf.Abs(node.X - x) <= tolerance &&
            Mathf.Abs(node.Y - y) <= tolerance);

            if (nodeToDelete != null)
            {
                return DeleteNode(nodeToDelete);
            }

            return false;
        }

        /// <summary>
        /// Deletes a node by its index in the specified road type
        /// </summary>
        /// <param name="index">Index of the node to delete</param>
        /// <param name="isMajorRoad">True for major road, false for minor road</param>
        /// <returns>True if node was deleted, false if index was invalid</returns>
        public bool DeleteNodeByIndex(int index, bool isMajorRoad = true)
        {
            List<Node> targetNodes = isMajorRoad ? MajorNodes : MinorNodes;

            if (index < 0 || index >= targetNodes.Count)
            {
                return false;
            }

            Node nodeToDelete = targetNodes[index];
            return DeleteNode(nodeToDelete);
        }

        /// <summary>
        /// Helper method to remove all edges connected to a specific node
        /// </summary>
        /// <param name="node">The node whose edges should be removed</param>
        /// <param name="edges">The edge list to search in</param>
        private void RemoveEdgesConnectedToNode(Node node, List<Edge> edges)
        {
            // Use a reverse loop to safely remove items while iterating
            for (int i = edges.Count - 1; i >= 0; i--)
            {
                if (edges[i].NodeA == node || edges[i].NodeB == node)
                {
                    Edge edge = edges[i];
                    DetachEdgeFromNode(edge.NodeA, edge);
                    DetachEdgeFromNode(edge.NodeB, edge);
                    edges.RemoveAt(i);
                }
            }
        }

        /// <summary>
        /// Gets the total number of nodes in the graph
        /// </summary>
        /// <returns>Total node count</returns>
        public int GetTotalNodeCount()
        {
            return MajorNodes.Count + MinorNodes.Count;
        }

        /// <summary>
        /// Gets the number of nodes for a specific road type
        /// </summary>
        /// <param name="isMajorRoad">True for major roads, false for minor roads</param>
        /// <returns>Node count for the specified road type</returns>
        public int GetNodeCount(bool isMajorRoad)
        {
            return isMajorRoad ? MajorNodes.Count : MinorNodes.Count;
        }

        /// <summary>
        /// Finds a node by coordinates with tolerance
        /// </summary>
        /// <param name="x">X coordinate</param>
        /// <param name="y">Y coordinate</param>
        /// <param name="isMajorRoad">True to search major roads, false for minor roads</param>
        /// <param name="tolerance">Tolerance for coordinate matching</param>
        /// <returns>Found node or null</returns>
        public Node FindNode(float x, float y, bool isMajorRoad = true, float tolerance = 0.01f)
        {
            List<Node> targetNodes = isMajorRoad ? MajorNodes : MinorNodes;

            return targetNodes.Find(node =>
            Mathf.Abs(node.X - x) <= tolerance &&
            Mathf.Abs(node.Y - y) <= tolerance);
        }

    }
}
