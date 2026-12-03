using RickysSoftware;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GraphModel
{
    public class DirtRoadGraph : MonoBehaviour
    {
        public List<Node> MajorNodes { get; set; } // For the major roads
        public List<Edge> MajorEdges { get; set; }
        public List<Node> MinorNodes { get; set; } // For the minor roads
        public List<Edge> MinorEdges { get; set; }

        public DirtRoadGraph()
        {
            MajorNodes = new List<Node>();
            MinorNodes = new List<Node>();

            MajorEdges = new List<Edge>();
            MinorEdges = new List<Edge>();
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
        }

        [System.Serializable]
        private class EdgeData
        {
            public int nodeAIndex;
            public int nodeBIndex;
        }


    

        public void SaveDirtRoadGraph(DirtRoadGraph graph)
        {
            // Don't save if there is no data
            if (graph.MajorNodes.Count == 0 && graph.MajorEdges.Count == 0)
            {
                return;
            }

            GraphData graphData = new GraphData
            {
                majorNodes = new List<NodeData>(),

                majorEdges = new List<EdgeData>(),

            };

            // Populate major node data
            foreach (var node in graph.MajorNodes)
            {
                graphData.majorNodes.Add(new NodeData { x = node.X, y = node.Y });
            }



            // Populate major edge data and set node indices
            foreach (var edge in graph.MajorEdges)
            {
                edge.SetNodeIndices(graph.MajorNodes.IndexOf(edge.NodeA), graph.MajorNodes.IndexOf(edge.NodeB));
                graphData.majorEdges.Add(new EdgeData { nodeAIndex = edge.NodeAIndex, nodeBIndex = edge.NodeBIndex });
            }



            // Serialize to JSON
            string json = JsonUtility.ToJson(graphData);
            string filePath = Path.Combine(Application.persistentDataPath, "graphDirtRoadData.json");

            // Write to file
            File.WriteAllText(filePath, json);
        }
       
        
        

    }
}
