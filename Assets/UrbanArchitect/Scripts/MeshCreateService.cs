using MeshGeneration;
using RickysSoftware;
using System.Collections.Generic;
using Szuszi;
using Unity.VisualScripting;
using UnityEngine;

namespace Services
{
    static class MeshCreateService
    {
        public static Mesh GenerateRoadMesh(int mapSize)
        {
            Mesh roadMesh = new Mesh();

            roadMesh.vertices = new[]
            {
                new Vector3(mapSize, 0f, mapSize),
                new Vector3(-mapSize, 0f, mapSize),
                new Vector3(mapSize, 0f, -mapSize),
                new Vector3(-mapSize, 0f, -mapSize)
            };

            roadMesh.triangles = new []
            {
                0, 2, 1,
                2, 3, 1
            };

            roadMesh.RecalculateNormals();

            return roadMesh;
        }

        public static Mesh GenerateBlockMesh(BlockMesh block, int subdivisions, float width, float h)
        {
            Mesh lMesh = new Mesh();

            List<Vector3> vertices = new List<Vector3>();
            List<int> triangles = new List<int>();
            List<Vector2> uvs = new List<Vector2>();
            int vertexIndex = 0;

            List<Vector3> perimeterPoints = GetPerimeterPoints(block);

            GenerateSideFaces(
                perimeterPoints,
                h,
                subdivisions * 2,
                vertices,
                triangles,
                uvs,
                ref vertexIndex,
                IsClockwise(perimeterPoints),
                width
            );

            lMesh.vertices = vertices.ToArray();
            lMesh.triangles = triangles.ToArray();
            lMesh.uv = uvs.ToArray();

            lMesh.RecalculateNormals();
            lMesh.RecalculateTangents();
            lMesh.name = "swMesh";

            return lMesh;
        }

