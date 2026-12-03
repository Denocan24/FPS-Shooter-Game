using System.Collections.Generic;
using UnityEngine;

namespace GraphModel
{
    public class Edge
    {
        public Node NodeA { get; set; }
        public Node NodeB { get; set; }
        public float width =0;

        public List<Vector3> curvePoints = new List<Vector3>();

        public float widthA;
        public float widthB;
        public bool generated = true;
        public bool oneWay;

        // OSM grade metadata is kept on the edge rather than the planar graph node.
        public int osmLayer;
        public bool osmBridge;
        public bool osmTunnel;
        public bool osmImported;

        public bool IsSameGrade(Edge other)
        {
            return other != null && osmLayer == other.osmLayer &&
                osmBridge == other.osmBridge && osmTunnel == other.osmTunnel;
        }

        public float DirRadianFromA { get; private set; }
        public float DirRadianFromB { get; private set; }

        public Edge(Node first, Node second)
        {
            SetNodes(first, second);

            first.AddEdge(this);
            second.AddEdge(this);
        }

        public void SetNodes(Node first, Node second)
        {
            NodeA = first;
            NodeB = second;
            DirRadianFromA = Mathf.Atan2(second.Y - first.Y, second.X - first.X);
            DirRadianFromB = Mathf.Atan2(first.Y - second.Y, first.X - second.X);
        }

        // ─── Equality overrides (order-independent, survives serialization) ───

        public override bool Equals(object obj)
        {
            if (obj is Edge other)
            {
                return (NodeA == other.NodeA && NodeB == other.NodeB) ||
                       (NodeA == other.NodeB && NodeB == other.NodeA);
            }
            return false;
        }

        public override int GetHashCode()
        {
            if (NodeA == null || NodeB == null) return 0;
            int ha = NodeA.GetHashCode();
            int hb = NodeB.GetHashCode();
            return ha ^ hb; // XOR is order-independent
        }

        public static bool operator ==(Edge a, Edge b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a is null || b is null) return false;
            return a.Equals(b);
        }

        public static bool operator !=(Edge a, Edge b)
        {
            return !(a == b);
        }

        // ─── Serialization helpers ───

        public int NodeAIndex;
        public int NodeBIndex;

        public void SetNodeIndices(int aIndex, int bIndex)
        {
            NodeAIndex = aIndex;
            NodeBIndex = bIndex;
        }
    }
}
