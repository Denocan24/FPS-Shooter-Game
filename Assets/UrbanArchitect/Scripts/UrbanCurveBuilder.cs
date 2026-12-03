using System;
using UnityEngine;
using GraphModel;

namespace RickysSoftware
{
    public static class UrbanCurveBuilder
    {
        public static UrbanCurve BuildForEdge(
            Edge edge,
            Func<Node, Vector3> nodeToWorld,
            int segments = 40,
            float tension = 0.5f)
        {
            if (edge == null || edge.NodeA == null || edge.NodeB == null)
                return null;

            Vector3 p1 = nodeToWorld(edge.NodeA);
            Vector3 p2 = nodeToWorld(edge.NodeB);

            Node prev = FindContinuationNeighbor(edge.NodeA, edge.NodeB, nodeToWorld);
            Node next = FindContinuationNeighbor(edge.NodeB, edge.NodeA, nodeToWorld);

            Vector3 p0 = prev != null ? nodeToWorld(prev) : p1 - (p2 - p1);
            Vector3 p3 = next != null ? nodeToWorld(next) : p2 + (p2 - p1);

            return new UrbanCurve(p0, p1, p2, p3, segments, tension);
        }

        // Picks the connected node (other than 'exclude') whose direction best
        // continues the road through 'from'. At 3/4-way intersections this avoids
        // bending the curve toward a perpendicular cross street.
        static Node FindContinuationNeighbor(Node from, Node exclude, Func<Node, Vector3> nodeToWorld)
        {
            if (from?.Edges == null) return null;

            Vector3 fromPos = nodeToWorld(from);
            Vector3 excludePos = nodeToWorld(exclude);
            Vector3 inDir = (fromPos - excludePos);
            inDir.y = 0f;
            if (inDir.sqrMagnitude > 1e-8f) inDir.Normalize();

            Node best = null;
            float bestDot = -1f;

            foreach (var e in from.Edges)
            {
                if (e == null) continue;
                Node other = e.NodeA == from ? e.NodeB : e.NodeA;
                if (other == null || other == exclude || !other.draw) continue;

                Vector3 outDir = nodeToWorld(other) - fromPos;
                outDir.y = 0f;
                if (outDir.sqrMagnitude < 1e-8f) continue;
                outDir.Normalize();

                float dot = Vector3.Dot(inDir, outDir);
                if (dot > bestDot)
                {
                    bestDot = dot;
                    best = other;
                }
            }

            return bestDot > 0.5f ? best : null;
        }
    }
}
