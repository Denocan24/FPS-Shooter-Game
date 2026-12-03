using UnityEngine;
using System.Collections.Generic;

namespace RickysSoftware
{
    public static class MeshSubdivider
    {
        public static Mesh SubdivideMesh(Mesh mesh, int iterations = 1)
        {
            Mesh result = mesh;

            for (int iter = 0; iter < iterations; iter++)
            {
                result = SubdivideMeshOnce(result);
            }

            return result;
        }

        private static Mesh SubdivideMeshOnce(Mesh mesh)
        {
            // Get original mesh data
            Vector3[] originalVertices = mesh.vertices;
            int[] originalTriangles = mesh.triangles;
            Vector2[] originalUVs = mesh.uv;

            // Handle meshes without UVs
            bool hasUVs = originalUVs != null && originalUVs.Length == originalVertices.Length;
            if (!hasUVs)
            {
                originalUVs = new Vector2[originalVertices.Length];
            }

            // Create data structures for new mesh
            List<Vector3> newVertices = new List<Vector3>(originalVertices);
            List<Vector2> newUVs = new List<Vector2>(originalUVs);
            List<int> newTriangles = new List<int>();

            Dictionary<Edge, int> edgeVertexMap = new Dictionary<Edge, int>();

            // Iterate over each triangle
            for (int i = 0; i < originalTriangles.Length; i += 3)
            {
                int i0 = originalTriangles[i];
                int i1 = originalTriangles[i + 1];
                int i2 = originalTriangles[i + 2];

                // Get midpoints and their indices
                int m0 = GetOrCreateMidpoint(i0, i1, originalVertices, originalUVs, newVertices, newUVs, edgeVertexMap);
                int m1 = GetOrCreateMidpoint(i1, i2, originalVertices, originalUVs, newVertices, newUVs, edgeVertexMap);
                int m2 = GetOrCreateMidpoint(i2, i0, originalVertices, originalUVs, newVertices, newUVs, edgeVertexMap);

                // Create new triangles (4 triangles from 1)
                newTriangles.AddRange(new int[] { i0, m0, m2 });
                newTriangles.AddRange(new int[] { i1, m1, m0 });
                newTriangles.AddRange(new int[] { i2, m2, m1 });
                newTriangles.AddRange(new int[] { m0, m1, m2 });
            }

            // Create new mesh
            Mesh subdividedMesh = new Mesh();
            subdividedMesh.name = mesh.name + "_Subdivided";
            subdividedMesh.indexFormat = newVertices.Count > 65535
                ? UnityEngine.Rendering.IndexFormat.UInt32
                : UnityEngine.Rendering.IndexFormat.UInt16;
            subdividedMesh.SetVertices(newVertices);

            if (hasUVs)
            {
                subdividedMesh.SetUVs(0, newUVs);
            }

            subdividedMesh.SetTriangles(newTriangles, 0);
            subdividedMesh.RecalculateNormals();
            subdividedMesh.RecalculateBounds();

            if (hasUVs)
            {
                subdividedMesh.RecalculateTangents();
            }

            return subdividedMesh;
        }

        private struct Edge
        {
            public int v1;
            public int v2;

            public Edge(int a, int b)
            {
                v1 = Mathf.Min(a, b);
                v2 = Mathf.Max(a, b);
            }

            public override bool Equals(object obj)
            {
                return obj is Edge edge && v1 == edge.v1 && v2 == edge.v2;
            }

            public override int GetHashCode()
            {
                int hashCode = 17;
                hashCode = hashCode * 31 + v1.GetHashCode();
                hashCode = hashCode * 31 + v2.GetHashCode();
                return hashCode;
            }
        }

        private static int GetOrCreateMidpoint(
            int indexA, int indexB,
            Vector3[] originalVertices, Vector2[] originalUVs,
            List<Vector3> newVertices, List<Vector2> newUVs,
            Dictionary<Edge, int> edgeVertexMap)
        {
            Edge edge = new Edge(indexA, indexB);

            if (edgeVertexMap.TryGetValue(edge, out int midpointIndex))
            {
                return midpointIndex;
            }

            // Create new midpoint vertex
            Vector3 midpointVertex = (originalVertices[indexA] + originalVertices[indexB]) * 0.5f;
            Vector2 midpointUV = Vector2.zero;

            if (originalUVs.Length > 0)
            {
                midpointUV = (originalUVs[indexA] + originalUVs[indexB]) * 0.5f;
            }

            midpointIndex = newVertices.Count;
            newVertices.Add(midpointVertex);
            newUVs.Add(midpointUV);

            edgeVertexMap[edge] = midpointIndex;

            return midpointIndex;
        }
    }
}
