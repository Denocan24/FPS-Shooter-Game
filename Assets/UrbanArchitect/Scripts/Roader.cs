using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UIElements;

namespace RickysSoftware
{
    [ExecuteAlways]
    public class Roader : MonoBehaviour
    {
       

        [Header("Road")]
        
        public float roadWidth = 10.0f;                 // fallback if UrbanArchitectGenerator not present
        [Min(0.1f)] public float majorRoadWidth = 20f;
        [Min(0.1f)] public float minorRoadWidth = 10f;
        public Material roadMaterial;
        [HideInInspector]
        public Material roadMaterialFourLane;
        public Material IntersectionMaterial;

        [Header("Curves")]
        public bool curvedRoads = true;
        [Range(0f, 0.49f)] public float curveEndStraightRatio = 0.05f;
        public int curveSegments = 48;
        [Range(0f, 1f)]
        public float curveStrength = 0.2f;
        [Header("Continue Road Curves")]
        public bool curveRoadContinue = true;

        [Range(0f, 0.45f)]
        public float continueCurveEndStraightRatio = 0.05f;

        [Range(0f, 1f)]
        public float continueCurveStrength = 0.35f;

        public int continueCurveSegments = 16;

        [Header("Intersections")]
        [Range(0.4f, 1f)] public float intersectionSizeMultiplier = 0.75f;
        [Range(0.2f, 0.45f)] public float shortRoadIntersectionMaxInsetRatio = 0.35f;

        [Header("Sidewalk")]
        public bool SideWalks = true;
        public Material sideWalkMaterial;
        public float sideWalkWidth = 3.0f;
        public float sideWalkHeight = 0.2f;             // not used for top surface (only if you generate side walls)
        public float sidewalkDistanceFromRoad = 1f;     // GAP from road edge to sidewalk inner edge (meters)
        public float sidewalkIntersectionExtension = 0.75f; // Extra length at road mouths to cover small intersection gaps

        [Header("Terrain")]
        public float terrainClearance = 0.05f;

        [Header("Block Surfaces")]
        public bool generateBlockSurfaces = true;
        [Range(0, 4)] public int blockSurfaceSubdivisions = 2;
        [Min(0f)]
        [Tooltip("Vertical distance below the generated road surface used by block fill meshes.")]
        public float blockSurfaceBelowRoadOffset = 0.02f;

        [HideInInspector]
        public int smoothingIterations = 5;                  // currently unused
        [HideInInspector]
        public bool addCurb = true;
        [HideInInspector]
        public int intersectionSize = 1;                      // currently unused

        [Header("Multi-Lane")]
        [Tooltip("Number of lanes in each direction on minor roads. Total minor lanes are doubled for two-way traffic; major roads apply Major Lane Multiplier to that total.")]
        public int lanes = 1;
        [Min(2)]
        [Tooltip("Multiplier applied to the configured lane count on major roads.")]
        public int majorLaneMultiplier = 2;

        [Header("Lane Dividers")]
        public bool generateLaneDividers = true;
        public GameObject laneDividerPrefab;
        [HideInInspector]
        public Material laneDividerMaterial;
        [Tooltip("Material used by the solid center divider on major roads. Falls back to Lane Divider Material when empty.")]
        public Material majorCenterDividerMaterial;
        [Tooltip("Material used by the extruded base and sides of the major center divider.")]
        public Material majorCenterDividerBaseMaterial;
        [Min(0.01f)]
        [Tooltip("Width of the solid center divider on major roads.")]
        public float majorCenterDividerWidth = 0.2f;
        [Min(0f)]
        [Tooltip("Depth of the major center divider base below its top surface.")]
        public float majorCenterDividerBaseDepth = 0.03f;
        [Tooltip("Additional vertical offset for the solid major center divider, separate from Lane Divider Height Offset.")]
        public float majorCenterDividerHeightOffset;
        [Min(0.01f)] public float decalReferenceRoadWidth = 10f;
        [Min(0f)] public float roadDecalHeightOffset = 0.03f;
        [Tooltip("Additional vertical offset for lane-divider decals and solid major center dividers.")]
        public float laneDividerHeightOffset;
        public float laneDividerRotationOffset = 90f;
        [Range(0, 4)] public int laneDividerDecalSubdivisions = 2;

        [Header("Crosswalks")]
        public bool generateCrosswalks = true;
        public GameObject crosswalkPrefab;
        public float crosswalkOffsetFromIntersection = 1.5f;
        public float crosswalkRotationOffset;
        [Tooltip("Additional vertical offset for crosswalk decals.")]
        public float crosswalkHeightOffset;
        public float crosswalkWidthScale = 1f;
        [Range(0, 4)] public int crosswalkDecalSubdivisions = 2;
        [Min(0.01f)] public float laneDividerWidth = 0.15f;
        [Min(0.1f)] public float laneDividerDashLength = 3f;
        [Min(0f)] public float laneDividerGap = 6f;

        [Header("Advanced")]
        public int roadSubdivisions = 1;
        public int sidewalkSubdivisions = 1;
        [Min(0f)] public float meshOnTerrainUnderRoadOffset = 0.05f;
        
        public float miterLimit = 8f;

        private Mesh mesh;

        // =========================
        // Public API (same names)
        // =========================

        public float GetRoadMouthInset(float baseInset, float intersectionSidewalkInset,
            int nodeDegree, float edgeLength)
        {
            if (nodeDegree <= 1)
                return 0f;

            bool isIntersection = nodeDegree >= 3;
            float inset = baseInset + (isIntersection ? intersectionSidewalkInset : 0f);
            if (isIntersection)
                inset *= intersectionSizeMultiplier;
            float maximumRatio = isIntersection ? shortRoadIntersectionMaxInsetRatio : 0.45f;
            return Mathf.Min(inset, edgeLength * maximumRatio);
        }

        public void GenerateRoad(List<CenterBoolPair> pairs, bool main, string roadName, float roadWdh)
        {
            if (!TryBuildCenterline(pairs, out var centerline))
                return;
            roadMaterialFourLane = roadMaterial;
            // Conform centerline to terrain
            ConformPointsToTerrain(centerline, terrainClearance);

            float roadW = roadWidth; // FULL width in meters
            if (roadWdh > 0) 
            {
                roadW = roadWdh;
            }

            int laneCount = GetConfiguredLaneCount(main);
            GenerateLaneMeshes(centerline, roadW, laneCount, main, roadName);
            GenerateLaneDividers(centerline, roadW, laneCount, main, roadName);

            if (SideWalks)
            {
                //GenerateCurbsAlongRoadEdges(centerline, roadW, roadW, 0.2f);
                GenerateSidewalkContinue(pairs, false, sideWalkWidth, sideWalkWidth, right: true, false,
                    roadWidthStartOverride: roadW, roadWidthEndOverride: roadW);
                GenerateSidewalkContinue(pairs, false, sideWalkWidth, sideWalkWidth, right: false, false,
                    roadWidthStartOverride: roadW, roadWidthEndOverride: roadW);
            }
        }

        public float off_test_multu = 1;

        //extrude base from upper mesh
        public void extrudeRoadOrSideWalkMesh(GameObject meshHolder, float height, float heightOffset)
        {
            MeshFilter rootMeshFilter = meshHolder.GetComponent<MeshFilter>();
            if (rootMeshFilter == null || rootMeshFilter.sharedMesh == null)
                return;

            MeshRenderer rootRenderer = rootMeshFilter.GetComponent<MeshRenderer>();

            Mesh sourceMesh = rootMeshFilter.sharedMesh;
            Vector3[] sourceVertices = sourceMesh.vertices;
            int[] sourceTriangles = sourceMesh.triangles;

            if (sourceVertices == null || sourceVertices.Length == 0)
                return;

            if (sourceTriangles == null || sourceTriangles.Length == 0)
                return;

            GameObject baseObject = CreateExtrudedBaseFromMesh(sourceMesh, height, heightOffset);

            baseObject.name = "Base_UA";
            baseObject.transform.SetParent(meshHolder.transform, false);

            if (rootRenderer != null)
            {
                MeshRenderer baseRenderer = baseObject.GetComponent<MeshRenderer>();
                if (baseRenderer != null)
                    baseRenderer.sharedMaterial = rootRenderer.sharedMaterial;
            }

            baseObject.transform.localPosition = Vector3.zero;
            baseObject.transform.localRotation = Quaternion.identity;
            baseObject.transform.localScale = Vector3.one;
        }
        private GameObject CreateExtrudedBaseFromMesh(Mesh sourceMesh, float height, float heightOffset)
        {
            GameObject baseObject = new GameObject();

            MeshFilter meshFilter = baseObject.AddComponent<MeshFilter>();
            MeshRenderer meshRenderer = baseObject.AddComponent<MeshRenderer>();

            Vector3[] srcVerts = sourceMesh.vertices;
            int[] srcTris = sourceMesh.triangles;
            Vector2[] srcUVs = sourceMesh.uv;

            int vertCount = srcVerts.Length;

            if (srcVerts == null || srcVerts.Length == 0)
                return baseObject;

            if (srcTris == null || srcTris.Length == 0)
                return baseObject;

            float topOffset = -heightOffset;
            float bottomOffset = -heightOffset - height;

            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();

            // ------------------------------------------------------------
            // Bottom face vertices
            // ------------------------------------------------------------
            int bottomStart = verts.Count;

            for (int i = 0; i < vertCount; i++)
            {
                Vector3 v = srcVerts[i];
                Vector3 bottom = new Vector3(v.x, v.y + bottomOffset, v.z);

                verts.Add(bottom);

                if (srcUVs != null && srcUVs.Length == vertCount)
                    uvs.Add(srcUVs[i]);
                else
                    uvs.Add(new Vector2(v.x, v.z));
            }

            // Bottom face: duplicate original triangles flipped downward.
            for (int i = 0; i < srcTris.Length; i += 3)
            {
                int a = srcTris[i];
                int b = srcTris[i + 1];
                int c = srcTris[i + 2];

                tris.Add(bottomStart + a);
                tris.Add(bottomStart + c);
                tris.Add(bottomStart + b);
            }

            // ------------------------------------------------------------
            // Boundary edge detection using welded / quantized positions
            // This is the important fix for curved sidewalk patches.
            // ------------------------------------------------------------
            float weldEpsilon = 0.001f;

            Dictionary<Vector3Int, int> weldedIndexByKey = new Dictionary<Vector3Int, int>();
            List<Vector3> weldedVerts = new List<Vector3>();
            int[] weldedIndexForSourceVert = new int[vertCount];

            Vector3Int GetWeldKey(Vector3 v)
            {
                return new Vector3Int(
                    Mathf.RoundToInt(v.x / weldEpsilon),
                    Mathf.RoundToInt(v.y / weldEpsilon),
                    Mathf.RoundToInt(v.z / weldEpsilon)
                );
            }

            for (int i = 0; i < vertCount; i++)
            {
                Vector3Int key = GetWeldKey(srcVerts[i]);

                if (!weldedIndexByKey.TryGetValue(key, out int weldedIndex))
                {
                    weldedIndex = weldedVerts.Count;
                    weldedIndexByKey.Add(key, weldedIndex);
                    weldedVerts.Add(srcVerts[i]);
                }

                weldedIndexForSourceVert[i] = weldedIndex;
            }

            Dictionary<EdgeKey, EdgeData> edgeMap = new Dictionary<EdgeKey, EdgeData>();

            for (int i = 0; i < srcTris.Length; i += 3)
            {
                int a = weldedIndexForSourceVert[srcTris[i]];
                int b = weldedIndexForSourceVert[srcTris[i + 1]];
                int c = weldedIndexForSourceVert[srcTris[i + 2]];

                if (a == b || b == c || c == a)
                    continue;

                AddEdge(edgeMap, a, b);
                AddEdge(edgeMap, b, c);
                AddEdge(edgeMap, c, a);
            }

            // ------------------------------------------------------------
            // Side walls
            // ------------------------------------------------------------
            float sideUVRepeatEveryMeters = 4f;
            float heightUVRepeatEveryMeters = 4f;

            foreach (var kv in edgeMap)
            {
                if (kv.Value.count != 1)
                    continue;

                int a = kv.Value.a;
                int b = kv.Value.b;

                Vector3 srcA = weldedVerts[a];
                Vector3 srcB = weldedVerts[b];

                Vector3 aTop = new Vector3(srcA.x, srcA.y + topOffset, srcA.z);
                Vector3 bTop = new Vector3(srcB.x, srcB.y + topOffset, srcB.z);
                Vector3 aBottom = new Vector3(srcA.x, srcA.y + bottomOffset, srcA.z);
                Vector3 bBottom = new Vector3(srcB.x, srcB.y + bottomOffset, srcB.z);

                Vector3 flatA = srcA;
                Vector3 flatB = srcB;
                flatA.y = 0f;
                flatB.y = 0f;

                float edgeLength = Vector3.Distance(flatA, flatB);

                if (edgeLength < 0.0001f)
                    continue;

                float u0 = 0f;
                float u1 = sideUVRepeatEveryMeters <= 0.0001f
                    ? edgeLength
                    : edgeLength / sideUVRepeatEveryMeters;

                float v0 = 0f;
                float v1 = heightUVRepeatEveryMeters <= 0.0001f
                    ? Mathf.Abs(height)
                    : Mathf.Abs(height) / heightUVRepeatEveryMeters;

                int sideStart = verts.Count;

                verts.Add(aTop);
                verts.Add(aBottom);
                verts.Add(bTop);
                verts.Add(bBottom);

                uvs.Add(new Vector2(u0, v1));
                uvs.Add(new Vector2(u0, v0));
                uvs.Add(new Vector2(u1, v1));
                uvs.Add(new Vector2(u1, v0));

                tris.Add(sideStart + 0);
                tris.Add(sideStart + 1);
                tris.Add(sideStart + 2);

                tris.Add(sideStart + 2);
                tris.Add(sideStart + 1);
                tris.Add(sideStart + 3);
            }

            Mesh mesh = new Mesh();

            if (verts.Count > 65535)
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);

            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();

            meshFilter.sharedMesh = mesh;

            return baseObject;
        }
        private struct EdgeKey
        {
            public int min;
            public int max;

            public EdgeKey(int a, int b)
            {
                min = Mathf.Min(a, b);
                max = Mathf.Max(a, b);
            }