        static void GenerateSideFaces(
            List<Vector3> points,
            float blockHeight,
            int subdivisions,
            List<Vector3> vertices,
            List<int> triangles,
            List<Vector2> uvs,
            ref int vertexIndex,
            bool isClockwise,
            float width
        )
        {
            int pointCount = points.Count;

            const float textureRepeatDistance = 2f;
            float topWidth = width;
            const bool flipSideUV = true;

            List<Vector3> innerBottomCorners = new();
            List<Vector3> innerTopCorners = new();
            List<Vector3> outerTopCorners = new();
            List<Vector3> outerBottomCorners = new();

            // --- Build corner rings ---
            for (int idx = 0; idx < pointCount; idx++)
            {
                Vector3 currentPoint = points[idx];
                Vector3 nextPoint = points[(idx + 1) % pointCount];

                float terrainHeight = GetTerrainHeightAtPosition(currentPoint);

                Vector3 innerBottom = new Vector3(currentPoint.x, terrainHeight, currentPoint.z);
                Vector3 innerTop = new Vector3(currentPoint.x, terrainHeight + blockHeight, currentPoint.z);

                Vector3 prevPoint = points[(idx - 1 + pointCount) % pointCount];
                Vector3 forward1 = (currentPoint - prevPoint).normalized;
                Vector3 forward2 = (nextPoint - currentPoint).normalized;
                Vector3 cornerForward = (forward1 + forward2).normalized;

                Vector3 outward = isClockwise
                    ? Vector3.Cross(Vector3.up, cornerForward).normalized
                    : Vector3.Cross(cornerForward, Vector3.up).normalized;

                Vector3 outerTop = innerTop + outward * topWidth;
                float outerTerrainHeight = GetTerrainHeightAtPosition(outerTop);
                Vector3 outerBottom = new Vector3(outerTop.x, outerTerrainHeight, outerTop.z);

                innerBottomCorners.Add(innerBottom);
                innerTopCorners.Add(innerTop);
                outerTopCorners.Add(outerTop);
                outerBottomCorners.Add(outerBottom);
            }

            float accumulatedU = 0f;

            // --- Side faces ---
            for (int idx = 0; idx < pointCount; idx++)
            {
                int nextIdx = (idx + 1) % pointCount;

                Vector3 startInnerBottom = innerBottomCorners[idx];
                Vector3 startInnerTop = innerTopCorners[idx];
                Vector3 startOuterTop = outerTopCorners[idx];
                Vector3 startOuterBottom = outerBottomCorners[idx];

                Vector3 endInnerBottom = innerBottomCorners[nextIdx];
                Vector3 endInnerTop = innerTopCorners[nextIdx];
                Vector3 endOuterTop = outerTopCorners[nextIdx];
                Vector3 endOuterBottom = outerBottomCorners[nextIdx];

                float segmentLength = Vector3.Distance(startInnerBottom, endInnerBottom);
                float uCurrent = accumulatedU / textureRepeatDistance;
                float uNext = (accumulatedU + segmentLength) / textureRepeatDistance;

                for (int i = 0; i <= subdivisions; i++)
                {
                    float t = (float)i / subdivisions;

                    Vector3 innerBottom = Vector3.Lerp(startInnerBottom, endInnerBottom, t);
                    Vector3 innerTop = Vector3.Lerp(startInnerTop, endInnerTop, t);
                    Vector3 outerTop = Vector3.Lerp(startOuterTop, endOuterTop, t);
                    Vector3 outerBottom = Vector3.Lerp(startOuterBottom, endOuterBottom, t);

                    float uCoord = Mathf.Lerp(uCurrent, uNext, t);

                    float innerWallHeight = innerTop.y - innerBottom.y;
                    float outerWallHeight = outerTop.y - outerBottom.y;

                    float vInnerBottom = 0f;
                    float vInnerTop = innerWallHeight / textureRepeatDistance;
                    float vOuterBottom = 0f;
                    float vOuterTop = outerWallHeight / textureRepeatDistance;

                    float topOuterV = topWidth / textureRepeatDistance;

                    // Inner wall
                    int innerBottomIdx = vertices.Count;
                    int innerTopIdx = vertices.Count + 1;

                    vertices.Add(innerBottom);
                    vertices.Add(innerTop);

                    if (flipSideUV)
                    {
                        uvs.Add(new Vector2(vInnerBottom, uCoord));
                        uvs.Add(new Vector2(vInnerTop, uCoord));
                    }
                   

                    // Top strip
                    int topInnerIdx = vertices.Count;
                    int topOuterIdx = vertices.Count + 1;

                    vertices.Add(innerTop);
                    vertices.Add(outerTop);
                    uvs.Add(new Vector2(uCoord, 0f));
                    uvs.Add(new Vector2(uCoord, topOuterV));

                    // Outer wall
                    int outerTopIdx = vertices.Count;
                    int outerBottomIdx = vertices.Count + 1;

                    vertices.Add(outerTop);
                    vertices.Add(outerBottom);

                    if (flipSideUV)
                    {
                        uvs.Add(new Vector2(vOuterTop, uCoord));
                        uvs.Add(new Vector2(vOuterBottom, uCoord));
                    }
                   

                    if (i < subdivisions)
                    {
                        int nextInnerBottomIdx = innerBottomIdx + 6;
                        int nextInnerTopIdx = innerBottomIdx + 7;
                        int nextTopInnerIdx = innerBottomIdx + 8;
                        int nextTopOuterIdx = innerBottomIdx + 9;
                        int nextOuterTopIdx = innerBottomIdx + 10;
                        int nextOuterBottomIdx = innerBottomIdx + 11;

                        // Inner wall
                        if (isClockwise)
                        {
                            triangles.Add(innerBottomIdx);
                            triangles.Add(nextInnerBottomIdx);
                            triangles.Add(innerTopIdx);
                            triangles.Add(innerTopIdx);
                            triangles.Add(nextInnerBottomIdx);
                            triangles.Add(nextInnerTopIdx);
                        }
                        else
                        {
                            triangles.Add(innerBottomIdx);
                            triangles.Add(innerTopIdx);
                            triangles.Add(nextInnerBottomIdx);
                            triangles.Add(innerTopIdx);
                            triangles.Add(nextInnerTopIdx);
                            triangles.Add(nextInnerBottomIdx);
                        }

                        // Top face
                        triangles.Add(topInnerIdx);
                        triangles.Add(nextTopInnerIdx);
                        triangles.Add(topOuterIdx);
                        triangles.Add(topOuterIdx);
                        triangles.Add(nextTopInnerIdx);
                        triangles.Add(nextTopOuterIdx);

                        // Outer wall
                        if (!isClockwise)
                        {
                            triangles.Add(outerTopIdx);
                            triangles.Add(outerBottomIdx);
                            triangles.Add(nextOuterTopIdx);
                            triangles.Add(outerBottomIdx);
                            triangles.Add(nextOuterBottomIdx);
                            triangles.Add(nextOuterTopIdx);
                        }
                        else
                        {
                            triangles.Add(outerTopIdx);
                            triangles.Add(nextOuterTopIdx);
                            triangles.Add(outerBottomIdx);
                            triangles.Add(outerBottomIdx);
                            triangles.Add(nextOuterTopIdx);
                            triangles.Add(nextOuterBottomIdx);
                        }
                    }
                }

                accumulatedU += segmentLength;
            }

            // ===== TOP CAP UV FIX (LOCAL PROJECTION) =====
            int topCapStartIdx = vertices.Count;

            Vector3 uAxis = (innerTopCorners[1] - innerTopCorners[0]);
            uAxis.y = 0f;
            uAxis.Normalize();

            Vector3 vAxis = Vector3.Cross(Vector3.up, uAxis).normalized;
            Vector3 origin = innerTopCorners[0];

            for (int i = 0; i < pointCount; i++)
            {
                Vector3 p = innerTopCorners[i];
                vertices.Add(p);

                Vector3 rel = p - origin;
                rel.y = 0f;

                float u = Vector3.Dot(rel, uAxis) / textureRepeatDistance;
                float v = Vector3.Dot(rel, vAxis) / textureRepeatDistance;

                uvs.Add(new Vector2(u, v));
            }

            for (int i = 1; i < pointCount - 1; i++)
            {
                if (isClockwise)
                {
                    triangles.Add(topCapStartIdx);
                    triangles.Add(topCapStartIdx + i);
                    triangles.Add(topCapStartIdx + i + 1);
                }
                else
                {
                    triangles.Add(topCapStartIdx);
                    triangles.Add(topCapStartIdx + i + 1);
                    triangles.Add(topCapStartIdx + i);
                }
            }

            vertexIndex = vertices.Count;
        }

