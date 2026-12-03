using System.Collections;
using System.Collections.Generic;
using UnityEngine;
namespace RickysSoftware
{
    public class IntersectionData : MonoBehaviour
    {
        public Vector3 Center;
        public List<GraphModel.Edge> edges = new List<GraphModel.Edge>();
        public bool isActualIntersection()
        {
            if (edges.Count > 2)
            {
                return true;
            }
            return false;
        }

        public List<Vector3> getPath()
        {
            List<Vector3> path = new List<Vector3>();
            foreach (GraphModel.Edge edge in edges)
            {
                Vector3 NodeA = new Vector3(edge.NodeA.X * 15, 0, edge.NodeA.Y * 15);
                Vector3 NodeB = new Vector3(edge.NodeB.X * 15, 0, edge.NodeB.Y * 15);
                Vector3 ComparePoint = new Vector3(Center.x, 0, Center.z);
                RaycastHit hit;
                if (Vector3.Distance(NodeA, ComparePoint) < 10f)
                {
                    for (int i = 0; i < 8; i++)
                    {
                        if (Physics.Raycast(Vector3.Lerp(NodeA, NodeB, i / 8) + (Vector3.up * 200f), Vector3.down, out hit))
                        {
                            path.Add(hit.point);
                        }
                    }

                }
                if (Vector3.Distance(NodeB, ComparePoint) < 10f)
                {
                    for (int i = 0; i < 8; i++)
                    {
                        if (Physics.Raycast(Vector3.Lerp(NodeB, NodeA, i / 8) + (Vector3.up * 200f), Vector3.down, out hit))
                        {
                            path.Add(hit.point);
                        }
                    }

                }
            }
            return path;
        }

        public List<Vector3> getNeighbors(Vector3 point)
        {
            List<Vector3> neighbors = new List<Vector3>();
            foreach (GraphModel.Edge edge in edges)
            {
                Vector3 NodeA = new Vector3(edge.NodeA.X * 15, 0, edge.NodeA.Y * 15);
                Vector3 NodeB = new Vector3(edge.NodeB.X * 15, 0, edge.NodeB.Y * 15);
                Vector3 ComparePoint = new Vector3(point.x, 0, point.z);
                RaycastHit hit;
                if (Vector3.Distance(NodeA, ComparePoint) < 10f)
                {
                    //lerp behind nodeA using lerp unclamped
                    if (Physics.Raycast(Vector3.LerpUnclamped(NodeA, NodeB, -0.1f) + (Vector3.up * 200f), Vector3.down, out hit))
                    {
                        neighbors.Add(hit.point);
                    }
                }
                if (Vector3.Distance(NodeB, ComparePoint) < 10f)
                {
                    //lerp ahead of nodeB using lerp unclamped
                    if (Physics.Raycast(Vector3.LerpUnclamped(NodeA, NodeB, 1.1f) + (Vector3.up * 200f), Vector3.down, out hit))
                    {
                        neighbors.Add(hit.point);
                    }
                }
            }
            return neighbors;
        }
    }
}