            public override bool Equals(object obj)
            {
                if (!(obj is EdgeKey))
                    return false;

                EdgeKey other = (EdgeKey)obj;
                return min == other.min && max == other.max;
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    return (min * 397) ^ max;
                }
            }
        }

        private struct EdgeData
        {
            public int a;
            public int b;
            public int count;

            public EdgeData(int a, int b)
            {
                this.a = a;
                this.b = b;
                this.count = 1;
            }
        }

        private void AddEdge(Dictionary<EdgeKey, EdgeData> edgeMap, int a, int b)
        {
            EdgeKey key = new EdgeKey(a, b);

            if (edgeMap.TryGetValue(key, out EdgeData data))
            {
                data.count++;
                edgeMap[key] = data;
            }
            else
            {
                edgeMap[key] = new EdgeData(a, b);
            }
        }
        private void ApplyCubeProjectionUVs(Mesh mesh, float uvScale = 1f)
        {
            if (mesh == null)
                return;

            Vector3[] vertices = mesh.vertices;
            int[] triangles = mesh.triangles;
            Vector2[] uvs = new Vector2[vertices.Length];

            if (vertices == null || vertices.Length == 0)
                return;

            if (triangles == null || triangles.Length == 0)
                return;

            for (int i = 0; i < triangles.Length; i += 3)
            {
                int i0 = triangles[i];
                int i1 = triangles[i + 1];
                int i2 = triangles[i + 2];

                Vector3 v0 = vertices[i0];
                Vector3 v1 = vertices[i1];
                Vector3 v2 = vertices[i2];

                Vector3 normal = Vector3.Cross(v1 - v0, v2 - v0).normalized;

                float absX = Mathf.Abs(normal.x);
                float absY = Mathf.Abs(normal.y);
                float absZ = Mathf.Abs(normal.z);

                Vector2 uv0;
                Vector2 uv1;
                Vector2 uv2;

                // Project by dominant normal axis.
                // Y-facing surfaces use XZ.
                // X-facing surfaces use ZY.
                // Z-facing surfaces use XY.
                if (absY >= absX && absY >= absZ)
                {
                    uv0 = new Vector2(v0.x, v0.z) * uvScale;
                    uv1 = new Vector2(v1.x, v1.z) * uvScale;
                    uv2 = new Vector2(v2.x, v2.z) * uvScale;
                }
                else if (absX >= absY && absX >= absZ)
                {
                    uv0 = new Vector2(v0.z, v0.y) * uvScale;
                    uv1 = new Vector2(v1.z, v1.y) * uvScale;
                    uv2 = new Vector2(v2.z, v2.y) * uvScale;
                }
                else
                {
                    uv0 = new Vector2(v0.x, v0.y) * uvScale;
                    uv1 = new Vector2(v1.x, v1.y) * uvScale;
                    uv2 = new Vector2(v2.x, v2.y) * uvScale;
                }

                uvs[i0] = uv0;
                uvs[i1] = uv1;
                uvs[i2] = uv2;
            }

            mesh.uv = uvs;
        }

        private bool TryBuildContinueCenterline(List<CenterBoolPair> pairs, out List<Vector3> centerline)
        {
            centerline = null;

            if (pairs == null || pairs.Count < 2)
                return false;

            // If disabled, use whatever the main centerline builder does.
            if (!curveRoadContinue)
                return TryBuildCenterline(pairs, out centerline);

            // For 2-point continues, there is no bend information.
            // Use the existing centerline builder, which may use the UrbanCurve if available.
            if (pairs.Count == 2)
            {
                if (!TryBuildCenterline(pairs, out var baseLine))
                    return false;

                centerline = DeduplicateConsecutive(baseLine, 0.01f);
                return centerline.Count >= 2;
            }

            // For 3+ points, create a smooth curve through the connector points
            // while preserving straight mouths at the beginning and end.
            List<Vector3> raw = new List<Vector3>();

            for (int i = 0; i < pairs.Count; i++)
            {
                raw.Add(pairs[i].Center);
            }

            raw = DeduplicateConsecutive(raw, 0.01f);

            if (raw.Count < 2)
                return false;

            if (raw.Count == 2)
            {
                centerline = raw;
                return true;
            }

            centerline = BuildSoftContinueCurve(
                raw,
                continueCurveEndStraightRatio,
                continueCurveStrength,
                continueCurveSegments
            );

            centerline = DeduplicateConsecutive(centerline, 0.01f);

            return centerline.Count >= 2;
        }

        public bool TryGetContinueCenterline(List<CenterBoolPair> pairs, out List<Vector3> centerline)
        {
            return TryBuildContinueCenterline(pairs, out centerline);
        }
        private List<Vector3> BuildSoftContinueCurve(
    List<Vector3> controlPoints,
    float straightRatio,
    float strength,
    int segmentsPerSpan)
        {
            List<Vector3> result = new List<Vector3>();

            if (controlPoints == null || controlPoints.Count < 2)
                return result;

            if (controlPoints.Count == 2)
            {
                result.Add(controlPoints[0]);
                result.Add(controlPoints[1]);
                return result;
            }

            straightRatio = Mathf.Clamp(straightRatio, 0f, 0.45f);
            strength = Mathf.Clamp01(strength);
            segmentsPerSpan = Mathf.Max(4, segmentsPerSpan);

            Vector3 start = controlPoints[0];
            Vector3 end = controlPoints[controlPoints.Count - 1];

            Vector3 startDir = controlPoints[1] - controlPoints[0];
            Vector3 endDir = controlPoints[controlPoints.Count - 1] - controlPoints[controlPoints.Count - 2];

            startDir.y = 0f;
            endDir.y = 0f;

            if (startDir.sqrMagnitude < 0.0001f || endDir.sqrMagnitude < 0.0001f)
            {
                result.AddRange(controlPoints);
                return result;
            }

            startDir.Normalize();
            endDir.Normalize();

            float firstLen = Vector3.Distance(
                new Vector3(controlPoints[0].x, 0f, controlPoints[0].z),
                new Vector3(controlPoints[1].x, 0f, controlPoints[1].z)
            );

            float lastLen = Vector3.Distance(
                new Vector3(controlPoints[controlPoints.Count - 2].x, 0f, controlPoints[controlPoints.Count - 2].z),
                new Vector3(controlPoints[controlPoints.Count - 1].x, 0f, controlPoints[controlPoints.Count - 1].z)
            );

            float startStraightLength = firstLen * straightRatio;
            float endStraightLength = lastLen * straightRatio;

            Vector3 startStraightEnd = start + startDir * startStraightLength;
            Vector3 endStraightStart = end - endDir * endStraightLength;

            startStraightEnd.y = Mathf.Lerp(controlPoints[0].y, controlPoints[1].y, straightRatio);
            endStraightStart.y = Mathf.Lerp(controlPoints[controlPoints.Count - 1].y, controlPoints[controlPoints.Count - 2].y, straightRatio);

            // Build modified control points:
            // start -> straight endpoint -> softened inner points -> straight start -> end
            List<Vector3> smoothControls = new List<Vector3>();
            smoothControls.Add(start);
            smoothControls.Add(startStraightEnd);

            for (int i = 1; i < controlPoints.Count - 1; i++)
            {
                Vector3 original = controlPoints[i];

                // Pull internal points slightly toward the average of neighbors.
                Vector3 average = (controlPoints[i - 1] + controlPoints[i + 1]) * 0.5f;

                Vector3 softened = Vector3.Lerp(original, average, strength);
                softened.y = original.y;

                smoothControls.Add(softened);
            }

            smoothControls.Add(endStraightStart);
            smoothControls.Add(end);

            result.Add(start);
            result.Add(startStraightEnd);

            // Catmull-Rom through the interior controls.
            for (int i = 1; i < smoothControls.Count - 2; i++)
            {
                Vector3 p0 = smoothControls[i - 1];
                Vector3 p1 = smoothControls[i];
                Vector3 p2 = smoothControls[i + 1];
                Vector3 p3 = smoothControls[i + 2];

                for (int s = 1; s <= segmentsPerSpan; s++)
                {
                    float t = s / (float)segmentsPerSpan;
                    Vector3 p = EvaluateCatmullRom(p0, p1, p2, p3, t);

                    result.Add(p);
                }
            }

            result.Add(endStraightStart);
            result.Add(end);

            return DeduplicateConsecutive(result, 0.01f);
        }
        private Vector3 EvaluateCatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            t = Mathf.Clamp01(t);

            float t2 = t * t;
            float t3 = t2 * t;

            return 0.5f * (
                (2f * p1) +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t3
            );
        }
        public void GenerateRoadContinue(List<CenterBoolPair> pairs, bool main, float width1, float width2)
        {
            if (!TryBuildContinueCenterline(pairs, out var centerline))
                return;

            if (centerline == null || centerline.Count < 2)
                return;

            centerline = DeduplicateConsecutive(centerline, 0.01f);

            if (centerline.Count < 2)
                return;

            ConformPointsToTerrain(centerline, terrainClearance);

            // If caller passes 0, fall back to the major/minor width policy.
            // width1 and width2 are FULL widths.
            float wStart = width1;
            float wEnd = width2;

            int laneCount = GetConfiguredLaneCount(main);
            GenerateLaneMeshes(centerline, wStart, laneCount, main, "Continue", wEnd);
            GenerateLaneDividers(centerline, wStart, laneCount, main, "Continue", wEnd);

            if (SideWalks)
            {
                float sidewalkRoadWStart = wStart > 0f ? wStart : GetRoadWidth(main);
                float sidewalkRoadWEnd = wEnd > 0f ? wEnd : GetRoadWidth(main);

                // Right Side
                GenerateSidewalkContinue(pairs, main, sideWalkWidth, sideWalkWidth, true, true,
                    sidewalkRoadWStart, sidewalkRoadWEnd);

                // Left Side
                GenerateSidewalkContinue(pairs, main, sideWalkWidth, sideWalkWidth,false, true,
                    sidewalkRoadWStart, sidewalkRoadWEnd);
               
            }
        }
        /// <summary>
        /// Extracts sidewalk pairs from the road mesh using bounding box logic.
        /// </summary>
        public Dictionary<string, List<CenterBoolPair>> SideWalkPairs(Mesh roadMesh)
        {
            Dictionary<string, List<CenterBoolPair>> result = new Dictionary<string, List<CenterBoolPair>>();

            // Initialize lists for all 6 sections
            string[] keys = { "UpperRightCorner", "RightEdge", "LowerRightCorner", "UpperLeftCorner", "LeftEdge", "LowerLeftCorner" };
            foreach (string key in keys)
            {
                result[key] = new List<CenterBoolPair>();
            }

            // 1. Get Mesh Bounds
            Bounds bounds = roadMesh.bounds;
            Vector3 center = bounds.center;
            Vector3 extents = bounds.extents;

            // 2. Define dimensions
            // "Make the size half of roadWidth" -> extents.x is half the total width
            float halfRoadWidth = extents.x;

            // Helper to create a bound centered at a specific offset from the mesh center
            Bounds CreateBounds(Vector3 offsetFromCenter, Vector3 size)
            {
                return new Bounds(center + offsetFromCenter, size);
            }

            // 3. Create the Bounds based on your logic
            // "Go from the center... to the upper corner" -> +X, +Z
            Bounds upperRightCornerBounds = CreateBounds(
                new Vector3(extents.x, 0, extents.z),
                new Vector3(halfRoadWidth, 0, halfRoadWidth)
            );

            // "Go down from that corner to the center but stay on that edge. Go down the same amount as the center is down."
            // This implies the edge bound spans the full length, minus the corners.
            // Center of Right Edge is at +X, 0Z.
            Bounds centerRightBounds = CreateBounds(
                new Vector3(extents.x, 0, 0),
                new Vector3(halfRoadWidth, 0, (extents.z * 2) - halfRoadWidth)
            );

            // "Do the bottom right corner similarly" -> +X, -Z
            Bounds lowerRightCornerBounds = CreateBounds(
                new Vector3(extents.x, 0, -extents.z),
                new Vector3(halfRoadWidth, 0, halfRoadWidth)
            );

            // "Do the left side the same way" -> -X
            Bounds upperLeftCornerBounds = CreateBounds(
                new Vector3(-extents.x, 0, extents.z),
                new Vector3(halfRoadWidth, 0, halfRoadWidth)
            );

            Bounds centerLeftBounds = CreateBounds(
                new Vector3(-extents.x, 0, 0),
                new Vector3(halfRoadWidth, 0, (extents.z * 2) - halfRoadWidth)
            );

            Bounds lowerLeftCornerBounds = CreateBounds(
                new Vector3(-extents.x, 0, -extents.z),
                new Vector3(halfRoadWidth, 0, halfRoadWidth)
            );

            // 4. Loop through vertices and assign to lists
            Vector3[] verts = roadMesh.vertices;

            foreach (Vector3 v in verts)
            {
                // Check Corners First (Priority)
                if (upperRightCornerBounds.Contains(v))
                {
                    CenterBoolPair p = new CenterBoolPair { Center = v};
                    result["UpperRightCorner"].Add(p);
                    continue;
                }
                if (lowerRightCornerBounds.Contains(v))
                {
                    CenterBoolPair p = new CenterBoolPair { Center = v};
                    result["LowerRightCorner"].Add(p);
                    continue;
                }
                if (upperLeftCornerBounds.Contains(v))
                {
                    CenterBoolPair p = new CenterBoolPair { Center = v };
                    result["UpperLeftCorner"].Add(p);
                    continue;
                }
                if (lowerLeftCornerBounds.Contains(v))
                {
                    CenterBoolPair p = new CenterBoolPair { Center = v};
                    result["LowerLeftCorner"].Add(p);
                    continue;
                }

                // Check Edges Second
                if (centerRightBounds.Contains(v))
                {
                    CenterBoolPair p = new CenterBoolPair { Center = v};
                    result["RightEdge"].Add(p);
                    continue;
                }
                if (centerLeftBounds.Contains(v))
                {
                    CenterBoolPair p = new CenterBoolPair { Center = v};
                    result["LeftEdge"].Add(p);
                    continue;
                }
            }

            return result;
        }


        public void GenerateSidewalkContinueNew(List<CenterBoolPair> pairs, bool main, float width1, float width2)
        {
            if (!TryBuildContinueCenterline(pairs, out var centerline))
                return;

            

            centerline = DeduplicateConsecutive(centerline, 0.01f);

            

            ConformPointsToTerrain(centerline, terrainClearance);

            // If caller passes 0, fall back to the major/minor width policy.
            // width1 and width2 are FULL widths.
            

            Mesh mesh = BuildCenteredStripMesh(
                centerline: centerline,
                widthStart: sideWalkWidth,
                widthEnd: sideWalkWidth,
                uvRepeatEveryMeters: 5f,
                miterLimit: miterLimit
            );

            if (mesh == null)
                return;

            mesh = SubdivideSafe(mesh, roadSubdivisions);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.name = "Sidewalk Mesh Continue";

            CreateGameObjectSideWalk(mesh, mesh.name);

            float multiMain = main ? 2f : 1f;

           
        }

        private bool IsFiniteVector3(Vector3 v)
        {
            return
                float.IsFinite(v.x) &&
                float.IsFinite(v.y) &&
                float.IsFinite(v.z);
        }

        private Vector3 GetCenterlineSideNormal(List<Vector3> centerline, int index, float sideSign)
        {
            if (centerline == null || centerline.Count < 2)
                return Vector3.right * sideSign;

            int count = centerline.Count;

            Vector3 dir;

            if (index <= 0)
                dir = centerline[1] - centerline[0];
            else if (index >= count - 1)
                dir = centerline[count - 1] - centerline[count - 2];
            else
                dir = centerline[index + 1] - centerline[index - 1];

            dir.y = 0f;

            if (dir.sqrMagnitude < 0.0001f)
                dir = Vector3.forward;

            dir.Normalize();

            return new Vector3(dir.z, 0f, -dir.x).normalized * sideSign;
        }
        private float Cross2D(Vector2 a, Vector2 b)
        {
            return a.x * b.y - a.y * b.x;
        }

        private bool TryLineIntersectionXZ(
    Vector3 a0,
    Vector3 a1,
    Vector3 b0,
    Vector3 b1,
    out Vector3 intersection)
        {
            intersection = Vector3.zero;

            Vector2 p = new Vector2(a0.x, a0.z);
            Vector2 r = new Vector2(a1.x - a0.x, a1.z - a0.z);

            Vector2 q = new Vector2(b0.x, b0.z);
            Vector2 s = new Vector2(b1.x - b0.x, b1.z - b0.z);

            float rxs = Cross2D(r, s);

            if (Mathf.Abs(rxs) < 0.000001f)
                return false;

            Vector2 qMinusP = q - p;
            float t = Cross2D(qMinusP, s) / rxs;

            Vector2 hit = p + t * r;

            intersection = new Vector3(hit.x, a0.y, hit.y);
            return true;
        }

        private Vector3 GetOffsetLineIntersectionAtCorner(
    Vector3 prev,
    Vector3 curr,
    Vector3 next,
    float prevOffset,
    float currOffset,
    float nextOffset,
    float sideSign)
        {
            Vector3 dirA = curr - prev;
            Vector3 dirB = next - curr;

            dirA.y = 0f;
            dirB.y = 0f;

            if (dirA.sqrMagnitude < 0.0001f || dirB.sqrMagnitude < 0.0001f)
                return Vector3.positiveInfinity;

            dirA.Normalize();
            dirB.Normalize();

            Vector3 normalA = new Vector3(dirA.z, 0f, -dirA.x).normalized * sideSign;
            Vector3 normalB = new Vector3(dirB.z, 0f, -dirB.x).normalized * sideSign;

            // Use average offsets per adjacent segment. This handles roads/sidewalks
            // whose widths vary from start to end.
            float offsetA = (prevOffset + currOffset) * 0.5f;
            float offsetB = (currOffset + nextOffset) * 0.5f;

            Vector3 a0 = prev + normalA * offsetA;
            Vector3 a1 = curr + normalA * offsetA;

            Vector3 b0 = curr + normalB * offsetB;
            Vector3 b1 = next + normalB * offsetB;

            if (TryLineIntersectionXZ(a0, a1, b0, b1, out Vector3 intersection))
            {
                intersection.y = curr.y;
                return intersection;
            }

            return Vector3.positiveInfinity;
        }
        private Mesh BuildSidewalkBandFromRoadEdge(
        List<Vector3> centerline,
        float roadHalfWidthStart,
        float roadHalfWidthEnd,
        float sidewalkWidthStart,
        float sidewalkWidthEnd,
        float gapFromRoadEdge,
        float sideSign,
        float uvRepeatEveryMeters)
        {
            if (centerline == null || centerline.Count < 2)
                return null;

            // Subdivide centerline so even straight segments produce enough
            // offset columns to keep corners well-formed.
            float subdivLen = Mathf.Min(Mathf.Max(sidewalkWidthStart, sidewalkWidthEnd, 2f), 5f);
            if (TrySubdivideCenterline(centerline, subdivLen, out var subdivided))
                centerline = subdivided;

            int count = centerline.Count;

            List<Vector3> vertices = new List<Vector3>();
            List<int> triangles = new List<int>();
            List<Vector2> uvs = new List<Vector2>();

            roadHalfWidthStart = Mathf.Max(0f, roadHalfWidthStart);
            roadHalfWidthEnd = Mathf.Max(0f, roadHalfWidthEnd);

            sidewalkWidthStart = Mathf.Max(0.01f, sidewalkWidthStart);
            sidewalkWidthEnd = Mathf.Max(0.01f, sidewalkWidthEnd);

            gapFromRoadEdge = Mathf.Max(0f, gapFromRoadEdge);

            List<Vector3> innerPoints = new List<Vector3>();
            List<Vector3> outerPoints = new List<Vector3>();
            List<float> sidewalkWidths = new List<float>();
            List<float> uCoords = new List<float>();

            float uDist = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = count <= 1 ? 0f : i / (float)(count - 1);

                float roadHalfWidth = Mathf.Lerp(roadHalfWidthStart, roadHalfWidthEnd, t);
                float sidewalkWidth = Mathf.Lerp(sidewalkWidthStart, sidewalkWidthEnd, t);

                float innerOffset = roadHalfWidth + gapFromRoadEdge;
                float outerOffset = roadHalfWidth + gapFromRoadEdge + sidewalkWidth;

                if (i > 0)
                {
                    Vector3 prev = centerline[i - 1];
                    Vector3 curr = centerline[i];

                    prev.y = 0f;
                    curr.y = 0f;

                    uDist += Vector3.Distance(prev, curr);
                }

                float u = uvRepeatEveryMeters <= 0.0001f
                    ? uDist
                    : uDist / uvRepeatEveryMeters;

                Vector3 p = centerline[i];

                if (i == 0 || i == count - 1)
                {
                    Vector3 dir;

                    if (i == 0)
                        dir = centerline[1] - centerline[0];
                    else
                        dir = centerline[count - 1] - centerline[count - 2];

                    dir.y = 0f;

                    if (dir.sqrMagnitude < 0.0001f)
                        dir = Vector3.forward;

                    dir.Normalize();

                    Vector3 normal = new Vector3(dir.z, 0f, -dir.x).normalized * sideSign;

                    Vector3 innerPoint = p + normal * innerOffset;
                    Vector3 outerPoint = p + normal * outerOffset;

                    innerPoints.Add(innerPoint);
                    outerPoints.Add(outerPoint);
                    sidewalkWidths.Add(sidewalkWidth);
                    uCoords.Add(u);
                    continue;
                }

                Vector3 prevDir = centerline[i] - centerline[i - 1];
                Vector3 nextDir = centerline[i + 1] - centerline[i];

                prevDir.y = 0f;
                nextDir.y = 0f;

                if (prevDir.sqrMagnitude < 0.0001f)
                    prevDir = Vector3.forward;

                if (nextDir.sqrMagnitude < 0.0001f)
                    nextDir = prevDir;

                prevDir.Normalize();
                nextDir.Normalize();

                Vector3 prevNormal = new Vector3(prevDir.z, 0f, -prevDir.x).normalized * sideSign;
                Vector3 nextNormal = new Vector3(nextDir.z, 0f, -nextDir.x).normalized * sideSign;

                // Keep the corner columns apart along the road. Columns stacked at the
                // exact bend point create folded fan triangles on short 90-degree turns.
                float previousLength = Vector3.Distance(centerline[i - 1], p);
                float nextLength = Vector3.Distance(p, centerline[i + 1]);
                float cornerInset = Mathf.Min(sidewalkWidth * 0.5f, previousLength * 0.25f, nextLength * 0.25f);

                Vector3 beforeCorner = p - prevDir * cornerInset;
                Vector3 afterCorner = p + nextDir * cornerInset;

                innerPoints.Add(beforeCorner + prevNormal * innerOffset);
                outerPoints.Add(beforeCorner + prevNormal * outerOffset);
                sidewalkWidths.Add(sidewalkWidth);
                uCoords.Add(u);

                innerPoints.Add(afterCorner + nextNormal * innerOffset);
                outerPoints.Add(afterCorner + nextNormal * outerOffset);
                sidewalkWidths.Add(sidewalkWidth);
                uCoords.Add(u);
            }

            // Remove any column where inner and outer are crossed (outer is inside inner)
            for (int i = innerPoints.Count - 1; i >= 0; i--)
            {
                Vector3 innerToOuter = outerPoints[i] - innerPoints[i];
                innerToOuter.y = 0f;

                if (innerToOuter.magnitude < 0.001f)
                {
                    innerPoints.RemoveAt(i);
                    outerPoints.RemoveAt(i);
                    sidewalkWidths.RemoveAt(i);
                    uCoords.RemoveAt(i);
                }
            }

            // Remove a column when its quad would fold over: the longitudinal inner and
            // outer edges cross between it and the previous column.
            bool removed;
            do
            {
                removed = false;
                for (int i = 1; i < innerPoints.Count; i++)
                {
                    if (DoLineSegmentsCross2D(innerPoints[i - 1], innerPoints[i],
                                             outerPoints[i - 1], outerPoints[i]))
                    {
                        innerPoints.RemoveAt(i);
                        outerPoints.RemoveAt(i);
                        sidewalkWidths.RemoveAt(i);
                        uCoords.RemoveAt(i);
                        removed = true;
                        break;
                    }
                }
            } while (removed && innerPoints.Count > 2);

            if (innerPoints.Count < 2)
                return null;

            List<int> innerIndices = new List<int>();
            List<int> outerIndices = new List<int>();

            for (int i = 0; i < innerPoints.Count; i++)
            {
                int innerIndex = vertices.Count;
                int outerIndex = vertices.Count + 1;

                vertices.Add(innerPoints[i]);
                vertices.Add(outerPoints[i]);

                innerIndices.Add(innerIndex);
                outerIndices.Add(outerIndex);

                float v = sidewalkWidths[i] / 4f;

                uvs.Add(new Vector2(uCoords[i], 0f));
                uvs.Add(new Vector2(uCoords[i], v));
            }

            ConformPointsToTerrain(vertices, terrainClearance);

            // Extra lift to prevent vertices from sinking into terrain bumps
            for (int i = 0; i < vertices.Count; i++)
            {
                Vector3 v = vertices[i];
                v.y += 0.15f;
                vertices[i] = v;
            }

            for (int i = 0; i < innerIndices.Count - 1; i++)
            {
                int innerA = innerIndices[i];
                int outerA = outerIndices[i];
                int innerB = innerIndices[i + 1];
                int outerB = outerIndices[i + 1];

                triangles.Add(innerA);
                triangles.Add(outerA);
                triangles.Add(innerB);

                triangles.Add(innerB);
                triangles.Add(outerA);
                triangles.Add(outerB);
            }

            if (triangles.Count < 3)
                return null;

            FixTriangleWindingToUp(vertices, triangles, Vector3.up);

            Mesh mesh = new Mesh();
            mesh.name = "Sidewalk Road Edge Band";

            if (vertices.Count > 65535)
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);

            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            return mesh;
        }

        private float TriangleArea2D(Vector3 a, Vector3 b, Vector3 c)
        {
            return Mathf.Abs((b.x - a.x) * (c.z - a.z) - (c.x - a.x) * (b.z - a.z)) * 0.5f;
        }

        // Check if two line segments cross in 2D (XZ plane)
        private bool DoLineSegmentsCross2D(Vector3 a1, Vector3 a2, Vector3 b1, Vector3 b2)
        {
            float Cross2D(Vector2 v, Vector2 w) => v.x * w.y - v.y * w.x;

            Vector2 a1_2d = new Vector2(a1.x, a1.z);
            Vector2 a2_2d = new Vector2(a2.x, a2.z);
            Vector2 b1_2d = new Vector2(b1.x, b1.z);
            Vector2 b2_2d = new Vector2(b2.x, b2.z);

            Vector2 da = a2_2d - a1_2d;
            Vector2 db = b2_2d - b1_2d;

            float cross1 = Cross2D(da, b1_2d - a1_2d);
            float cross2 = Cross2D(da, b2_2d - a1_2d);
            float cross3 = Cross2D(db, a1_2d - b1_2d);
            float cross4 = Cross2D(db, a2_2d - b1_2d);

            if (cross1 * cross2 < 0 && cross3 * cross4 < 0)
                return true;

            return false;
        }

        // 2D line intersection in XZ plane
        private bool LineLineIntersection2D(Vector3 a1, Vector3 a2, Vector3 b1, Vector3 b2, out Vector3 intersection)
        {
            intersection = Vector3.zero;

            float x1 = a1.x, z1 = a1.z;
            float x2 = a2.x, z2 = a2.z;
            float x3 = b1.x, z3 = b1.z;
            float x4 = b2.x, z4 = b2.z;

            float denominator = (x1 - x2) * (z3 - z4) - (z1 - z2) * (x3 - x4);

            if (Mathf.Abs(denominator) < 0.0001f)
                return false;

            float t = ((x1 - x3) * (z3 - z4) - (z1 - z3) * (x3 - x4)) / denominator;
            float u = -((x1 - x2) * (z1 - z3) - (z1 - z2) * (x1 - x3)) / denominator;

            if (t >= 0 && t <= 1 && u >= 0 && u <= 1)
            {
                float y = Mathf.Lerp(a1.y, a2.y, t);
                intersection = new Vector3(
                    x1 + t * (x2 - x1),
                    y,
                    z1 + t * (z2 - z1)
                );
                return true;
            }

            return false;
        }
        private Vector3 GetCenterlineTangent(List<Vector3> centerline, int index)
        {
            if (centerline == null || centerline.Count < 2)
                return Vector3.forward;

            Vector3 tangent;

            if (index <= 0)
            {
                tangent = centerline[1] - centerline[0];
            }
            else if (index >= centerline.Count - 1)
            {
                tangent = centerline[centerline.Count - 1] - centerline[centerline.Count - 2];
            }
            else
            {
                Vector3 prevDir = centerline[index] - centerline[index - 1];
                Vector3 nextDir = centerline[index + 1] - centerline[index];

                prevDir.y = 0f;
                nextDir.y = 0f;

                if (prevDir.sqrMagnitude > 0.0001f)
                    prevDir.Normalize();

                if (nextDir.sqrMagnitude > 0.0001f)
                    nextDir.Normalize();

                tangent = prevDir + nextDir;

                if (tangent.sqrMagnitude < 0.0001f)
                    tangent = nextDir.sqrMagnitude > 0.0001f ? nextDir : prevDir;
            }

            tangent.y = 0f;

            if (tangent.sqrMagnitude < 0.0001f)
                tangent = Vector3.forward;

            return tangent.normalized;
        }

        public float offsetForsidewalk = 0f;
        public void GenerateSidewalkContinue(
     List<CenterBoolPair> pairs,
     bool main,
     float width1,
     float width2,
     bool right,
     bool continu,
     float roadWidthStartOverride = -1f,
     float roadWidthEndOverride = -1f)
        {
            float sideSign = right ? 1f : -1f;

            List<Vector3> centerline;

            // Continue sidewalks should use the same curved/straight-mouth centerline
            // as GenerateRoadContinue.
            if (continu)
            {
                if (!TryBuildContinueCenterline(pairs, out centerline))
                    return;
            }
            else
            {
                if (!TryBuildCenterline(pairs, out centerline))
                    return;
            }

            if (centerline == null || centerline.Count < 2)
                return;

            centerline = DeduplicateConsecutive(centerline, 0.01f);

            if (centerline.Count < 2)
                return;

            ConformPointsToTerrain(centerline, terrainClearance);

            // Use passed-in sidewalk widths when provided.
            float sidewalkWStart = width1 > 0f ? width1 : sideWalkWidth;
            float sidewalkWEnd = width2 > 0f ? width2 : sideWalkWidth;

            // The sidewalk must offset from the ACTUAL road width used by the road mesh.
            // For continue roads, this may differ from GetRoadWidth(main).
            float fallbackRoadW = GetRoadWidth(main);

            float roadWStart = roadWidthStartOverride > 0f
                ? roadWidthStartOverride
                : fallbackRoadW;

            float roadWEnd = roadWidthEndOverride > 0f
                ? roadWidthEndOverride
                : fallbackRoadW;

            float gap = Mathf.Max(0f, sidewalkDistanceFromRoad);

            Mesh sidewalkMesh = BuildOffsetBandMesh(
                centerline: centerline,
                roadHalfWidth: roadWStart * 0.5f,
                gapFromRoadEdge: gap,
                bandWidthStart: sidewalkWStart,
                bandWidthEnd: sidewalkWEnd,
                sideSign: sideSign,
                uvRepeatEveryMeters: 5f,
                miterLimit: Mathf.Min(miterLimit, 3f),
                roadHalfWidthEnd: roadWEnd * 0.5f
            );

            if (sidewalkMesh == null)
                return;

            sidewalkMesh = SubdivideSafe(sidewalkMesh, sidewalkSubdivisions);

            sidewalkMesh.RecalculateNormals();
            sidewalkMesh.RecalculateBounds();

            sidewalkMesh.name = right ? "Sidewalk Mesh R" : "Sidewalk Mesh L";

            CreateGameObjectSideWalk(sidewalkMesh, sidewalkMesh.name);
        }
        List<CenterBoolPair> offsetPairs = new List<CenterBoolPair>();

        // =========================
        // Mesh builders (the “nice” part)
        // =========================

        private Mesh BuildCenteredStripMesh(
     List<Vector3> centerline,
     float widthStart,
     float widthEnd,
     float uvRepeatEveryMeters,
     float miterLimit
 )
        {
            if (centerline == null || centerline.Count < 2)
                return null;

            centerline = RemoveConsecutiveDuplicatePoints(centerline);
            if (centerline.Count < 2)
                return null;

            widthStart = Mathf.Max(0.01f, widthStart);
            widthEnd = Mathf.Max(0.01f, widthEnd);

            var vertices = new List<Vector3>(centerline.Count * 2);
            var uvs = new List<Vector2>(centerline.Count * 2);
            var triangles = new List<int>((centerline.Count - 1) * 6);

            float uDist = 0f;

            for (int i = 0; i < centerline.Count; i++)
            {
                float t = (centerline.Count == 1) ? 0f : (float)i / (centerline.Count - 1);
                float widthHere = Mathf.Lerp(widthStart, widthEnd, t);
                float half = widthHere * 0.5f;

                ComputeMiter(centerline, i, miterLimit, out Vector3 miter, out float miterScale);

                Vector3 p = centerline[i];

                // miter points "right" => left is p - right, right is p + right
                Vector3 left = p - miter * (half * miterScale);
                Vector3 right = p + miter * (half * miterScale);

                left.y = p.y;
                right.y = p.y;

                if (i > 0)
                {
                    Vector3 a = centerline[i - 1]; a.y = 0f;
                    Vector3 b = centerline[i]; b.y = 0f;
                    uDist += Vector3.Distance(a, b);
                }

                float u = (uvRepeatEveryMeters <= 0.0001f) ? uDist : (uDist / uvRepeatEveryMeters);

                vertices.Add(left);   // index i*2 + 0
                vertices.Add(right);  // index i*2 + 1
                uvs.Add(new Vector2(u, 0f));
                uvs.Add(new Vector2(u, 1f));

                if (i > 0)
                {
                    int a0 = (i - 1) * 2;
                    int a1 = a0 + 1;
                    int b0 = i * 2;
                    int b1 = b0 + 1;

                    // quad strip
                    triangles.Add(a0);
                    triangles.Add(a1);
                    triangles.Add(b0);

                    triangles.Add(b1);
                    triangles.Add(b0);
                    triangles.Add(a1);
                }
            }

            if (!checkverts(vertices))
            {
                Debug.LogError("Centered strip: vertices contain NaN. Aborting.");
                return null;
            }

            var m = new Mesh();
            m.name = "Strip Mesh";
            m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(vertices);
            m.SetUVs(0, uvs);
            m.SetTriangles(triangles, 0, true);

            EnsureWindingFacesUp(m);

            return m;
        }

        private List<Vector3> swCenterlineInner = new List<Vector3>();
        private List<Vector3> swCenterlineOutter = new List<Vector3>();

        private Mesh BuildOffsetBandMesh(
    List<Vector3> centerline,
    float roadHalfWidth,
    float gapFromRoadEdge,
    float bandWidthStart,
    float bandWidthEnd,
    float sideSign,                 // +1 = right side, -1 = left side (given miter points right)
    float uvRepeatEveryMeters,
    float miterLimit,
    float roadHalfWidthEnd = -1f
)
        {
            if (centerline == null || centerline.Count < 2)
                return null;

            centerline = RemoveConsecutiveDuplicatePoints(centerline);
            if (centerline.Count < 2)
                return null;

            roadHalfWidth = Mathf.Max(0f, roadHalfWidth);
            if (roadHalfWidthEnd < 0f)
                roadHalfWidthEnd = roadHalfWidth;
            roadHalfWidthEnd = Mathf.Max(0f, roadHalfWidthEnd);
            gapFromRoadEdge = Mathf.Max(0f, gapFromRoadEdge);
            bandWidthStart = Mathf.Max(0.01f, bandWidthStart);
            bandWidthEnd = Mathf.Max(0.01f, bandWidthEnd);

            var vertices = new List<Vector3>(centerline.Count * 2);
            var uvs = new List<Vector2>(centerline.Count * 2);
            var triangles = new List<int>((centerline.Count - 1) * 6);

            float uDist = 0f;

            swCenterlineOutter.Clear();
            swCenterlineInner.Clear();

            for (int i = 0; i < centerline.Count; i++)
            {
                float t = (centerline.Count == 1) ? 0f : (float)i / (centerline.Count - 1);
                float bandWidthHere = Mathf.Lerp(bandWidthStart, bandWidthEnd, t);

                float roadHalfWidthHere = Mathf.Lerp(roadHalfWidth, roadHalfWidthEnd, t);
                float inner = roadHalfWidthHere + gapFromRoadEdge;
                float outer = inner + bandWidthHere;

                ComputeMiter(centerline, i, miterLimit, out Vector3 miter, out float miterScale);

                Vector3 p = centerline[i];

                // miter points right; sideSign chooses which side of road this band lives on
                Vector3 innerPos = p + miter * (inner * miterScale) * sideSign;
                Vector3 outerPos = p + miter * (outer * miterScale) * sideSign;

                innerPos.y = p.y;
                outerPos.y = p.y;
                swCenterlineInner.Add(innerPos);
                swCenterlineOutter.Add(outerPos);



                if (i > 0)
                {
                    Vector3 a = centerline[i - 1]; a.y = 0f;
                    Vector3 b = centerline[i]; b.y = 0f;
                    uDist += Vector3.Distance(a, b);
                }

                float u = (uvRepeatEveryMeters <= 0.0001f) ? uDist : (uDist / uvRepeatEveryMeters);

                vertices.Add(innerPos); // index i*2 + 0
                vertices.Add(outerPos); // index i*2 + 1
                uvs.Add(new Vector2(u, 0f));
                uvs.Add(new Vector2(u, 1f));

                if (i > 0)
                {
                    int a0 = (i - 1) * 2;
                    int a1 = a0 + 1;
                    int b0 = i * 2;
                    int b1 = b0 + 1;

                    triangles.Add(a0);
                    triangles.Add(a1);
                    triangles.Add(b0);

                    triangles.Add(b1);
                    triangles.Add(b0);
                    triangles.Add(a1);
                }
            }

            if (!checkverts(vertices))
            {
                Debug.LogError("Offset band: vertices contain NaN. Aborting.");
                return null;
            }

            var m = new Mesh();
            m.name = "Offset Band Mesh";
            m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(vertices);
            m.SetUVs(0, uvs);
            m.SetTriangles(triangles, 0, true);

            EnsureWindingFacesUp(m);

            return m;
        }

        /// <summary>Renders an imported OSM way as one continuous strip.</summary>
        public void GenerateOsmRoadMesh(List<Vector3> centerline, float width, string roadName)
        {
            Mesh roadMesh = BuildCenteredStripMesh(centerline, width, width, 5f, 1.5f);
            if (roadMesh == null)
                return;

            roadMesh.name = $"OSM Road Mesh {roadName}";
            CreateGameObjectRoad(roadMesh, roadMesh.name, false);
            GenerateLaneDividers(centerline, width, 1, false, $"OSM {roadName}");
        }

        public void ClearRoadVisualMeshes()
        {
            Transform parent = CreateOrFindRoadsP();
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                GameObject child = parent.GetChild(i).gameObject;
#if UNITY_EDITOR
                if (!Application.isPlaying)
                    DestroyImmediate(child);
                else
#endif
                    Destroy(child);
            }
        }

        private static List<Vector3> RemoveConsecutiveDuplicatePoints(List<Vector3> path)
        {
            List<Vector3> result = new(path.Count) { path[0] };
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 previous = result[result.Count - 1];
                Vector3 current = path[i];
                float dx = current.x - previous.x;
                float dz = current.z - previous.z;
                if (dx * dx + dz * dz > 0.0001f)
                    result.Add(current);
            }
            return result;
        }
        private void EnsureWindingFacesUp(Mesh mesh)
        {
            if (mesh == null) return;

            var v = mesh.vertices;
            var t = mesh.triangles;
            bool changed = false;

            for (int i = 0; i < t.Length; i += 3)
            {
                int i0 = t[i];
                int i1 = t[i + 1];
                int i2 = t[i + 2];
                Vector3 n = Vector3.Cross(v[i1] - v[i0], v[i2] - v[i0]);
                if (n.sqrMagnitude > 0.0001f && n.y < 0f)
                {
                    int tmp = t[i + 1];
                    t[i + 1] = t[i + 2];
                    t[i + 2] = tmp;
                    changed = true;
                }
            }

            if (changed)
                mesh.triangles = t;
        }

        private void ComputeMiter(IReadOnlyList<Vector3> path, int i, float miterLimit, out Vector3 miter, out float miterScale)
        {
            int n = path.Count;

            Vector3 pPrev = path[Mathf.Max(i - 1, 0)];
            Vector3 p = path[i];
            Vector3 pNext = path[Mathf.Min(i + 1, n - 1)];

            Vector3 dirA = p - pPrev;
            Vector3 dirB = pNext - p;

            // Flatten to XZ so slopes don't change width
            dirA.y = 0f;
            dirB.y = 0f;

            if (dirA.sqrMagnitude < 1e-8f) dirA = dirB;
            if (dirB.sqrMagnitude < 1e-8f) dirB = dirA;

            dirA.Normalize();
            dirB.Normalize();

            Vector3 nA = Vector3.Cross(Vector3.up, dirA).normalized;
            Vector3 nB = Vector3.Cross(Vector3.up, dirB).normalized;

            // A single strip vertex cannot represent a true bevel. Only a near
            // reversal makes the bisector unusable; ordinary right-angle bends
            // retain a bounded bisector so both road edges meet evenly.
            if (Vector3.Dot(dirA, dirB) <= -0.5f)
            {
                miter = nB;
                miterScale = 1f;
                return;
            }

            miter = nA + nB;

            if (miter.sqrMagnitude < 1e-8f)
            {
                miter = nB;
                miterScale = 1f;
                return;
            }

            miter.Normalize();

            float denom = Vector3.Dot(miter, nB);

            // If denom is too small or negative (very sharp turns), bevel/fallback
            if (denom < 1e-3f)
            {
                miter = nB;
                miterScale = 1f;
                return;
            }

            miterScale = 1f / denom;

            float safeMiterLimit = miterLimit > 0.001f ? Mathf.Min(miterLimit, 1.5f) : 1.5f;
            if (miterScale > safeMiterLimit)
            {
                // Keep the corner centered while limiting its extension. Falling
                // back to the outgoing normal here pulls one side of the strip
                // inward and leaves the other side visibly incomplete.
                miterScale = safeMiterLimit;
            }
        }

        public Mesh SubdivideSafe(Mesh src, int times)
        {
            if (src == null) return null;
            if (times <= 0 || Terrain.activeTerrain == null) return src;

            Mesh m = src;
            for (int i = 0; i < times; i++)
            {
                m = MeshSubdivider.SubdivideMesh(m);
                if (m == null) break;
            }
            return m;
        }

        // =========================
        // Centerline preparation
        // =========================

        private bool TryBuildCenterline(List<CenterBoolPair> pairs, out List<Vector3> centerline)
        {
            centerline = null;
            if (pairs == null || pairs.Count < 2)
                return false;

            // Curved path: a simple A->B segment carrying an edge curve
            if (curvedRoads && pairs.Count == 2 && pairs[0].curve != null)
            {
                // Pair centers were created at lerp 0.12 / 0.88 of the node-to-node
                // chord in BuildRoadsV2, so map them to the same t range on the curve.
                List<Vector3> curved = pairs[0].curve.BuildTrimmedCenterline(
                    pairs[0].Center,
                    pairs[1].Center,
                    tStart: 0.05f,
                    tEnd: 0.95f,
                    straightRatio: curveEndStraightRatio,
                    midSegments: Mathf.Max(2, curveSegments),
                    curveStrength: curveStrength
                );

                centerline = DeduplicateConsecutive(curved, 0.01f);
                return centerline.Count >= 2;
            }

            // Fallback: straight polyline through the pair centers
            List<Vector3> raw = new List<Vector3>(pairs.Count);
            for (int i = 0; i < pairs.Count; i++)
                raw.Add(pairs[i].Center);

            centerline = DeduplicateConsecutive(raw, 0.01f);
            return centerline.Count >= 2;
        }

        public bool TryGetRoadCenterline(List<CenterBoolPair> pairs, out List<Vector3> centerline)
        {
            return TryBuildCenterline(pairs, out centerline);
        }
        private bool TrySubdivideCenterline(List<Vector3> input, float maxSegmentLength, out List<Vector3> subdivided)
        {
            subdivided = null;

            // This happens during editing / node placement; don't spam errors.
            if (input == null || input.Count < 2)
                return false;

            // Nothing to do / invalid config; keep it quiet for editor workflows.
            if (maxSegmentLength <= 0f)
            {
                subdivided = new List<Vector3>(input);
                return true;
            }

            // Subdivide line
            List<Vector3> result = new List<Vector3>(input.Count);

            float maxLenSq = maxSegmentLength * maxSegmentLength;

            for (int i = 0; i < input.Count - 1; i++)
            {
                Vector3 a = input[i];
                Vector3 b = input[i + 1];

                if (result.Count == 0)
                    result.Add(a);

                Vector3 ab = b - a;
                float lenSq = ab.sqrMagnitude;

                if (lenSq <= maxLenSq)
                {
                    result.Add(b);
                    continue;
                }

                float len = Mathf.Sqrt(lenSq);

                // Number of segments after subdivision so each is <= maxSegmentLength
                int segments = Mathf.CeilToInt(len / maxSegmentLength);

                for (int s = 1; s < segments; s++)
                {
                    float t = (float)s / segments;
                    result.Add(Vector3.LerpUnclamped(a, b, t));
                }

                result.Add(b);
            }

            subdivided = result;

            // Also not an "error" in editor workflows; just means there's no valid segment to mesh yet.
            if (subdivided.Count < 2)
                return false;

            return true;
        }
        private List<Vector3> DeduplicateConsecutive(List<Vector3> pts, float minDist)
        {
            if (pts == null || pts.Count == 0) return new List<Vector3>();
            float minSqr = minDist * minDist;

            var outPts = new List<Vector3>(pts.Count) { pts[0] };
            for (int i = 1; i < pts.Count; i++)
            {
                if ((pts[i] - outPts[outPts.Count - 1]).sqrMagnitude > minSqr)
                    outPts.Add(pts[i]);
            }
            return outPts;
        }

        private float GetRoadWidth(bool main)
        {
            float major = majorRoadWidth > 0.001f ? majorRoadWidth : roadWidth;
            major = Mathf.Max(0.01f, major);

            float minor = minorRoadWidth > 0.001f ? minorRoadWidth : major * 0.5f;

            return main ? major : minor;
        }

        public int GetConfiguredLaneCount(bool main)
        {
            int minorTotalLanes = Mathf.Max(1, lanes) * 2;
            return main ? minorTotalLanes * Mathf.Max(2, majorLaneMultiplier) : minorTotalLanes;
        }

        private float GetLaneWidth(bool main, float totalWidth)
        {
            int count = GetConfiguredLaneCount(main);
            return totalWidth / count;
        }

        private List<Vector3> OffsetCenterline(List<Vector3> centerline, float offset)
        {
            var result = new List<Vector3>(centerline.Count);
            for (int i = 0; i < centerline.Count; i++)
            {
                Vector3 right = ComputeRightDirection(centerline, i);
                result.Add(centerline[i] + right * offset);
            }
            return result;
        }

        private List<Vector3> OffsetCenterline(List<Vector3> centerline, float startOffset, float endOffset)
        {
            var result = new List<Vector3>(centerline.Count);
            for (int i = 0; i < centerline.Count; i++)
            {
                float t = centerline.Count <= 1 ? 0f : i / (float)(centerline.Count - 1);
                Vector3 right = ComputeRightDirection(centerline, i);
                result.Add(centerline[i] + right * Mathf.Lerp(startOffset, endOffset, t));
            }
            return result;
        }

        private Vector3 ComputeRightDirection(List<Vector3> centerline, int i)
        {
            if (centerline.Count < 2)
                return Vector3.right;

            ComputeMiter(centerline, i, 1.5f, out Vector3 miter, out float miterScale);
            return miter * miterScale;
        }

        private void GenerateLaneMeshes(List<Vector3> centerline, float totalWidth, int laneCount, bool main,
            string nameSuffix, float totalWidthEnd = -1f)
        {
            float liftAmount = 0.15f;
            if (totalWidthEnd <= 0f)
                totalWidthEnd = totalWidth;

            // Build one continuous asphalt surface. Offsetting and then separately
            // mitering every lane causes overlapping wedges at sharp bends.
            Mesh roadMesh = BuildCenteredStripMesh(
                centerline: centerline,
                widthStart: totalWidth,
                widthEnd: totalWidthEnd,
                uvRepeatEveryMeters: 5f,
                miterLimit: Mathf.Min(miterLimit, 2f)
            );
            if (roadMesh == null) return;

            roadMesh = SubdivideSafe(roadMesh, roadSubdivisions);
            LiftMeshVertices(roadMesh, liftAmount);
            roadMesh.RecalculateNormals();
            roadMesh.RecalculateBounds();
            roadMesh.RecalculateTangents();
            roadMesh.name = $"Road Mesh {nameSuffix}";
            CreateGameObjectRoad(roadMesh, roadMesh.name, main);
        }

        private void GenerateLaneDividers(List<Vector3> centerline, float totalWidth, int laneCount, bool main,
            string nameSuffix, float totalWidthEnd = -1f)
        {
            if (!generateLaneDividers || laneDividerPrefab == null || centerline == null || centerline.Count < 2)
                return;

            if (totalWidthEnd <= 0f)
                totalWidthEnd = totalWidth;
            float laneWidth = totalWidth / laneCount;
            float laneWidthEnd = totalWidthEnd / laneCount;
            if (laneCount == 1)
            {
                InstantiateLaneDividerPrefabs(centerline, totalWidth, nameSuffix);
                return;
            }

            for (int divider = 1; divider < laneCount; divider++)
            {
                float offset = -totalWidth * 0.5f + laneWidth * divider;
                float offsetEnd = -totalWidthEnd * 0.5f + laneWidthEnd * divider;
                List<Vector3> dividerPath = OffsetCenterline(centerline, offset, offsetEnd);
                if (main && laneCount % 2 == 0 && divider == laneCount / 2)
                    CreateSolidCenterDivider(dividerPath, nameSuffix);
                else
                    InstantiateLaneDividerPrefabs(dividerPath, (totalWidth + totalWidthEnd) * 0.5f, nameSuffix);
            }
        }

        private void CreateSolidCenterDivider(List<Vector3> path, string nameSuffix)
        {
            if (path == null || path.Count < 2)
                return;

            List<Vector3> vertices = new(path.Count * 4);
            List<Vector2> uvs = new(path.Count * 4);
            List<int> topTriangles = new((path.Count - 1) * 6);
            List<int> baseTriangles = new((path.Count - 1) * 12 + 12);
            float distance = 0f;
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 tangent;
                if (i == 0)
                    tangent = path[1] - path[0];
                else if (i == path.Count - 1)
                    tangent = path[^1] - path[^2];
                else
                    tangent = path[i + 1] - path[i - 1];

                tangent.y = 0f;
                tangent = tangent.sqrMagnitude > 0.0001f ? tangent.normalized : Vector3.forward;
                Vector3 right = Vector3.Cross(Vector3.up, tangent).normalized * (majorCenterDividerWidth * 0.5f);
                Vector3 point = path[i] + Vector3.up * (0.18f + roadDecalHeightOffset + majorCenterDividerHeightOffset);
                Vector3 basePoint = point - Vector3.up * majorCenterDividerBaseDepth;
                if (i > 0)
                    distance += Vector3.Distance(path[i - 1], path[i]);

                vertices.Add(point - right);
                vertices.Add(point + right);
                vertices.Add(basePoint - right);
                vertices.Add(basePoint + right);
                uvs.Add(new Vector2(0f, distance / Mathf.Max(decalReferenceRoadWidth, 0.01f)));
                uvs.Add(new Vector2(1f, distance / Mathf.Max(decalReferenceRoadWidth, 0.01f)));
                uvs.Add(new Vector2(0f, distance / Mathf.Max(decalReferenceRoadWidth, 0.01f)));
                uvs.Add(new Vector2(1f, distance / Mathf.Max(decalReferenceRoadWidth, 0.01f)));

                if (i == 0)
                    continue;

                int previous = (i - 1) * 4;
                int current = i * 4;
                topTriangles.Add(previous);
                topTriangles.Add(previous + 1);
                topTriangles.Add(current);
                topTriangles.Add(current);
                topTriangles.Add(previous + 1);
                topTriangles.Add(current + 1);

                // Left and right vertical faces use the base material.
                baseTriangles.Add(previous);
                baseTriangles.Add(current);
                baseTriangles.Add(previous + 2);
                baseTriangles.Add(previous + 2);
                baseTriangles.Add(current);
                baseTriangles.Add(current + 2);
                baseTriangles.Add(previous + 1);
                baseTriangles.Add(previous + 3);
                baseTriangles.Add(current + 1);
                baseTriangles.Add(previous + 3);
                baseTriangles.Add(current + 3);
                baseTriangles.Add(current + 1);
                // Bottom face.
                baseTriangles.Add(previous + 2);
                baseTriangles.Add(current + 2);
                baseTriangles.Add(previous + 3);
                baseTriangles.Add(previous + 3);
                baseTriangles.Add(current + 2);
                baseTriangles.Add(current + 3);
            }

            // Close the exposed start and end caps with the base material.
            int last = (path.Count - 1) * 4;
            baseTriangles.Add(0); baseTriangles.Add(2); baseTriangles.Add(1);
            baseTriangles.Add(1); baseTriangles.Add(2); baseTriangles.Add(3);
            baseTriangles.Add(last); baseTriangles.Add(last + 1); baseTriangles.Add(last + 2);
            baseTriangles.Add(last + 1); baseTriangles.Add(last + 3); baseTriangles.Add(last + 2);

            Mesh mesh = new() { name = $"Major Solid Center Divider {nameSuffix}" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(topTriangles, 0);
            mesh.SetTriangles(baseTriangles, 1);
            FixTriangleWindingToUp(vertices, topTriangles, Vector3.up);
            mesh.SetTriangles(topTriangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();

            GameObject divider = new($"Major Solid Center Divider {nameSuffix}");
            divider.transform.SetParent(CreateOrFindRoadsP(), true);
            divider.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = divider.AddComponent<MeshRenderer>();
            Material topMaterial = majorCenterDividerMaterial != null
                ? majorCenterDividerMaterial
                : laneDividerMaterial;
            if (topMaterial == null && laneDividerPrefab != null && laneDividerPrefab.TryGetComponent(out MeshRenderer prefabRenderer))
                topMaterial = prefabRenderer.sharedMaterial;
            renderer.sharedMaterials = new[]
            {
                topMaterial,
                majorCenterDividerBaseMaterial != null ? majorCenterDividerBaseMaterial : topMaterial
            };
        }

        private void InstantiateLaneDividerPrefabs(List<Vector3> path, float roadWidth, string nameSuffix)
        {
            float totalLength = 0f;
            for (int i = 1; i < path.Count; i++)
                totalLength += Vector3.Distance(path[i - 1], path[i]);

            float roadScale = roadWidth / Mathf.Max(decalReferenceRoadWidth, 0.01f);
            float dashLength = laneDividerDashLength * roadScale;
            float gapLength = laneDividerGap * roadScale;
            float repeatLength = dashLength + gapLength;
            if (totalLength < 0.01f || repeatLength <= 0f)
                return;

            Transform parent = CreateOrFindRoadsP();
            for (float distance = dashLength * 0.5f; distance < totalLength; distance += repeatLength)
            {
                if (!SamplePolylineAtDistance(path, distance, out Vector3 position, out Vector3 tangent))
                    continue;

                position.y += 0.18f + roadDecalHeightOffset + laneDividerHeightOffset;
                Quaternion rotation = Quaternion.LookRotation(tangent, Vector3.up) * Quaternion.Euler(0f, laneDividerRotationOffset, 0f);
                GameObject decal = Instantiate(laneDividerPrefab, position, rotation, parent);
                decal.name = $"Lane Divider Decal {nameSuffix}";

                MeshFilter meshFilter = decal.GetComponent<MeshFilter>();
                if (meshFilter != null && meshFilter.sharedMesh != null)
                {
                    if (Terrain.activeTerrain != null && laneDividerDecalSubdivisions > 0)
                        meshFilter.sharedMesh = MeshSubdivider.SubdivideMesh(meshFilter.sharedMesh, laneDividerDecalSubdivisions);

                    float sourceWidth = meshFilter.sharedMesh.bounds.size.z * Mathf.Abs(decal.transform.localScale.z);
                    if (sourceWidth > 0.0001f)
                    {
                        Vector3 scale = decal.transform.localScale;
                        scale.z *= laneDividerWidth * roadScale / sourceWidth;
                        decal.transform.localScale = scale;
                    }
                }
            }
        }

        private void AddDashedDivider(List<Vector3> path, List<Vector3> vertices, List<int> triangles, List<Vector2> uvs)
        {
            float totalLength = 0f;
            for (int i = 1; i < path.Count; i++)
                totalLength += Vector3.Distance(path[i - 1], path[i]);

            float cycleLength = laneDividerDashLength + laneDividerGap;
            if (totalLength < 0.01f || cycleLength <= 0f)
                return;

            for (float startDistance = 0f; startDistance < totalLength; startDistance += cycleLength)
            {
                float endDistance = Mathf.Min(startDistance + laneDividerDashLength, totalLength);
                if (!SamplePolylineAtDistance(path, startDistance, out Vector3 start, out Vector3 startTangent) ||
                    !SamplePolylineAtDistance(path, endDistance, out Vector3 end, out Vector3 endTangent))
                    continue;

                Vector3 startRight = Vector3.Cross(Vector3.up, startTangent).normalized * (laneDividerWidth * 0.5f);
                Vector3 endRight = Vector3.Cross(Vector3.up, endTangent).normalized * (laneDividerWidth * 0.5f);
                start.y += 0.18f;
                end.y += 0.18f;

                int index = vertices.Count;
                vertices.Add(start - startRight);
                vertices.Add(start + startRight);
                vertices.Add(end - endRight);
                vertices.Add(end + endRight);
                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(1f, 0f));
                uvs.Add(new Vector2(0f, 1f));
                uvs.Add(new Vector2(1f, 1f));
                triangles.Add(index);
                triangles.Add(index + 1);
                triangles.Add(index + 2);
                triangles.Add(index + 2);
                triangles.Add(index + 1);
                triangles.Add(index + 3);
            }
        }

        private bool SamplePolylineAtDistance(List<Vector3> path, float distance, out Vector3 position, out Vector3 tangent)
        {
            position = Vector3.zero;
            tangent = Vector3.forward;
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 segment = path[i] - path[i - 1];
                float length = segment.magnitude;
                if (length < 0.0001f) continue;

                if (distance <= length || i == path.Count - 1)
                {
                    position = Vector3.Lerp(path[i - 1], path[i], Mathf.Clamp01(distance / length));
                    tangent = segment.normalized;
                    tangent.y = 0f;
                    tangent = tangent.sqrMagnitude > 0.0001f ? tangent.normalized : Vector3.forward;
                    return true;
                }

                distance -= length;
            }

            return false;
        }

        private void CreateGameObjectLaneDivider(Mesh mesh, string name)
        {
            GameObject obj = new GameObject(name);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = obj.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.sharedMaterial = laneDividerMaterial;
            obj.transform.SetParent(CreateOrFindRoadsP(), worldPositionStays: true);
        }

        private void LiftMeshVertices(Mesh mesh, float amount)
        {
            Vector3[] verts = mesh.vertices;
            for (int i = 0; i < verts.Length; i++)
            {
                verts[i].y += amount;
            }
            mesh.vertices = verts;
        }

        private void GenerateCurbsAlongRoadEdges(
            List<Vector3> centerline,
            float fullWidthStart,
            float fullWidthEnd,
            float curbWidth,
            float sideOffset = 0f, // offset of the whole line sideways
            float curbHeight = 0.2f
        )
        {
            if (centerline == null || centerline.Count < 2) return;

            for (int i = 1; i < centerline.Count; i++)
            {
                Vector3 a = centerline[i - 1];
                Vector3 b = centerline[i];

                Vector3 dir = b - a;
                dir.y = 0f;
                if (dir.sqrMagnitude < 1e-8f)
                    continue;

                dir.Normalize();

                // "Right" of the segment
                Vector3 rightDir = Vector3.Cross(Vector3.up, dir).normalized;

                // Offset the *center* of the road sideways
                Vector3 offsetVec = rightDir * sideOffset;
                a += offsetVec;
                b += offsetVec;

                // Match any width taper used for the road mesh
                float ta = (centerline.Count == 1) ? 0f : (float)(i - 1) / (centerline.Count - 1);
                float tb = (centerline.Count == 1) ? 0f : (float)i / (centerline.Count - 1);

                float halfA = 0.5f * Mathf.Lerp(fullWidthStart, fullWidthEnd, ta);
                float halfB = 0.5f * Mathf.Lerp(fullWidthStart, fullWidthEnd, tb);

                // Compute curb positions from the offset centerline
                Vector3 NodeARight = a + rightDir * halfA;
                Vector3 NodeBRight = b + rightDir * halfB;
                Vector3 NodeALeft = a - rightDir * halfA;
                Vector3 NodeBLeft = b - rightDir * halfB;

                // Keep terrain-conformed Y (use original heights if needed)
                NodeARight.y = centerline[i - 1].y;
                NodeALeft.y = centerline[i - 1].y;
                NodeBRight.y = centerline[i].y;
                NodeBLeft.y = centerline[i].y;

                // Curb blocks along both edges
                TryInvokeGenerateBlocksNow(NodeARight, NodeBRight, curbWidth, curbHeight);
                TryInvokeGenerateBlocksNow(NodeALeft, NodeBLeft, curbWidth, curbHeight);
            }
        }
        private bool TryInvokeGenerateBlocksNow(Vector3 a, Vector3 b, float width, float curbHeight)
        {
            // Find a component on this GameObject that has a method:
            // GenerateBlocksNow(?, ?, float)
            var comps = GetComponents<MonoBehaviour>();
            for (int ci = 0; ci < comps.Length; ci++)
            {
                var comp = comps[ci];
                if (comp == null) continue;

                var type = comp.GetType();

                // Prefer the actual CityGenerator component if possible
                // (keeps us from accidentally calling some other GenerateBlocksNow)
                if (!(type.Name == "CityGenerator" || type.Name.Contains("CityGenerator")))
                    continue;

                // 1) Best case: GenerateBlocksNow(Vector3, Vector3, float, float)
                {
                    MethodInfo mi = type.GetMethod(
                        "GenerateBlocksNow",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                        binder: null,
                        types: new[] { typeof(Vector3), typeof(Vector3), typeof(float), typeof(float) },
                        modifiers: null
                    );

                    if (mi != null)
                    {
                        mi.Invoke(comp, new object[] { a, b, width, curbHeight });
                        return true;
                    }
                }

                // 2) Fallback: GenerateBlocksNow(NodeType, NodeType, float, float)
                // We try to construct NodeType from Vector3 via reflection.
                {
                    MethodInfo[] methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    for (int i = 0; i < methods.Length; i++)
                    {
                        MethodInfo m = methods[i];
                        if (m.Name != "GenerateBlocksNow") continue;

                        var ps = m.GetParameters();
                        if (ps.Length != 4) continue;
                        if (ps[2].ParameterType != typeof(float)) continue;
                        if (ps[0].ParameterType != ps[1].ParameterType) continue;

                        Type nodeType = ps[0].ParameterType;
                        object nodeA = CreateNodeLike(nodeType, a);
                        object nodeB = CreateNodeLike(nodeType, b);

                        if (nodeA == null || nodeB == null)
                            continue;

                        m.Invoke(comp, new object[] { nodeA, nodeB, width, curbHeight });
                        return true;
                    }
                }
            }

            // If you want to see when it's not found, uncomment:
            return false;
        }

        private object CreateNodeLike(Type nodeType, Vector3 pos)
        {
            if (nodeType == null) return null;

            // Try ctor(Vector3)
            try
            {
                var ctor = nodeType.GetConstructor(new[] { typeof(Vector3) });
                if (ctor != null)
                    return ctor.Invoke(new object[] { pos });
            }
            catch { /* ignore */ }

            // Try parameterless ctor + set common field/property names
            object obj;
            try
            {
                obj = Activator.CreateInstance(nodeType);
            }
            catch
            {
                return null;
            }

            // Common property names that might hold a Vector3 position
            string[] names = { "Position", "position", "Center", "center", "WorldPosition", "worldPosition", "Pos", "pos" };

            // Properties first
            for (int i = 0; i < names.Length; i++)
            {
                var p = nodeType.GetProperty(names[i], BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (p != null && p.CanWrite && p.PropertyType == typeof(Vector3))
                {
                    p.SetValue(obj, pos);
                    return obj;
                }
            }

            // Then fields
            for (int i = 0; i < names.Length; i++)
            {
                var f = nodeType.GetField(names[i], BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (f != null && f.FieldType == typeof(Vector3))
                {
                    f.SetValue(obj, pos);
                    return obj;
                }
            }

            // Couldn't set a position => can't use this Node type reliably
            return null;
        }

        // =========================
        // Terrain helpers
        // =========================

        private void ConformPointsToTerrain(List<Vector3> points, float clearance)
        {
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 p = points[i];
                if (TryGetTerrainHit(p, out RaycastHit hit))
                {
                    p.x = hit.point.x;
                    p.z = hit.point.z;
                    p.y = hit.point.y + clearance;
                }
                else
                {
                    Terrain terrain = UrbanTerrainUtility.GetTerrainByPos(p);
                    if (terrain != null)
                        p.y = terrain.SampleHeight(p) + terrain.transform.position.y + clearance;
                }
                points[i] = p;
            }
        }

        private bool TryGetTerrainHit(Vector3 p, out RaycastHit bestHit)
        {
            bestHit = default;

            RaycastHit[] hits = Physics.RaycastAll(p + Vector3.up * 1000f, Vector3.down, 5000f);
            bool found = false;
            float bestDist = float.MaxValue;

            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null) continue;

                // Prefer Terrain hits (matches your old behavior)
                if (h.collider.GetComponent<Terrain>() == null) continue;

                if (h.distance < bestDist)
                {
                    bestDist = h.distance;
                    bestHit = h;
                    found = true;
                }
            }

            return found;
        }

        private bool checkverts(List<Vector3> points)
        {
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 p = points[i];
                if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z))
                    return false;
            }
            return true;
        }
        public void UpdateRoads()
        {
            var urban = GetComponent<UrbanArchitectGenerator>();
            Transform roadsParent = FindAnyObjectByType<UrbanSpline>().transform;
            if (roadsParent == null)
            {
                return;
            }

            foreach (Transform child in roadsParent)
            {
                var mf = child.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;

                bool isSidewalk =
                    child.name.IndexOf("sidewalk", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    mf.sharedMesh.name.IndexOf("sidewalk", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isLaneDivider = child.name.IndexOf("lane divider", StringComparison.OrdinalIgnoreCase) >= 0;

                float clearance = isSidewalk ? terrainClearance + sideWalkHeight : terrainClearance + 0.1f;
                if (isLaneDivider)
                    clearance += 0.08f + roadDecalHeightOffset;

                if (child.name.Contains("patch"))
                {
                    clearance = isSidewalk ? terrainClearance + sideWalkHeight : terrainClearance + 0.1f;
                }
                if (child.name.Contains("Road Intersection Mesh"))
                {
                    clearance = isSidewalk ? terrainClearance + sideWalkHeight : terrainClearance + 0.1f;
                }
                if (child.name.Contains("sw Intersection Mesh"))
                {
                    clearance = isSidewalk ? terrainClearance * 0.8f - 0.32f : terrainClearance - 0.32f;
                    clearance += 0.1f;
                }

                ConformMeshFilterToTerrain(mf, clearance);

                if (!isLaneDivider && (urban == null || !urban.fastDebugMode))
                    extrudeRoadOrSideWalkMesh(child.gameObject, clearance, 0);

            }

            // Preserve old behavior if you have these systems
            if (urban != null && urban.cityGenerator != null)
            {
                if (!urban.fastDebugMode)
                {
                    urban.cityGenerator.GenBlockCustom();
                    urban.RefreshRoadsideObjectsAfterRoadUpdate();
                }
            }
        }

        public void UpdateUVs(Mesh mesh, float uvRepeatEveryMeters = 4f)
        {
            if (mesh == null) return;

            var vertices = mesh.vertices;
            int vertCount = vertices.Length;

            if (vertCount < 4 || vertCount % 2 != 0)
                return; // must be inner/outer strip pairs

            Vector2[] uvs = new Vector2[vertCount];
            int pairCount = vertCount / 2;

            float uDist = 0f;

            Vector3 prevMid = Vector3.zero;
            Vector3 prevTangent = Vector3.forward;

            for (int i = 0; i < pairCount; i++)
            {
                int innerIndex = i * 2;
                int outerIndex = innerIndex + 1;

                // Centerline midpoint
                Vector3 mid = (vertices[innerIndex] + vertices[outerIndex]) * 0.5f;

                if (i > 0)
                {
                    Vector3 tangent = mid - prevMid;
                    tangent.y = 0f;

                    if (tangent.sqrMagnitude > 1e-6f)
                        prevTangent = tangent.normalized;

                    uDist += tangent.magnitude;
                }

                prevMid = mid;

                float u = uvRepeatEveryMeters <= 0.0001f
                    ? uDist
                    : uDist / uvRepeatEveryMeters;

                uvs[innerIndex] = new Vector2(u, 0f);
                uvs[outerIndex] = new Vector2(u, 1f);
            }

            mesh.uv = uvs;
            mesh.RecalculateTangents();
        }




        public void SplitMeshesAtTerrainSeams()
        {
            Terrain[] terrains = Terrain.activeTerrains;
            if (terrains == null || terrains.Length == 0)
            {
                return;
            }

            var terrainList = terrains.ToList();
            var terrainBoundsList = new List<Bounds>(terrainList.Count);

            for (int i = 0; i < terrainList.Count; i++)
            {
                Terrain t = terrainList[i];
                TerrainData td = t.terrainData;

                Vector3 pos = t.transform.position;
                Vector3 size = td.size;

                Bounds b = new Bounds(pos + size * 0.5f, size);
                terrainBoundsList.Add(b);
            }

            MeshFilter[] meshFilters = FindObjectsByType<MeshFilter>(FindObjectsSortMode.None);

            foreach (MeshFilter meshFilter in meshFilters)
            {
                Mesh mesh = meshFilter.sharedMesh;
                if (mesh == null) continue;

                // Only process road/sidewalk-ish meshes (adjust to your naming)
                string n = mesh.name;
                if (!(n.IndexOf("road", StringComparison.OrdinalIgnoreCase) >= 0 ||
                      n.IndexOf("sidewalk", StringComparison.OrdinalIgnoreCase) >= 0 ||
                      n.IndexOf("intersection", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    continue;
                }

                Bounds worldMeshBounds = GetWorldBounds(meshFilter);

                // Which terrains overlap this mesh?
                List<int> overlapping = new List<int>();
                for (int i = 0; i < terrainBoundsList.Count; i++)
                {
                    if (terrainBoundsList[i].Intersects(worldMeshBounds))
                        overlapping.Add(i);
                }

                if (overlapping.Count <= 1)
                    continue;

                // Map terrain index -> triangle list (old vertex indices)
                Dictionary<int, List<int>> terrainTriangles = new Dictionary<int, List<int>>();
                for (int i = 0; i < overlapping.Count; i++)
                    terrainTriangles[overlapping[i]] = new List<int>();

                Vector3[] vertices = mesh.vertices;
                int[] tris = mesh.triangles;

                for (int tri = 0; tri < tris.Length; tri += 3)
                {
                    int i0 = tris[tri];
                    int i1 = tris[tri + 1];
                    int i2 = tris[tri + 2];

                    Vector3 v0 = meshFilter.transform.TransformPoint(vertices[i0]);
                    Vector3 v1 = meshFilter.transform.TransformPoint(vertices[i1]);
                    Vector3 v2 = meshFilter.transform.TransformPoint(vertices[i2]);

                    int t0 = GetTerrainIndexAtPosition(v0, terrainBoundsList);
                    int t1 = GetTerrainIndexAtPosition(v1, terrainBoundsList);
                    int t2 = GetTerrainIndexAtPosition(v2, terrainBoundsList);

                    int assigned = MajorityTerrainIndex(t0, t1, t2);
                    if (assigned == -1 || !terrainTriangles.ContainsKey(assigned))
                        continue;

                    terrainTriangles[assigned].Add(i0);
                    terrainTriangles[assigned].Add(i1);
                    terrainTriangles[assigned].Add(i2);
                }

                // Build a split mesh for each terrain
                foreach (var kvp in terrainTriangles)
                {
                    int terrainIndex = kvp.Key;
                    List<int> triList = kvp.Value;
                    if (triList.Count == 0) continue;

                    Mesh newMesh = new Mesh();
                    newMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                    newMesh.name = mesh.name + "_Terrain_" + terrainIndex;

                    Dictionary<int, int> vertexMap = new Dictionary<int, int>();
                    List<Vector3> newVerts = new List<Vector3>();
                    List<Vector3> newNormals = new List<Vector3>();
                    List<Vector2> newUVs = new List<Vector2>();
                    List<int> newTris = new List<int>();

                    Vector3[] normals = mesh.normals;
                    Vector2[] uv = mesh.uv;

                    for (int i = 0; i < triList.Count; i++)
                    {
                        int oldIndex = triList[i];
                        if (!vertexMap.TryGetValue(oldIndex, out int newIndex))
                        {
                            newIndex = newVerts.Count;
                            vertexMap[oldIndex] = newIndex;
                            newVerts.Add(vertices[oldIndex]);

                            if (normals != null && normals.Length == vertices.Length) newNormals.Add(normals[oldIndex]);
                            if (uv != null && uv.Length == vertices.Length) newUVs.Add(uv[oldIndex]);
                        }
                        newTris.Add(newIndex);
                    }

                    newMesh.SetVertices(newVerts);
                    if (newNormals.Count == newVerts.Count) newMesh.SetNormals(newNormals);
                    if (newUVs.Count == newVerts.Count) newMesh.SetUVs(0, newUVs);
                    newMesh.SetTriangles(newTris, 0, true);
                    newMesh.RecalculateBounds();

                    GameObject newGO = new GameObject(meshFilter.gameObject.name + "_Terrain_" + terrainIndex);
                    newGO.transform.SetPositionAndRotation(meshFilter.transform.position, meshFilter.transform.rotation);
                    newGO.transform.localScale = meshFilter.transform.localScale;
                    newGO.transform.SetParent(terrainList[terrainIndex].transform, worldPositionStays: true);

                    var newMF = newGO.AddComponent<MeshFilter>();
                    newMF.sharedMesh = newMesh;

                    var newMR = newGO.AddComponent<MeshRenderer>();
                    var oldMR = meshFilter.GetComponent<MeshRenderer>();
                    if (oldMR != null) newMR.sharedMaterials = oldMR.sharedMaterials;

                    var newMC = newGO.AddComponent<MeshCollider>();
                    newMC.sharedMesh = newMesh;
                }

                // Disable original
                meshFilter.gameObject.SetActive(false);
            }
        }

        private void ConformMeshFilterToTerrain(MeshFilter mf, float clearance)
        {
            Mesh m = mf.sharedMesh;
            if (m == null) return;

            //get center of mesh bounds
            Vector3 center = mf.transform.TransformPoint(m.bounds.center);
            Vector3[] verts = m.vertices;

            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 world = mf.transform.TransformPoint(verts[i]);
                Terrain terrain = UrbanTerrainUtility.GetTerrainByPos(world);

                if (terrain != null)
                {
                    float terrainHeight = terrain.SampleHeight(world) + terrain.transform.position.y;
                    world.y = terrainHeight + clearance;

                    if (m.name.Contains("Road"))
                        world.y += 0.02f;

                    verts[i] = mf.transform.InverseTransformPoint(world);
                }
                else if (TryGetTerrainHit(world, out RaycastHit hit))
                {
                    world.y = hit.point.y + clearance;
                    verts[i] = mf.transform.InverseTransformPoint(world);
                }
            }

            m.vertices = verts;
            m.RecalculateBounds();
            m.RecalculateNormals();

            var mc = mf.GetComponent<MeshCollider>();
            if (mc != null) mc.sharedMesh = m;
        }

        private Bounds GetWorldBounds(MeshFilter mf)
        {
            var r = mf.GetComponent<Renderer>();
            if (r != null) return r.bounds;

            Mesh m = mf.sharedMesh;
            if (m == null) return new Bounds(mf.transform.position, Vector3.zero);

            // Fallback: approximate bounds from transformed local bounds
            Bounds lb = m.bounds;
            Vector3 c = mf.transform.TransformPoint(lb.center);
            Vector3 e = lb.extents;

            // Conservative: scale extents by lossyScale magnitude
            Vector3 s = mf.transform.lossyScale;
            Vector3 we = new Vector3(Mathf.Abs(e.x * s.x), Mathf.Abs(e.y * s.y), Mathf.Abs(e.z * s.z));
            return new Bounds(c, we * 2f);
        }

        private int GetTerrainIndexAtPosition(Vector3 position, List<Bounds> terrainBoundsList)
        {
            for (int i = 0; i < terrainBoundsList.Count; i++)
            {
                if (terrainBoundsList[i].Contains(position))
                    return i;
            }
            return -1;
        }
        public void GenerateMeshOnTerrain(
     Vector3 originPoint,
     Transform basis,
     List<Vector3> points,
     bool main,
     string meshName,
     Material material,
     float meshWidth)
        {
            if (points == null || points.Count < 2)
                return;

            // Treat points as LOCAL offsets in the prefab.
            // The prefab pivot (local 0,0,0) will land at originPoint.
            Quaternion rot = basis.rotation; // optionally: * Quaternion.Euler(0f, -YRotationOffset, 0f)

            var centerline = new List<Vector3>(points.Count);
            for (int i = 0; i < points.Count; i++)
            {
                // Rotation-only (recommended; avoids weirdness if prefab scale != 1)
                Vector3 wp = originPoint + (rot * points[i]);

                // If you WANT scale too, use:
                // Vector3 wp = originPoint + rot * Vector3.Scale(points[i], basis.lossyScale);

                centerline.Add(wp);
            }

            ConformPointsToTerrain(centerline, terrainClearance);

            float roadW = meshWidth;

            Mesh mesh = BuildCenteredStripMesh(
                centerline: centerline,
                widthStart: roadW,
                widthEnd: roadW,
                uvRepeatEveryMeters: 5f,
                miterLimit: miterLimit
            );

            if (mesh == null)
                return;

            mesh = SubdivideSafe(mesh, roadSubdivisions);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.name = $"Mesh On Terrain {meshName}";

            GameObject meshObject = CreateGameObjectMeshOnTerrain(mesh, mesh.name, material, basis);
            MeshFilter meshFilter = meshObject.GetComponent<MeshFilter>();
            float roadSurfaceClearance = terrainClearance + 0.1f;
            float meshClearance = roadSurfaceClearance - meshOnTerrainUnderRoadOffset;
            ConformMeshFilterToTerrain(meshFilter, meshClearance);
            extrudeRoadOrSideWalkMesh(meshObject, Mathf.Max(meshClearance, 0.1f), 0f);
        }
        private int MajorityTerrainIndex(int a, int b, int c)
        {
            if (a == b || a == c) return a;
            if (b == c) return b;
            return -1;
        }
        // =========================
        // GameObject creation
        // =========================

        public Transform CreateOrFindRoadsP()
        {
            var go = FindAnyObjectByType<UrbanSpline>();
            if (go != null) return go.transform;
            GameObject r_p = new GameObject("Spline - Roads");
            r_p.AddComponent<UrbanSpline>();
            return r_p.transform;
        }
        private GameObject CreateGameObjectMeshOnTerrain(Mesh m, string name, Material material, Transform parent)
        {
            GameObject obj = new GameObject(name);
            obj.AddComponent<MeshFilter>().sharedMesh = m;

            var mr = obj.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            if (material != null)
                mr.sharedMaterial = material;

            var mc = obj.AddComponent<MeshCollider>();
            mc.sharedMesh = m;

            obj.transform.SetParent(parent != null ? parent : CreateOrFindRoadsP(), worldPositionStays: true);
            return obj;
        }

        public GameObject CreateConformingBlockSurface(Mesh sourceMesh, Transform parent)
        {
            if (!generateBlockSurfaces || sourceMesh == null)
                return null;

            Mesh blockMesh = SubdivideSafe(sourceMesh, blockSurfaceSubdivisions);
            if (blockMesh == null)
                return null;

            blockMesh.name = "Block Surface Mesh";
            GameObject blockObject = new("Block Surface");
            UrbanArchitectGenerator generator = GetComponent<UrbanArchitectGenerator>();
            if (generator != null)
                blockObject.layer = generator.LayerForRoadsAndBuildings;
            blockObject.transform.SetParent(parent, false);
            MeshFilter meshFilter = blockObject.AddComponent<MeshFilter>();
            meshFilter.sharedMesh = blockMesh;

            MeshRenderer meshRenderer = blockObject.AddComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.sharedMaterial = roadMaterial;

            const float roadSurfaceLift = 0.15f;
            float blockClearance = terrainClearance + roadSurfaceLift - blockSurfaceBelowRoadOffset;
            if (Terrain.activeTerrains != null && Terrain.activeTerrains.Length > 0)
            {
                ConformMeshFilterToTerrain(meshFilter, blockClearance);
            }
            else
            {
                LiftMeshVertices(blockMesh, roadSurfaceLift - blockSurfaceBelowRoadOffset);
            }

            blockMesh = TessellateForCollider(blockMesh, 200f, 1000000);
            if (blockMesh == null)
            {
                DestroyImmediate(blockObject);
                return null;
            }
            meshFilter.sharedMesh = blockMesh;
            blockMesh.RecalculateNormals();
            blockMesh.RecalculateBounds();
            blockMesh.RecalculateTangents();
            MeshCollider meshCollider = blockObject.AddComponent<MeshCollider>();
            meshCollider.sharedMesh = blockMesh;

            return blockObject;
        }

        private Mesh TessellateForCollider(Mesh source, float maximumEdgeLength, int triangleBudget)
        {
            if (source == null || maximumEdgeLength <= 0f)
                return null;

            Vector3[] sourceVertices = source.vertices;
            Vector2[] sourceUvs = source.uv;
            int[] sourceTriangles = source.triangles;
            float maximumEdgeSquared = maximumEdgeLength * maximumEdgeLength;
            List<Vector3> vertices = new();
            List<Vector2> uvs = new();
            List<int> triangles = new();
            Stack<(Vector3 a, Vector3 b, Vector3 c, Vector2 uvA, Vector2 uvB, Vector2 uvC)> pending = new();

            for (int i = 0; i + 2 < sourceTriangles.Length; i += 3)
            {
                int ia = sourceTriangles[i];
                int ib = sourceTriangles[i + 1];
                int ic = sourceTriangles[i + 2];
                if (ia < 0 || ib < 0 || ic < 0 || ia >= sourceVertices.Length ||
                    ib >= sourceVertices.Length || ic >= sourceVertices.Length)
                    continue;

                Vector3 a = sourceVertices[ia];
                Vector3 b = sourceVertices[ib];
                Vector3 c = sourceVertices[ic];
                if (!IsFinite(a) || !IsFinite(b) || !IsFinite(c))
                    continue;

                pending.Push((a, b, c,
                    ia < sourceUvs.Length ? sourceUvs[ia] : Vector2.zero,
                    ib < sourceUvs.Length ? sourceUvs[ib] : Vector2.zero,
                    ic < sourceUvs.Length ? sourceUvs[ic] : Vector2.zero));
                while (pending.Count > 0)
                {
                    var triangle = pending.Pop();
                    float ab = (triangle.a - triangle.b).sqrMagnitude;
                    float bc = (triangle.b - triangle.c).sqrMagnitude;
                    float ca = (triangle.c - triangle.a).sqrMagnitude;
                    if (ab <= maximumEdgeSquared && bc <= maximumEdgeSquared && ca <= maximumEdgeSquared)
                    {
                        if (Vector3.Cross(triangle.b - triangle.a, triangle.c - triangle.a).sqrMagnitude < 0.000001f)
                            continue;
                        if (triangles.Count / 3 >= triangleBudget)
                            return null;

                        int start = vertices.Count;
                        vertices.Add(triangle.a);
                        vertices.Add(triangle.b);
                        vertices.Add(triangle.c);
                        uvs.Add(triangle.uvA);
                        uvs.Add(triangle.uvB);
                        uvs.Add(triangle.uvC);
                        triangles.Add(start);
                        triangles.Add(start + 1);
                        triangles.Add(start + 2);
                        continue;
                    }

                    if (ab >= bc && ab >= ca)
                    {
                        Vector3 midpoint = (triangle.a + triangle.b) * 0.5f;
                        Vector2 midpointUv = (triangle.uvA + triangle.uvB) * 0.5f;
                        pending.Push((triangle.a, midpoint, triangle.c, triangle.uvA, midpointUv, triangle.uvC));
                        pending.Push((midpoint, triangle.b, triangle.c, midpointUv, triangle.uvB, triangle.uvC));
                    }
                    else if (bc >= ca)
                    {
                        Vector3 midpoint = (triangle.b + triangle.c) * 0.5f;
                        Vector2 midpointUv = (triangle.uvB + triangle.uvC) * 0.5f;
                        pending.Push((triangle.a, triangle.b, midpoint, triangle.uvA, triangle.uvB, midpointUv));
                        pending.Push((triangle.a, midpoint, triangle.c, triangle.uvA, midpointUv, triangle.uvC));
                    }
                    else
                    {
                        Vector3 midpoint = (triangle.c + triangle.a) * 0.5f;
                        Vector2 midpointUv = (triangle.uvC + triangle.uvA) * 0.5f;
                        pending.Push((triangle.a, triangle.b, midpoint, triangle.uvA, triangle.uvB, midpointUv));
                        pending.Push((midpoint, triangle.b, triangle.c, midpointUv, triangle.uvB, triangle.uvC));
                    }
                }
            }

            if (vertices.Count == 0)
                return null;

            Mesh result = new()
            {
                name = source.name,
                indexFormat = vertices.Count > 65535
                    ? UnityEngine.Rendering.IndexFormat.UInt32
                    : UnityEngine.Rendering.IndexFormat.UInt16
            };
            result.SetVertices(vertices);
            result.SetUVs(0, uvs);
            result.SetTriangles(triangles, 0);
            return result;
        }

        private static bool IsFinite(Vector3 value)
        {
            return !float.IsNaN(value.x) && !float.IsInfinity(value.x) &&
                !float.IsNaN(value.y) && !float.IsInfinity(value.y) &&
                !float.IsNaN(value.z) && !float.IsInfinity(value.z);
        }
        private void CreateGameObjectRoad(Mesh m, string name, bool main)
        {
            GameObject obj = new GameObject(name);
            obj.AddComponent<MeshFilter>().sharedMesh = m;

            var mr = obj.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Safer material assignment
            Material mat = main ? roadMaterialFourLane : roadMaterial;
            if (mat != null) mr.sharedMaterial = mat;

            var mc = obj.AddComponent<MeshCollider>();
            mc.sharedMesh = m;

            obj.transform.SetParent(CreateOrFindRoadsP(), worldPositionStays: true);
        }

        private GameObject CreateGameObjectSideWalk(Mesh m, string name)
        {
            GameObject obj = new GameObject(name);
            obj.AddComponent<MeshFilter>().sharedMesh = m;

            var mr = obj.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (sideWalkMaterial != null) mr.sharedMaterial = sideWalkMaterial;

            var mc = obj.AddComponent<MeshCollider>();
            mc.sharedMesh = m;

            obj.transform.SetParent(CreateOrFindRoadsP(), worldPositionStays: true);

            // Terrain conformance supplies this elevation when terrain exists. On a
            // flat terrain-free scene, raise the sidewalk so its curb remains visible.
            if (Terrain.activeTerrain == null)
                obj.transform.position += Vector3.up * sideWalkHeight;

            return obj;
        }

        // =========================
        // Intersections (kept simple)
        // =========================

        public void GenerateRoadIntersection(List<Vector3> points, Vector3 center)
        {
            // Backward compatible default (treat as major).
            GenerateRoadIntersection(points, center, main: true, allowSidewalks: true);
        }
        public static bool IsApproximately(float value, float target, float tolerance = 0.0001f)
        {
            return Math.Abs(value - target) <= tolerance;
        }
        private struct RoadIntersectionPair
        {
            public Vector3 A;
            public Vector3 B;
            public Vector3 Mid;
            public float Angle;

            public Vector3 OuterA;
            public Vector3 OuterB;
        }
        private Vector3 OffsetPointOutwardFromCenter(Vector3 point, Vector3 center, float width)
        {
            Vector3 dir = point - center;
            dir.y = 0f;

            if (dir.sqrMagnitude < 0.001f)
                return point;

            dir.Normalize();

            return point + dir * width;
        }
        private bool IsSamePointXZ(Vector3 a, Vector3 b, float epsilon = 0.05f)
        {
            Vector2 axz = new Vector2(a.x, a.z);
            Vector2 bxz = new Vector2(b.x, b.z);
            return Vector2.Distance(axz, bxz) <= epsilon;
        }

        private bool IsRoadMouthEdge(Vector3 a, Vector3 b, List<RoadIntersectionPair> roadPairs, float epsilon = 0.05f)
        {
            for (int i = 0; i < roadPairs.Count; i++)
            {
                bool forward =
                    IsSamePointXZ(a, roadPairs[i].A, epsilon) &&
                    IsSamePointXZ(b, roadPairs[i].B, epsilon);

                bool reverse =
                    IsSamePointXZ(a, roadPairs[i].B, epsilon) &&
                    IsSamePointXZ(b, roadPairs[i].A, epsilon);

                if (forward || reverse)
                    return true;
            }

            return false;
        }
        private void GenerateSidewalkRingAroundIntersection(
     List<Vector3> outlinePoints,
     List<RoadIntersectionPair> roadPairs,
     Vector3 center,
     bool main)
        {
            if (outlinePoints == null || outlinePoints.Count < 3)
                return;

            for (int i = 0; i < outlinePoints.Count; i++)
            {
                Vector3 innerA = outlinePoints[i];
                Vector3 innerB = outlinePoints[(i + 1) % outlinePoints.Count];

                // Do not fill sidewalk across the actual road openings.
                if (IsRoadMouthEdge(innerA, innerB, roadPairs))
                    continue;

                Vector3 mid = Vector3.Lerp(innerA, innerB, 0.5f);

                Vector3 outward = mid - center;
                outward.y = 0f;

                if (outward.sqrMagnitude < 0.001f)
                    continue;

                outward.Normalize();

                Vector3 outerA = innerA + outward * sideWalkWidth;
                Vector3 outerB = innerB + outward * sideWalkWidth;

                List<Vector3> outerPoints = new List<Vector3> { outerA, outerB };
                ConformPointsToTerrain(outerPoints, terrainClearance);

                outerA = outerPoints[0];
                outerB = outerPoints[1];

                Mesh sidewalkMesh = new Mesh();
                sidewalkMesh.name = "Intersection Sidewalk Segment";

                List<Vector3> verts = new List<Vector3>
        {
            innerA,
            innerB,
            outerB,
            outerA
        };

                List<int> tris = new List<int>
        {
            0, 1, 2,
            0, 2, 3
        };

                FixTriangleWindingToUp(verts, tris, Vector3.up);

                float uvScale = 0.05f;

                List<Vector2> uvs = new List<Vector2>
        {
            new Vector2(innerA.x * uvScale, innerA.z * uvScale),
            new Vector2(innerB.x * uvScale, innerB.z * uvScale),
            new Vector2(outerB.x * uvScale, outerB.z * uvScale),
            new Vector2(outerA.x * uvScale, outerA.z * uvScale)
        };

                sidewalkMesh.SetVertices(verts);
                sidewalkMesh.SetTriangles(tris, 0);
                sidewalkMesh.SetUVs(0, uvs);

                sidewalkMesh.RecalculateNormals();
                sidewalkMesh.RecalculateTangents();

                CreateGameObjectIntersection(sidewalkMesh, sidewalkMesh.name);
            }
        }

        public void GenerateRoadIntersection(List<Vector3> points, Vector3 Center, bool main,
            bool allowSidewalks = true)
        {
            // Intersection geometry and its decals must use the same width as the
            // connected road class. Continue sections keep their edge width separately.
            roadWidth = GetRoadWidth(main);
            List<Vector3> sideWalkIntersectionsPointsT = new List<Vector3>();

            if (points == null || points.Count < 2)
                return;

            // 1) Work on a copy
            List<Vector3> roadPoints = new List<Vector3>(points);

            // 2) Optional: scale
            ScalePolygonXZAboutCenter(roadPoints, Center, 1.0f);

            // 3) Conform to terrain
            ConformPointsToTerrain(roadPoints, terrainClearance);

            // BuildRoadsV2 emits two consecutive corners for each incoming road mouth.
            // Preserve those pairs; sorting individual corners loses their edge identity.
            if (roadPoints.Count < 4 || roadPoints.Count % 2 != 0)
                return;

            int subdivPerEdge = 4;

            // Build explicit road-width pairs from the caller's edge-grouped points.
            List<RoadIntersectionPair> roadPairs = new List<RoadIntersectionPair>();
            for (int i = 0; i < roadPoints.Count; i += 2)
            {
                Vector3 a = roadPoints[i];
                Vector3 b = roadPoints[i + 1];
                Vector3 mid = Vector3.Lerp(a, b, 0.5f);
                roadPairs.Add(new RoadIntersectionPair
                {
                    A = a,
                    B = b,
                    Mid = mid,
                    Angle = Mathf.Atan2(mid.z - Center.z, mid.x - Center.x)
                });
            }

            // Need at least 2 roads to make an intersection shape.
            if (roadPairs.Count < 2)
            {
                return;
            }

            roadPairs = SanitizeRoadIntersectionPairs(roadPairs, Center);
            if (roadPairs.Count < 2)
                return;
            List<Vector3> sanitizedMouthPoints = new List<Vector3>(roadPairs.Count * 2);
            foreach (RoadIntersectionPair pair in roadPairs)
            {
                sanitizedMouthPoints.Add(pair.A);
                sanitizedMouthPoints.Add(pair.B);
            }

            // Build final polygon explicitly:
            // pair.A -> pair.B -> curve to next pair.A -> next pair.B -> curve to next...
            List<Vector3> finalPoints = new List<Vector3>();

            for (int i = 0; i < roadPairs.Count; i++)
            {
                RoadIntersectionPair currentPair = roadPairs[i];
                RoadIntersectionPair nextPair = roadPairs[(i + 1) % roadPairs.Count];

                // Add the two road-mouth points directly.
                // This keeps the road opening straight.
                finalPoints.Add(currentPair.A);
                finalPoints.Add(currentPair.B);

                // Curve ONLY between this road pair and the next road pair.
                Vector3 curveStart = currentPair.B;
                Vector3 curveEnd = nextPair.A;

                for (int k = 1; k <= subdivPerEdge; k++)
                {
                    float t = k / (float)(subdivPerEdge + 1);
                    Vector3 sample = SampleIntersectionCurvePoint(t, curveStart, curveEnd, Center);
                    finalPoints.Add(sample);
                }
            }

            // Conform final sampled points to terrain.
            ConformPointsToTerrain(finalPoints, terrainClearance);

            // Extra lift to prevent terrain peeking through
            for (int i = 0; i < finalPoints.Count; i++)
            {
                Vector3 v = finalPoints[i];
                v.y += 0.15f;
                finalPoints[i] = v;
            }

          
            

            // 8) Triangulate using ear-clipping on XZ plane.
            bool invalidOutline = HasSelfIntersectingIntersectionOutline(finalPoints);
            List<int> triangles = invalidOutline ? null : TriangulateEarClipping(finalPoints);

            int expectedTriangleIndexCount = Mathf.Max(0, finalPoints.Count - 2) * 3;
            if (triangles == null || triangles.Count != expectedTriangleIndexCount)
            {
                // Never fan-triangulate an uncertain outline. A convex fallback
                // keeps the surface bounded and avoids spike triangles.
                finalPoints = BuildIntersectionConvexFallback(roadPairs, Center);
                if (finalPoints.Count < 3)
                    return;
                ConformPointsToTerrain(finalPoints, terrainClearance);
                for (int i = 0; i < finalPoints.Count; i++)
                    finalPoints[i] += Vector3.up * 0.15f;
                triangles = BuildSafeIntersectionFan(finalPoints, Center);
            }

            FixTriangleWindingToUp(finalPoints, triangles, Vector3.up);

            // 9) Build mesh.
            Mesh roadMesh = new Mesh();
            roadMesh.name = "Road Intersection Mesh";

            // UVs: simple planar mapping around Center.
            float uvScale = 0.05f;
            List<Vector2> uvs = new List<Vector2>(finalPoints.Count);

            for (int i = 0; i < finalPoints.Count; i++)
            {
                Vector3 v = finalPoints[i];
                uvs.Add(new Vector2(
                    0.5f + (v.x - Center.x) * uvScale,
                    0.5f + (v.z - Center.z) * uvScale
                ));
            }

            roadMesh.SetVertices(finalPoints);
            roadMesh.SetUVs(0, uvs);
            roadMesh.SetTriangles(triangles, 0);

            // Optional smoothing / subdivision steps.
            if (Terrain.activeTerrain != null && roadSubdivisions > 0)
                roadMesh = MeshSubdivider.SubdivideMesh(roadMesh, roadSubdivisions);
          


            roadMesh.RecalculateBounds();
            roadMesh.RecalculateNormals();
            roadMesh.RecalculateTangents();

            UrbanArchitectGenerator ua = GetComponent<UrbanArchitectGenerator>();

            GameObject GoIntersection = CreateGameObjectIntersection(roadMesh, roadMesh.name);

            if (ua.trafficLight && roadPairs.Count >= 1) // No need for >= 2 anymore
            {
                for (int i = 0; i < roadPairs.Count; i++)
                {
                    RoadIntersectionPair currentPair = roadPairs[i];

                    // Direction from the intersection edge (B) back towards the center of the road (Mid).
                    // This makes the traffic light face the cars that are driving towards the intersection.
                    Vector3 dir = (currentPair.Mid - currentPair.B).normalized;

                    // Flatten to 2D (XZ plane) to keep the light perfectly upright.
                    Vector3 forward = new Vector3(dir.x, 0f, dir.z).normalized;

                    // If the direction is perfectly straight up/down (shouldn't happen on a flat road),
                    // fallback to a safe default.
                    if (forward == Vector3.zero)
                        forward = Vector3.forward;

                    Quaternion rotation = Quaternion.LookRotation(forward, Vector3.up);

                    // Apply your global inspector offset for prefab tweaks.
                    rotation *= Quaternion.Euler(0f, ua.trafficLightRotationOffset, 0f);

                    Instantiate(
                        ua.trafficLight,
                        currentPair.B,
                        rotation,
                        GoIntersection.transform
                    );
                }
            }

            if (SideWalks && allowSidewalks && generateCrosswalks && crosswalkPrefab != null)
            {
                for (int i = 0; i < roadPairs.Count; i++)
                {
                    RoadIntersectionPair currentPair = roadPairs[i];
                    Vector3 forward = currentPair.Mid - currentPair.B;
                    forward.y = 0f;
                    if (forward.sqrMagnitude < 0.0001f)
                        continue;
                    forward.Normalize();

                    float mouthWidth = Vector3.Distance(currentPair.A, currentPair.B);
                    float roadScale = mouthWidth / Mathf.Max(decalReferenceRoadWidth, 0.01f);
                    Vector3 position = currentPair.B + forward * crosswalkOffsetFromIntersection * roadScale;
                    Terrain terrain = UrbanTerrainUtility.GetTerrainByPos(position);
                    if (terrain != null)
                        position.y = terrain.SampleHeight(position) + terrain.transform.position.y + terrainClearance + 0.12f + roadDecalHeightOffset + crosswalkHeightOffset;
                    else
                        position.y += terrainClearance + 0.12f + roadDecalHeightOffset + crosswalkHeightOffset;

                    Quaternion rotation = Quaternion.LookRotation(forward, Vector3.up) *
                        Quaternion.Euler(0f, crosswalkRotationOffset, 0f);
                    MeshFilter meshFilter = crosswalkPrefab.GetComponent<MeshFilter>();
                    float tileWidth = meshFilter != null && meshFilter.sharedMesh != null
                        ? meshFilter.sharedMesh.bounds.size.z * Mathf.Abs(crosswalkPrefab.transform.localScale.z)
                        : mouthWidth;
                    int tileCount = Mathf.Max(1, Mathf.CeilToInt(mouthWidth * crosswalkWidthScale / Mathf.Max(tileWidth, 0.0001f)));
                    Vector3 tileDirection = rotation * Vector3.forward;

                    float routeHalfLength = tileCount * tileWidth * 0.5f;
                    GameObject routeObject = new("Crosswalk Route");
                    routeObject.transform.SetParent(GoIntersection.transform, true);
                    UACrosswalkRoute route = routeObject.AddComponent<UACrosswalkRoute>();
                    route.nodeId = Mathf.RoundToInt(Center.x / 15f * 1000f) + "," +
                        Mathf.RoundToInt(Center.z / 15f * 1000f);
                    route.nodeCenter = Center;
                    route.start = position - tileDirection * routeHalfLength;
                    route.end = position + tileDirection * routeHalfLength;

                    for (int tile = 0; tile < tileCount; tile++)
                    {
                        float tileOffset = (tile - (tileCount - 1) * 0.5f) * tileWidth;
                        GameObject crosswalk = Instantiate(crosswalkPrefab, position + tileDirection * tileOffset, rotation, GoIntersection.transform);
                        crosswalk.name = "Crosswalk Decal";
                        ConformCrosswalkDecal(crosswalk);
                    }
                }
            }
            //GenerateForSideWalkIntersection(points, Center, main);
            if (allowSidewalks)
                GenerateRoadIntersectionUShapeAreasOnly(sanitizedMouthPoints, Center, main);
        }

        private static List<RoadIntersectionPair> SanitizeRoadIntersectionPairs(
            List<RoadIntersectionPair> source, Vector3 center)
        {
            List<RoadIntersectionPair> result = new List<RoadIntersectionPair>();
            if (source == null)
                return result;

            const float minimumMouthWidth = 0.05f;
            const float duplicateMouthDistance = 0.1f;

            foreach (RoadIntersectionPair sourcePair in source)
            {
                RoadIntersectionPair pair = sourcePair;
                if (IntersectionFlatDistance(pair.A, pair.B) < minimumMouthWidth)
                    continue;

                pair.Mid = Vector3.Lerp(pair.A, pair.B, 0.5f);
                pair.Angle = Mathf.Atan2(pair.Mid.z - center.z, pair.Mid.x - center.x);

                bool duplicate = false;
                foreach (RoadIntersectionPair existing in result)
                {
                    if (IntersectionFlatDistance(existing.Mid, pair.Mid) <= duplicateMouthDistance)
                    {
                        duplicate = true;
                        break;
                    }
                }
                if (!duplicate)
                    result.Add(pair);
            }

            if (result.Count >= 3)
            {
                List<float> radii = result
                    .Select(pair => IntersectionFlatDistance(pair.Mid, center))
                    .OrderBy(radius => radius)
                    .ToList();
                float medianRadius = radii[radii.Count / 2];
                float maximumRadius = Mathf.Max(1f, medianRadius * 2.5f);

                // A malformed edge can place one mouth far beyond the junction. It
                // would make the intersection fan span across the city as a spike.
                result.RemoveAll(pair => IntersectionFlatDistance(pair.Mid, center) > maximumRadius);
            }

            result.Sort((a, b) => a.Angle.CompareTo(b.Angle));
            if (result.Count < 2)
                return result;

            // Every mouth must travel around the center in the same rotational
            // direction. Inconsistent A/B ordering makes the curve from pair.B
            // to nextPair.A cross the polygon and produces long triangle spikes.
            for (int i = 0; i < result.Count; i++)
            {
                RoadIntersectionPair pair = result[i];
                Vector3 dirA = pair.A - center;
                Vector3 dirB = pair.B - center;
                float cross = Vector3.Cross(dirA, dirB).y;

                // Midpoints are sorted by increasing XZ angle. In Unity's XZ plane,
                // that traversal has a negative Y cross product from A to B.
                if (cross > 0.0001f)
                {
                    Vector3 temp = pair.A;
                    pair.A = pair.B;
                    pair.B = temp;
                    pair.Mid = Vector3.Lerp(pair.A, pair.B, 0.5f);
                }

                result[i] = pair;
            }

            return result;
        }

        private static float IntersectionFlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static bool HasSelfIntersectingIntersectionOutline(List<Vector3> points)
        {
            if (points == null || points.Count < 4)
                return false;

            for (int i = 0; i < points.Count; i++)
            {
                Vector3 a = points[i];
                Vector3 b = points[(i + 1) % points.Count];

                for (int j = i + 1; j < points.Count; j++)
                {
                    if (j == i || (j + 1) % points.Count == i ||
                        (i + 1) % points.Count == j)
                        continue;

                    Vector3 c = points[j];
                    Vector3 d = points[(j + 1) % points.Count];
                    if (IntersectionSegmentsCross(a, b, c, d))
                        return true;
                }
            }

            return false;
        }

        private static bool IntersectionSegmentsCross(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            float abC = IntersectionCrossXZ(a, b, c);
            float abD = IntersectionCrossXZ(a, b, d);
            float cdA = IntersectionCrossXZ(c, d, a);
            float cdB = IntersectionCrossXZ(c, d, b);

            return ((abC > 0f && abD < 0f) || (abC < 0f && abD > 0f)) &&
                ((cdA > 0f && cdB < 0f) || (cdA < 0f && cdB > 0f));
        }

        private static float IntersectionCrossXZ(Vector3 a, Vector3 b, Vector3 p)
        {
            return (b.x - a.x) * (p.z - a.z) -
                (b.z - a.z) * (p.x - a.x);
        }

        private static List<Vector3> BuildIntersectionConvexFallback(
            List<RoadIntersectionPair> roadPairs, Vector3 center)
        {
            List<Vector3> points = new List<Vector3>();
            if (roadPairs == null)
                return points;

            foreach (RoadIntersectionPair pair in roadPairs)
            {
                AddUniqueIntersectionPoint(points, pair.A);
                AddUniqueIntersectionPoint(points, pair.B);
            }

            if (points.Count < 3)
                return points;

            points.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.z.CompareTo(b.z));
            List<Vector3> hull = new List<Vector3>();
            foreach (Vector3 point in points)
            {
                while (hull.Count >= 2 && IntersectionCrossXZ(hull[^2], hull[^1], point) <= 0f)
                    hull.RemoveAt(hull.Count - 1);
                hull.Add(point);
            }

            int lowerCount = hull.Count;
            for (int i = points.Count - 2; i >= 0; i--)
            {
                Vector3 point = points[i];
                while (hull.Count > lowerCount && IntersectionCrossXZ(hull[^2], hull[^1], point) <= 0f)
                    hull.RemoveAt(hull.Count - 1);
                hull.Add(point);
            }

            hull.RemoveAt(hull.Count - 1);
            return hull;
        }

        private List<int> BuildSafeIntersectionFan(List<Vector3> boundary, Vector3 center)
        {
            List<int> triangles = new List<int>();
            if (boundary == null || boundary.Count < 3)
                return triangles;

            Vector3 fanCenter = Vector3.zero;
            foreach (Vector3 point in boundary)
                fanCenter += point;
            fanCenter /= boundary.Count;

            List<Vector3> centerPoint = new List<Vector3> { fanCenter };
            ConformPointsToTerrain(centerPoint, terrainClearance);
            centerPoint[0] += Vector3.up * 0.15f;
            int centerIndex = boundary.Count;
            boundary.Add(centerPoint[0]);

            for (int i = 0; i < centerIndex; i++)
            {
                triangles.Add(centerIndex);
                triangles.Add(i);
                triangles.Add((i + 1) % centerIndex);
            }

            return triangles;
        }

        private static void AddUniqueIntersectionPoint(List<Vector3> points, Vector3 point)
        {
            foreach (Vector3 existing in points)
            {
                if (IntersectionFlatDistance(existing, point) <= 0.05f)
                    return;
            }
            points.Add(point);
        }

        private void ConformCrosswalkDecal(GameObject crosswalk)
        {
            MeshFilter meshFilter = crosswalk.GetComponent<MeshFilter>();
            if (meshFilter == null || meshFilter.sharedMesh == null)
                return;

            if (Terrain.activeTerrain != null && crosswalkDecalSubdivisions > 0)
                meshFilter.sharedMesh = MeshSubdivider.SubdivideMesh(meshFilter.sharedMesh, crosswalkDecalSubdivisions);

            ConformMeshFilterToTerrain(meshFilter, terrainClearance + 0.12f + roadDecalHeightOffset + crosswalkHeightOffset);
        }
        public void GenerateForSideWalkIntersection(List<Vector3> points, Vector3 Center, bool main)
        {
            List<Vector3> sideWalkIntersectionsPointsT = new List<Vector3>();

            if (points == null || points.Count < 2)
                return;

            // 1) Work on a copy of the original, unscaled points
            // We keep these at original scale so roadWidth math works perfectly.
            List<Vector3> roadPoints = new List<Vector3>(points);

            // 3) Conform original points to terrain (Optional, helps with initial sorting/alignment)
            ConformPointsToTerrain(roadPoints, terrainClearance);

            // 5) Sort clockwise once around the center
            roadPoints.Sort((a, b) =>
            {
                float angleA = Mathf.Atan2(a.z - Center.z, a.x - Center.x);
                float angleB = Mathf.Atan2(b.z - Center.z, b.x - Center.x);
                return angleA.CompareTo(angleB);
            });

            // 6) Remove near-duplicate points
            roadPoints = RemoveCloseDuplicates(roadPoints, 0.01f);

            if (roadPoints.Count < 3)
                return;

            int subdivPerEdge = 4;

            // Build explicit road-width pairs based on UNALTERED roadWidth.
            List<RoadIntersectionPair> roadPairs = new List<RoadIntersectionPair>();
            HashSet<int> used = new HashSet<int>();

            for (int i = 0; i < roadPoints.Count; i++)
            {
                if (used.Contains(i)) continue;

                int bestIndex = -1;
                float bestError = float.MaxValue;

                for (int j = 0; j < roadPoints.Count; j++)
                {
                    if (i == j || used.Contains(j)) continue;

                    float dist = Vector3.Distance(roadPoints[i], roadPoints[j]);
                    float error = Mathf.Abs(dist - roadWidth);

                    if (error < bestError)
                    {
                        bestError = error;
                        bestIndex = j;
                    }
                }

                // Now that roadPoints aren't scaled, this comparison is mathematically sound.
                if (bestIndex != -1 && bestError <= 0.5f)
                {
                    Vector3 a = roadPoints[i];
                    Vector3 b = roadPoints[bestIndex];
                    Vector3 mid = Vector3.Lerp(a, b, 0.5f);
                    float angle = Mathf.Atan2(mid.z - Center.z, mid.x - Center.x);

                    roadPairs.Add(new RoadIntersectionPair
                    {
                        A = a,
                        B = b,
                        Mid = mid,
                        Angle = angle
                    });

                    used.Add(i);
                    used.Add(bestIndex);
                }
            }

            if (roadPairs.Count < 2)
            {
                GenerateSidewalkIntersection(points, Center);
                return;
            }

            // Sort and ensure consistent winding
            roadPairs.Sort((p1, p2) => p1.Angle.CompareTo(p2.Angle));

            for (int i = 0; i < roadPairs.Count; i++)
            {
                RoadIntersectionPair pair = roadPairs[i];
                Vector3 dirA = pair.A - Center;
                Vector3 dirB = pair.B - Center;
                float angleA = Mathf.Atan2(dirA.z, dirA.x);
                float angleB = Mathf.Atan2(dirB.z, dirB.x);
                float delta = Mathf.DeltaAngle(angleA * Mathf.Rad2Deg, angleB * Mathf.Rad2Deg);

                if (delta < 0f)
                {
                    Vector3 temp = pair.A;
                    pair.A = pair.B;
                    pair.B = temp;
                }
                roadPairs[i] = pair;
            }

            // Sanity check on the original geometry
            float longestdist = 0f;
            float avgdist = 0f;
            for (int i = 0; i < roadPoints.Count; i++)
            {
                float dist = Vector3.Distance(roadPoints[i], roadPoints[(i + 1) % roadPoints.Count]);
                avgdist += dist;
                if (dist > longestdist) longestdist = dist;
            }
            avgdist /= roadPoints.Count;

            if (longestdist > avgdist + 45f)
            {
                GenerateSidewalkIntersection(points, Center);
                return;
            }

            // Build the final polygon geometry in its original size
            List<Vector3> finalPoints = new List<Vector3>();
            for (int i = 0; i < roadPairs.Count; i++)
            {
                RoadIntersectionPair currentPair = roadPairs[i];
                RoadIntersectionPair nextPair = roadPairs[(i + 1) % roadPairs.Count];

                finalPoints.Add(currentPair.A);
                finalPoints.Add(currentPair.B);

                Vector3 curveStart = currentPair.B;
                Vector3 curveEnd = nextPair.A;

                for (int k = 1; k <= subdivPerEdge; k++)
                {
                    float t = k / (float)(subdivPerEdge + 1);
                    Vector3 nCenter = Vector3.Lerp(curveEnd, Center, 0.3f);
                    Vector3 sample = SampleIntersectionCurvePoint(t, curveStart, curveEnd, nCenter);
                    finalPoints.Add(sample);
                }
            }

            // --- THE FIX: SCALE THE FINAL RESULT ---
            // We scale the completed shape, then snap it to the terrain so it stays grounded.
            ScalePolygonXZAboutCenter(finalPoints, Center, 2.0f);
            ConformPointsToTerrain(finalPoints, terrainClearance);

            // 8) Triangulate
            List<int> triangles = TriangulateEarClipping(finalPoints);

            if (triangles == null || triangles.Count < 3)
                return;

            FixTriangleWindingToUp(finalPoints, triangles, Vector3.up);

            // 9) Build mesh
            Mesh roadMesh = new Mesh();
            roadMesh.name = "sw Intersection Mesh";

            float uvScale = 0.05f;
            List<Vector2> uvs = new List<Vector2>(finalPoints.Count);
            for (int i = 0; i < finalPoints.Count; i++)
            {
                Vector3 v = finalPoints[i];
                uvs.Add(new Vector2(
                    0.5f + (v.x - Center.x) * uvScale,
                    0.5f + (v.z - Center.z) * uvScale
                ));
            }

            roadMesh.SetVertices(finalPoints);
            roadMesh.SetUVs(0, uvs);
            roadMesh.SetTriangles(triangles, 0);

            roadMesh.RecalculateNormals();
            roadMesh.RecalculateTangents();

            GameObject GoIntersection = CreateGameObjectSideWalk(roadMesh, roadMesh.name);
        }

        [Header("U Shape Patch Tuning")]
        public float uShapePatchSideOffset = 0f;

        // Pushes the curved side of the U patch toward the node/center.
        // Increase this to cover grass gaps between the U patch and the road/sidewalk.
        public float uShapePatchCurveOverlap = 0.1f;

        // Pushes the straight side slightly backward/forward if needed.
        // Usually leave this at 0.
        public float uShapePatchStraightOverlap = 0f;
        private Vector3 SampleIntersectionCurvePoint(float t, Vector3 curveStart, Vector3 curveEnd, Vector3 center)
        {
            Vector3 midpoint = Vector3.Lerp(curveStart, curveEnd, 0.5f);
            Vector3 control = Vector3.Lerp(midpoint, center, 0.3f);
            return CalculateQuadraticBezierPoint(t, curveStart, control, curveEnd);
        }
        private static bool LineIntersectionXZ(
    Vector3 p1,
    Vector3 d1,
    Vector3 p2,
    Vector3 d2,
    out Vector3 result)
        {
            result = Vector3.zero;

            float det = d1.x * d2.z - d1.z * d2.x;

            if (Mathf.Abs(det) < 0.0001f)
                return false;

            Vector3 diff = p2 - p1;

            float t =
                (diff.x * d2.z - diff.z * d2.x)
                / det;

            result = p1 + d1 * t;

            return true;
        }

        private static Vector3 LeftNormal(Vector3 dir)
        {
            return new Vector3(dir.z, 0f, -dir.x).normalized;
        }
        private GameObject BuildUShapePatchMesh(Vector3 p0, Vector3 p2, Vector3 Center, int subdivPerEdge)
        {
            List<Vector3> vertices = new List<Vector3>();
            List<int> triangles = new List<int>();

            int sampleCount = Mathf.Max(6, subdivPerEdge + 2);

            List<Vector3> roadEdgePoints = new List<Vector3>();
            List<Vector3> outerSidewalkPoints = new List<Vector3>();

            Vector3 chord = p2 - p0;
            chord.y = 0f;

            if (chord.sqrMagnitude < 0.0001f)
                return null;
            Vector3 nCenter = Vector3.Lerp(p2, Center, 0.2f);

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)(sampleCount - 1);
                Vector3 point = SampleIntersectionCurvePoint(t, p0, p2, Center);
                roadEdgePoints.Add(point);
            }

            roadEdgePoints[0] = p0;
            roadEdgePoints[roadEdgePoints.Count - 1] = p2;

            Vector3 mouthForward = p2 - p0;
            mouthForward.y = 0f;

            if (mouthForward.sqrMagnitude < 0.0001f)
                return null;

            mouthForward.Normalize();

            Vector3 mouthNormalA = new Vector3(mouthForward.z, 0f, -mouthForward.x).normalized;
            Vector3 mouthNormalB = -mouthNormalA;

            Vector3 mouthMid = Vector3.Lerp(p0, p2, 0.5f);
            Vector3 mouthAway = mouthMid - Center;
            mouthAway.y = 0f;

            Vector3 mouthOutwardNormal = mouthNormalA;

            if (mouthAway.sqrMagnitude > 0.0001f)
            {
                mouthAway.Normalize();

                if (Vector3.Dot(mouthNormalB, mouthAway) > Vector3.Dot(mouthNormalA, mouthAway))
                    mouthOutwardNormal = mouthNormalB;
            }

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)(sampleCount - 1);
                bool isMouth = i == 0 || i == sampleCount - 1;

                Vector3 basePoint = roadEdgePoints[i];

                Vector3 tangent = GetPatchTangent(roadEdgePoints, i);
                tangent.y = 0f;

                if (tangent.sqrMagnitude < 0.0001f)
                    tangent = mouthForward;

                tangent.Normalize();

                Vector3 normalA = new Vector3(tangent.z, 0f, -tangent.x).normalized;
                Vector3 normalB = -normalA;

                Vector3 awayFromCenter = basePoint - Center;
                awayFromCenter.y = 0f;

                Vector3 curveOutwardNormal = normalA;

                if (awayFromCenter.sqrMagnitude > 0.0001f)
                {
                    awayFromCenter.Normalize();

                    if (Vector3.Dot(normalB, awayFromCenter) > Vector3.Dot(normalA, awayFromCenter))
                        curveOutwardNormal = normalB;
                }

                float blendToCurve = Mathf.Sin(t * Mathf.PI);
                blendToCurve = Mathf.SmoothStep(0f, 1f, blendToCurve);

                Vector3 outwardNormal = Vector3.Slerp(
                    mouthOutwardNormal,
                    curveOutwardNormal,
                    blendToCurve);

                outwardNormal.y = 0f;

                if (outwardNormal.sqrMagnitude < 0.0001f)
                    outwardNormal = mouthOutwardNormal;

                outwardNormal.Normalize();

                Vector3 outerPoint = basePoint + outwardNormal * sideWalkWidth;

                if (isMouth)
                    outerPoint = basePoint + mouthOutwardNormal * sideWalkWidth;

                outerSidewalkPoints.Add(outerPoint);
            }

            outerSidewalkPoints[0] = roadEdgePoints[0] + mouthOutwardNormal * sideWalkWidth;
            outerSidewalkPoints[outerSidewalkPoints.Count - 1] =
                roadEdgePoints[roadEdgePoints.Count - 1] + mouthOutwardNormal * sideWalkWidth;

            // Miter sharp corners: find self-intersection of outer edge and trim
            for (int i = 0; i < outerSidewalkPoints.Count - 2; i++)
            {
                for (int j = i + 2; j < outerSidewalkPoints.Count - 1; j++)
                {
                    Vector3 intersection;
                    if (LineLineIntersection2D(
                        outerSidewalkPoints[i], outerSidewalkPoints[i + 1],
                        outerSidewalkPoints[j], outerSidewalkPoints[j + 1],
                        out intersection))
                    {
                        // Found the miter point - remove the loop and insert the intersection
                        int start = i + 1;
                        int count = j - i;

                        // Remove the folded-over outer points
                        outerSidewalkPoints.RemoveRange(start, count);

                        // Remove corresponding road points
                        roadEdgePoints.RemoveRange(start, count);

                        // Insert the miter intersection point for outer edge
                        outerSidewalkPoints.Insert(start, intersection);

                        // For the road edge, interpolate a corresponding point
                        float t = (float)(i + 1) / (sampleCount - 1);
                        Vector3 roadMiterPoint = SampleIntersectionCurvePoint(t, p0, p2, Center);
                        roadEdgePoints.Insert(start, roadMiterPoint);

                        sampleCount = roadEdgePoints.Count;

                        // Exit nested loops since we've modified the collections
                        i = outerSidewalkPoints.Count;
                        break;
                    }
                }
            }

            if (Mathf.Abs(uShapePatchSideOffset) > 0.0001f)
            {
                for (int i = 0; i < sampleCount; i++)
                {
                    Vector3 tangent = GetPatchTangent(roadEdgePoints, i);
                    tangent.y = 0f;

                    if (tangent.sqrMagnitude < 0.0001f)
                        tangent = mouthForward;

                    tangent.Normalize();

                    Vector3 right = new Vector3(tangent.z, 0f, -tangent.x).normalized;
                    Vector3 offset = right * uShapePatchSideOffset;

                    outerSidewalkPoints[i] += offset;
                }
            }

            for (int i = 0; i < sampleCount; i++)
            {
                vertices.Add(outerSidewalkPoints[i] + Vector3.up * 0.005f);
                vertices.Add(roadEdgePoints[i] + Vector3.up * 0.005f);
            }

            ConformPointsToTerrain(vertices, terrainClearance);

            for (int i = 0; i < sampleCount - 1; i++)
            {
                int baseA = i * 2;
                int baseB = (i + 1) * 2;

                int outerA = baseA;
                int roadA = baseA + 1;

                int outerB = baseB;
                int roadB = baseB + 1;

                triangles.Add(outerA);
                triangles.Add(roadA);
                triangles.Add(outerB);

                triangles.Add(outerB);
                triangles.Add(roadA);
                triangles.Add(roadB);
            }

            if (triangles.Count < 3)
                return null;

            FixTriangleWindingToUp(vertices, triangles, Vector3.up);

            Mesh uShapeMesh = new Mesh();
            uShapeMesh.name = "Sidewalk UA patch";
            uShapeMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

            float uvRepeatEveryMeters = 4f;
            float vRepeatEveryMeters = 4f;

            List<Vector2> uvs = new List<Vector2>(vertices.Count);

            float uDist = 0f;

            for (int i = 0; i < sampleCount; i++)
            {
                if (i > 0)
                {
                    Vector3 outerPrev = vertices[(i - 1) * 2 + 0];
                    Vector3 outerCurr = vertices[i * 2 + 0];

                    Vector3 roadPrev = vertices[(i - 1) * 2 + 1];
                    Vector3 roadCurr = vertices[i * 2 + 1];

                    outerPrev.y = 0f;
                    outerCurr.y = 0f;

                    roadPrev.y = 0f;
                    roadCurr.y = 0f;

                    float outerSeg = Vector3.Distance(outerPrev, outerCurr);
                    float roadSeg = Vector3.Distance(roadPrev, roadCurr);

                    uDist += (outerSeg + roadSeg) * 0.5f;
                }

                float u = uvRepeatEveryMeters <= 0.0001f
                    ? uDist
                    : uDist / uvRepeatEveryMeters;

                Vector3 outerPoint = vertices[i * 2 + 0];
                Vector3 roadPoint = vertices[i * 2 + 1];

                outerPoint.y = 0f;
                roadPoint.y = 0f;

                float vOuter = 0f;
                float vRoad = Vector3.Distance(outerPoint, roadPoint);

                if (vRepeatEveryMeters > 0.0001f)
                {
                    vOuter /= vRepeatEveryMeters;
                    vRoad /= vRepeatEveryMeters;
                }

                uvs.Add(new Vector2(u, vOuter));
                uvs.Add(new Vector2(u, vRoad));
            }

            uShapeMesh.SetVertices(vertices);
            uShapeMesh.SetUVs(0, uvs);
            uShapeMesh.SetTriangles(triangles, 0);

            uShapeMesh = SubdivideSafe(uShapeMesh, 2);

            uShapeMesh.RecalculateNormals();
            uShapeMesh.RecalculateTangents();
            uShapeMesh.RecalculateBounds();

           return CreateGameObjectSideWalk(uShapeMesh, uShapeMesh.name);
        }

        // 2D line intersection in XZ plane
        

        // Helper method to detect line intersections
        private bool LineLineIntersection(Vector3 a1, Vector3 a2, Vector3 b1, Vector3 b2, out Vector3 intersection)
        {
            intersection = Vector3.zero;

            float x1 = a1.x, z1 = a1.z;
            float x2 = a2.x, z2 = a2.z;
            float x3 = b1.x, z3 = b1.z;
            float x4 = b2.x, z4 = b2.z;

            float denominator = (x1 - x2) * (z3 - z4) - (z1 - z2) * (x3 - x4);

            if (Mathf.Abs(denominator) < 0.0001f)
                return false;

            float t = ((x1 - x3) * (z3 - z4) - (z1 - z3) * (x3 - x4)) / denominator;
            float u = -((x1 - x2) * (z1 - z3) - (z1 - z2) * (x1 - x3)) / denominator;

            if (t >= 0 && t <= 1 && u >= 0 && u <= 1)
            {
                intersection = new Vector3(
                    x1 + t * (x2 - x1),
                    Mathf.Lerp(a1.y, a2.y, t),
                    z1 + t * (z2 - z1)
                );
                return true;
            }

            return false;
        }
        private Vector3 GetPatchTangent(List<Vector3> points, int index)
        {
            if (points == null || points.Count < 2)
                return Vector3.forward;

            Vector3 tangent;

            if (index <= 0)
            {
                tangent = points[1] - points[0];
            }
            else if (index >= points.Count - 1)
            {
                tangent = points[points.Count - 1] - points[points.Count - 2];
            }
            else
            {
                Vector3 prev = points[index] - points[index - 1];
                Vector3 next = points[index + 1] - points[index];

                prev.y = 0f;
                next.y = 0f;

                if (prev.sqrMagnitude > 0.0001f)
                    prev.Normalize();

                if (next.sqrMagnitude > 0.0001f)
                    next.Normalize();

                tangent = prev + next;

                if (tangent.sqrMagnitude < 0.0001f)
                    tangent = next.sqrMagnitude > 0.0001f ? next : prev;
            }

            tangent.y = 0f;

            if (tangent.sqrMagnitude < 0.0001f)
                tangent = Vector3.forward;

            return tangent.normalized;
        }
        private void ApplyUShapePatchCenterOffset(List<Vector3> points, Vector3 center, float offset)
        {
            if (points == null || points.Count == 0)
                return;

            if (Mathf.Abs(offset) <= 0.0001f)
                return;

            for (int i = 0; i < points.Count; i++)
            {
                Vector3 dir = points[i] - center;
                dir.y = 0f;

                if (dir.sqrMagnitude <= 0.0001f)
                    continue;

                dir.Normalize();

                points[i] += dir * offset;
            }
        }
        public void GenerateRoadIntersectionUShapeAreasOnly(List<Vector3> points, Vector3 Center, bool main)
        {
            if (points == null || points.Count < 3)
                return;

            List<Vector3> roadPoints = new List<Vector3>(points);

            ScalePolygonXZAboutCenter(roadPoints, Center, 1.0f);
            ConformPointsToTerrain(roadPoints, terrainClearance);

            if (roadPoints.Count < 4 || roadPoints.Count % 2 != 0)
                return;

            // Keep this matching the road intersection subdivision.
            // BuildUShapePatchMesh uses sampleCount = subdivPerEdge + 2,
            // giving the same t values as the road curve: 0, 1/5, 2/5, 3/5, 4/5, 1.
            int subdivPerEdge = 16;

            List<RoadIntersectionPair> roadPairs = new();
            for (int i = 0; i < roadPoints.Count; i += 2)
            {
                Vector3 a = roadPoints[i];
                Vector3 b = roadPoints[i + 1];
                Vector3 mid = Vector3.Lerp(a, b, 0.5f);
                roadPairs.Add(new RoadIntersectionPair
                {
                    A = a,
                    B = b,
                    Mid = mid,
                    Angle = Mathf.Atan2(mid.z - Center.z, mid.x - Center.x)
                });
            }

            if (roadPairs == null || roadPairs.Count < 2)
            {
                return;
            }

            // Use exactly the same validated mouth ordering as the road surface.
            // The old independent ordering could connect the wrong mouth corners
            // and create the long sidewalk triangles seen at OSM intersections.
            roadPairs = SanitizeRoadIntersectionPairs(roadPairs, Center);
            if (roadPairs.Count < 2)
                return;

            for (int i = 0; i < roadPairs.Count; i++)
            {
                RoadIntersectionPair pair = roadPairs[i];

                pair.OuterA = OffsetPointOutwardFromCenter(pair.A, Center, sideWalkWidth);
                pair.OuterB = OffsetPointOutwardFromCenter(pair.B, Center, sideWalkWidth);

                roadPairs[i] = pair;
            }

            for (int i = 0; i < roadPairs.Count; i++)
            {
                RoadIntersectionPair currentPair = roadPairs[i];
                RoadIntersectionPair nextPair = roadPairs[(i + 1) % roadPairs.Count];

                Vector3 forwardStart = (currentPair.B - currentPair.A).normalized;
                Vector3 forwardEnd = (nextPair.A - nextPair.B).normalized;
                Vector3 start = currentPair.B;
                Vector3 end = nextPair.A;
                Vector3 direction = (end - start).normalized;

                // Calculate the "Side" vector (Perpendicular to the segment)
                // This uses the Cross product to find a vector pointing 90 degrees away
                Vector3 sideDirection = Vector3.Cross(direction, Vector3.up).normalized;
                // Note: If your segment is pointing straight up, use Vector3.right instead of Vector3.up

                float moveSideAmount = 0f; // How far to move the segment to the side
                float extendAmount = 0f;   // How much to grow the ends outward

                // 1. Move the start: Move it SIDEWAYS, then push it BACKWARD to extend
                Vector3 pushedStart = start + (sideDirection * moveSideAmount) - (direction * extendAmount);

                // 2. Move the end: Move it SIDEWAYS, then push it FORWARD to extend
                Vector3 pushedEnd = end + (sideDirection * moveSideAmount) + (direction * extendAmount);



                float gapDist = Vector3.Distance(start, end);

                if (gapDist < 0.05f)
                    continue;

                if (SideWalks)
                {
                    List<Vector3> sideWalkIntersectionsPointsT = new List<Vector3>();
                    //raycast down to check if center is on the road mesh
                    RaycastHit h;
                    Vector3 fwd = (pushedStart - pushedEnd).normalized;
                    Vector3 rght = Vector3.Cross(fwd, Vector3.up);
                    Physics.Raycast(Vector3.Lerp(pushedStart, pushedEnd, 0.5f)+(rght*0.01f)+(Vector3.up*100), Vector3.down, out h, 1000f);
                    bool roadHit = false;
                    if (h.collider != null)
                    {
                        if (h.collider.gameObject.name.Contains("Road"))
                        {
                            
                            //move pushed start to the right by sidewalk width

                            // 1. Move the start: Move it SIDEWAYS, then push it BACKWARD to extend
                             pushedStart = start + (sideDirection * moveSideAmount) - (direction * 1.5f);

                            // 2. Move the end: Move it SIDEWAYS, then push it FORWARD to extend
                            pushedEnd = end + (sideDirection * moveSideAmount) + (direction * 1.5f);

                            roadHit = true;
                        }
                    }
                    GameObject go = BuildUShapePatchMesh(pushedStart, pushedEnd, Center, subdivPerEdge);
                    if (roadHit)
                    {
                        go.transform.position += (rght * sideWalkWidth * 0.89f);

                    }

                    Vector3 dp1 = currentPair.A;
                    Vector3 dp2 = currentPair.B;

                    // Add the points for sidewalk generation.
                    sideWalkIntersectionsPointsT.Add(dp1);
                    sideWalkIntersectionsPointsT.Add(dp2);
                    //Vector3 forward = (dp2 - dp1).normalized;
                    //Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
                    //offset the points to the right
                    //dp1 = dp1 + (right*sideWalkWidth);
                    //dp2 = dp2 + (right * sideWalkWidth);

                    Vector3 point2 = Vector3.Lerp(dp1, dp2, 0.5f);

                    // Create pairs for sidewalk.
                    List<CenterBoolPair> pairs = new List<CenterBoolPair>();

                    CenterBoolPair pair = new CenterBoolPair();
                    CenterBoolPair pair1 = new CenterBoolPair();
                    pair.Center = dp1;
                  
                    pair1.Center =point2 ;

                    CenterBoolPair pair2 = new CenterBoolPair();
                    pair2.Center = dp2;

                    pairs.Add(pair);
                    pairs.Add(pair1);
                    pairs.Add(pair2);

                    //GenerateSidewalkContinue(pairs, main, sideWalkWidth, sideWalkWidth, true, false);
                    //GenerateSidewalkContinue(pairs, main, sideWalkWidth, sideWalkWidth, false, false);
                    //GenerateRoadContinue(pairs, main, sideWalkWidth, sideWalkWidth);

                    pairs.Clear();
                }
            }
        }




        private List<RoadIntersectionPair> BuildRoadWidthPairs(
    List<Vector3> roadPoints,
    Vector3 center,
    float targetRoadWidth,
    float tolerance)
        {
            List<RoadIntersectionPair> pairs = new List<RoadIntersectionPair>();
            HashSet<int> used = new HashSet<int>();

            for (int i = 0; i < roadPoints.Count; i++)
            {
                if (used.Contains(i))
                    continue;

                int bestIndex = -1;
                float bestError = float.MaxValue;

                for (int j = 0; j < roadPoints.Count; j++)
                {
                    if (i == j || used.Contains(j))
                        continue;

                    float dist = Vector3.Distance(roadPoints[i], roadPoints[j]);
                    float error = Mathf.Abs(dist - targetRoadWidth);

                    if (error < bestError)
                    {
                        bestError = error;
                        bestIndex = j;
                    }
                }

                if (bestIndex != -1 && bestError <= tolerance)
                {
                    Vector3 a = roadPoints[i];
                    Vector3 b = roadPoints[bestIndex];
                    Vector3 mid = Vector3.Lerp(a, b, 0.5f);

                    float pairAngle = Mathf.Atan2(mid.z - center.z, mid.x - center.x);

                    pairs.Add(new RoadIntersectionPair
                    {
                        A = a,
                        B = b,
                        Mid = mid,
                        Angle = pairAngle
                    });

                    used.Add(i);
                    used.Add(bestIndex);
                }
            }

            pairs.Sort((p1, p2) => p1.Angle.CompareTo(p2.Angle));

            for (int i = 0; i < pairs.Count; i++)
            {
                RoadIntersectionPair pair = pairs[i];

                float angleA = Mathf.Atan2(pair.A.z - center.z, pair.A.x - center.x);
                float angleB = Mathf.Atan2(pair.B.z - center.z, pair.B.x - center.x);

                float delta = Mathf.DeltaAngle(angleA * Mathf.Rad2Deg, angleB * Mathf.Rad2Deg);

                if (delta < 0f)
                {
                    Vector3 temp = pair.A;
                    pair.A = pair.B;
                    pair.B = temp;
                }

                pairs[i] = pair;
            }

            return pairs;
        }
        private void FixTriangleWindingToUp(List<Vector3> verts, List<int> tris, Vector3 targetUp)
        {
            if (tris == null || tris.Count < 3) return;

            for (int i = 0; i + 2 < tris.Count; i += 3)
            {
                Vector3 a = verts[tris[i]];
                Vector3 b = verts[tris[i + 1]];
                Vector3 c = verts[tris[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude > 0.0001f && Vector3.Dot(n, targetUp) < 0f)
                {
                    int tmp = tris[i + 1];
                    tris[i + 1] = tris[i + 2];
                    tris[i + 2] = tmp;
                }
            }
        }
        public static Vector3 CalculateQuadraticBezierPoint(float t, Vector3 p0, Vector3 p1, Vector3 p2)
        {
            float u = 1 - t;
            float tt = t * t;
            float uu = u * u;
            return uu * p0 + 2f * u * t * p1 + tt * p2;
        }
        private float PolygonAreaXZ(List<Vector3> verts)
        {
            float area = 0f;
            int n = verts.Count;
            for (int i = 0; i < n; i++)
            {
                Vector3 a = verts[i];
                Vector3 b = verts[(i + 1) % n];
                area += a.x * b.z - b.x * a.z;
            }
            return area * 0.5f;
        }

        private bool IsConvexXZ(Vector3 a, Vector3 b, Vector3 c)
        {
            // returns true if angle ABC is convex for CCW polygon (cross.z > 0)
            Vector2 ab = new Vector2(b.x - a.x, b.z - a.z);
            Vector2 bc = new Vector2(c.x - b.x, c.z - b.z);
            float cross = ab.x * bc.y - ab.y * bc.x;
            return cross > 1e-6f;
        }

        private bool IsTriangleValidXZ(Vector3 a, Vector3 b, Vector3 c)
        {
            // reject very skinny / degenerate triangles
            Vector2 ab = new Vector2(b.x - a.x, b.z - a.z);
            Vector2 ac = new Vector2(c.x - a.x, c.z - a.z);
            float area2 = Mathf.Abs(ab.x * ac.y - ab.y * ac.x);
            return area2 > 1e-6f;
        }

        private bool PointInTriangleXZ(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector2 p2 = new Vector2(p.x, p.z);
            Vector2 a2 = new Vector2(a.x, a.z);
            Vector2 b2 = new Vector2(b.x, b.z);
            Vector2 c2 = new Vector2(c.x, c.z);

            // Barycentric technique
            Vector2 v0 = c2 - a2;
            Vector2 v1 = b2 - a2;
            Vector2 v2 = p2 - a2;

            float dot00 = Vector2.Dot(v0, v0);
            float dot01 = Vector2.Dot(v0, v1);
            float dot02 = Vector2.Dot(v0, v2);
            float dot11 = Vector2.Dot(v1, v1);
            float dot12 = Vector2.Dot(v1, v2);

            float denom = dot00 * dot11 - dot01 * dot01;
            if (Mathf.Abs(denom) < 1e-9f) return false;

            float u = (dot11 * dot02 - dot01 * dot12) / denom;
            float v = (dot00 * dot12 - dot01 * dot02) / denom;

            // inside if u,v >= 0 and u+v < 1 (allow boundary by small epsilon)
            return (u >= -1e-4f) && (v >= -1e-4f) && (u + v <= 1f + 1e-4f);
        }
        private List<Vector3> RemoveCloseDuplicates(List<Vector3> pts, float minDist)
        {
            List<Vector3> outPts = new List<Vector3>();
            float minDistSq = minDist * minDist;
            foreach (var p in pts)
            {
                bool found = false;
                foreach (var q in outPts)
                {
                    if ((new Vector2(p.x, p.z) - new Vector2(q.x, q.z)).sqrMagnitude <= minDistSq)
                    {
                        found = true;
                        break;
                    }
                }
                if (!found) outPts.Add(p);
            }
            return outPts;
        }
        private List<int> TriangulateEarClipping(List<Vector3> verts)
        {
            int n = verts.Count;
            if (n < 3) return null;

            // Work on a list of indices
            List<int> indices = new List<int>(n);
            for (int i = 0; i < n; i++) indices.Add(i);

            // Ensure polygon is CCW for the algorithm (compute signed area in XZ)
            float area = PolygonAreaXZ(verts);
            if (area < 0f) // if negative, polygon is CW -> reverse to CCW
            {
                indices.Reverse();
            }

            List<int> result = new List<int>();

            int guard = 0;
            while (indices.Count > 3 && guard < 10000)
            {
                bool earFound = false;
                for (int i = 0; i < indices.Count; i++)
                {
                    int prevIndex = indices[(i - 1 + indices.Count) % indices.Count];
                    int currIndex = indices[i];
                    int nextIndex = indices[(i + 1) % indices.Count];

                    Vector3 a = verts[prevIndex];
                    Vector3 b = verts[currIndex];
                    Vector3 c = verts[nextIndex];

                    if (!IsTriangleValidXZ(a, b, c)) continue;

                    if (IsConvexXZ(a, b, c))
                    {
                        bool containsOther = false;
                        for (int j = 0; j < indices.Count; j++)
                        {
                            int idx = indices[j];
                            if (idx == prevIndex || idx == currIndex || idx == nextIndex) continue;
                            if (PointInTriangleXZ(verts[idx], a, b, c))
                            {
                                containsOther = true;
                                break;
                            }
                        }

                        if (!containsOther)
                        {
                            // It's an ear
                            result.Add(prevIndex);
                            result.Add(currIndex);
                            result.Add(nextIndex);

                            indices.RemoveAt(i);
                            earFound = true;
                            break;
                        }
                    }
                }

                if (!earFound)
                {
                    // fallback: polygon might be degenerate, break to avoid infinite loop
                    break;
                }

                guard++;
            }

            // Add the final triangle
            if (indices.Count == 3)
            {
                result.Add(indices[0]);
                result.Add(indices[1]);
                result.Add(indices[2]);
            }

            return result;
        }


        public List<Vector3> GenerateSidewalkIntersectionPoints(Vector3 pointA, Vector3 pointB)
        {
            List<Vector3> sidewalkPoints = new List<Vector3>();

            // 1. Calculate road direction
            Vector3 roadDirection = (pointB - pointA).normalized;

            // 2. Calculate right direction (perpendicular to road)
            Vector3 rightDirection = Vector3.Cross(roadDirection, Vector3.up).normalized;

            // 3. Create points offset to the right
            Vector3 pointARight = pointA + rightDirection * sideWalkWidth;
            Vector3 pointBRight = pointB + rightDirection * sideWalkWidth;

            // 4. Calculate backward direction (opposite of road direction)
            Vector3 backwardDirection = -roadDirection;

            // 5. Create extended points (going backward)
            Vector3 pointAExtended = pointA + backwardDirection * sidewalkIntersectionExtension;
            Vector3 pointARightExtended = pointARight + backwardDirection * sidewalkIntersectionExtension;
            Vector3 pointBExtended = pointB + backwardDirection * sidewalkIntersectionExtension;
            Vector3 pointBRightExtended = pointBRight + backwardDirection * sidewalkIntersectionExtension;

            // 6. Arrange in clockwise order (8 points)
            sidewalkPoints.Add(pointA);              // 0: Original point A
            sidewalkPoints.Add(pointARight);        // 1: Right of point A
            sidewalkPoints.Add(pointBRight);        // 2: Right of point B
            sidewalkPoints.Add(pointB);             // 3: Original point B
            sidewalkPoints.Add(pointBExtended);     // 4: Extended from point B
            sidewalkPoints.Add(pointBRightExtended); // 5: Extended from point B right
            sidewalkPoints.Add(pointARightExtended); // 6: Extended from point A right
            sidewalkPoints.Add(pointAExtended);     // 7: Extended from point A

            return sidewalkPoints;
        }
        public List<Vector3> scaleBetweenPoints(float width, List<Vector3> points)
        {
            List<Vector3> scaledPoints = new List<Vector3>();
            for (int i = 0; i < points.Count; i += 2)
            {
                Vector3 pA = points[i];
                Vector3 pB = points[i + 1];
                //get the width between the points as is
                float currentWidth = Vector3.Distance(pA, pB);
                //get the direction between the points
                Vector3 direction = (pB - pA).normalized;
                //set each point to a 0 width location by subtracting half the current width in the direction
                Vector3 centerPoint = pA + direction * (currentWidth / 2f);
                //now scale out from the center point to the desired width
                Vector3 newPA = centerPoint - direction * (width / 2f);
                Vector3 newPB = centerPoint + direction * (width / 2f);
                //get right direction
                Vector3 right = Vector3.Cross(Vector3.up, direction).normalized;
                //create control point offset by half the width in the right direction
                Vector3 controlPoint = centerPoint + right * (width / 2f);
                var (newA, newB) = TranslatePairKeepWidth(newPA, newPA, controlPoint);
                scaledPoints.Add(newPA);
                scaledPoints.Add(newPB);


            }
            return scaledPoints;
        }

        public (Vector3 newPointA, Vector3 newPointB) TranslatePairKeepWidth(
    Vector3 pointA,
    Vector3 pointB,
    Vector3 controlPoint)
        {
            // Get current width and direction
            float currentWidth = Vector3.Distance(pointA, pointB);
            Vector3 direction = (pointB - pointA).normalized;

            // Find the original center between the two points
            Vector3 originalCenter = pointA + direction * (currentWidth / 2f);

            // Calculate translation vector from original center to control point
            Vector3 translation = controlPoint - originalCenter;

            // Apply translation to both points
            Vector3 newPointA = pointA + translation;
            Vector3 newPointB = pointB + translation;

            return (newPointA, newPointB);
        }
        public void GenerateSidewalkIntersection(List<Vector3> points, Vector3 Center)
        {
            //scale points
            float m_multiplier = 1.1f;

            ScalePolygonXZAboutCenter(points, Center, m_multiplier);



            ConformPointsToTerrain(points, terrainClearance);


            float referenceAngle = Mathf.Atan2(points[0].z - Center.z, points[0].x - Center.x);

            points.Sort((a, b) =>
            {
                // Compute angles relative to the Center
                float angleA = Mathf.Atan2(a.z - Center.z, a.x - Center.x) - referenceAngle;
                float angleB = Mathf.Atan2(b.z - Center.z, b.x - Center.x) - referenceAngle;

                // Normalize angles to [0, 2?)
                if (angleA < 0) angleA += 2f * Mathf.PI;
                if (angleB < 0) angleB += 2f * Mathf.PI;

                // Now compare the normalized angles
                return angleA.CompareTo(angleB);
            });

            //points.AddRange(PairPoints(points, Center));

            //make points distinct
            points = points.Distinct().ToList();

            points.Sort((a, b) =>
            {
                // Compute angles relative to the Center
                float angleA = Mathf.Atan2(a.z - Center.z, a.x - Center.x) - referenceAngle;
                float angleB = Mathf.Atan2(b.z - Center.z, b.x - Center.x) - referenceAngle;

                // Normalize angles to [0, 2?)
                if (angleA < 0) angleA += 2f * Mathf.PI;
                if (angleB < 0) angleB += 2f * Mathf.PI;

                // Now compare the normalized angles
                return angleA.CompareTo(angleB);
            });


            Vector3 pA = Vector3.zero;
            Vector3 pB = Vector3.zero;

            ConformPointsToTerrain(points, terrainClearance);

            //points.AddRange( PairPoints(points,Center));
            points = points.Distinct().ToList();






            // Sort the points in clockwise order around the center
            points.Sort((x, y) =>
            {
                float angleA = Mathf.Atan2(x.z - Center.z, x.x - Center.x);
                float angleB = Mathf.Atan2(y.z - Center.z, y.x - Center.x);
                return angleA.CompareTo(angleB);
            });







            Mesh mesh = new Mesh();
            mesh.name = "Sidewalk Intersection Mesh";

            List<Vector3> vertices = new List<Vector3>();
            List<int> triangles = new List<int>();
            List<Vector2> uvs = new List<Vector2>();

            // Calculate overall bounds for UV normalization
            Bounds uvBounds = new Bounds(new Vector3(Center.x, 0f, Center.z), Vector3.zero);
            uvBounds.Encapsulate(new Vector3(Center.x, 0f, Center.z));
            foreach (var point in points)
            {
                uvBounds.Encapsulate(new Vector3(point.x, 0f, point.z));
            }

            // Prevent zero size to avoid division by zero
            if (uvBounds.size.x == 0f) uvBounds.size += new Vector3(1f, 0f, 0f);
            if (uvBounds.size.z == 0f) uvBounds.size += new Vector3(0f, 0f, 1f);


            // Choose a scale factor for tiling (adjust as needed)
            float uvScale = 0.05f;

            for (int j = 0; j < points.Count; j++)
            {
                // Create triangle vertices: center, current point, next point
                vertices.Add(Center);
                vertices.Add(points[j]);
                vertices.Add(j == points.Count - 1 ? points[0] : points[j + 1]);

                // Compute UVs relative to the center
                // This maps the center of the intersection to (0.5, 0.5)
                Vector2 uvCenter = new Vector2(0.5f, 0.5f);
                Vector2 uvPoint1 = new Vector2(0.5f + (points[j].x - Center.x) * uvScale,
                0.5f + (points[j].z - Center.z) * uvScale);
                Vector2 uvPoint2 = (j == points.Count - 1)
                ? new Vector2(0.5f + (points[0].x - Center.x) * uvScale,
                0.5f + (points[0].z - Center.z) * uvScale)
                : new Vector2(0.5f + (points[j + 1].x - Center.x) * uvScale,
                0.5f + (points[j + 1].z - Center.z) * uvScale);

                // Add the UVs in the same order as vertices
                uvs.Add(uvCenter);
                uvs.Add(uvPoint1);
                uvs.Add(uvPoint2);

                // And add triangle indices as before
                int baseIndex = j * 3;
                triangles.Add(baseIndex);
                triangles.Add(baseIndex + 2);
                triangles.Add(baseIndex + 1);
            }



            // Assign vertices, UVs, and triangles to the mesh
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            
            // Recalculate normals
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();



            mesh.name = "SideWalk Intersection Mesh";




            // Create the GameObject for the intersection
            CreateGameObjectSideWalk(mesh, mesh.name);

        }
        private void ScalePolygonXZAboutCenter_Multiply(List<Vector3> pts, Vector3 center, float scale)
        {
            if (pts == null) return;

            // Avoid inverted/NaN scaling disasters
            if (float.IsNaN(scale) || float.IsInfinity(scale)) return;

            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 p = pts[i];

                float dx = p.x - center.x;
                float dz = p.z - center.z;

                // IMPORTANT: multiply (0.5 shrinks, 2 grows)
                p.x = center.x + dx * scale;
                p.z = center.z + dz * scale;

                pts[i] = p;
            }
        }
        public void GenerateSidewalkIntersection(List<Vector3> points, Vector3 center, bool main)
        {
            if (points == null || points.Count < 3) return;

            List<Vector3> pts = new List<Vector3>(points);

            // Keep sidewalk intersection consistent with road intersection sizing
            float scale = main ? 1f : 0.5f;
            ScalePolygonXZAboutCenter_Multiply(pts, center, scale);

            // Push outward for sidewalk area
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 dir = (pts[i] - center);
                dir.y = 0f;
                if (dir.sqrMagnitude > 1e-6f) dir.Normalize();
                pts[i] += dir * (sideWalkWidth * 2f);
            }

            ConformPointsToTerrain(pts, terrainClearance * 0.5f);
            if (TryGetTerrainHit(center, out var hit)) center.y = hit.point.y + terrainClearance * 0.5f;

            pts = OrderPointsClockwise(pts, center);
            pts = pts.Distinct().ToList();

            Mesh m = BuildTriangleFan(pts, center, uvScale: 0.05f);
            if (m == null) return;

            EnsureWindingFacesUp(m);

            m = SubdivideSafe(m, 1);
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            m.name = "Sidewalk Intersection Mesh";

            CreateGameObjectSideWalk(m, m.name);
        }
        private void ScalePolygonXZAboutCenter(List<Vector3> pts, Vector3 center, float scale)
        {
            if (pts == null) return;

            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 p = pts[i];
                float dx = p.x - center.x;
                float dz = p.z - center.z;

                p.x = center.x + dx * scale;
                p.z = center.z + dz * scale;

                pts[i] = p;
            }
        }
        private List<Vector3> OrderPointsClockwise(List<Vector3> points, Vector3 center)
        {
            return points.OrderBy(p => Mathf.Atan2(p.z - center.z, p.x - center.x)).ToList();
        }

        private Mesh BuildTriangleFan(List<Vector3> points, Vector3 center, float uvScale)
        {
            if (points == null || points.Count < 3) return null;

            var vertices = new List<Vector3>(points.Count * 3);
            var triangles = new List<int>(points.Count * 3);
            var uvs = new List<Vector2>(points.Count * 3);

            for (int i = 0; i < points.Count; i++)
            {
                Vector3 a = points[i];
                Vector3 b = (i == points.Count - 1) ? points[0] : points[i + 1];

                int baseIndex = vertices.Count;

                vertices.Add(center);
                vertices.Add(a);
                vertices.Add(b);

                uvs.Add(new Vector2(0.5f, 0.5f));
                uvs.Add(new Vector2(0.5f + (a.x - center.x) * uvScale, 0.5f + (a.z - center.z) * uvScale));
                uvs.Add(new Vector2(0.5f + (b.x - center.x) * uvScale, 0.5f + (b.z - center.z) * uvScale));

                // Winding chosen to face up with typical clockwise ordering
                triangles.Add(baseIndex);
                triangles.Add(baseIndex + 2);
                triangles.Add(baseIndex + 1);
            }

            var m = new Mesh();
            m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(vertices);
            m.SetUVs(0, uvs);
            m.SetTriangles(triangles, 0, true);
            return m;
        }

        private GameObject CreateGameObjectIntersection(Mesh m, string name)
        {
            GameObject obj = new GameObject(name);

            // Keep your layer behavior if UrbanArchitectGenerator exists
            var urban = GetComponent<UrbanArchitectGenerator>();
            if (urban != null) obj.layer = urban.LayerForRoadsAndBuildings;

            obj.AddComponent<MeshFilter>().sharedMesh = m;

            var mr = obj.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (IntersectionMaterial != null) mr.sharedMaterial = IntersectionMaterial;

            var mc = obj.AddComponent<MeshCollider>();
            mc.sharedMesh = m;

            obj.transform.SetParent(CreateOrFindRoadsP(), worldPositionStays: true);
            return obj;
        }
    }
}