        public static List<Vector3> GetPerimeterPoints(BlockMesh block)
        {
            List<Vector3> points = new List<Vector3>();
            for (int i = 0; i < block.Block.Nodes.Count; i++)
            {
                float x = block.Block.Nodes[i].X * 15f;
                float z = block.Block.Nodes[i].Y * 15f;
                float yHeight = GetTerrainHeightAtPosition(new Vector3(x, 6000f, z));
                points.Add(new Vector3(x, yHeight, z));
            }

            bool isClockwise = IsClockwise(points);
            if (!isClockwise)
            {
                points.Reverse();
                isClockwise = true;
            }

            return points;
        }

        static bool IsClockwise(List<Vector3> points)
        {
            float sum = 0f;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 current = points[i];
                Vector3 next = points[(i + 1) % points.Count];
                sum += (next.x - current.x) * (next.z + current.z);
            }
            return sum > 0f;
        }



        static void SubdivideTriangle(Triangle t, int depth, List<Triangle> result, HashSet<Vector3> perimeterVertices, float BlockHeight)
        {
            if (depth == 0)
            {
                result.Add(t);
                return;
            }

            // Compute midpoints
            Vector3 AB = GetMidpoint(t.A, t.B);
            Vector3 AC = GetMidpoint(t.A, t.C);
            Vector3 BC = GetMidpoint(t.B, t.C);

            AB.y = GetTerrainHeightAtPosition(AB) + BlockHeight;
            AC.y = GetTerrainHeightAtPosition(AC) + BlockHeight;
            BC.y = GetTerrainHeightAtPosition(BC) + BlockHeight;

            // Create new triangles
            SubdivideTriangle(new Triangle(t.A, AB, AC), depth - 1, result, perimeterVertices, BlockHeight);
            SubdivideTriangle(new Triangle(AB, t.B, BC), depth - 1, result, perimeterVertices, BlockHeight);
            SubdivideTriangle(new Triangle(AC, BC, t.C), depth - 1, result, perimeterVertices, BlockHeight);
            SubdivideTriangle(new Triangle(AB, BC, AC), depth - 1, result, perimeterVertices, BlockHeight);
        }

        static Vector3 GetMidpoint(Vector3 v1, Vector3 v2)
        {
            // Always calculate and return the midpoint
            return (v1 + v2) * 0.5f;
        }




        public static float GetTerrainHeightAtPosition(Vector3 position)
        {
            float terrainY = 0f;
            RaycastHit[] hits = Physics.RaycastAll(position + Vector3.up * 1000f, Vector3.down);
            foreach(RaycastHit hit in hits)
            {
                if (hit.collider.GetComponent<Terrain>())
                {
                    terrainY = hit.collider.GetComponent<Terrain>().SampleHeight(hit.point);
                }
            }
            
            
            return terrainY;
        }



    }



    // Comparer for Vector3 to handle floating point precision issues
    class Vector3Comparer : IEqualityComparer<Vector3>
    {
        private const float tolerance = 0.0001f;

        public bool Equals(Vector3 v1, Vector3 v2)
        {
            return Mathf.Abs(v1.x - v2.x) < tolerance &&
                   Mathf.Abs(v1.y - v2.y) < tolerance &&
                   Mathf.Abs(v1.z - v2.z) < tolerance;
        }

        public int GetHashCode(Vector3 v)
        {
            int hash = 17;
            hash = hash * 23 + Mathf.RoundToInt(v.x / tolerance);
            hash = hash * 23 + Mathf.RoundToInt(v.y / tolerance);
            hash = hash * 23 + Mathf.RoundToInt(v.z / tolerance);
            return hash;
        }
    }

}

