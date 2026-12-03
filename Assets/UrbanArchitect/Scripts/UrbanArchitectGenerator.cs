using BlockGeneration;
using GraphModel;
using RickysSoftware;
using RoadGeneration;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Szuszi;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;












namespace RickysSoftware
{
    [ExecuteAlways]
    public class UrbanArchitectGenerator : MonoBehaviour
    {
        

        #region Mostly Private Variables

        //Mostly Private Variables
        [HideInInspector]
        public float roadWidth;
        [HideInInspector]
        public Roader roader;
        private float intersectionMultiplier;
        public bool manualGenerationPos;
        public Vector3 GenerationPos;
        [HideInInspector] public bool carveTerrain = true;
        [HideInInspector]
        public List<IntersectionData> DataForIntersections = new();
        [HideInInspector]
        public List<CityCurve> GCurvesAdded = new();
        private readonly List<float[,]> Oheights = new();
        [HideInInspector]
        public List<CityCurve> LockedCurves = new();
        [HideInInspector]
        public UrbanSpline spline;
        [HideInInspector]
        public CityGenerator cityGenerator;
        private readonly float multi = 1;
        [HideInInspector]
        public List<Vector2> positionsOfNodes = new();
        private RaycastHit hit1;
        [HideInInspector]
        public List<Vector3> NormalListOfNodes = new();
        [HideInInspector]
        public List<Vector3> CheckedPoints = new();
        [HideInInspector]
        public Bounds CityBounds;
        [HideInInspector]
        public Bounds roadsBounds;
        private RaycastHit Highest;
        private Smoothit smoothIt;
        [HideInInspector]
        public UrbanSpline gSpline;
        public float DesiredRoadGrade = 0;
        [Tooltip("Vertical separation used when OSM bridge, tunnel, or layer tags do not include surveyed elevations.")]
        [Min(0f)] public float osmGradeSeparationHeight = 6f;
        [HideInInspector] public int carveSteps = 50;
        [HideInInspector] public float carveFlattenMultiplier = 20f;
        [HideInInspector] public int carveBlurRadius = 8;
        [HideInInspector, Min(1)] public int terrainSmoothIterations = 4;
        [HideInInspector] public float carveStrength = 1f;
        [HideInInspector] public bool carveBuildingFootprints = true;
        [HideInInspector] public bool fastDebugMode;
        [HideInInspector] public bool applyBuildingAdjustmentsToPrefabs;
        private bool skipNextRoadTerrainCarve;
        [HideInInspector] public bool bypassRoadsidePlacementCollision = true;
        private readonly List<Vector3> _buildingFlattenPositions = new();
        private readonly List<Vector3> _buildingFlattenSizes = new();
        private bool placementPhysicsDirty = true;
        public List<RoadNetworkRoad> RoadNetworkRoads = new();
        private readonly Dictionary<Edge, RoadNetworkRoad> roadNetworkByEdge = new();
        private readonly List<(List<Vector3> centerline, float roadWidth)> continueBuildingPaths = new();
        private const float LotRoadCellSize = 100f;
        private readonly List<LotRoadSegment> lotRoadSegments = new();
        private readonly Dictionary<Vector2Int, List<int>> lotRoadSegmentsByCell = new();
        private readonly HashSet<int> lotRoadQueryIndices = new();
        private readonly List<PlacedBuildingFootprint> placedBuildingFootprints = new();
        private readonly Dictionary<Vector2Int, List<int>> placedBuildingFootprintsByCell = new();
        private readonly HashSet<int> placedBuildingQueryIndices = new();
        private readonly struct PlacedBuildingFootprint
        {
            public readonly Vector3 Position;
            public readonly Vector3 Size;
            public readonly Quaternion Rotation;
            public PlacedBuildingFootprint(Vector3 position, Vector3 size, Quaternion rotation)
            { Position = position; Size = size; Rotation = rotation; }
        }
        private readonly struct LotRoadSegment
        {
            public readonly Vector3 A;
            public readonly Vector3 B;
            public readonly float Width;
            public LotRoadSegment(Vector3 a, Vector3 b, float width) { A = a; B = b; Width = width; }
        }
        private static readonly Dictionary<GameObject, BuildingPrefabData> buildingPrefabDataCache = new();
        private readonly struct BuildingPrefabData
        {
            public readonly BuildingType Type;
            public readonly Vector3 LocalCenter;
            public readonly Vector3 LocalSize;
            public BuildingPrefabData(BuildingType type, Vector3 localCenter, Vector3 localSize)
            { Type = type; LocalCenter = localCenter; LocalSize = localSize; }
        }

        public int LayerForRoadsAndBuildings;
        public Material Base;
        [HideInInspector]
        public Vector3 gizmoPosition;
        [HideInInspector]
        public List<NodeToV3> nodesV3sList = new();
        [HideInInspector]
        public List<Transform> tLights = new();
        [HideInInspector]
        public List<IntersectionData> iData = new();
        #endregion  //Mostly Private Variables

        #region public variables






        [Tooltip("Change these as needed")]
        public GameObject[] Buildings;
        public GameObject[] SpecialBuildings;
        [Range(0f, 360f)]
        [HideInInspector] public float allBuildingsRotationOffset;
        [HideInInspector] public float allBuildingsHeightOffset;
        [HideInInspector] public float allBuildingsDistanceFromRoad;
        public GameObject[] Signs;
        public GameObject[] SideObjects;
        public GameObject[] SpecialSideObjects;


        public float BuildingDensity = 1f;
        public float gap = 35;
        [Min(0f)] public float buildingSpacing = 1f;
        [Min(0f)]
        [Tooltip("Additional world-space distance to push lot buildings toward their nearest road.")]
        public float lotBuildingRoadwardPush;
        [Min(0f)]
        [Tooltip("Maximum additional setback allowed behind the road-facing building position.")]
        public float lotBuildingMaximumSetback = 4f;
        [Range(0, 10)]
        [Tooltip("Number of recently placed lot-building prefabs to avoid before allowing a repeat.")]
        public int lotBuildingRepeatAvoidance = 3;
        [Header("Procedural Building Test")]
        [HideInInspector] public bool instantCityUseGeneratedBuildings;
        [Min(1)] public int proceduralBuildingsPerRoad = 4;
        [Min(0f)] public float proceduralBuildingEdgeGap = 2f;
        [Min(1f)] public float proceduralBuildingDepth = 18f;
        [Min(0f), Tooltip("Distance between the road edge and generated procedural buildings.")]
        public float proceduralBuildingDistanceFromRoad = 8f;
        [Min(1f)] public float proceduralBuildingMinHeight = 10f;
        [Min(1f)] public float proceduralBuildingMaxHeight = 35f;
        [Tooltip("Random wall materials used by generated buildings. Building Wall Mat is used when this list is empty.")]
        public Material[] proceduralBuildingWallMaterials;
        [Min(0.1f)] public float proceduralBuildingWallTextureWorldSize = 12f;
        [Min(0.1f)] public float proceduralBuildingRoofTextureWorldSize = 12f;
        [Min(1)] public int maxProceduralBuildings = 5000;
        public int intervalToPlaceSpecialBuildings;
        [Header("Sideobjects Settings")]
        public float sideobjectGap = 5;
        public int intervalForSpecialSideObjects;
        public bool randomizeSideObjectRotation;
        [Range(0f, 180f)] public float sideObjectRandomYawRange = 180f;
        [Min(0f)] public float sideObjectEndTrimPadding;
        private UrbanSpline tempGSpline;
        [HideInInspector]
        public Vector3 mapSize;
        [Header("Sea level")]
        [Tooltip("Set The Sea Level if we can't find your water plane.")]
        public float Sealevel = -6;
        [HideInInspector]
        public bool finished;
        [Header("Intersection Traffic lights/Stop Signs")]
        [HideInInspector]
        public bool useStopSign;
        public float trafficLightRotationOffset;
        [HideInInspector]
        public float trafficLightRotationOffset_m;
        [Tooltip("Replace with Stop Sign if desired")]
        public GameObject trafficLight;
        public float stopSignRotationOffset;
        [HideInInspector]
        public float stopSignRotationOffset_m;
        [HideInInspector]
        public GameObject stopSign;
        [HideInInspector]
        public List<Transform> traffic_lights_list = new();
        [HideInInspector]
        public int traffic_lights_count;
        [HideInInspector]
        public List<Transform> stop_signs_list = new();
        [HideInInspector]
        public int stop_signs_count;




        // Update is called every frame, if the MonoBehaviour is enabled











        #endregion

        #region Necessary Methods

        public void ClearRoadsOnly()
        {

            // Destroy road mesh objects
            DestroyGeneratedObject(GameObject.Find("Spline - Roads"));
            DestroyGeneratedObject(GameObject.Find("roads_P"));
            DestroyGeneratedObject(GameObject.Find("Blocks_P"));

            // Clear road tracking data
            positionsOfNodes.Clear();
            NormalListOfNodes.Clear();
            nodes.Clear();
            activeNodes.Clear();
            roadSpots.Clear();
            addedNodesToRoads.Clear();
                        nodesV3sList.Clear();

        }

        public void GenerateMapOverExisting()
        {


            CityBounds.size = mapSize;
            CityBounds.center = transform.position;

            roadsBounds = CityBounds;
            roadsBounds.center = transform.position;
            roadsBounds.size = mapSize * 1f;

            BoundsBools boolBounds = new()
            {
                sideWalks = roader.SideWalks,
                bounds = CityBounds
            };

            if (!BoundsHistoryCheckCity(boolBounds))
            {
                cityGenerator.boundsHistory.Add(boolBounds);
            }

            //remove existing roads and sidewalks
            GameObject roadsP = CreateSplineParentIfNeeded();
            GameObject Spline = roadsP;
           
            if (Spline != null)
            {
                DestroyGeneratedObject(Spline);
            }

            if (roadsP != null)
            {
                DestroyGeneratedObject(roadsP);
            }


            if (cityGenerator.roadGraph != null)
            {
                cityGenerator.ThreadProcOverExisting();

            }
        }

        public GameObject CreateBlocksParentIfNeeded()
        {
            
            if (!FindAnyObjectByType<BlocksType>())
            {
              
            }
            else
            {
                
            }
            return null;
        }
        public GameObject CreateSplineParentIfNeeded()
        {
            GameObject roadsP;
            if (!FindAnyObjectByType<UrbanSpline>())
            {
                roadsP = new GameObject("Spline - Roads");
                roadsP.AddComponent<UrbanSpline>();
            }
            else
            {
                roadsP = FindAnyObjectByType<UrbanSpline>().gameObject;
            }
            return roadsP;
        }

        public void UpdateNodeDrawMode()
        {
            if (cityGenerator?.roadGraph == null)
                return;

            if (cityGenerator.boundsHistory == null || cityGenerator.boundsHistory.Count == 0)
            {
                foreach (Node node in cityGenerator.roadGraph.MajorNodes.Concat(cityGenerator.roadGraph.MinorNodes))
                {
                    if (node != null)
                        node.draw = true;
                }
                return;
            }

            for (int i = 0; i < cityGenerator.roadGraph.MajorNodes.Count; i++)
            {
                Node node = cityGenerator.roadGraph.MajorNodes[i];
                Vector3 position = new(node.X * 10f, 0f, node.Y * 10f);
                node.draw = BoundsHistoryCheck(position, position);

            }
            //Now minor nodes
            for (int i = 0; i < cityGenerator.roadGraph.MinorNodes.Count; i++)
            {
                Node node = cityGenerator.roadGraph.MinorNodes[i];
                Vector3 position = new(node.X * 10f, 0f, node.Y * 10f);
                node.draw = BoundsHistoryCheck(position, position);
            }



        }
        private void ConformPointsToTerrain(List<Vector3> points, float clearance)
        {
            for (int i = 0; i < points.Count; i++)
            {
                if (TryGetTerrainHit(points[i], out RaycastHit hit))
                {
                    Vector3 p = points[i];
                    p.x = hit.point.x;
                    p.z = hit.point.z;
                    p.y = hit.point.y + clearance;
                    points[i] = p;
                }
            }
        }
        private static readonly RaycastHit[] _raycastHits = new RaycastHit[128];
        private static readonly Collider[] _overlapBuffer = new Collider[200];

        private bool TryGetTerrainHit(Vector3 p, out RaycastHit bestHit)
        {
            bestHit = default;

            int numHits = Physics.RaycastNonAlloc(p + Vector3.up * 1000f, Vector3.down, _raycastHits, 5000f);
            bool found = false;
            float bestDist = float.MaxValue;

            for (int i = 0; i < numHits; i++)
            {
                var h = _raycastHits[i];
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
                    (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);
                }
            }
        }
        public void ExtrudeBuildingMesh(GameObject meshHolder, float height, float heightOffset, Material mat)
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
                if (baseObject.TryGetComponent<MeshRenderer>(out var baseRenderer))
                    baseRenderer.sharedMaterial = mat;
            }

            baseObject.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            baseObject.transform.localScale = Vector3.one;
        }
        private GameObject CreateExtrudedBaseFromMesh(Mesh sourceMesh, float height, float heightOffset)
        {
            GameObject baseObject = new();

            MeshFilter meshFilter = baseObject.AddComponent<MeshFilter>();
            baseObject.AddComponent<MeshRenderer>();

            Vector3[] srcVerts = sourceMesh.vertices;
            int[] srcTris = sourceMesh.triangles;
            Vector2[] srcUVs = sourceMesh.uv;

            int vertCount = srcVerts.Length;

            float topOffset = -heightOffset;
            float bottomOffset = -heightOffset - height;

            List<Vector3> verts = new();
            List<Vector2> uvs = new();
            List<int> tris = new();

            // ------------------------------------------------------------
            // Bottom face vertices
            // ------------------------------------------------------------
            int bottomStart = verts.Count;

            for (int i = 0; i < vertCount; i++)
            {
                Vector3 v = srcVerts[i];
                Vector3 bottom = new(v.x, v.y + bottomOffset, v.z);

                verts.Add(bottom);

                if (srcUVs != null && srcUVs.Length == vertCount)
                    uvs.Add(srcUVs[i]);
                else
                    uvs.Add(new(v.x, v.z));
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
            // Find boundary edges of the original mesh
            // ------------------------------------------------------------
            Dictionary<EdgeKey, EdgeData> edgeMap = new();

            for (int i = 0; i < srcTris.Length; i += 3)
            {
                AddEdge(edgeMap, srcTris[i], srcTris[i + 1], srcTris[i + 2]);
                AddEdge(edgeMap, srcTris[i + 1], srcTris[i + 2], srcTris[i]);
                AddEdge(edgeMap, srcTris[i + 2], srcTris[i], srcTris[i + 1]);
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

                Vector3 srcA = srcVerts[a];
                Vector3 srcB = srcVerts[b];

                Vector3 aTop = new(srcA.x, srcA.y + topOffset, srcA.z);
                Vector3 bTop = new(srcB.x, srcB.y + topOffset, srcB.z);
                Vector3 aBottom = new(srcA.x, srcA.y + bottomOffset, srcA.z);
                Vector3 bBottom = new(srcB.x, srcB.y + bottomOffset, srcB.z);

                Vector3 flatA = srcA;
                Vector3 flatB = srcB;
                flatA.y = 0f;
                flatB.y = 0f;

                float edgeLength = Vector3.Distance(flatA, flatB);

                float u0 = 0f;
                float u1 = (sideUVRepeatEveryMeters <= 0.0001f)
                    ? edgeLength
                    : edgeLength / sideUVRepeatEveryMeters;

                float v0 = 0f;
                float v1 = (heightUVRepeatEveryMeters <= 0.0001f)
                    ? Mathf.Abs(height)
                    : Mathf.Abs(height) / heightUVRepeatEveryMeters;

                int sideStart = verts.Count;

                verts.Add(aTop);     // sideStart + 0
                verts.Add(aBottom);  // sideStart + 1
                verts.Add(bTop);     // sideStart + 2
                verts.Add(bBottom);  // sideStart + 3

                uvs.Add(new(u0, v1)); // aTop
                uvs.Add(new(u0, v0)); // aBottom
                uvs.Add(new(u1, v1)); // bTop
                uvs.Add(new(u1, v0)); // bBottom

                Vector3 wallNormal = Vector3.Cross(aBottom - aTop, bTop - aTop);
                Vector3 inward = srcVerts[kv.Value.interior] - (srcA + srcB) * 0.5f;
                inward.y = 0f;
                bool facesOutward = Vector3.Dot(wallNormal, inward) <= 0f;
                if (facesOutward)
                {
                    tris.Add(sideStart + 0); tris.Add(sideStart + 1); tris.Add(sideStart + 2);
                    tris.Add(sideStart + 2); tris.Add(sideStart + 1); tris.Add(sideStart + 3);
                }
                else
                {
                    tris.Add(sideStart + 0); tris.Add(sideStart + 2); tris.Add(sideStart + 1);
                    tris.Add(sideStart + 2); tris.Add(sideStart + 3); tris.Add(sideStart + 1);
                }
            }
            Mesh mesh = new();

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
        public GameObject GenerateBuildingFootprint(List<Vector3> points, Vector3 Center, float Height, bool hippedRoof)
        {

            List<Vector3> sideWalkIntersectionsPointsT = new();
            if (points == null || points.Count < 2)
                return null;

            // 1) Work on a copy
            List<Vector3> buildingPoints;







            if (points.Count < 3)
                return null;







            // Optionally conform final sampled points to terrain too (recommended)
            ConformPointsToTerrain(points, Height);
            buildingPoints = new(points);

            // 8) Triangulate using ear-clipping on XZ plane
            List<int> triangles = TriangulateEarClipping(points);

            if (triangles == null || triangles.Count < 3)
                return null;
            FixTriangleWindingToUp(points, triangles, Vector3.up);
            // 9) Build mesh
            Mesh buildingMesh = new() { name = "Building Footprint Mesh" };

            // UVs: simple planar mapping around Center
            float uvScale = 0.05f;
            List<Vector2> uvs = new(points.Count);
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 v = points[i];
                uvs.Add(new(0.5f + (v.x - Center.x) * uvScale, 0.5f + (v.z - Center.z) * uvScale));
            }

            Vector3 meshOrigin = Center;
            Quaternion buildingRotation = Quaternion.identity;
            float smallestBoundsArea = float.MaxValue;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 edge = points[(i + 1) % points.Count] - points[i];
                edge.y = 0f;
                if (edge.sqrMagnitude <= .0001f) continue;

                Quaternion candidateRotation = Quaternion.LookRotation(edge.normalized, Vector3.up);
                Quaternion inverseCandidate = Quaternion.Inverse(candidateRotation);
                Vector2 min = new(float.MaxValue, float.MaxValue);
                Vector2 max = new(float.MinValue, float.MinValue);
                for (int pointIndex = 0; pointIndex < points.Count; pointIndex++)
                {
                    Vector3 local = inverseCandidate * (points[pointIndex] - meshOrigin);
                    min = Vector2.Min(min, new Vector2(local.x, local.z));
                    max = Vector2.Max(max, new Vector2(local.x, local.z));
                }

                float area = (max.x - min.x) * (max.y - min.y);
                if (area >= smallestBoundsArea) continue;
                smallestBoundsArea = area;
                buildingRotation = candidateRotation;
            }
            Quaternion inverseBuildingRotation = Quaternion.Inverse(buildingRotation);
            List<Vector3> localPoints = points.Select(point => inverseBuildingRotation * (point - meshOrigin)).ToList();
            buildingMesh.SetVertices(localPoints);
            buildingMesh.SetUVs(0, uvs);
            buildingMesh.SetTriangles(triangles, 0);

            // Terrain conformance benefits from extra vertices; flat, terrain-free builds do not.
            if (Terrain.activeTerrain != null)
            {
                buildingMesh = MeshSubdivider.SubdivideMesh(buildingMesh);
                buildingMesh = MeshSubdivider.SubdivideMesh(buildingMesh);
            }

            buildingMesh.RecalculateNormals();
            buildingMesh.RecalculateTangents();
            UrbanArchitectGenerator ua = GetComponent<UrbanArchitectGenerator>();
            GameObject GoIntersection = CreateGameObjectBuilding(buildingMesh, buildingMesh.name, BuildingRoofMat);
            // Keep generated geometry local to its building. This avoids distant
            // pivots and makes reparenting independent of the road hierarchy.
            GoIntersection.transform.SetParent(null, true);
            GoIntersection.transform.SetPositionAndRotation(meshOrigin, buildingRotation);
            GoIntersection.transform.localScale = Vector3.one;
            if (hippedRoof && IsConvexPolygonXZ(buildingPoints))
            {
                AddHippedRoof(GoIntersection, buildingPoints, Center, Height, Height * 0.06f);
            }
            return GoIntersection;





        }
        public Material BuildingRoofMat;
        public Material BuildingWallMat;

        private static bool IsConvexPolygonXZ(List<Vector3> points)
        {
            if (points == null || points.Count < 3)
                return false;

            float expectedSign = 0f;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 a = points[i];
                Vector3 b = points[(i + 1) % points.Count];
                Vector3 c = points[(i + 2) % points.Count];
                Vector2 ab = new Vector2(b.x - a.x, b.z - a.z);
                Vector2 bc = new Vector2(c.x - b.x, c.z - b.z);
                float cross = ab.x * bc.y - ab.y * bc.x;
                if (Mathf.Abs(cross) < 0.0001f)
                    continue;
                float sign = Mathf.Sign(cross);
                if (expectedSign == 0f)
                    expectedSign = sign;
                else if (sign != expectedSign)
                    return false;
            }
            return expectedSign != 0f;
        }
        /// <summary>
        /// Adds a hipped roof on top of an existing building footprint mesh.
        /// perimeterPoints and center are expected to be WORLD SPACE positions.
        /// wallHeight is added above terrain height.
        /// roofHeight is added above the wall top.
        /// </summary>
        public GameObject AddHippedRoof(
            GameObject buildingGo,
            List<Vector3> perimeterPoints,
            Vector3 center,
            float wallHeight,
            float roofHeight
        )
        {
            if (buildingGo == null || perimeterPoints == null || perimeterPoints.Count < 3)
                return null;

            int n = perimeterPoints.Count;

            // Work in WORLD SPACE to avoid parent/local height problems.
            List<Vector3> pts = new(n);

            for (int i = 0; i < n; i++)
            {
                Vector3 p = perimeterPoints[i];

                pts.Add(p);
            }

            Vector3 roofCenter = center;
            roofCenter.y = pts.Average(point => point.y);

            // Sort points around center in XZ plane.
            pts.Sort((a, b) =>
            {
                float angleA = Mathf.Atan2(a.z - roofCenter.z, a.x - roofCenter.x);
                float angleB = Mathf.Atan2(b.z - roofCenter.z, b.x - roofCenter.x);
                return angleA.CompareTo(angleB);
            });

            // Recalculate n after sorting, just for safety.
            n = pts.Count;

            // Determine winding order.
            float signedArea = 0f;

            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                signedArea += pts[i].x * pts[next].z - pts[next].x * pts[i].z;
            }

            bool isClockwise = signedArea < 0f;

            float insetDistance = roofHeight * 0.5f;

            List<Vector3> ridgePoints = new(n);

            for (int i = 0; i < n; i++)
            {
                Vector3 dir = roofCenter - pts[i];
                dir.y = 0f;

                float len = dir.magnitude;

                if (len < 0.001f)
                {
                    dir = Vector3.forward;
                    len = 1f;
                }
                else
                {
                    dir /= len;
                }

                // Prevent ridge from overshooting center.
                float actualInset = Mathf.Min(insetDistance, len * 0.45f);

                Vector3 ridgePt = pts[i] + dir * actualInset;

                // Ridge/top sits above the roof base.
                ridgePt.y = roofCenter.y + roofHeight;

                ridgePoints.Add(ridgePt);
            }

            List<Vector3> vertices = new(n * 2);
            List<int> triangles = new();
            List<Vector2> uvs = new(n * 2);

            // Base roof perimeter vertices.
            for (int i = 0; i < n; i++)
            {
                Vector3 v = pts[i];

                vertices.Add(v);
                uvs.Add(new(v.x * 0.05f, v.z * 0.05f));
            }

            // Upper ridge/cap vertices.
            for (int i = 0; i < n; i++)
            {
                Vector3 v = ridgePoints[i];

                vertices.Add(v);
                uvs.Add(new(v.x * 0.05f, v.z * 0.05f));
            }

            // Build sloped side faces.
            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;

                int periCurr = i;
                int periNext = next;
                int ridgeCurr = i + n;
                int ridgeNext = next + n;

                if (isClockwise)
                {
                    triangles.Add(periCurr);
                    triangles.Add(periNext);
                    triangles.Add(ridgeCurr);

                    triangles.Add(periNext);
                    triangles.Add(ridgeNext);
                    triangles.Add(ridgeCurr);
                }
                else
                {
                    triangles.Add(periCurr);
                    triangles.Add(ridgeCurr);
                    triangles.Add(periNext);

                    triangles.Add(periNext);
                    triangles.Add(ridgeCurr);
                    triangles.Add(ridgeNext);
                }
            }

            // Build top cap.
            // This fills the missing roof top surface.
            int ridgeStart = n;

            for (int i = 1; i < n - 1; i++)
            {
                if (isClockwise)
                {
                    triangles.Add(ridgeStart);
                    triangles.Add(ridgeStart + i);
                    triangles.Add(ridgeStart + i + 1);
                }
                else
                {
                    triangles.Add(ridgeStart);
                    triangles.Add(ridgeStart + i + 1);
                    triangles.Add(ridgeStart + i);
                }
            }

            Mesh roofMesh = new() { name = "Hipped Roof Mesh" };

            for (int i = 0; i < vertices.Count; i++)
                vertices[i] = buildingGo.transform.InverseTransformPoint(vertices[i]);
            roofMesh.SetVertices(vertices);
            roofMesh.SetUVs(0, uvs);
            roofMesh.SetTriangles(triangles, 0);

            roofMesh.RecalculateNormals();
            roofMesh.RecalculateTangents();
            roofMesh.RecalculateBounds();

            GameObject roofGo = CreateGameObjectBuilding(roofMesh, roofMesh.name, BuildingRoofMat);

            // Roof vertices are in building-local space.
            roofGo.transform.SetParent(buildingGo.transform, false);
            roofGo.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            roofGo.transform.localScale = Vector3.one;
            return roofGo;
        }
        private float GetTerrainHeightAtWorldPosition(Vector3 worldPosition)
        {
            Terrain terrain = UrbanTerrainUtility.GetTerrainByPos(worldPosition);

            if (terrain == null)
                return 0f;

            return terrain.SampleHeight(worldPosition) + terrain.transform.position.y;
        }

        public Transform CreateOrFindRoadsP()
        {
            var go = FindAnyObjectByType<UrbanSpline>();
            if (go != null) return go.transform;
            GameObject r_p = new("Spline - Roads");
            r_p.AddComponent<UrbanSpline>();
            return r_p.transform;
        }
        private GameObject CreateGameObjectBuilding(Mesh m, string name, Material mat)
        {
            GameObject obj = new(name);

            // Keep your layer behavior if UrbanArchitectGenerator exists
            if (TryGetComponent<UrbanArchitectGenerator>(out var urban)) obj.layer = urban.LayerForRoadsAndBuildings;

            obj.AddComponent<MeshFilter>().sharedMesh = m;

            var mr = obj.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (BuildingRoofMat != null) mr.sharedMaterial = mat;

            var mc = obj.AddComponent<MeshCollider>();
            mc.sharedMesh = m;

            obj.transform.SetParent(CreateOrFindRoadsP(), worldPositionStays: true);
            return obj;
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
        private List<int> TriangulateEarClipping(List<Vector3> verts)
        {
            int n = verts.Count;
            if (n < 3) return null;

            // Work on a list of indices
            List<int> indices = new(n);
            for (int i = 0; i < n; i++) indices.Add(i);

            // Ensure polygon is CCW for the algorithm (compute signed area in XZ)
            float area = PolygonAreaXZ(verts);
            if (area < 0f) // if negative, polygon is CW -> reverse to CCW
            {
                indices.Reverse();
            }

            List<int> result = new();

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
        private bool IsConvexXZ(Vector3 a, Vector3 b, Vector3 c)
        {
            // returns true if angle ABC is convex for CCW polygon (cross.z > 0)
            Vector2 ab = new(b.x - a.x, b.z - a.z);
            Vector2 bc = new(c.x - b.x, c.z - b.z);
            float cross = ab.x * bc.y - ab.y * bc.x;
            return cross > 1e-6f;
        }

        private bool IsTriangleValidXZ(Vector3 a, Vector3 b, Vector3 c)
        {
            // reject very skinny / degenerate triangles
            Vector2 ab = new(b.x - a.x, b.z - a.z);
            Vector2 ac = new(c.x - a.x, c.z - a.z);
            float area2 = Mathf.Abs(ab.x * ac.y - ab.y * ac.x);
            return area2 > 1e-6f;
        }

        private bool PointInTriangleXZ(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector2 p2 = new(p.x, p.z);
            Vector2 a2 = new(a.x, a.z);
            Vector2 b2 = new(b.x, b.z);
            Vector2 c2 = new(c.x, c.z);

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
        public void UpdateTrafficLightsOrStopSigns()
        {
            traffic_lights_list = new();
            //Find and add traffic_lights to light
            foreach (GameObject go in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
            {
                if (go.name.Contains("rafficLight"))
                {
                    //add to list 
                    traffic_lights_list.Add(go.transform);
                    traffic_lights_count++;
                }
                if (go.name.Contains("SignStop"))
                {
                    //add to list 
                    stop_signs_list.Add(go.transform);
                    stop_signs_count++;
                }


            }
            foreach (Transform t in traffic_lights_list)
            {
                t.transform.rotation *= Quaternion.Euler(0, trafficLightRotationOffset, 0);

                t.position = GetPosHeightOnTerrain(t.position);
            }
            foreach (Transform t in stop_signs_list)
            {
                t.transform.rotation *= Quaternion.Euler(0, stopSignRotationOffset, 0);

                t.position = GetPosHeightOnTerrain(t.position);

            }

        }


        float MapValue(float input)
        {
            // Clamp the input to ensure it's between 0 and 8
            float clampedInput = Mathf.Clamp(input, 0f, 8f);

            // Map the input from [0, 20] to [16, 5]
            // As input increases from 0 to 20, output decreases from 16 to 8
            float output = Mathf.Lerp(8f, 1f, clampedInput / 8f);

            return output;
        }
        //update graph automatically
       
        private void Update()
        {
            if (b0000000)
            {
                b0000000 = false;
                GetConnectionsForCurves();
            }
            


            if (cityGenerator.genReady)
            {
                UpdateNodeDrawMode();

                cityGenerator.genDone = false;
                cityGenerator.genReady = false;
            }

            CityBounds.size = mapSize;
            CityBounds.center = transform.position;

            roadsBounds = CityBounds;
            roadsBounds.center = transform.position;
            roadsBounds.size = mapSize * 1f;
            if (roader == null)
            {
                roader = GetComponent<Roader>();
                roader.CreateOrFindRoadsP();
            }

            if (spline == null)
            {
                spline = GameObject.FindAnyObjectByType<UrbanSpline>();
            }
            if (gSpline == null && GameObject.FindAnyObjectByType<UrbanSpline>() != null)
            {
                tempGSpline = GameObject.Find("Spline - Roads").GetComponent<UrbanSpline>();

                gSpline = tempGSpline;



            }







        }



        public void FinalizeCity()
        {
            roader = GetComponent<Roader>();
            foreach (BuildingType bt in UnityEngine.Object.FindObjectsByType<BuildingType>(FindObjectsSortMode.None))
            {
                DestroyGeneratedObject(bt);
            }

            roader.SplitMeshesAtTerrainSeams();

        }

        private static void DestroyGeneratedObject(UnityEngine.Object value)
        {
            if (value == null) return;
            if (Application.isPlaying) Destroy(value); else DestroyImmediate(value);
        }

        public void ClearBuildings()
        {
            foreach (BuildingType go in UnityEngine.Object.FindObjectsByType<BuildingType>(FindObjectsSortMode.None))
            {
                if (!go.isSign && !go.isSideObject)
                    DestroyGeneratedObject(go.gameObject);
            }
            LockedCurves.Clear();
        }

        public void RemovePrefabBuildingsFromGeneratedCity()
        {
            BuildingType[] buildings = UnityEngine.Object.FindObjectsByType<BuildingType>(FindObjectsSortMode.None);
            for (int i = 0; i < buildings.Length; i++)
            {
                BuildingType building = buildings[i];
                if (building == null || building.isSign || building.isSideObject || building.isRoadsideObject ||
                    building.isProceduralGeneratedBuilding) continue;
                DestroyGeneratedObject(building.gameObject);
            }
            LockedCurves.Clear();
        }

        public void ClearSigns()
        {
            foreach (BuildingType go in UnityEngine.Object.FindObjectsByType<BuildingType>(FindObjectsSortMode.None))
            {
                if (go.isSign)
                    DestroyGeneratedObject(go.gameObject);
            }
        }

        public void ClearSideObjects()
        {
            foreach (BuildingType go in UnityEngine.Object.FindObjectsByType<BuildingType>(FindObjectsSortMode.None))
            {
                if (go.isSideObject)
                    DestroyGeneratedObject(go.gameObject);
            }
        }
        public void TerrainBackup()
        {
            foreach (Terrain terrain in Terrain.activeTerrains)
            {
                string filePath = Application.dataPath + "/TerrainData" + terrain.name + terrain.transform.position + ".dat";
                string texturesPath = Application.dataPath + "/TextureData" + terrain.name + terrain.transform.position + ".dat";
                GetComponent<Smoothit>().SaveTerrainData(filePath, texturesPath, terrain);
            }
        }

        public void TerrainRestore()
        {
            foreach (Terrain terrain in Terrain.activeTerrains)
            {
                string filePath = Application.dataPath + "/TerrainData" + terrain.name + terrain.transform.position + ".dat";
                string texturesPath = Application.dataPath + "/TextureData" + terrain.name + terrain.transform.position + ".dat";
                GetComponent<Smoothit>().LoadTerrainData(filePath, texturesPath, terrain);
            }
        }


        public void RegenenerateData(bool manual)
        {

            Graph graph = GetComponent<Graph>();
            positionsOfNodes.Clear();
            NormalListOfNodes.Clear();
            nodes.Clear();
            activeNodes.Clear();
            Oheights.Clear();
            cityGenerator = GetComponent<CityGenerator>();

            //check if the graph is there
            if (!GetComponent<Graph>())
            {
                //add the graph
                Graph graph0 = gameObject.AddComponent<Graph>();
                //make it the roadGraph
                cityGenerator.roadGraph = graph0;
            }

            if (!manual)
            {
                //regenerate if cityGenerator.roadGraph has no edges
                if (cityGenerator.roadGraph != null && cityGenerator.roadGraph.MajorEdges.Count < 2)
                {
                    //remove the blocks as well if they exist
                    if (cityGenerator.blocks != null)
                    {
                        cityGenerator.blocks.Clear();
                        cityGenerator.blockNodes.Clear();
                    }
                    //regenerate the graph

                    cityGenerator.StartAgain(manual);

                    //save graph
                    graph.SaveGraph(cityGenerator.roadGraph);
                    //save blocks
                    cityGenerator.SetBlocksFilePath(Path.Combine(Application.persistentDataPath, "blockData.json"));
                    cityGenerator.SaveBlocks();


                }
                //regenerate the graph

                cityGenerator.StartAgain(manual);

                //save graph
                graph.SaveGraph(cityGenerator.roadGraph);
                //save blocks
                cityGenerator.SetBlocksFilePath(Path.Combine(Application.persistentDataPath, "blockData.json"));
                cityGenerator.SaveBlocks();
            }







            smoothIt = GetComponent<Smoothit>();


            GCurvesAdded.Clear();



            foreach (GameObject GO in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
            {
                if (GO.name.Contains("Water") || GO.name.Contains("Sea") || GO.name.Contains("Ocean") || GO.name.Contains("water") || GO.name.Contains("sea") || GO.name.Contains("ocean"))
                {
                    if (GO.GetComponent<MeshRenderer>() != null)
                    {
                        Sealevel = GO.transform.position.y + 3;
                        break;
                    }
                }
            }

            foreach (Terrain terrain in Terrain.activeTerrains)
            {
                Oheights.Add(terrain.terrainData.GetHeights(0, 0, terrain.terrainData.heightmapResolution, terrain.terrainData.heightmapResolution));
            }

        }
        public void RegenenerateMap(bool manual)
        {

            Graph graph = GetComponent<Graph>();
            positionsOfNodes.Clear();
            NormalListOfNodes.Clear();
            nodes.Clear();
            activeNodes.Clear();
            Oheights.Clear();
            cityGenerator = GetComponent<CityGenerator>();




            //regenerate if cityGenerator.roadGraph has no edges
            if (!manual)
            {
                if (cityGenerator.roadGraph != null && cityGenerator.roadGraph.MajorEdges.Count < 2)
                {
                    //remove the blocks as well if they exist
                    if (cityGenerator.blocks != null)
                    {
                        cityGenerator.blocks.Clear();
                        cityGenerator.blockNodes.Clear();
                    }
                    //regenerate the graph

                    cityGenerator.StartAgain(manual);

                    //save graph
                    graph.SaveGraph(cityGenerator.roadGraph);
                    //save blocks
                    cityGenerator.SetBlocksFilePath(Path.Combine(Application.persistentDataPath, "blockData.json"));
                    cityGenerator.SaveBlocks();


                }
            }







            smoothIt = GetComponent<Smoothit>();


            GCurvesAdded.Clear();



            foreach (GameObject GO in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
            {
                if (GO.name.Contains("Water") || GO.name.Contains("Sea") || GO.name.Contains("Ocean") || GO.name.Contains("water") || GO.name.Contains("sea") || GO.name.Contains("ocean"))
                {
                    if (GO.GetComponent<MeshRenderer>() != null)
                    {
                        Sealevel = GO.transform.position.y + 3;
                        break;
                    }
                }
            }

            foreach (Terrain terrain in Terrain.activeTerrains)
            {
                Oheights.Add(terrain.terrainData.GetHeights(0, 0, terrain.terrainData.heightmapResolution, terrain.terrainData.heightmapResolution));
            }

        }

        //refreshroads
        public void RefreshRoads(bool randomClearance)
        {
            RefreshRoads(randomClearance, false);
        }

        public void RefreshRoads(bool randomClearance, bool skipTerrainChanges)
        {
            CreateSplineParentIfNeeded();
            DestroyGeneratedObject(FindAnyObjectByType<UrbanSpline>().gameObject);

            CreateSplineParentIfNeeded();

            GenerateTheRoadsV2(randomClearance, skipTerrainChanges);
        }

        

        public void BuildACity(bool Manual, bool skipRoadTerrainCarve = false)//Starts The City Building Process
        {
            if (skipRoadTerrainCarve)
                skipNextRoadTerrainCarve = true;

            CityBounds.size = mapSize;
            CityBounds.center = transform.position;

            roadsBounds = CityBounds;
            roadsBounds.center = transform.position;
            roadsBounds.size = mapSize * 1f;
            if (roader == null)
            {
                roader = GetComponent<Roader>();
            }

            if (spline == null)
            {
                spline = GameObject.FindAnyObjectByType<UrbanSpline>();
            }
            if (gSpline == null && GameObject.FindAnyObjectByType<UrbanSpline>() != null)
            {
                tempGSpline = GameObject.Find("Spline - Roads").GetComponent<UrbanSpline>();

                gSpline = tempGSpline;



            }
            roader = GetComponent<Roader>();
            smoothIt = GetComponent<Smoothit>();
            cityGenerator = GetComponent<CityGenerator>();
            BoundsBools boolBounds = new()
            {
                sideWalks = roader.SideWalks,
                bounds = CityBounds
            };

            if (!BoundsHistoryCheckCity(boolBounds))
            {
                cityGenerator.boundsHistory.Add(boolBounds);
            }

            if (ModifyTerrainDetails)
            {


                //VegetationRemovalUtility.RemoveVegetationInBounds(...);
            }

            RegenenerateData(Manual);


            Physics.Raycast(new(transform.position.x, 10000, transform.position.z), Vector3.down, out _, Mathf.Infinity);


            CheckedPoints.Clear();
            smoothIt = GetComponent<Smoothit>();
            if (spline == null)
            {
                GameObject tempSpline = new("Spline - Roads");
                tempSpline.AddComponent<UrbanSpline>();
                spline = tempSpline.GetComponent<UrbanSpline>();

            }




            if (gSpline == null)
            {

                gSpline = GameObject.FindAnyObjectByType<UrbanSpline>();

            }






            GenerateTheRoadsV2(false);
            spline.curves = spline.curves.Distinct().ToList();

            GetConnectionsForCurves();





        }
        //check bounds history
        public bool BoundsHistoryCheckCity(BoundsBools bounds)
        {
            for (int i = 0; i < cityGenerator.boundsHistory.Count; i++)
            {
                BoundsBools boundsBools = cityGenerator.boundsHistory[i];
                //compare the bounds by position
                if (bounds.bounds.center == boundsBools.bounds.center)
                {
                    return true;
                }
            }
            return false;

        }

        [HideInInspector]
        public bool b0000000 = false;


        [HideInInspector]
        public List<Node> nodes = new();
        [HideInInspector]
        public List<Node> activeNodes = new();

        private void GetConnectionsForCurves()
        {
            foreach (CityCurve _ in spline.curves)
            {

                // Get all connected curves - intentionally empty

            }
        }

        public void GenerateTheRoadsV2(bool randomClearance, bool skipTerrainChanges = false)
        {
            cityGenerator.roadGraph = GetComponent<Graph>();
            nodes.Clear();
            activeNodes.Clear();

            // The configured city bounds are the generation boundary. Graph nodes may
            // exist outside it for editing or imported context, but must not emit meshes.
            roadsBounds = new Bounds(transform.position,
                new Vector3(mapSize.x, 10000f, mapSize.z));

            CityBounds.size = new Vector3(mapSize.x * 0.9f, 1000, mapSize.z * 0.9f);



            for (int i = 0; i < cityGenerator.roadGraph.MajorNodes.Count; i++)
            {

                if (!nodes.Contains(cityGenerator.roadGraph.MajorNodes[i]))
                {
                    nodes.Add(cityGenerator.roadGraph.MajorNodes[i]);

                }
            }

            for (int i = 0; i < cityGenerator.roadGraph.MinorNodes.Count; i++)
            {

                if (!nodes.Contains(cityGenerator.roadGraph.MinorNodes[i]))
                {
                    nodes.Add(cityGenerator.roadGraph.MinorNodes[i]);
                }
            }


            for (int i = 0; i < nodes.Count; i++)
            {



                Vector3 nodeWorldPosition = new(nodes[i].X * 10f, 0f, nodes[i].Y * 10f);
                if (!roadsBounds.Contains(nodeWorldPosition))
                    continue;

                if (Terrain.activeTerrain == null)
                {
                    if (!activeNodes.Contains(nodes[i]))
                        activeNodes.Add(nodes[i]);
                    continue;
                }

                if (Physics.Raycast(new(nodeWorldPosition.x, 11000f, nodeWorldPosition.z), Vector3.down, out hit1, Mathf.Infinity))
                {


                    if (hit1.point.y > Sealevel + 3)
                    {

                        if (hit1.point != Vector3.zero && !activeNodes.Contains(nodes[i]))
                        {
                            if (roadsBounds.Contains(nodeWorldPosition))
                            {
                                activeNodes.Add(nodes[i]);
                            }
                        }



                    }



                }

            }







            CityBounds.size = mapSize;
            Roader roader = GetComponent<Roader>();
            roader.CreateOrFindRoadsP();







            Bounds bounds = new()
            {
                center = transform.position,
                size = mapSize * 1f
            };

























































            skipNextRoadTerrainCarve = false;
            if (!skipTerrainChanges)
                VegetationRemovalUtility.RemoveVegetationInBounds(bounds, null, vegetationMeshMask, true, true, null);

            BuildRoadsV2(activeNodes, randomClearance);

            if (FindAnyObjectByType<UrbanSpline>() != null)
            {
                if (FindAnyObjectByType<UrbanSpline>().transform.childCount > 2)
                {
                    roader.UpdateRoads();
                }
            }

        }

        private bool IsRoadFootprintInsideBounds(Vector3 position, float roadWidth, Roader roader)
        {
            float margin = Mathf.Max(0f, roadWidth * 0.5f);
            if (roader != null && roader.SideWalks)
                margin += Mathf.Max(0f, roader.sidewalkDistanceFromRoad + roader.sideWalkWidth);

            Bounds footprintBounds = roadsBounds;
            Vector3 size = footprintBounds.size;
            size.x = Mathf.Max(0f, size.x - margin * 2f);
            size.z = Mathf.Max(0f, size.z - margin * 2f);
            footprintBounds.size = size;
            return size.x > 0f && size.z > 0f && footprintBounds.Contains(position);
        }


        Texture2D invertedTexture = null;
        Material blurMat = null;

        // Helper method for terrain detection
  















        public Vector3 GetPosHeightOnTerrain(Vector3 Center)
        {
            Vector3 Pos = Center;
            foreach (Terrain terrain in Terrain.activeTerrains)
            {
                if (terrain == null) continue;

                Vector3 terrainPosition = terrain.transform.position;
                Vector3 terrainSize = terrain.terrainData.size;
                if (Center.x >= terrainPosition.x && Center.x <= terrainPosition.x + terrainSize.x &&
                    Center.z >= terrainPosition.z && Center.z <= terrainPosition.z + terrainSize.z)
                {
                    Pos.y = terrain.SampleHeight(Center) + terrainPosition.y;
                    return Pos;
                }
            }

            return Pos;
        }

        public bool CheckRoadMesh(Vector3 pos, bool intersection)
        {
            int numAllHits = Physics.BoxCastNonAlloc(pos + (Vector3.up * 100f), new(roader.roadWidth * 2f, 100f, roader.roadWidth * 2f), Vector3.down, _raycastHits, Quaternion.identity, 110f);

            if (!intersection) return false;

            for (int i = 0; i < numAllHits; i++)
            {
                RaycastHit hit = _raycastHits[i];
                if (hit.collider == null) continue;

                if (hit.collider.gameObject.name.Contains("Intersection"))
                {
                    DestroyGeneratedObject(hit.collider.gameObject);
                    continue;
                }

                if (hit.collider.gameObject.name.Contains("Curb"))
                {
                    DestroyGeneratedObject(hit.collider.gameObject);
                    continue;
                }

                if (hit.collider.gameObject.name == "Road Mesh")
                {
                    continue;
                }

                if (hit.collider.gameObject.name.Contains("Continue"))
                {
                    DestroyGeneratedObject(hit.collider.gameObject);
                    continue;
                }

                if (hit.collider.gameObject.name.Contains("walk"))
                {
                    continue;
                }
            }

            return false;
        }

        public bool UpdateRoadMesh(Vector3 pos, bool intersection)
        {
            //raycastAll down
            int numAllHits = Physics.RaycastNonAlloc(pos + (Vector3.up * 200f), Vector3.down, _raycastHits, Mathf.Infinity);
            GameObject hitGO;

            for (int i = 0; i < numAllHits; i++)
            {
                RaycastHit hit = _raycastHits[i];

                if (hit.collider.gameObject.name.Contains("Road Mesh"))
                {
                    hitGO = hit.collider.gameObject;
                    if (intersection)
                    {
                        DestroyGeneratedObject(hitGO);
                        return true;
                    }
                    DestroyGeneratedObject(hitGO);
                    return true;
                }
            }

            return false;
        }

        public bool CheckIntersectionSigns(Vector3 pos)
        {
            //raycastAll down
            int numAllHits = Physics.BoxCastNonAlloc(pos + (Vector3.up * 10f), new(10, 1000, 10), Vector3.down, _raycastHits, Quaternion.identity);
            GameObject hitGO;

            for (int i = 0; i < numAllHits; i++)
            {
                RaycastHit hit = _raycastHits[i];

                if (hit.collider.gameObject.name.Contains("SignStop"))
                {
                    hitGO = hit.collider.gameObject;

                    DestroyGeneratedObject(hitGO);
                    return true;

                }
                if (hit.collider.gameObject.name.Contains("TrafficLight"))
                {
                    hitGO = hit.collider.gameObject;

                    DestroyGeneratedObject(hitGO);
                    return true;
                }
            }

            return false;
        }
        [HideInInspector]
        public List<Vector3> addedNodesToRoads = new();

        [HideInInspector]
        public List<Vector3> roadSpots = new();
        [HideInInspector]
        public List<BoundsBools> rbHistory;

        private bool BypassUnusableDegreeTwoNodes(Graph graph, Roader roader)
        {
            bool graphChanged = MergeCloseJunctionClusters(graph, 20f);
            bool collapsedNode;

            do
            {
                collapsedNode = false;
                List<Node> graphNodes = graph.MajorNodes.Concat(graph.MinorNodes).Distinct().ToList();
                List<Edge> graphEdges = graph.MajorEdges.Concat(graph.MinorEdges).ToList();

                bool IsTooShortToMesh(Edge edge)
                {
                    float edgeLength = Vector2.Distance(
                        new Vector2(edge.NodeA.X, edge.NodeA.Y),
                        new Vector2(edge.NodeB.X, edge.NodeB.Y)) * 10f;
                    bool isMajor = graph.MajorEdges.Contains(edge);
                    float edgeWidth = edge.width > 0f
                        ? edge.width
                        : (isMajor ? roader.majorRoadWidth : roader.minorRoadWidth);
                    if (edgeWidth <= 0f)
                        edgeWidth = roader.roadWidth;

                    float baseInset = edgeWidth * 1.25f;
                    if (roader.SideWalks)
                        baseInset += roader.sideWalkWidth * 3f;

                    float intersectionSidewalkInset = roader.SideWalks
                        ? roader.sideWalkWidth + roader.sidewalkDistanceFromRoad
                        : 0f;
                    int degreeA = graphEdges.Count(candidate => ReferenceEquals(candidate.NodeA, edge.NodeA) || ReferenceEquals(candidate.NodeB, edge.NodeA));
                    int degreeB = graphEdges.Count(candidate => ReferenceEquals(candidate.NodeA, edge.NodeB) || ReferenceEquals(candidate.NodeB, edge.NodeB));
                    float insetA = roader.GetRoadMouthInset(baseInset, intersectionSidewalkInset, degreeA, edgeLength);
                    float insetB = roader.GetRoadMouthInset(baseInset, intersectionSidewalkInset, degreeB, edgeLength);

                    // A road section narrower than itself after both intersection mouths are cut back
                    // folds lane offsets and divider decals into the adjoining junctions.
                    return edgeLength - insetA - insetB < edgeWidth;
                }

                foreach (Node node in graphNodes)
                {
                    List<Edge> incidentEdges = graphEdges
                        .Where(edge => ReferenceEquals(edge.NodeA, node) || ReferenceEquals(edge.NodeB, node))
                        .ToList();
                    if (incidentEdges.Count != 2)
                        continue;

                    Edge firstEdge = incidentEdges[0];
                    Edge secondEdge = incidentEdges[1];
                    // OSM ways are intentionally segmented at their surveyed
                    // shape nodes. Collapsing those nodes turns curved roads into
                    // shortcuts and makes the graph renderer diverge from OSM.
                    if (firstEdge.osmImported || secondEdge.osmImported)
                        continue;
                    Node firstNeighbor = ReferenceEquals(firstEdge.NodeA, node) ? firstEdge.NodeB : firstEdge.NodeA;
                    Node secondNeighbor = ReferenceEquals(secondEdge.NodeA, node) ? secondEdge.NodeB : secondEdge.NodeA;
                    if (firstNeighbor == null || secondNeighbor == null || ReferenceEquals(firstNeighbor, secondNeighbor))
                        continue;

                    if (!firstEdge.IsSameGrade(secondEdge) ||
                        (!IsTooShortToMesh(firstEdge) && !IsTooShortToMesh(secondEdge)))
                        continue;

                    bool replacementIsMajor = graph.MajorEdges.Contains(firstEdge) && graph.MajorEdges.Contains(secondEdge);
                    bool alreadyConnected = graphEdges.Any(edge =>
                        !ReferenceEquals(edge, firstEdge) && !ReferenceEquals(edge, secondEdge) &&
                        ((ReferenceEquals(edge.NodeA, firstNeighbor) && ReferenceEquals(edge.NodeB, secondNeighbor)) ||
                         (ReferenceEquals(edge.NodeA, secondNeighbor) && ReferenceEquals(edge.NodeB, firstNeighbor))));

                    graph.MajorEdges.RemoveAll(edge => ReferenceEquals(edge, firstEdge) || ReferenceEquals(edge, secondEdge));
                    graph.MinorEdges.RemoveAll(edge => ReferenceEquals(edge, firstEdge) || ReferenceEquals(edge, secondEdge));
                    firstNeighbor.Edges.RemoveAll(edge => ReferenceEquals(edge, firstEdge) || ReferenceEquals(edge, secondEdge));
                    secondNeighbor.Edges.RemoveAll(edge => ReferenceEquals(edge, firstEdge) || ReferenceEquals(edge, secondEdge));
                    node.Edges.Clear();
                    graph.MajorNodes.RemoveAll(candidate => ReferenceEquals(candidate, node));
                    graph.MinorNodes.RemoveAll(candidate => ReferenceEquals(candidate, node));

                    if (!alreadyConnected)
                    {
                        Edge replacement = new(firstNeighbor, secondNeighbor)
                        {
                            generated = firstEdge.generated && secondEdge.generated,
                            width = Mathf.Max(firstEdge.width, secondEdge.width),
                            oneWay = firstEdge.oneWay && secondEdge.oneWay
                        };
                        if (replacementIsMajor)
                            graph.MajorEdges.Add(replacement);
                        else
                            graph.MinorEdges.Add(replacement);
                    }

                    graphChanged = true;
                    collapsedNode = true;
                    break;
                }

                if (!collapsedNode)
                {
                    foreach (Edge edge in graphEdges)
                    {
                        if (edge.osmImported)
                            continue;
                        int degreeA = graphEdges.Count(candidate => ReferenceEquals(candidate.NodeA, edge.NodeA) || ReferenceEquals(candidate.NodeB, edge.NodeA));
                        int degreeB = graphEdges.Count(candidate => ReferenceEquals(candidate.NodeA, edge.NodeB) || ReferenceEquals(candidate.NodeB, edge.NodeB));
                        if (degreeA < 3 || degreeB < 3 || !IsTooShortToMesh(edge))
                            continue;

                        // Keep the busier junction and fold the short connector into it. Only
                        // directly connected junctions are merged, so parallel carriageways remain separate.
                        Node retainedNode = degreeB > degreeA ? edge.NodeB : edge.NodeA;
                        Node removedNode = ReferenceEquals(retainedNode, edge.NodeA) ? edge.NodeB : edge.NodeA;
                        foreach (Edge candidate in graphEdges)
                        {
                            Node nodeA = ReferenceEquals(candidate.NodeA, removedNode) ? retainedNode : candidate.NodeA;
                            Node nodeB = ReferenceEquals(candidate.NodeB, removedNode) ? retainedNode : candidate.NodeB;
                            candidate.SetNodes(nodeA, nodeB);
                        }

                        graph.MajorNodes.RemoveAll(candidate => ReferenceEquals(candidate, removedNode));
                        graph.MinorNodes.RemoveAll(candidate => ReferenceEquals(candidate, removedNode));

                        List<Edge> keptEdges = new();
                        bool IsDuplicateOrLoop(Edge candidate)
                        {
                            if (candidate == null || ReferenceEquals(candidate.NodeA, candidate.NodeB))
                                return true;
                            foreach (Edge kept in keptEdges)
                            {
                                if ((ReferenceEquals(kept.NodeA, candidate.NodeA) && ReferenceEquals(kept.NodeB, candidate.NodeB)) ||
                                    (ReferenceEquals(kept.NodeA, candidate.NodeB) && ReferenceEquals(kept.NodeB, candidate.NodeA)))
                                    return true;
                            }
                            keptEdges.Add(candidate);
                            return false;
                        }

                        List<Edge> duplicateEdges = graph.MajorEdges.Concat(graph.MinorEdges)
                            .Where(IsDuplicateOrLoop).ToList();
                        graph.MajorEdges.RemoveAll(candidate => duplicateEdges.Contains(candidate));
                        graph.MinorEdges.RemoveAll(candidate => duplicateEdges.Contains(candidate));

                        foreach (Node graphNode in graph.MajorNodes.Concat(graph.MinorNodes))
                            graphNode.Edges.Clear();
                        foreach (Edge graphEdge in graph.MajorEdges.Concat(graph.MinorEdges))
                        {
                            graphEdge.NodeA.AddEdge(graphEdge);
                            graphEdge.NodeB.AddEdge(graphEdge);
                        }

                        graphChanged = true;
                        collapsedNode = true;
                        break;
                    }
                }
            }
            while (collapsedNode);

            return graphChanged;
        }

        private static bool MergeCloseJunctionClusters(Graph graph, float maximumWorldDistance)
        {
            bool changed = false;
            bool merged;
            float maximumGraphDistanceSquared = maximumWorldDistance * maximumWorldDistance * 0.01f;

            do
            {
                merged = false;
                List<Node> nodes = graph.MajorNodes.Concat(graph.MinorNodes).Distinct().ToList();
                List<Edge> edges = graph.MajorEdges.Concat(graph.MinorEdges)
                    .Where(edge => edge?.NodeA != null && edge.NodeB != null).ToList();

                foreach (Node seed in nodes)
                {
                    List<Edge> seedEdges = edges.Where(edge =>
                        ReferenceEquals(edge.NodeA, seed) || ReferenceEquals(edge.NodeB, seed)).ToList();
                    if (seedEdges.Count == 0 || seedEdges.Any(edge => !edge.IsSameGrade(seedEdges[0])))
                        continue;
                    if (seedEdges.Any(edge => edge.osmImported))
                        continue;

                    List<Node> cluster = nodes.Where(candidate =>
                        (candidate.GetPosition() - seed.GetPosition()).sqrMagnitude <= maximumGraphDistanceSquared &&
                        edges.Where(edge => ReferenceEquals(edge.NodeA, candidate) || ReferenceEquals(edge.NodeB, candidate))
                            .All(edge => edge.IsSameGrade(seedEdges[0]))).ToList();
                    if (cluster.Count < 3)
                        continue;

                    HashSet<Node> members = new(cluster);
                    List<Edge> outwardEdges = edges.Where(edge =>
                        members.Contains(edge.NodeA) ^ members.Contains(edge.NodeB)).ToList();
                    if (outwardEdges.Count < 3)
                        continue;

                    Node retained = cluster.OrderByDescending(node =>
                        edges.Count(edge => ReferenceEquals(edge.NodeA, node) || ReferenceEquals(edge.NodeB, node))).First();
                    Vector2 center = Vector2.zero;
                    foreach (Node member in cluster)
                        center += member.GetPosition();
                    center /= cluster.Count;
                    retained.X = center.x;
                    retained.Y = center.y;

                    foreach (Edge edge in edges)
                    {
                        Node nodeA = members.Contains(edge.NodeA) ? retained : edge.NodeA;
                        Node nodeB = members.Contains(edge.NodeB) ? retained : edge.NodeB;
                        edge.SetNodes(nodeA, nodeB);
                    }

                    graph.MajorNodes.RemoveAll(node => members.Contains(node) && !ReferenceEquals(node, retained));
                    graph.MinorNodes.RemoveAll(node => members.Contains(node) && !ReferenceEquals(node, retained));

                    List<Edge> uniqueEdges = new();
                    bool RemoveInvalidOrDuplicate(Edge edge)
                    {
                        if (edge == null || ReferenceEquals(edge.NodeA, edge.NodeB))
                            return true;
                        if (uniqueEdges.Any(existing =>
                            (ReferenceEquals(existing.NodeA, edge.NodeA) && ReferenceEquals(existing.NodeB, edge.NodeB)) ||
                            (ReferenceEquals(existing.NodeA, edge.NodeB) && ReferenceEquals(existing.NodeB, edge.NodeA))))
                            return true;
                        uniqueEdges.Add(edge);
                        return false;
                    }

                    List<Edge> removedEdges = graph.MajorEdges.Concat(graph.MinorEdges)
                        .Where(RemoveInvalidOrDuplicate).ToList();
                    graph.MajorEdges.RemoveAll(removedEdges.Contains);
                    graph.MinorEdges.RemoveAll(removedEdges.Contains);

                    foreach (Node node in graph.MajorNodes.Concat(graph.MinorNodes))
                        node.Edges.Clear();
                    foreach (Edge edge in graph.MajorEdges.Concat(graph.MinorEdges))
                    {
                        edge.NodeA.AddEdge(edge);
                        edge.NodeB.AddEdge(edge);
                    }

                    changed = true;
                    merged = true;
                    break;
                }
            }
            while (merged);

            return changed;
        }


        public void BuildRoadsV2(List<Node> nodes, bool randomClearance)
        {
            edgeCurveCache.Clear();
            roadSpline.Clear();
            // Cache expensive operations
            if (spline == null)
            {
                spline = GameObject.FindAnyObjectByType<UrbanSpline>();
                if (spline == null)
                {
                    spline = new GameObject("Spline - Roads").AddComponent<UrbanSpline>();
                }
            }

            // Clear existing lists to prevent accumulation
            addedNodesToRoads.Clear();
            if (addedNodesToRoads.Capacity < nodes.Count * 2) { addedNodesToRoads.Capacity = nodes.Count * 2; }

            Roader roader = GetComponent<Roader>();
            if (BypassUnusableDegreeTwoNodes(cityGenerator.roadGraph, roader))
            {
                nodes.Clear();
                nodes.AddRange(cityGenerator.roadGraph.MajorNodes);
                nodes.AddRange(cityGenerator.roadGraph.MinorNodes);
                cityGenerator.roadGraph.SaveGraph(cityGenerator.roadGraph);
            }
            float intersectionWidth = roader.roadWidth;
            List<List<CenterBoolPair>> roadsPointsList = new();
            List<Dictionary<CenterBoolPair, List<Vector3>>> intersectionsPointsList = new();
            Vector3 CenterA = Vector3.zero;
            Vector3 CenterB = Vector3.zero;
            roadWidth = roader.roadWidth;
            Edge capturedEdge = null;
            Vector3 NextPoint = Vector3.zero;

            DataForIntersections.Clear();
            intersectionMultiplier = (float)roader.intersectionSize * 0.15f;

            // Use HashSet for faster lookups
            HashSet<Vector3> processedNodePositions = new();
            HashSet<Node> processedIntersections = new();
            HashSet<Edge> processedRoadEdges = new();

            // Pre-calculate all edges once
            List<Edge> allEdges = cityGenerator.roadGraph.MajorEdges
                .Concat(cityGenerator.roadGraph.MinorEdges)
                .Where(edge => edge?.NodeA != null && edge.NodeB != null)
                .Distinct()
                .ToList();
            PrepareRoadNetwork(allEdges);

            // Cache node positions to avoid repeated calculations
            Dictionary<Node, Vector3> nodePositionCache = new();
            Dictionary<Edge, (Vector3, Vector3)> edgePositionCache = new();

            // Pre-calculate all node positions
            foreach (Edge edge in allEdges)
            {
                if (!nodePositionCache.ContainsKey(edge.NodeA))
                {
                    nodePositionCache[edge.NodeA] = GetPosHeightOnTerrain(new(edge.NodeA.X * 10f, 0, edge.NodeA.Y * 10f));
                }
                if (!nodePositionCache.ContainsKey(edge.NodeB))
                {
                    nodePositionCache[edge.NodeB] = GetPosHeightOnTerrain(new(edge.NodeB.X * 10f, 0, edge.NodeB.Y * 10f));
                }

                if (!edgePositionCache.ContainsKey(edge))
                {
                    edgePositionCache[edge] = (
                        GetEdgeEndpointPosition(edge, edge.NodeA),
                        GetEdgeEndpointPosition(edge, edge.NodeB));
                }
            }

            // Cache spline curves for faster lookup
            Dictionary<(Vector3, Vector3), CityCurve> curveCache = new();
            foreach (CityCurve c in spline.curves)
            {
                curveCache[(c.NodeA, c.NodeB)] = c;
            }

            foreach (Edge edge1 in allEdges)
            {
                for (int n = 0; n < 2; n++)
                {
                    Node node = n == 0 ? edge1.NodeA : edge1.NodeB;
                    capturedEdge = edge1;

                    Vector3 Center = nodePositionCache[node];

                    // Check if this intersection has been processed
                    bool processedIntersection = processedIntersections.Contains(node);

                    // List of points for the intersections
                    List<Vector3> intersectionsPoints = new();
                    

                    if (roadsBounds.Contains(Center))
                    {
                        foreach (Edge edge in node.Edges)
                        {
                            bool edgeIsMajor = cityGenerator.roadGraph.MajorEdges.Contains(edge);
                            float edgeRoadWidth = edge.width > 0f
                                ? edge.width
                                : (edgeIsMajor ? roader.majorRoadWidth : roader.minorRoadWidth);
                            if (edgeRoadWidth <= 0f)
                                edgeRoadWidth = edgeIsMajor ? roader.roadWidth * 2f : roader.roadWidth;
                            edge.width = edgeRoadWidth;

                            List<CenterBoolPair> points = new();
                            CenterBoolPair pair0 = new() { main = false, edge1 = edge };
                            CenterBoolPair pair1 = new() { main = false, edge1 = edge };

                            pair0.curve = TryAddCurveForEdge(edge);
                            pair1.curve = TryAddCurveForEdge(edge);

                            // Data to build roads
                            NodeToV3 v3Node = new()
                            {
                                node = edge.NodeA,
                                nodeWorldPosition = nodePositionCache[edge.NodeA]
                            };
                            nodesV3sList.Add(v3Node);

                            NodeToV3 v3NodeB = new()
                            {
                                node = edge.NodeB,
                                nodeWorldPosition = nodePositionCache[edge.NodeB]
                            };
                            nodesV3sList.Add(v3NodeB);

                            (Vector3 pointA, Vector3 pointB) = edgePositionCache[edge];
                            float rrw = roader.roadWidth;


                            Vector3 shiftedA = Vector3.Lerp(pointA, pointB, 0.10f);
                            Vector3 shiftedB = Vector3.Lerp(pointA, pointB, 1f - 0.10f);
                            Vector3 forwardDir = (pointB - pointA).normalized;
                            float shiftedAmount = edgeRoadWidth * 1.25f;
                            if (roader.SideWalks)
                            {
                                shiftedAmount += roader.sideWalkWidth * 3f;
                            }
                            // Multi-branch intersections need extra room for their sidewalk ring.
                            // Apply it independently at each end so two-road continues stay tight.
                            float intersectionSidewalkInset = roader.SideWalks
                                ? roader.sideWalkWidth + roader.sidewalkDistanceFromRoad
                                : 0f;
                            float edgeLength = Vector3.Distance(pointA, pointB);
                            bool directOsmShapeNodeA = IsDirectOsmShapeNode(edge.NodeA);
                            bool directOsmShapeNodeB = IsDirectOsmShapeNode(edge.NodeB);
                            float shiftedAmountA = roader.GetRoadMouthInset(shiftedAmount,
                                intersectionSidewalkInset,
                                directOsmShapeNodeA ? 1 : edge.NodeA.Edges.Count, edgeLength);
                            float shiftedAmountB = roader.GetRoadMouthInset(shiftedAmount,
                                intersectionSidewalkInset,
                                directOsmShapeNodeB ? 1 : edge.NodeB.Edges.Count, edgeLength);
                            shiftedA = pointA + forwardDir * shiftedAmountA;
                            shiftedB = pointB - forwardDir * shiftedAmountB;

                            float edgeGradeOffset = GetOsmGradeOffset(edge);
                            shiftedA = GetPosHeightOnTerrain(shiftedA) + Vector3.up * edgeGradeOffset;
                            shiftedB = GetPosHeightOnTerrain(shiftedB) + Vector3.up * edgeGradeOffset;

                            CenterBoolPair pair3 = new() { edge1 = edge1 };

                            // Flatten shifted nodes
                            Vector3 AFlattened = new(shiftedA.x, 0, shiftedA.z);
                            Vector3 BFlattened = new(shiftedB.x, 0, shiftedB.z);

                            // Get forward direction
                            Vector3 forward = (pointB - pointA).normalized;
                            Vector3 right = Vector3.Cross(Vector3.up, forward);

                            float m_width = edgeRoadWidth;

                            if (edge.NodeA == node)
                            {
                                if (!processedIntersection && IsRoadFootprintInsideBounds(shiftedA, edgeRoadWidth, roader) &&
                                    shiftedA.y > Sealevel && shiftedB.y > Sealevel)
                                {
                                    Vector3 pt1 = (shiftedA + (forward * 0.18f)) + (right * m_width / 2);
                                    Vector3 pt2 = shiftedA + (forward * 0.18f) - (right * m_width / 2);

                                    if (!intersectionsPoints.Contains(pt1) && !intersectionsPoints.Contains(pt2))
                                    {
                                        intersectionsPoints.Add(pt1);
                                        intersectionsPoints.Add(pt2);
                                    }
                                }

                                NextPoint = nodePositionCache[edge.NodeB];
                            }

                            if (edge.NodeB == node)
                            {
                                if (!processedIntersection && IsRoadFootprintInsideBounds(shiftedB, edgeRoadWidth, roader) &&
                                    shiftedA.y > Sealevel && shiftedB.y > Sealevel)
                                {
                                    Vector3 pt1 = shiftedB - (forward * 0.18f) + (right * m_width / 2);
                                    Vector3 pt2 = shiftedB - (forward * 0.18f) - (right * m_width / 2);

                                    if (!intersectionsPoints.Contains(pt1) && !intersectionsPoints.Contains(pt2))
                                    {
                                        intersectionsPoints.Add(pt1);
                                        intersectionsPoints.Add(pt2);
                                    }
                                }

                                NextPoint = nodePositionCache[edge.NodeA];
                                pair3.Center = NextPoint;
                            }

                            // Check if we can add this road segment using HashSet for O(1) lookup
                            bool edgeAlreadyAdded = processedRoadEdges.Contains(edge);
                            if (IsRoadFootprintInsideBounds(AFlattened, edgeRoadWidth, roader) &&
                                IsRoadFootprintInsideBounds(BFlattened, edgeRoadWidth, roader) &&
                                !edgeAlreadyAdded && shiftedA.y > Sealevel && shiftedB.y > Sealevel)
                            {
                                processedRoadEdges.Add(edge);
                                addedNodesToRoads.Add(AFlattened);
                                pair0.Center = shiftedA;
                                pair0.Node = node;
                                points.Add(pair0);

                                pair1.Center = shiftedB;
                                addedNodesToRoads.Add(BFlattened);
                                pair1.Node = node;
                                points.Add(pair1);

                                // Check cache first
                                (Vector3, Vector3) curveKey = (pair0.Center, pair1.Center);

                                if (!curveCache.TryGetValue(curveKey, out var curve))
                                {
                                    GameObject co = new("RoadData");
                                    curve = co.AddComponent<CityCurve>();
                                    curve.NodeA = pair0.Center;
                                    curve.NodeB = pair1.Center;
                                    curve.major = cityGenerator.roadGraph.MajorNodes.Contains(node);
                                    curve.minor = !curve.major;
                                    spline.curves.Add(curve);
                                    co.transform.parent = spline.transform;
                                    curveCache[curveKey] = curve;

                                    // Add connected curves
                                    foreach (Edge e in node.Edges)
                                    {
                                        Vector3 nodeA1 = nodePositionCache[e.NodeA];
                                        Vector3 nodeB1 = nodePositionCache[e.NodeB];
                                        (Vector3, Vector3) connectedKey = (nodeA1, nodeB1);

                                        if (!curveCache.TryGetValue(connectedKey, out CityCurve curve00))
                                        {
                                            GameObject co1 = new("RoadData");
                                            curve00 = co1.AddComponent<CityCurve>();
                                            co1.transform.parent = spline.transform;
                                            curve00.NodeA = nodeA1;
                                            curve00.NodeB = nodeB1;
                                            curve00.major = cityGenerator.roadGraph.MajorNodes.Contains(node);
                                            curve00.minor = !curve00.major;
                                            spline.curves.Add(curve00);
                                            curveCache[connectedKey] = curve00;
                                        }

                                        curve.ConnectedCurves.Add(curve00);
                                    }
                                }
                            }

                            if (shiftedA.y > Sealevel && shiftedB.y > Sealevel)
                            {
                                points.Add(pair3);
                            }

                            if (points.Count > 0)
                            {
                                roadsPointsList.Add(points);
                            }
                        }
                    }

                    if (roadsBounds.Contains(Center))
                    {
                        Dictionary<CenterBoolPair, List<Vector3>> keyValuePairs = new();
                        CenterBoolPair pair = new()
                        {
                            Center = Center,
                            edge1 = capturedEdge,
                            Node = node
                        };

                        keyValuePairs.Add(pair, intersectionsPoints);
                        intersectionsPointsList.Add(keyValuePairs);

                        processedIntersections.Add(node);
                    }
                }
            }

            // Build roads - use for loop instead of foreach for better performance
            for (int i = 0; i < roadsPointsList.Count; i++)
            {
                List<CenterBoolPair> roadPoints = roadsPointsList[i];
                if (roadPoints.Count > 0)
                {
                    // Remove last point if needed
                    if (roadPoints.Count > 1)
                    {
                        roadPoints.RemoveAt(roadPoints.Count - 1);
                    }

                    float tempClearance = roader.terrainClearance;
                    if (randomClearance)
                    {
                        roader.terrainClearance = UnityEngine.Random.Range(roader.terrainClearance, roader.terrainClearance + 0.025f);
                    }
                    bool isMajorRoad = cityGenerator.roadGraph.MajorEdges.Contains(roadPoints[0].edge1);
                    float configuredRoadWidth = roadPoints[0].edge1.width > 0f
                        ? roadPoints[0].edge1.width
                        : (isMajorRoad ? roader.majorRoadWidth : roader.minorRoadWidth);
                    if (configuredRoadWidth <= 0f)
                        configuredRoadWidth = isMajorRoad ? roader.roadWidth * 2f : roader.roadWidth;
                    roadPoints[0].edge1.width = configuredRoadWidth;

                    RegisterRoadNetworkRoad(roadPoints[0].edge1, roadPoints, configuredRoadWidth, roader);
                    roader.GenerateRoad(roadPoints, isMajorRoad, i.ToString(), configuredRoadWidth);
                    if (randomClearance)
                    {
                        roader.terrainClearance = tempClearance;
                    }
                }
            }

            LinkRoadNetworkRoads();

            // Build intersections with optimized processing
            HashSet<Node> processedIntersectionCenters = new();

            for (int i = 0; i < intersectionsPointsList.Count; i++)
            {
                foreach (KeyValuePair<CenterBoolPair, List<Vector3>> kvp in intersectionsPointsList[i])
                {
                    CenterBoolPair Center = kvp.Key;
                    List<Vector3> points = kvp.Value;

                    // Create key for this intersection center
                    // Skip if already processed
                    if (processedIntersectionCenters.Contains(Center.Node))
                        continue;

                    if (Center.Node == null || points == null)
                        continue;

                    // Mouths are emitted as consecutive point pairs. Ignore a
                    // trailing incomplete point rather than skipping the node.
                    int validPointCount = points.Count - (points.Count % 2);
                    if (validPointCount != points.Count)
                        points = points.GetRange(0, validPointCount);

                    int mouthCount = validPointCount / 2;
                    int nodeDegree = Center.Node.Edges != null ? Center.Node.Edges.Count : 0;

                    // Build intersections from valid mouths, not the raw list
                    // length. A node can be visited before every mouth passes the
                    // bounds/terrain checks; do not mark it processed until a mesh
                    // or continue section is actually attempted.
                    // A clipped or out-of-bounds branch can remove one mouth. Still
                    // fill the valid road mouths instead of leaving an intersection hole.
                    if (nodeDegree >= 3 && mouthCount >= 2)
                    {
                        float intersectionRoadWidth = Center.Node.Edges
                            .Where(edge => edge != null)
                            .Select(edge => edge.width > 0f ? edge.width : roader.roadWidth)
                            .DefaultIfEmpty(roader.roadWidth)
                            .Max();
                        if (IsRoadFootprintInsideBounds(Center.Center, intersectionRoadWidth, roader) &&
                            !cityGenerator.CheckAllBounds(Center.Center, rbHistory))
                        {
                            processedIntersectionCenters.Add(Center.Node);
                            CheckRoadMesh(Center.Center, true);

                            bool intersectionIsMajor = Center.Node != null && Center.Node.Edges.Any(edge =>
                                cityGenerator.roadGraph.MajorEdges.Contains(edge));
                            roader.GenerateRoadIntersection(points, Center.Center,
                                intersectionIsMajor, true);


                        }
                    }
                    else if (nodeDegree == 2 && mouthCount >= 2 && !IsDirectOsmShapeNode(Center.Node))
                    {
                        // Corners are appended as two consecutive pairs, one pair per edge.
                        // Do not sort individual corners: a mouth can straddle the Atan2 seam.
                        // Build a tapered continue bridge. Each mouth is matched to a
                        // distinct connected edge so both endpoint widths remain exact.
                        List<CenterBoolPair> points0 = new();
                        CenterBoolPair p0 = new() { edge1 = Center.edge1 };
                        Vector3 unC0 = Vector3.LerpUnclamped(points[0], points[1], 0f);
                        Vector3 unC1 = Vector3.LerpUnclamped(points[0], points[1], 1f);
                        bool isContinueMajor = Center.Node != null && Center.Node.Edges.Any(edge =>
                            cityGenerator.roadGraph.MajorEdges.Contains(edge));

                        p0.Center = Vector3.Lerp(unC0, unC1, 0.5f);
                        CenterBoolPair p1 = new() { edge1 = Center.edge1, Center = Center.Center, Node = Center.Node };
                        CenterBoolPair p2 = new() { edge1 = Center.edge1 };
                        Vector3 unC2 = Vector3.LerpUnclamped(points[^2], points[^1], 0f);
                        Vector3 unC3 = Vector3.LerpUnclamped(points[^2], points[^1], 1f);
                        p2.Center = Vector3.Lerp(unC2, unC3, 0.5f);
                        GetContinueMouthWidths(Center.Node, p0.Center, p2.Center, roader,
                            out float width1, out float width2);

                        points0.Add(p0);
                        points0.Add(p1);
                        points0.Add(p2);

                        float continueRoadWidth = Mathf.Max(width1, width2);
                        if (IsRoadFootprintInsideBounds(Center.Center, continueRoadWidth, roader) &&
                            !cityGenerator.CheckAllBounds(Center.Center, rbHistory))
                        {
                            processedIntersectionCenters.Add(Center.Node);
                            if (!CheckRoadMesh(Center.Center, false))
                            {

                                float tempClearance = roader.terrainClearance;
                                if (randomClearance)
                                {
                                    roader.terrainClearance = UnityEngine.Random.Range(roader.terrainClearance, roader.terrainClearance + 0.025f);
                                }



                                roader.GenerateRoadContinue(points0, isContinueMajor, width1, width2);
                                if (roader.TryGetContinueCenterline(points0, out List<Vector3> continueCenterline))
                                    continueBuildingPaths.Add((continueCenterline, (width1 + width2) * 0.5f));
                                if (randomClearance)
                                {
                                    roader.terrainClearance = tempClearance;
                                }
                            }
                        }
                    }
                }
            }

            // Remove duplicates from nodesV3sList
            nodesV3sList = nodesV3sList.Distinct().ToList();

            BoundsBools bb = new() { bounds = CityBounds };
            rbHistory.Add(bb);

            if (roader.SideWalks)
            {
                BuildSidewalkContinueOptimized();
            }


            UAPathNetwork pathNetwork = GetComponent<UAPathNetwork>();
            if (pathNetwork != null && pathNetwork.autoRebuildFromRoads)
                pathNetwork.RebuildFromGenerator(this);
        }

        private void GetContinueMouthWidths(Node intersectionNode, Vector3 firstMouth, Vector3 secondMouth,
            Roader roadGenerator, out float firstWidth, out float secondWidth)
        {
            firstWidth = roadGenerator.minorRoadWidth;
            secondWidth = roadGenerator.minorRoadWidth;
            if (intersectionNode?.Edges == null || intersectionNode.Edges.Count == 0)
                return;

            Vector3 nodePosition = GetPosHeightOnTerrain(
                new Vector3(intersectionNode.X * 10f, 0f, intersectionNode.Y * 10f));
            Vector3 firstDirection = firstMouth - nodePosition;
            Vector3 secondDirection = secondMouth - nodePosition;
            firstDirection.y = 0f;
            secondDirection.y = 0f;
            firstDirection = firstDirection.sqrMagnitude > 0.0001f ? firstDirection.normalized : Vector3.forward;
            secondDirection = secondDirection.sqrMagnitude > 0.0001f ? secondDirection.normalized : Vector3.back;

            Edge firstEdge = null;
            Edge secondEdge = null;
            float bestScore = float.NegativeInfinity;
            foreach (Edge candidateA in intersectionNode.Edges)
            {
                Node otherA = candidateA.NodeA == intersectionNode ? candidateA.NodeB : candidateA.NodeA;
                if (otherA == null)
                    continue;
                Vector3 directionA = new(otherA.X - intersectionNode.X, 0f, otherA.Y - intersectionNode.Y);
                if (directionA.sqrMagnitude < 0.0001f)
                    continue;

                foreach (Edge candidateB in intersectionNode.Edges)
                {
                    if (candidateB == candidateA)
                        continue;
                    Node otherB = candidateB.NodeA == intersectionNode ? candidateB.NodeB : candidateB.NodeA;
                    if (otherB == null)
                        continue;
                    Vector3 directionB = new(otherB.X - intersectionNode.X, 0f, otherB.Y - intersectionNode.Y);
                    if (directionB.sqrMagnitude < 0.0001f)
                        continue;

                    float score = Vector3.Dot(firstDirection, directionA.normalized) +
                        Vector3.Dot(secondDirection, directionB.normalized);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        firstEdge = candidateA;
                        secondEdge = candidateB;
                    }
                }
            }

            firstWidth = GetEdgeRoadWidth(firstEdge, roadGenerator);
            secondWidth = GetEdgeRoadWidth(secondEdge, roadGenerator);
        }

        private static bool IsDirectOsmShapeNode(Node node)
        {
            return node?.Edges != null && node.Edges.Count == 2 &&
                node.Edges.All(edge => edge != null && edge.osmImported);
        }

        private float GetEdgeRoadWidth(Edge edge, Roader roadGenerator)
        {
            if (edge != null && edge.width > 0f)
                return edge.width;
            return edge != null && cityGenerator.roadGraph.MajorEdges.Contains(edge)
                ? roadGenerator.majorRoadWidth
                : roadGenerator.minorRoadWidth;
        }







        public void BuildSidewalkContinueOptimized()
        {
            // Use HashSet to track processed edges
            HashSet<(Node, Node)> processedEdges = new();

            foreach (Node node in cityGenerator.roadGraph.MajorNodes.Concat(cityGenerator.roadGraph.MinorNodes))
            {
                foreach (Edge edge in node.Edges)
                {
                    // Skip if edge already processed
                    if (processedEdges.Contains((edge.NodeA, edge.NodeB)) || processedEdges.Contains((edge.NodeB, edge.NodeA)))
                        continue;

                    processedEdges.Add((edge.NodeA, edge.NodeB));

                    Vector3 nodePos, otherPos;
                    if (edge.NodeA == node)
                    {
                        nodePos = new Vector3(edge.NodeA.X * 10, 0, edge.NodeA.Y * 10f);
                        otherPos = new Vector3(edge.NodeB.X * 10f, 0, edge.NodeB.Y * 10f);
                    }
                    else
                    {
                        nodePos = new Vector3(edge.NodeB.X * 10f, 0, edge.NodeB.Y * 10f);
                        otherPos = new Vector3(edge.NodeA.X * 10f, 0, edge.NodeA.Y * 10f);
                    }

                    nodePos = GetPosHeightOnTerrain(nodePos);
                    otherPos = GetPosHeightOnTerrain(otherPos);

                    Vector3 inside = Vector3.Lerp(otherPos, nodePos, 1f);
                    inside = GetPosHeightOnTerrain(inside);

                    Vector3 outside = Vector3.Lerp(nodePos, otherPos, 1f);
                    outside = GetPosHeightOnTerrain(outside);

                    var pair0 = new CenterBoolPair() { main = false, edge1 = edge, Center = inside };
                    var pair1 = new CenterBoolPair() { main = false, edge1 = edge, Center = outside };

                    if (!cityGenerator.CheckAllBounds(pair0.Center, rbHistory) && !cityGenerator.CheckAllBounds(pair1.Center, rbHistory))
                    {
                        Bounds b = new()
                        {
                            size = cityGenerator.Size * 1f,
                            center = transform.position
                        };
                        if (b.Contains(pair0.Center) && b.Contains(pair1.Center))
                        {
                            //roader.GenerateSidewalkContinue(points, false, width, width, true);
                            //roader.GenerateSidewalkContinue(points, false, width, width, false);
                        }
                    }
                }
            }
        }

        public void BuildSidewalkContinue()
        {
            foreach (Node node in cityGenerator.roadGraph.MajorNodes.Concat(cityGenerator.roadGraph.MinorNodes))
            {
                foreach (Edge edge in node.Edges)
                {
                    
                    // Determine which side of the edge this node is
                    Vector3 nodePos, otherPos;
                    if (edge.NodeA == node)
                    {
                        nodePos = new Vector3(edge.NodeA.X * 10f, 0, edge.NodeA.Y * 10f);
                        otherPos = new Vector3(edge.NodeB.X * 10f, 0, edge.NodeB.Y * 10f);
                    }
                    else if (edge.NodeB == node)
                    {
                        nodePos = new Vector3(edge.NodeB.X * 10f, 0, edge.NodeB.Y * 10f);
                        otherPos = new Vector3(edge.NodeA.X * 10f, 0, edge.NodeA.Y * 10f);
                    }
                    else
                    {
                        continue;
                    }

                    nodePos = GetPosHeightOnTerrain(nodePos);
                    otherPos = GetPosHeightOnTerrain(otherPos);

                    // -------------------------
                    // 2. Build a segment

                    Vector3 inside = Vector3.Lerp(otherPos, nodePos, 1f);
                    inside = GetPosHeightOnTerrain(inside);


                    Vector3 outside = Vector3.Lerp(nodePos, otherPos, 1f);
                    outside = GetPosHeightOnTerrain(outside);

                    var pair0 = new CenterBoolPair() { main = false, edge1 = edge, Center = inside };
                    var pair1 = new CenterBoolPair() { main = false, edge1 = edge, Center = outside };

                    if (!cityGenerator.CheckAllBounds(pair0.Center, rbHistory) && !cityGenerator.CheckAllBounds(pair1.Center, rbHistory))
                    {
                        Bounds b = new()
                        {
                            size = cityGenerator.Size * 1f,
                            center = transform.position
                        };
                        if (b.Contains(pair0.Center) && b.Contains(pair1.Center))
                        {
                            //roader.GenerateSidewalkContinue(points, MR, width, width, true);   // one side
                            //roader.GenerateSidewalkContinue(points, MR, width, width, false);  // opposite side
                        }
                    }
                }
            }
        }






        private Material material;

        private void PrepareRoadNetwork(List<Edge> edges)
        {
            RoadNetworkRoads.Clear();
            roadNetworkByEdge.Clear();
            continueBuildingPaths.Clear();

            HashSet<Node> nodesInNetwork = new();
            foreach (Edge edge in edges)
            {
                if (edge?.NodeA != null) nodesInNetwork.Add(edge.NodeA);
                if (edge?.NodeB != null) nodesInNetwork.Add(edge.NodeB);
            }

            foreach (Node node in nodesInNetwork)
            {
                node.Edges ??= new List<Edge>();
                node.Edges.Clear();
            }

            // The graph edge lists are authoritative. Rebuild adjacency so an edge cannot
            // render as a road while being omitted from its endpoint's intersection.
            foreach (Edge edge in edges)
            {
                if (edge?.NodeA == null || edge.NodeB == null)
                    continue;

                edge.NodeA.Edges.Add(edge);
                edge.NodeB.Edges.Add(edge);
            }

            foreach (Node node in nodesInNetwork)
            {
                node.Intersection = node.Edges.Count > 2;
            }
        }

        private void RegisterRoadNetworkRoad(Edge edge, List<CenterBoolPair> roadPoints, float width, Roader roader)
        {
            if (edge == null || roadPoints == null || roadPoints.Count < 2 || roadNetworkByEdge.ContainsKey(edge))
                return;

            Vector3 start = roadPoints[0].Center;
            Vector3 end = roadPoints[^1].Center;
            Vector3 forward = end - start;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
                return;

            forward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            float roadWidth = width > 0f ? width : roader.roadWidth;
            float sidewalkOffset = roadWidth * 0.5f + roader.sidewalkDistanceFromRoad + roader.sideWalkWidth;
            float sidewalkMouthInset = roader.sideWalkWidth + roader.sidewalkDistanceFromRoad;
            UrbanCurve curve = roadPoints[0].curve;
            float roadLength = curve != null ? curve.GetTotalLength() : Vector3.Distance(start, end);
            List<Vector3> centerline = roader.TryGetRoadCenterline(roadPoints, out List<Vector3> generatedCenterline)
                ? generatedCenterline
                : new List<Vector3> { start, end };

            // Include one connected edge on either side so GenerateGOs can cover
            // node-adjacent frontage instead of stopping at each Edge endpoint.
            if (centerline.Count >= 2)
            {
                Vector3 nodeA = GetPosHeightOnTerrain(new Vector3(edge.NodeA.X * 10f, 0f, edge.NodeA.Y * 10f));
                Vector3 nodeB = GetPosHeightOnTerrain(new Vector3(edge.NodeB.X * 10f, 0f, edge.NodeB.Y * 10f));
                bool forwardMatchesNodes = Vector3.Distance(centerline[0], nodeA) + Vector3.Distance(centerline[^1], nodeB) <=
                    Vector3.Distance(centerline[0], nodeB) + Vector3.Distance(centerline[^1], nodeA);
                Vector3 placementStart = forwardMatchesNodes ? nodeA : nodeB;
                Vector3 placementEnd = forwardMatchesNodes ? nodeB : nodeA;
                Vector3 direction = placementEnd - placementStart;
                direction.y = 0f;

                if (direction.sqrMagnitude > 0.0001f)
                {
                    Node startNeighbor = GetOneHopNeighbor(placementStart == nodeA ? edge.NodeA : edge.NodeB, edge);
                    Node endNeighbor = GetOneHopNeighbor(placementEnd == nodeA ? edge.NodeA : edge.NodeB, edge);

                    centerline.Insert(0, placementStart);
                    if (startNeighbor != null)
                        centerline.Insert(0, GetPosHeightOnTerrain(new(startNeighbor.X * 10f, 0f, startNeighbor.Y * 10f)));

                    centerline.Add(placementEnd);
                    if (endNeighbor != null)
                        centerline.Add(GetPosHeightOnTerrain(new(endNeighbor.X * 10f, 0f, endNeighbor.Y * 10f)));
                }
            }

            RoadNetworkRoad road = new()
            {
                Edge = edge,
                StartNode = edge.NodeA,
                EndNode = edge.NodeB,
                RoadWidth = roadWidth,
                LaneCount = roader.GetConfiguredLaneCount(cityGenerator.roadGraph.MajorEdges.Contains(edge)),
                HasSidewalks = roader.SideWalks,
                RoadLength = roadLength,
                SidewalkLength = roader.SideWalks ? roadLength : 0f,
                Forward = forward,
                Right = right,
                Curve = curve,
                Centerline = centerline,
                StartMouth = CreateRoadMouth(edge.NodeA, start, start + forward * sidewalkMouthInset, right, roadWidth, sidewalkOffset),
                EndMouth = CreateRoadMouth(edge.NodeB, end, end - forward * sidewalkMouthInset, right, roadWidth, sidewalkOffset)
            };

            roadNetworkByEdge.Add(edge, road);
            RoadNetworkRoads.Add(road);
        }

        private static Node GetOneHopNeighbor(Node node, Edge excludedEdge)
        {
            if (node?.Edges == null || node.Edges.Count != 2)
                return null;

            foreach (Edge connectedEdge in node.Edges)
            {
                if (connectedEdge == null || connectedEdge == excludedEdge)
                    continue;

                return connectedEdge.NodeA == node ? connectedEdge.NodeB : connectedEdge.NodeA;
            }

            return null;
        }

        private static RoadMouthCorners CreateRoadMouth(Node node, Vector3 center, Vector3 sidewalkCenter, Vector3 right, float roadWidth, float sidewalkOffset)
        {
            return new RoadMouthCorners
            {
                Node = node,
                Center = center,
                RoadLeft = center - right * (roadWidth * 0.5f),
                RoadRight = center + right * (roadWidth * 0.5f),
                SidewalkRoadLeft = sidewalkCenter - right * (roadWidth * 0.5f),
                SidewalkRoadRight = sidewalkCenter + right * (roadWidth * 0.5f),
                SidewalkLeft = sidewalkCenter - right * sidewalkOffset,
                SidewalkRight = sidewalkCenter + right * sidewalkOffset
            };
        }

        private void LinkRoadNetworkRoads()
        {
            foreach (RoadNetworkRoad road in RoadNetworkRoads)
            {
                road.NextRoads.Clear();
                road.PreviousRoads.Clear();

                foreach (Edge edge in road.EndNode.Edges)
                {
                    if (edge != road.Edge && roadNetworkByEdge.TryGetValue(edge, out RoadNetworkRoad nextRoad))
                        road.NextRoads.Add(nextRoad);
                }

                foreach (Edge edge in road.StartNode.Edges)
                {
                    if (edge != road.Edge && roadNetworkByEdge.TryGetValue(edge, out RoadNetworkRoad previousRoad))
                        road.PreviousRoads.Add(previousRoad);
                }
            }
        }

        public bool TryGetRoadNetworkRoad(Edge edge, out RoadNetworkRoad road)
        {
            return roadNetworkByEdge.TryGetValue(edge, out road);
        }

        private void CreateRoadNetworkDataGameObjects()
        {
            GameObject existingParent = GameObject.Find("RoadNetworkData");
            if (existingParent != null)
            {
                DestroyGeneratedObject(existingParent);
            }

            GameObject parent = new("RoadNetworkData");

            foreach (RoadNetworkRoad road in RoadNetworkRoads)
            {
                GameObject roadDataObject = new($"Road_{road.StartNode.Id}_{road.EndNode.Id}");
                roadDataObject.transform.SetParent(parent.transform, false);
                roadDataObject.transform.position = Vector3.Lerp(road.StartMouth.Center, road.EndMouth.Center, 0.5f);
                RoadNetworkRoadComponent component = roadDataObject.AddComponent<RoadNetworkRoadComponent>();
                component.Initialize(road);
#if UNITY_EDITOR
                EditorUtility.SetDirty(component);
#endif
            }

#if UNITY_EDITOR
            EditorUtility.SetDirty(parent);
#endif
        }

        private readonly Dictionary<Edge, UrbanCurve> edgeCurveCache = new();
        public UrbanRoadSpline roadSpline = new();

        private float GetOsmGradeOffset(Edge edge)
        {
            if (edge == null)
                return 0f;

            if (edge.osmLayer != 0)
                return Mathf.Sign(edge.osmLayer) * Mathf.Abs(edge.osmLayer) * osmGradeSeparationHeight;
            if (edge.osmBridge)
                return osmGradeSeparationHeight;
            if (edge.osmTunnel)
                return -osmGradeSeparationHeight;
            return 0f;
        }

        private Vector3 GetEdgeEndpointPosition(Edge edge, Node node)
        {
            Vector3 position = GetPosHeightOnTerrain(new(node.X * 10f, 0f, node.Y * 10f));
            position.y += GetOsmGradeOffset(edge);
            return position;
        }

        public UrbanCurve TryAddCurveForEdge(Edge edge)
        {
            if (edge == null) return null;
            if (edgeCurveCache.TryGetValue(edge, out var existing)) return existing;

            UrbanCurve curve = UrbanCurveBuilder.BuildForEdge(
                edge,
                n => GetEdgeEndpointPosition(edge, n),
                segments: 40,
                tension: 0.5f);

            if (curve != null)
            {
                edgeCurveCache[edge] = curve;
                roadSpline.AddCurve(curve);
            }
            return curve;
        }

        public bool GetCurveControlPoints(Edge edge, out Vector3 p0, out Vector3 p1, out Vector3 p2, out Vector3 p3)
        {
            p0 = p1 = p2 = p3 = Vector3.zero;

            if (edge == null || !edge.NodeA.draw || !edge.NodeB.draw)
                return false;

            // First, get the actual node positions
            p1 = GetPosHeightOnTerrain(new(edge.NodeA.X * 10f, 0, edge.NodeA.Y * 10f)); // Assuming NodeA has a 'position' property
            p2 = GetPosHeightOnTerrain(new(edge.NodeB.X * 10f, 0, edge.NodeB.Y * 10f)); // Assuming NodeB has a 'position' property

            // Calculate control points based only on the edge itself
            // Create a simple curve that arcs away from the straight line
            Vector3 edgeDirection = (p2 - p1).normalized;
            Vector3 perpendicular = Vector3.Cross(edgeDirection, Vector3.up).normalized;
            float edgeLength = Vector3.Distance(p1, p2);
            float controlOffset = edgeLength * 0.25f; // Control point offset as 25% of edge length

            // Control points are offset perpendicular to create a gentle arc
            Vector3 arcOffset = perpendicular * controlOffset;

            p0 = p1 + arcOffset;
            p3 = p2 + arcOffset;

            return true;
        }
        public LayerMask vegetationMeshMask;
        public void CarveRoads(float strength, Vector3 width, List<Terrain> terrainsAffected)
        {
            if (activeNodes == null || activeNodes.Count == 0) return;
            if (terrainsAffected == null || terrainsAffected.Count == 0) return;

           

            // Cache terrain array once
            Terrain[] terrainsArray = terrainsAffected.ToArray();

            // Pre-cache node positions with height
            var nodePos = new Dictionary<Node, Vector3>(activeNodes.Count);
            foreach (var node in activeNodes)
            {
                Vector3 world = GetPosHeightOnTerrain(new(node.X * 10f, 0f, node.Y * 10f));

                Terrain ter = UrbanTerrainUtility.GetTerrainAtPosition(world, terrainsArray);
                if (ter != null) world.y = ter.SampleHeight(world);

                nodePos[node] = world;
            }
            float gradeLerp = Mathf.Clamp01(DesiredRoadGrade / 50f); // 0 = flat, 1 = full terrain variation

            // Track processed edges
            HashSet<(Node, Node)> processedEdges = new();

            List<Vector3> allFlattenPositions = new();
            float flattenSize = Mathf.Max(roader.roadWidth * carveFlattenMultiplier, 1f);

            // Flatten + blur cache per terrain per position to reduce repeated lookups
            foreach (var node in activeNodes)
            {
                Vector3 posA = nodePos[node];

                foreach (var edge in node.Edges)
                {
                    if (edge == null || !processedEdges.Add((edge.NodeA, edge.NodeB))) continue;

                    // Do not flatten terrain through OSM overpasses or tunnels.
                    if (edge.osmBridge || edge.osmTunnel || edge.osmLayer != 0)
                        continue;

                    Node other = edge.NodeA == node ? edge.NodeB : edge.NodeA;
                    if (other == null) continue;

                    if (!nodePos.TryGetValue(other, out Vector3 posB))
                    {
                        posB = GetPosHeightOnTerrain(new(other.X * 10f, 0f, other.Y * 10f));
                        Terrain ter = UrbanTerrainUtility.GetTerrainAtPosition(posB, terrainsArray);
                        if (ter != null) posB.y = ter.SampleHeight(posB);
                        nodePos[other] = posB;
                    }

                    float edgeLength = Vector3.Distance(posA, posB);
                    float sampleSpacing = Mathf.Max(2f, flattenSize * 0.35f);
                    int edgeSteps = Mathf.Clamp(
                        Mathf.CeilToInt(edgeLength / sampleSpacing) + 1,
                        2,
                        Mathf.Max(2, carveSteps));
                    float invEdgeSteps = 1f / (edgeSteps - 1);
                    Vector3 delta = (posB - posA) * invEdgeSteps;
                    float edgeAvgHeight = (posA.y + posB.y) * 0.5f;
                    for (int i = 0; i < edgeSteps; i++)
                    {
                        Vector3 pos = posA + delta * i;

                        // Blend between flat and road height based on grade
                        pos.y = Mathf.Lerp(edgeAvgHeight, pos.y, gradeLerp);

                        allFlattenPositions.Add(pos);
                    }
                }
            }

            float flattenStrength = carveStrength;
            int blurRadius = carveBlurRadius;
            UrbanTerrainUtility.FlattenTerrainAtPositions(allFlattenPositions, flattenStrength, new(flattenSize, flattenSize, flattenSize), terrainsArray, Sealevel, blurRadius, terrainSmoothIterations);

        }

        public bool CarveBuildingFootprints()
        {
            if (fastDebugMode)
            {
                _buildingFlattenPositions.Clear();
                _buildingFlattenSizes.Clear();
                return false;
            }

            if (!carveBuildingFootprints)
            {
                _buildingFlattenPositions.Clear();
                _buildingFlattenSizes.Clear();
                return false;
            }

            if (_buildingFlattenPositions.Count == 0)
                return false;

            Terrain[] terrains = Terrain.activeTerrains;
            if (terrains == null || terrains.Length == 0)
                return false;

            List<Vector3> paddedSizes = new(_buildingFlattenSizes.Count);
            for (int i = 0; i < _buildingFlattenSizes.Count; i++)
                paddedSizes.Add(_buildingFlattenSizes[i] * 1.5f);
            UrbanTerrainUtility.FlattenTerrainAtPositions(_buildingFlattenPositions, paddedSizes, 1f, terrains, Sealevel, 2, terrainSmoothIterations);

            _buildingFlattenPositions.Clear();
            _buildingFlattenSizes.Clear();

            // Re-carve roads once, then rebuild them without a duplicate carve pass.
            if (roader == null) roader = GetComponent<Roader>();
            BuildACity(true, skipRoadTerrainCarve: true);
            GetNewHeightForBuilding();
            return true;
        }







// CarvePoints removed (dead code)









        private void LevelOutNodes(float strength, Vector3 area, Terrain[] _)
        {
            List<Edge> edges = cityGenerator.roadGraph.MajorEdges.Concat(cityGenerator.roadGraph.MinorEdges).ToList();

            float multiplier;
            if (DesiredRoadGrade > 6f)
            {
                multiplier = 2.1f;
            }
            else
            {
                multiplier = 1.1f;
            }

            for (int i = 0; i < edges.Count; i++)
            {
                Vector3 startPos = GetPosHeightOnTerrain(new(edges[i].NodeA.X * 10f, 0, edges[i].NodeA.Y * 10f));
                Vector3 endPos = GetPosHeightOnTerrain(new(edges[i].NodeB.X * 10f, 0, edges[i].NodeB.Y * 10f));

                if (BoundsHistoryCheck(startPos, endPos))
                {
                    UrbanTerrainUtility.FlattenTerrain(startPos, strength, area * multiplier);
                }






            }


        }





        bool BoundsHistoryCheck(Vector3 p1, Vector3 p2)
        {
            bool check = false;
            foreach (Szuszi.BoundsBools bounds in cityGenerator.boundsHistory)
            {
                if (bounds.bounds.Contains(p1) || bounds.bounds.Contains(p2))
                {
                    check = true;
                }
            }
            return check;
        }

        private float GetBuildingRoadCurveLength(Edge edge, Vector3 fallbackStart, Vector3 fallbackEnd)
        {
            if (TryGetRoadNetworkRoad(edge, out RoadNetworkRoad generatedRoad) && generatedRoad.Centerline != null)
            {
                float length = 0f;
                for (int i = 1; i < generatedRoad.Centerline.Count; i++)
                    length += Vector3.Distance(generatedRoad.Centerline[i - 1], generatedRoad.Centerline[i]);
                if (length > 0.0001f)
                    return length;
            }

            return Vector3.Distance(fallbackStart, fallbackEnd);
        }

        private void SampleBuildingRoadCurve(Edge edge, float normalizedDistance, Vector3 fallbackStart, Vector3 fallbackEnd, out Vector3 position, out Vector3 tangent)
        {
            if (TryGetRoadNetworkRoad(edge, out RoadNetworkRoad generatedRoad) &&
                generatedRoad.Centerline != null && generatedRoad.Centerline.Count >= 2 &&
                SamplePolylineByNormalizedDistance(generatedRoad.Centerline, normalizedDistance, out position, out tangent))
            {
                return;
            }

            UrbanCurve roadCurve = TryAddCurveForEdge(edge);
            Roader roader = GetComponent<Roader>();
            Vector3 roadStart = fallbackStart;
            Vector3 roadEnd = fallbackEnd;
            Vector3 roadDirection = roadEnd - roadStart;
            roadDirection.y = 0f;

            if (roader != null && roadDirection.sqrMagnitude > 0.0001f)
            {
                roadDirection.Normalize();
                float mouthInset = roader.roadWidth * 1.25f;
                if (roader.SideWalks)
                    mouthInset += roader.sideWalkWidth * 3f;

                if (Vector3.Distance(roadStart, roadEnd) > mouthInset * 2f)
                {
                    roadStart += roadDirection * mouthInset;
                    roadEnd -= roadDirection * mouthInset;
                }
            }

            if (roader != null)
            {
                List<Vector3> roadCenterline;
                if (roadCurve != null && roader.curvedRoads)
                {
                    roadCenterline = roadCurve.BuildTrimmedCenterline(
                        roadStart,
                        roadEnd,
                        tStart: 0.05f,
                        tEnd: 0.95f,
                        straightRatio: roader.curveEndStraightRatio,
                        midSegments: Mathf.Max(2, roader.curveSegments),
                        curveStrength: roader.curveStrength);
                }
                else
                {
                    roadCenterline = new List<Vector3> { roadStart, roadEnd };
                }

                if (SamplePolylineByNormalizedDistance(roadCenterline, normalizedDistance, out position, out tangent))
                    return;
            }

            if (roadCurve != null && roadCurve.SampleByDistance(roadCurve.GetTotalLength() * Mathf.Clamp01(normalizedDistance), out position, out tangent))
            {
                tangent.y = 0f;
                if (tangent.sqrMagnitude > 0.0001f)
                {
                    tangent.Normalize();
                    return;
                }
            }

            position = Vector3.Lerp(fallbackStart, fallbackEnd, normalizedDistance);
            tangent = fallbackEnd - fallbackStart;
            tangent.y = 0f;
            tangent = tangent.sqrMagnitude > 0.0001f ? tangent.normalized : Vector3.forward;
        }

        private bool SamplePolylineByNormalizedDistance(List<Vector3> points, float normalizedDistance, out Vector3 position, out Vector3 tangent)
        {
            position = Vector3.zero;
            tangent = Vector3.forward;
            if (points == null || points.Count < 2) return false;

            float totalLength = 0f;
            for (int i = 1; i < points.Count; i++)
                totalLength += Vector3.Distance(points[i - 1], points[i]);

            if (totalLength < 0.0001f) return false;

            float remaining = totalLength * Mathf.Clamp01(normalizedDistance);
            for (int i = 1; i < points.Count; i++)
            {
                Vector3 segment = points[i] - points[i - 1];
                float segmentLength = segment.magnitude;
                if (segmentLength < 0.0001f) continue;

                if (remaining <= segmentLength || i == points.Count - 1)
                {
                    float t = Mathf.Clamp01(remaining / segmentLength);
                    position = Vector3.Lerp(points[i - 1], points[i], t);
                    tangent = segment.normalized;
                    tangent.y = 0f;
                    tangent = tangent.sqrMagnitude > 0.0001f ? tangent.normalized : Vector3.forward;
                    return true;
                }

                remaining -= segmentLength;
            }

            return false;
        }

        private GameObject CreateProceduralPrism(List<Vector3> basePoints, float height, Transform parent)
        {
            if (basePoints == null || basePoints.Count != 4)
                return null;

            Vector3 origin = Vector3.zero;
            for (int i = 0; i < basePoints.Count; i++)
                origin += basePoints[i];
            origin /= basePoints.Count;

            Vector3 forward = basePoints[2] - basePoints[1];
            forward.y = 0f;
            Quaternion buildingRotation = forward.sqrMagnitude > .0001f
                ? Quaternion.LookRotation(forward.normalized, Vector3.up)
                : Quaternion.identity;
            Quaternion inverseBuildingRotation = Quaternion.Inverse(buildingRotation);
            Vector3[] corners = new Vector3[8];
            for (int i = 0; i < 4; i++)
            {
                corners[i] = inverseBuildingRotation * (basePoints[i] - origin);
                corners[i + 4] = corners[i] + Vector3.up * height;
            }

            List<Vector3> vertices = new();
            List<Vector2> uvs = new();
            List<int> triangles = new();

            void AddBoxFace(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int start = vertices.Count;
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                vertices.Add(d);
                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(0f, 1f));
                uvs.Add(new Vector2(1f, 1f));
                uvs.Add(new Vector2(1f, 0f));
                triangles.Add(start);
                triangles.Add(start + 1);
                triangles.Add(start + 2);
                triangles.Add(start);
                triangles.Add(start + 2);
                triangles.Add(start + 3);

            }

            void AddWallFace(Vector3 bottomA, Vector3 topA, Vector3 topB, Vector3 bottomB)
            {
                int start = vertices.Count;
                vertices.Add(bottomA);
                vertices.Add(topA);
                vertices.Add(topB);
                vertices.Add(bottomB);
                float horizontalRepeat = Vector3.Distance(bottomA, bottomB) /
                    Mathf.Max(0.1f, proceduralBuildingWallTextureWorldSize);
                float verticalRepeat = Mathf.Abs(topA.y - bottomA.y) /
                    Mathf.Max(0.1f, proceduralBuildingWallTextureWorldSize);
                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(0f, verticalRepeat));
                uvs.Add(new Vector2(horizontalRepeat, verticalRepeat));
                uvs.Add(new Vector2(horizontalRepeat, 0f));
                Vector3 wallNormal = Vector3.Cross(topA - bottomA, topB - bottomA);
                Vector3 outward = (bottomA + bottomB) * 0.5f;
                outward.y = 0f;
                bool facesOutward = Vector3.Dot(wallNormal, outward) >= 0f;
                if (facesOutward)
                {
                    triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
                    triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
                }
                else
                {
                    triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 1);
                    triangles.Add(start); triangles.Add(start + 3); triangles.Add(start + 2);
                }
            }

            AddBoxFace(corners[3], corners[2], corners[1], corners[0]); // base
            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) % 4;
                AddWallFace(corners[i], corners[i + 4], corners[next + 4], corners[next]);
            }

            Mesh mesh = new() { name = "Procedural Building Prism" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();

            GameObject building = new("Procedural Test Building");
            building.transform.SetParent(parent, true);
            building.transform.SetPositionAndRotation(origin, buildingRotation);
            building.layer = LayerForRoadsAndBuildings;
            building.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = building.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = GetRandomProceduralWallMaterial();
            building.AddComponent<MeshCollider>().sharedMesh = mesh;
            CreateProceduralFlatRoof(corners, building.transform);
            return building;
        }

        private Material GetRandomProceduralWallMaterial()
        {
            if (proceduralBuildingWallMaterials != null)
            {
                List<Material> available = proceduralBuildingWallMaterials
                    .Where(material => material != null).ToList();
                if (available.Count > 0)
                    return available[UnityEngine.Random.Range(0, available.Count)];
            }
            return BuildingWallMat != null ? BuildingWallMat : BuildingRoofMat;
        }

        private void CreateProceduralFlatRoof(Vector3[] corners, Transform parent)
        {
            Vector3[] roofVertices = { corners[4], corners[5], corners[6], corners[7] };
            int[] roofTriangles = Vector3.Cross(roofVertices[1] - roofVertices[0],
                roofVertices[2] - roofVertices[0]).y >= 0f
                ? new[] { 0, 1, 2, 0, 2, 3 }
                : new[] { 0, 2, 1, 0, 3, 2 };
            float roofUvScale = 1f / Mathf.Max(0.1f, proceduralBuildingRoofTextureWorldSize);
            Vector2[] roofUvs = roofVertices
                .Select(vertex => new Vector2(vertex.x, vertex.z) * roofUvScale).ToArray();
            Mesh roofMesh = new() { name = "Procedural Building Roof" };
            roofMesh.vertices = roofVertices;
            roofMesh.triangles = roofTriangles;
            roofMesh.uv = roofUvs;
            roofMesh.RecalculateBounds();
            roofMesh.RecalculateNormals();
            roofMesh.RecalculateTangents();

            GameObject roof = new("Roof");
            roof.layer = LayerForRoadsAndBuildings;
            roof.transform.SetParent(parent, false);
            roof.AddComponent<MeshFilter>().sharedMesh = roofMesh;
            roof.AddComponent<MeshRenderer>().sharedMaterial = BuildingRoofMat;
            roof.AddComponent<MeshCollider>().sharedMesh = roofMesh;
        }

        private float GetProceduralEdgeLength(Edge edge, Vector3 start, Vector3 end)
        {
            UrbanCurve curve = TryAddCurveForEdge(edge);
            return curve != null ? curve.GetTotalLength() : Vector3.Distance(start, end);
        }

        private void SampleProceduralEdge(Edge edge, float normalizedDistance, Vector3 start, Vector3 end,
            out Vector3 position, out Vector3 tangent)
        {
            UrbanCurve curve = TryAddCurveForEdge(edge);
            if (curve != null && curve.SampleByDistance(curve.GetTotalLength() * Mathf.Clamp01(normalizedDistance), out position, out tangent))
            {
                tangent.y = 0f;
                tangent = tangent.sqrMagnitude > 0.0001f ? tangent.normalized : Vector3.forward;
                return;
            }

            position = Vector3.Lerp(start, end, normalizedDistance);
            tangent = end - start;
            tangent.y = 0f;
            tangent = tangent.sqrMagnitude > 0.0001f ? tangent.normalized : Vector3.forward;
        }

        public void GenerateProceduralBuildingsOnly()
        {
            CityBounds.size = mapSize;
            CityBounds.center = transform.position;
            roadsBounds = CityBounds;
            roadsBounds.center = transform.position;
            roadsBounds.size = mapSize;

            Roader roader = GetComponent<Roader>();
            if (roader == null || cityGenerator?.roadGraph == null)
                return;

            GameObject parentObject = GameObject.Find("UA Procedural Buildings") ?? new GameObject("UA Procedural Buildings");
            int placedCount = 0;
            GenerateProceduralBuildingsAlongEdges(cityGenerator.roadGraph.MajorEdges, roader.roadWidth * 2f, roader, parentObject.transform, ref placedCount);
            GenerateProceduralBuildingsAlongEdges(cityGenerator.roadGraph.MinorEdges, roader.roadWidth, roader, parentObject.transform, ref placedCount);
            ChangeToSelectedLayer();
        }

        private bool HasUsableLots()
        {
            return cityGenerator?.Lots != null && cityGenerator.Lots.Any(lot =>
                lot != null && !lot.IsPark && lot.Nodes != null && lot.Nodes.Count >= 3);
        }

        private void EnsureLotsForBuildingPlacement()
        {
            if (HasUsableLots() || cityGenerator?.roadGraph == null)
                return;

            bool hasRoads = cityGenerator.roadGraph.MajorEdges.Count > 0 ||
                cityGenerator.roadGraph.MinorEdges.Count > 0;
            if (hasRoads)
                cityGenerator.GenBlocks();
        }

        private void GenerateBuildingsInLots()
        {
            GameObject[] regularBuildings = Buildings
                .Where(building => building != null && building.GetComponent<BuildingType>() != null)
                .ToArray();
            GameObject[] specialBuildings = SpecialBuildings
                .Where(building => building != null && building.GetComponent<BuildingType>() != null)
                .ToArray();
            if (regularBuildings.Length == 0)
                return;
            BuildLotRoadSpatialIndex();

            float smallestFootprint = regularBuildings.Min(building =>
            {
                BuildingType type = building.GetComponent<BuildingType>();
                return Mathf.Min(type.size.x, type.size.z) * 0.9f;
            });
            // Sampling substantially below a building footprint only repeats rejected overlap probes.
            float gridSpacing = Mathf.Max(1f, smallestFootprint * 0.75f + buildingSpacing * 0.5f);
            float maximumFrontageDepth = regularBuildings.Concat(specialBuildings).Max(building =>
            {
                BuildingType type = building.GetComponent<BuildingType>();
                return type != null ? Mathf.Max(type.size.x, type.size.z) : 0f;
            });
            int regularSinceSpecial = 0;
            bool specialDue = false;
            Dictionary<GameObject, int> prefabUseCounts = new();
            Queue<GameObject> recentPrefabs = new();

            foreach (Block lot in cityGenerator.Lots)
            {
                if (lot == null || lot.IsPark || lot.Nodes == null || lot.Nodes.Count < 3)
                    continue;

                List<Vector3> polygon = lot.Nodes
                    .Select(node => new Vector3(node.X * 10f, 0f, node.Y * 10f))
                    .ToList();
                Vector3 origin = Vector3.zero;
                foreach (Vector3 point in polygon)
                    origin += point;
                origin /= polygon.Count;

                Vector3 forward = GetLongestLotEdge(polygon);
                if (forward.sqrMagnitude < 0.0001f)
                    continue;

                Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
                float minForward = float.MaxValue;
                float maxForward = float.MinValue;
                float minRight = float.MaxValue;
                float maxRight = float.MinValue;
                foreach (Vector3 point in polygon)
                {
                    Vector3 offset = point - origin;
                    float forwardDistance = Vector3.Dot(offset, forward);
                    float rightDistance = Vector3.Dot(offset, right);
                    minForward = Mathf.Min(minForward, forwardDistance);
                    maxForward = Mathf.Max(maxForward, forwardDistance);
                    minRight = Mathf.Min(minRight, rightDistance);
                    maxRight = Mathf.Max(maxRight, rightDistance);
                }

                List<(Vector3 position, Vector3 roadPoint, Vector3 facingRoad, float roadDistance, float roadWidth)> perimeterCandidates = new();
                for (float forwardDistance = minForward + gridSpacing * 0.5f;
                    forwardDistance < maxForward;
                    forwardDistance += gridSpacing)
                {
                    for (float rightDistance = minRight + gridSpacing * 0.5f;
                        rightDistance < maxRight;
                        rightDistance += gridSpacing)
                    {
                        Vector3 position = origin + forward * forwardDistance + right * rightDistance;
                        if (!TryGetNearestRoad(position, out Vector3 roadPoint, out _, out float roadWidth))
                            continue;

                        Vector3 facingRoad = roadPoint - position;
                        facingRoad.y = 0f;
                        float roadDistance = facingRoad.magnitude;
                        if (facingRoad.sqrMagnitude < 0.0001f)
                            continue;
                        float sidewalkDepth = roader != null && roader.SideWalks
                            ? roader.sidewalkDistanceFromRoad + roader.sideWalkWidth : 0f;
                        float frontageLimit = roadWidth * .5f + sidewalkDepth + maximumFrontageDepth + lotBuildingMaximumSetback;
                        if (roadDistance > frontageLimit) continue;

                        perimeterCandidates.Add((position, roadPoint, facingRoad.normalized, roadDistance, roadWidth));
                    }
                }

                foreach (var candidate in perimeterCandidates.OrderBy(candidate => candidate.roadDistance))
                {
                        if (specialDue && specialBuildings.Length > 0 &&
                            TryPlaceLotBuilding(specialBuildings, candidate.position, candidate.roadPoint,
                                candidate.roadWidth, candidate.facingRoad, polygon, prefabUseCounts, recentPrefabs))
                        {
                            specialDue = false;
                            regularSinceSpecial = 0;
                            continue;
                        }

                        if (TryPlaceLotBuilding(regularBuildings, candidate.position, candidate.roadPoint,
                            candidate.roadWidth, candidate.facingRoad, polygon, prefabUseCounts, recentPrefabs) &&
                            specialBuildings.Length > 0 && intervalToPlaceSpecialBuildings > 0 &&
                            ++regularSinceSpecial >= intervalToPlaceSpecialBuildings)
                        {
                            specialDue = true;
                        }
                }
            }
        }

        private bool TryPlaceLotBuilding(GameObject[] candidates, Vector3 position, Vector3 roadPoint,
            float roadWidthAtPoint, Vector3 facingRoad, List<Vector3> polygon,
            Dictionary<GameObject, int> prefabUseCounts, Queue<GameObject> recentPrefabs)
        {
            if (candidates == null || candidates.Length == 0)
                return false;

            GameObject[] orderedCandidates = candidates
                .OrderBy(candidate => recentPrefabs.Contains(candidate) ? 1 : 0)
                .ThenBy(candidate => prefabUseCounts.TryGetValue(candidate, out int count) ? count : 0)
                .ThenBy(_ => UnityEngine.Random.value)
                .ToArray();
            foreach (GameObject prefab in orderedCandidates)
            {
                BuildingType type = prefab.GetComponent<BuildingType>();
                if (type == null)
                    continue;

                // Try a varied scale first, then the minimum allowed scale to recover tight gaps.
                for (int scaleAttempt = 0; scaleAttempt < 2; scaleAttempt++)
                {
                    float scale = scaleAttempt == 0 ? UnityEngine.Random.Range(0.9f, 1.2f) : 0.9f;
                    Vector3 scaledSize = type.size * scale;
                    Quaternion rotation = Quaternion.LookRotation(facingRoad, Vector3.up) *
                        Quaternion.Euler(0f, 180f + type.YRotationOffset, 0f) * prefab.transform.rotation;
                    Vector3 footprintRight = rotation * Vector3.right * (scaledSize.x * 0.5f);
                    Vector3 footprintForward = rotation * Vector3.forward * (scaledSize.z * 0.5f);
                    float halfDepthTowardRoad = Mathf.Abs(Vector3.Dot(footprintRight, facingRoad)) +
                        Mathf.Abs(Vector3.Dot(footprintForward, facingRoad));
                    float sidewalkOffset = roader != null && roader.SideWalks
                        ? roader.sidewalkDistanceFromRoad + roader.sideWalkWidth
                        : 0f;
                    float targetDistanceFromRoad = roadWidthAtPoint * 0.5f + sidewalkOffset +
                        halfDepthTowardRoad + 0.25f - lotBuildingRoadwardPush;
                    Vector3 roadAnchoredPosition = roadPoint - facingRoad * targetDistanceFromRoad;
                    roadAnchoredPosition.y = position.y;

                    // Stay in a shallow frontage band; never fall back to the deep interior sample.
                    const int positionAttempts = 3;
                    for (int positionAttempt = 0; positionAttempt < positionAttempts; positionAttempt++)
                    {
                        float setback = positionAttempts > 1
                            ? lotBuildingMaximumSetback * positionAttempt / (positionAttempts - 1f) : 0f;
                        Vector3 candidatePosition = roadAnchoredPosition - facingRoad * setback;
                        if (!IsFootprintInsideLot(candidatePosition, scaledSize, rotation, polygon, lotBuildingRoadwardPush))
                            continue;

                        Vector3 surfacePosition = GetPosHeightOnTerrain(candidatePosition);
                        if (!IsLotSpaceFree(surfacePosition, scaledSize, rotation))
                            continue;

                        GameObject building = InstantiateBuildingAtCenter(prefab, surfacePosition, rotation, scale);
                        prefabUseCounts[prefab] = prefabUseCounts.TryGetValue(prefab, out int count) ? count + 1 : 1;
                        if (lotBuildingRepeatAvoidance > 0)
                        {
                            recentPrefabs.Enqueue(prefab);
                            while (recentPrefabs.Count > lotBuildingRepeatAvoidance)
                                recentPrefabs.Dequeue();
                        }
                        return true;
                    }
                }
            }

            return false;
        }

        private bool IsLotSpaceFree(Vector3 position, Vector3 size, Quaternion rotation)
        {
            if (position.y <= Sealevel || !IsFootprintInsideCityBounds(position, size, rotation))
                return false;
            if (!IsLogicalBuildingSpaceFree(position, size, rotation, .1f) ||
                !IsFootprintClearOfRoads(position, size, rotation)) return false;

            SyncPlacementPhysics();
            int hitCount = Physics.OverlapBoxNonAlloc(position, size * 0.5f, _overlapBuffer, rotation,
                Physics.AllLayers, QueryTriggerInteraction.Collide);
            for (int i = 0; i < hitCount; i++)
            {
                Collider hit = _overlapBuffer[i];
                if (hit != null && (HasBuildingType(hit.transform) || IsRoadSurfaceCollider(hit)))
                    return false;
            }

            // Sidewalk colliders are intentionally allowed for lot placement.
            return true;
        }

        private bool TryGetNearestRoad(Vector3 position, out Vector3 roadPoint, out Vector3 roadTangent,
            out float roadWidthAtPoint)
        {
            roadPoint = Vector3.zero;
            roadTangent = Vector3.forward;
            roadWidthAtPoint = 0f;
            if (lotRoadSegments.Count == 0)
                return false;

            float bestDistanceSquared = float.MaxValue;
            Vector2Int cell = GetLotRoadCell(position);
            lotRoadQueryIndices.Clear();
            for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                    if (lotRoadSegmentsByCell.TryGetValue(new Vector2Int(cell.x + x, cell.y + y), out List<int> indices))
                        for (int i = 0; i < indices.Count; i++) lotRoadQueryIndices.Add(indices[i]);
            if (lotRoadQueryIndices.Count == 0)
                for (int i = 0; i < lotRoadSegments.Count; i++) lotRoadQueryIndices.Add(i);
            foreach (int index in lotRoadQueryIndices)
                UpdateNearestRoad(lotRoadSegments[index], position, ref bestDistanceSquared,
                    ref roadPoint, ref roadTangent, ref roadWidthAtPoint);

            return bestDistanceSquared < float.MaxValue;
        }

        private void BuildLotRoadSpatialIndex()
        {
            lotRoadSegments.Clear();
            lotRoadSegmentsByCell.Clear();
            Roader roadGenerator = roader != null ? roader : GetComponent<Roader>();
            if (cityGenerator?.roadGraph == null || roadGenerator == null) return;
            foreach (Edge edge in cityGenerator.roadGraph.MajorEdges) AddLotRoadSegments(edge, roadGenerator.roadWidth * 2f);
            foreach (Edge edge in cityGenerator.roadGraph.MinorEdges) AddLotRoadSegments(edge, roadGenerator.roadWidth);
        }

        private void AddLotRoadSegments(Edge edge, float width)
        {
            if (edge == null) return;
            UrbanCurve curve = TryAddCurveForEdge(edge);
            IReadOnlyList<Vector3> points = curve?.GetPolyline();
            if (points == null || points.Count < 2)
                points = new[] { new Vector3(edge.NodeA.X * 10f, 0f, edge.NodeA.Y * 10f), new Vector3(edge.NodeB.X * 10f, 0f, edge.NodeB.Y * 10f) };
            for (int i = 1; i < points.Count; i++)
            {
                Vector3 a = points[i - 1];
                Vector3 b = points[i];
                if ((b - a).sqrMagnitude < .0001f) continue;
                int index = lotRoadSegments.Count;
                lotRoadSegments.Add(new LotRoadSegment(a, b, width));
                Vector2Int min = GetLotRoadCell(Vector3.Min(a, b));
                Vector2Int max = GetLotRoadCell(Vector3.Max(a, b));
                for (int x = min.x; x <= max.x; x++)
                    for (int y = min.y; y <= max.y; y++)
                    {
                        Vector2Int cell = new(x, y);
                        if (!lotRoadSegmentsByCell.TryGetValue(cell, out List<int> indices))
                            lotRoadSegmentsByCell.Add(cell, indices = new List<int>());
                        indices.Add(index);
                    }
            }
        }

        private static Vector2Int GetLotRoadCell(Vector3 position) => new(
            Mathf.FloorToInt(position.x / LotRoadCellSize), Mathf.FloorToInt(position.z / LotRoadCellSize));

        private static void UpdateNearestRoad(LotRoadSegment road, Vector3 position,
            ref float bestDistanceSquared, ref Vector3 roadPoint, ref Vector3 roadTangent,
            ref float roadWidthAtPoint)
        {
            Vector3 segment = road.B - road.A;
            segment.y = 0f;
            float lengthSquared = segment.sqrMagnitude;
            if (lengthSquared < .0001f) return;
            Vector3 flatPosition = new(position.x, 0f, position.z);
            Vector3 flatA = new(road.A.x, 0f, road.A.z);
            float t = Mathf.Clamp01(Vector3.Dot(flatPosition - flatA, segment) / lengthSquared);
            Vector3 candidate = flatA + segment * t;
            float distanceSquared = (flatPosition - candidate).sqrMagnitude;
            if (distanceSquared >= bestDistanceSquared) return;
            bestDistanceSquared = distanceSquared;
            roadPoint = candidate;
            roadTangent = segment.normalized;
            roadWidthAtPoint = road.Width;
        }

        private void UpdateNearestRoad(Edge edge, float currentRoadWidth, Vector3 position,
            ref float bestDistanceSquared, ref Vector3 roadPoint, ref Vector3 roadTangent,
            ref float roadWidthAtPoint)
        {
            if (edge == null)
                return;

            UrbanCurve curve = TryAddCurveForEdge(edge);
            IReadOnlyList<Vector3> points = curve?.GetPolyline();
            if (points == null || points.Count < 2)
            {
                points = new[]
                {
                    new Vector3(edge.NodeA.X * 10f, 0f, edge.NodeA.Y * 10f),
                    new Vector3(edge.NodeB.X * 10f, 0f, edge.NodeB.Y * 10f)
                };
            }

            for (int i = 1; i < points.Count; i++)
            {
                Vector3 a = points[i - 1];
                Vector3 b = points[i];
                Vector3 segment = b - a;
                segment.y = 0f;
                float lengthSquared = segment.sqrMagnitude;
                if (lengthSquared < 0.0001f)
                    continue;

                Vector3 flatPosition = new(position.x, 0f, position.z);
                Vector3 flatA = new(a.x, 0f, a.z);
                float t = Mathf.Clamp01(Vector3.Dot(flatPosition - flatA, segment) / lengthSquared);
                Vector3 candidate = flatA + segment * t;
                float distanceSquared = (flatPosition - candidate).sqrMagnitude;
                if (distanceSquared >= bestDistanceSquared)
                    continue;

                bestDistanceSquared = distanceSquared;
                roadPoint = candidate;
                roadTangent = segment.normalized;
                roadWidthAtPoint = currentRoadWidth;
            }
        }

        private static Vector3 GetLongestLotEdge(List<Vector3> polygon)
        {
            Vector3 longestEdge = Vector3.zero;
            float longestLength = 0f;
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector3 edge = polygon[(i + 1) % polygon.Count] - polygon[i];
                edge.y = 0f;
                if (edge.sqrMagnitude > longestLength)
                {
                    longestLength = edge.sqrMagnitude;
                    longestEdge = edge.normalized;
                }
            }

            return longestEdge;
        }

        private static bool IsFootprintInsideLot(Vector3 center, Vector3 size, Quaternion rotation,
            List<Vector3> polygon, float edgeTolerance = 0f)
        {
            Vector3 right = rotation * Vector3.right * (size.x * 0.5f);
            Vector3 forward = rotation * Vector3.forward * (size.z * 0.5f);
            return IsPointInLot(center - right - forward, polygon, edgeTolerance) &&
                IsPointInLot(center - right + forward, polygon, edgeTolerance) &&
                IsPointInLot(center + right + forward, polygon, edgeTolerance) &&
                IsPointInLot(center + right - forward, polygon, edgeTolerance);
        }

        private static bool IsPointInLot(Vector3 point, List<Vector3> polygon, float edgeTolerance = 0f)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                Vector3 a = polygon[i];
                Vector3 b = polygon[j];
                bool crossesRay = (a.z > point.z) != (b.z > point.z) &&
                    point.x < (b.x - a.x) * (point.z - a.z) / (b.z - a.z) + a.x;
                if (crossesRay)
                    inside = !inside;
            }

            if (inside || edgeTolerance <= 0f)
                return inside;

            float toleranceSquared = edgeTolerance * edgeTolerance;
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector3 a = polygon[i];
                Vector3 b = polygon[(i + 1) % polygon.Count];
                Vector3 segment = b - a;
                segment.y = 0f;
                float lengthSquared = segment.sqrMagnitude;
                if (lengthSquared < 0.0001f)
                    continue;

                Vector3 pointOffset = new(point.x - a.x, 0f, point.z - a.z);
                float t = Mathf.Clamp01(Vector3.Dot(pointOffset, segment) / lengthSquared);
                Vector3 closest = a + segment * t;
                Vector3 delta = new(point.x - closest.x, 0f, point.z - closest.z);
                if (delta.sqrMagnitude <= toleranceSquared)
                    return true;
            }

            return false;
        }

        private void GenerateProceduralBuildingsAlongEdges(IEnumerable<Edge> edges, float currentRoadWidth, Roader roader,
            Transform parent, ref int placedCount)
        {
            foreach (Edge edge in edges)
            {
                if (placedCount >= maxProceduralBuildings || edge == null)
                    return;

                Vector3 nodeA = GetPosHeightOnTerrain(new(edge.NodeA.X * 10f, 0f, edge.NodeA.Y * 10f));
                Vector3 nodeB = GetPosHeightOnTerrain(new(edge.NodeB.X * 10f, 0f, edge.NodeB.Y * 10f));
                float roadLength = GetProceduralEdgeLength(edge, nodeA, nodeB);
                if (roadLength <= 0.0001f)
                    continue;

                int buildingCount = Mathf.Max(1, proceduralBuildingsPerRoad);
                float slotLength = roadLength / buildingCount;
                float buildingLength = Mathf.Max(1f, slotLength - proceduralBuildingEdgeGap);

                for (int buildingIndex = 0; buildingIndex < buildingCount && placedCount < maxProceduralBuildings; buildingIndex++)
                {
                    float normalizedDistance = (buildingIndex + 0.5f) / buildingCount;
                    SampleProceduralEdge(edge, normalizedDistance, nodeA, nodeB, out Vector3 roadPosition, out Vector3 forward);
                    Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

                    for (int sideIndex = -1; sideIndex <= 1 && placedCount < maxProceduralBuildings; sideIndex += 2)
                    {
                        float side = sideIndex;
                        Vector3 center = GetPosHeightOnTerrain(roadPosition + right * side *
                            (currentRoadWidth * 0.5f + proceduralBuildingDepth * 0.5f + proceduralBuildingDistanceFromRoad));
                        Vector3 halfForward = forward * (buildingLength * 0.5f);
                        Vector3 halfRight = right * (proceduralBuildingDepth * 0.5f);
                        List<Vector3> points = new()
                        {
                            center - halfForward - halfRight,
                            center - halfForward + halfRight,
                            center + halfForward + halfRight,
                            center + halfForward - halfRight
                        };

                        if (!roadsBounds.Contains(center))
                            continue;

                        float height = UnityEngine.Random.Range(proceduralBuildingMinHeight, Mathf.Max(proceduralBuildingMinHeight, proceduralBuildingMaxHeight));
                        Quaternion buildingRotation = Quaternion.LookRotation(forward, Vector3.up);
                        Vector3 buildingSize = new(proceduralBuildingDepth, height, buildingLength);
                        if (!IsSpaceFree(center, buildingSize, buildingRotation))
                            continue;

                        GameObject building = CreateProceduralPrism(points, height, parent);
                        if (building == null)
                            continue;

                        BuildingType buildingType = building.AddComponent<BuildingType>();
                        buildingType.isProceduralGeneratedBuilding = true;
                        buildingType.YRotationOffset = 0f;
                        buildingType.size = buildingSize;
                        buildingType.distanceFromRoad = proceduralBuildingDistanceFromRoad;
                        buildingType.Center = building.transform.InverseTransformPoint(BoundsUtils.CalculateBounds(building).center);
                        placedCount++;
                    }
                }
            }
        }

        public void GenerateGOs()
        {
            buildingPrefabDataCache.Clear();
            placementPhysicsDirty = true;
            placedBuildingFootprints.Clear();
            placedBuildingFootprintsByCell.Clear();
            CityBounds.size = mapSize;
            CityBounds.center = transform.position;

            roadsBounds = CityBounds;
            roadsBounds.center = transform.position;
            roadsBounds.size = mapSize * 1f;

            Roader roader = GetComponent<Roader>();

            GameObject[] BuildingsArray = Buildings;

            cityGenerator?.EnsureBlockSurfaceMeshes();

            // Ensure all buildings have a BuildingType component
            foreach (GameObject gameO in BuildingsArray.Concat(SpecialBuildings))
            {
                //ensure that gameO is the root
                if (gameO.transform.parent == null)
                {
                    if (gameO.GetComponent<BuildingType>() == null)
                    {
                        BuildingType buildingType = gameO.AddComponent<BuildingType>();
                        buildingType.YRotationOffset = 0;
                        buildingType.size = BoundsUtils.CalculateSize(gameO);
                        buildingType.distanceFromRoad = 12;
                        buildingType.Center = gameO.transform.InverseTransformPoint(BoundsUtils.CalculateBounds(gameO).center);
                    }
                }
                BuildingType configuredType = gameO.GetComponentInChildren<BuildingType>(true);
                if (configuredType != null)
                {
                    BuildingPrefabData data = GetBuildingPrefabData(gameO);
                    configuredType.Center = data.LocalCenter;
                    configuredType.size = data.LocalSize;
                    configuredType.sizeIsLocal = true;
                    if (configuredType.TryGetComponent(out BoxCollider box))
                    {
                        box.center = data.LocalCenter;
                        box.size = data.LocalSize;
                    }
                }
            }

            if (HasUsableLots())
            {
                GenerateBuildingsInLots();
            }

            float DGap = gap / 2;

            //major edges
            foreach (Edge curve in cityGenerator.roadGraph.MajorEdges)
            {
                roadWidth = roader.roadWidth * 2;

                Vector3 nodeA = GetPosHeightOnTerrain(new Vector3(curve.NodeA.X * 10f, 0, curve.NodeA.Y * 10f));
                Vector3 nodeB = GetPosHeightOnTerrain(new Vector3(curve.NodeB.X * 10f, 0, curve.NodeB.Y * 10f));

                Vector3 nodeALerped = Vector3.Lerp(nodeA, nodeB, 0.0f);
                Vector3 nodeBLerped = Vector3.Lerp(nodeA, nodeB, 1f);

                nodeA = nodeALerped;
                nodeB = nodeBLerped;

                float sGap = intervalToPlaceSpecialBuildings;

                if (SegmentIntersectsCityBounds(nodeA, nodeB))
                {
                    float CurveSpaceTotal = GetBuildingRoadCurveLength(curve, nodeA, nodeB);
                    float CurveSpace = CurveSpaceTotal;

                    Vector3 LerpPos = Vector3.zero;
                    float CurrentPosInCurve = 0f;

                    int maxAttempts = 500;

                    while (CurveSpace > 0f && maxAttempts > 0)
                    {
                        List<GameObject> fittingBuildings = Buildings.ToList();

                        if (sGap <= 0)
                        {
                            sGap = intervalToPlaceSpecialBuildings;
                            fittingBuildings = SpecialBuildings.ToList();
                        }

                        if (fittingBuildings.Count == 0)
                            break;
                        GameObject building = fittingBuildings[UnityEngine.Random.Range(0, fittingBuildings.Count)];

                        BuildingType BT = building.GetComponent<BuildingType>();

                        float BWidth = (BT.YRotationOffset % 180 == 90) ? BT.size.z : BT.size.x;
                        BT.BWidth = BWidth;

                        SampleBuildingRoadCurve(curve, CurrentPosInCurve, nodeA, nodeB, out LerpPos, out Vector3 forward);
                        Vector3 right = Vector3.Cross(Vector3.up, forward);

                        Vector3 offset = right * (BT.distanceFromRoad + roadWidth / 2 + BWidth / 2) + right;

                        Vector3 GoPosRight = GetPosHeightOnTerrain(LerpPos + offset);
                        Vector3 GoPosLeft = GetPosHeightOnTerrain(LerpPos - offset);

                        Quaternion prefabRotation = building.transform.rotation;

                        Quaternion rotationRight =
                            Quaternion.LookRotation(right, Vector3.up) *
                            Quaternion.Euler(0f, BT.YRotationOffset, 0f) *
                            prefabRotation;
                        Quaternion rotationLeft =
                            Quaternion.LookRotation(-right, Vector3.up) *
                            Quaternion.Euler(0f, BT.YRotationOffset, 0f) *
                            prefabRotation;
                        bool placedBuilding = false;

                        // Place on the right side
                        if (IsSpaceFree(GoPosRight, BT.size, rotationRight))
                        {
                            GameObject goRight = InstantiateBuildingAtCenter(building, GoPosRight, rotationRight);

                            placedBuilding = true;

                            if (BT.drivewayNodes.Count > 1)
                            {
                                roader.GenerateMeshOnTerrain(goRight.transform.position, goRight.transform, BT.drivewayNodes, false, "driveway", BT.drivewayMaterial, BT.widthForDriveway);
                            }

                            if (BT.walkwayNodes.Count > 1)
                            {
                                roader.GenerateMeshOnTerrain(goRight.transform.position, goRight.transform, BT.walkwayNodes, false, "walkway", BT.walkwayMaterial, BT.widthForWalkway);
                            }

                            if (BT.parkingLotNodes.Count > 1)
                            {
                                roader.GenerateMeshOnTerrain(goRight.transform.position, goRight.transform, BT.parkingLotNodes, false, "parkinglot", BT.parkingLotMaterial, BT.widthForParkinglot);
                            }
                        }

                        // Place on the left side
                        if (IsSpaceFree(GoPosLeft, BT.size, rotationLeft))
                        {
                            GameObject goLeft = InstantiateBuildingAtCenter(building, GoPosLeft, rotationLeft);

                            placedBuilding = true;

                            if (BT.drivewayNodes.Count > 1)
                            {
                                roader.GenerateMeshOnTerrain(goLeft.transform.position, goLeft.transform, BT.drivewayNodes, false, "driveway", BT.drivewayMaterial, BT.widthForDriveway);
                            }

                            if (BT.walkwayNodes.Count > 1)
                            {
                                roader.GenerateMeshOnTerrain(goLeft.transform.position, goLeft.transform, BT.walkwayNodes, false, "walkway", BT.walkwayMaterial, BT.widthForWalkway);
                            }

                            if (BT.parkingLotNodes.Count > 1)
                            {
                                roader.GenerateMeshOnTerrain(goLeft.transform.position, goLeft.transform, BT.parkingLotNodes, false, "parkinglot", BT.parkingLotMaterial, BT.widthForParkinglot);
                            }
                        }

                        if (placedBuilding)
                        {
                            float placementStep = BWidth + buildingSpacing;
                            CurrentPosInCurve += placementStep / CurveSpaceTotal;
                            CurveSpace -= placementStep;
                            sGap -= placementStep;
                            maxAttempts = 500;
                        }
                        else
                        {
                            float failedStep = Mathf.Max(1f, BWidth * 0.25f);
                            float advanceStep = failedStep / CurveSpaceTotal;
                            CurrentPosInCurve += advanceStep;
                            CurveSpace -= failedStep;
                            sGap -= failedStep;
                            maxAttempts--;
                        }
                    }

                }
            }

            //minor edges
            foreach (Edge curve in cityGenerator.roadGraph.MinorEdges)
            {
                float sGap = intervalToPlaceSpecialBuildings;
                roadWidth = roader.roadWidth;

                Vector3 nodeA = GetPosHeightOnTerrain(new Vector3(curve.NodeA.X * 10f, 0, curve.NodeA.Y * 10f));
                Vector3 nodeB = GetPosHeightOnTerrain(new Vector3(curve.NodeB.X * 10f, 0, curve.NodeB.Y * 10f));

                Vector3 nodeALerped = Vector3.Lerp(nodeA, nodeB, 0.0f);
                Vector3 nodeBLerped = Vector3.Lerp(nodeA, nodeB, 1f);

                nodeA = nodeALerped;
                nodeB = nodeBLerped;

                if (SegmentIntersectsCityBounds(nodeA, nodeB))
                {
                    float CurveSpaceTotal = GetBuildingRoadCurveLength(curve, nodeA, nodeB);
                    float CurveSpace = CurveSpaceTotal;

                    Vector3 LerpPos = Vector3.zero;
                    float CurrentPosInCurve = 0f;

                    int maxAttempts = 500;

                    while (CurveSpace > 0f && maxAttempts > 0)
                    {
                        List<GameObject> fittingBuildings = Buildings.ToList();

                        if (sGap <= 0)
                        {
                            sGap = intervalToPlaceSpecialBuildings;
                            fittingBuildings = SpecialBuildings.ToList();
                        }

                        if (fittingBuildings.Count == 0)
                            break;
                        GameObject building = fittingBuildings[UnityEngine.Random.Range(0, fittingBuildings.Count)];

                        BuildingType BT = building.GetComponent<BuildingType>();

                        float BWidth = (BT.YRotationOffset % 180 == 90) ? BT.size.z : BT.size.x;
                        BT.BWidth = BWidth;

                        SampleBuildingRoadCurve(curve, CurrentPosInCurve, nodeA, nodeB, out LerpPos, out Vector3 forward);
                        Vector3 right = Vector3.Cross(Vector3.up, forward);

                        Vector3 offset = right * (BT.distanceFromRoad + roadWidth / 2 + BWidth / 2) + right;

                        Vector3 GoPosRight = GetPosHeightOnTerrain(LerpPos + offset);
                        Vector3 GoPosLeft = GetPosHeightOnTerrain(LerpPos - offset);

                        Quaternion prefabRotation = building.transform.rotation;

                        Quaternion rotationRight =
                            Quaternion.LookRotation(right, Vector3.up) *
                            Quaternion.Euler(0f, BT.YRotationOffset, 0f) *
                            prefabRotation;
                        Quaternion rotationLeft =
                            Quaternion.LookRotation(-right, Vector3.up) *
                            Quaternion.Euler(0f, BT.YRotationOffset, 0f) *
                            prefabRotation;
                        bool placedBuilding = false;

                        // Place on the right side
                        if (IsSpaceFree(GoPosRight, BT.size, rotationRight))
                        {
                            GameObject goRight = InstantiateBuildingAtCenter(building, GoPosRight, rotationRight);

                            placedBuilding = true;

                            if (BT.drivewayNodes.Count > 1)
                            {
                                roader.GenerateMeshOnTerrain(goRight.transform.position, goRight.transform, BT.drivewayNodes, false, "driveway", BT.drivewayMaterial, BT.widthForDriveway);
                            }

                            if (BT.walkwayNodes.Count > 1)
                            {
                                roader.GenerateMeshOnTerrain(goRight.transform.position, goRight.transform, BT.walkwayNodes, false, "walkway", BT.walkwayMaterial, BT.widthForWalkway);
                            }

                            if (BT.parkingLotNodes.Count > 1)
                            {
                                roader.GenerateMeshOnTerrain(goRight.transform.position, goRight.transform, BT.parkingLotNodes, false, "parkinglot", BT.parkingLotMaterial, BT.widthForParkinglot);
                            }
                        }

                        // Place on the left side
                        if (IsSpaceFree(GoPosLeft, BT.size, rotationLeft))
                        {
                            GameObject goLeft = InstantiateBuildingAtCenter(building, GoPosLeft, rotationLeft);

                            placedBuilding = true;

                            if (BT.drivewayNodes.Count > 1)
                            {
                                roader.GenerateMeshOnTerrain(goLeft.transform.position, goLeft.transform, BT.drivewayNodes, false, "driveway", BT.drivewayMaterial, BT.widthForDriveway);
                            }

                            if (BT.walkwayNodes.Count > 1)
                            {
                                roader.GenerateMeshOnTerrain(goLeft.transform.position, goLeft.transform, BT.walkwayNodes, false, "walkway", BT.walkwayMaterial, BT.widthForWalkway);
                            }

                            if (BT.parkingLotNodes.Count > 1)
                            {
                                roader.GenerateMeshOnTerrain(goLeft.transform.position, goLeft.transform, BT.parkingLotNodes, false, "parkinglot", BT.parkingLotMaterial, BT.widthForParkinglot);
                            }
                        }

                        if (placedBuilding)
                        {
                            float placementStep = BWidth + buildingSpacing;
                            CurrentPosInCurve += placementStep / CurveSpaceTotal;
                            CurveSpace -= placementStep;
                            sGap -= placementStep;
                            maxAttempts = 500;
                        }
                        else
                        {
                            float failedStep = Mathf.Max(1f, BWidth * 0.25f);
                            float advanceStep = failedStep / CurveSpaceTotal;
                            CurrentPosInCurve += advanceStep;
                            CurveSpace -= failedStep;
                            sGap -= failedStep;
                            maxAttempts--;
                        }
                    }

                }
            }

            FillTwoWayNodeBuildingGaps(roader, BuildingsArray);

            ChangeToSelectedLayer();
            GetNewHeightForBuilding();

            //check colliders
            //CheckColliders();
        }

        private void FillTwoWayNodeBuildingGaps(Roader roader, GameObject[] buildingPrefabs)
        {
            if (buildingPrefabs == null || buildingPrefabs.Length == 0)
                return;

            GameObject prefab = buildingPrefabs
                .Where(candidate => candidate != null && candidate.GetComponent<BuildingType>() != null)
                .OrderBy(candidate =>
                {
                    BuildingType type = candidate.GetComponent<BuildingType>();
                    return Mathf.Min(type.size.x, type.size.z);
                })
                .FirstOrDefault();
            if (prefab == null)
                return;

            BuildingType buildingType = prefab.GetComponent<BuildingType>();
            foreach (Node node in cityGenerator.roadGraph.MajorNodes.Concat(cityGenerator.roadGraph.MinorNodes).Distinct())
            {
                if (node?.Edges == null || node.Edges.Count != 2)
                    continue;

                Node firstNeighbor = node.Edges[0].NodeA == node ? node.Edges[0].NodeB : node.Edges[0].NodeA;
                Node secondNeighbor = node.Edges[1].NodeA == node ? node.Edges[1].NodeB : node.Edges[1].NodeA;
                if (firstNeighbor == null || secondNeighbor == null)
                    continue;

                Vector3 nodePosition = GetPosHeightOnTerrain(new(node.X * 10f, 0f, node.Y * 10f));
                Vector3 forward = GetPosHeightOnTerrain(new(secondNeighbor.X * 10f, 0f, secondNeighbor.Y * 10f)) -
                    GetPosHeightOnTerrain(new(firstNeighbor.X * 10f, 0f, firstNeighbor.Y * 10f));
                forward.y = 0f;
                if (forward.sqrMagnitude < 0.0001f)
                    continue;

                forward.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                float buildingWidth = (buildingType.YRotationOffset % 180 == 90) ? buildingType.size.z : buildingType.size.x;
                float roadWidthAtNode = node.Edges.Max(edge => edge.width > 0f ? edge.width : roader.roadWidth);
                Vector3 offset = right * (buildingType.distanceFromRoad + roadWidthAtNode * 0.5f + buildingWidth * 0.5f) + right;
                Quaternion prefabRotation = prefab.transform.rotation;
                float coverageStep = buildingWidth * 0.8f;

                foreach (float alongRoad in new[] { -coverageStep, 0f, coverageStep })
                {
                    Vector3 placementCenter = nodePosition + forward * alongRoad;
                    TryPlaceNodeGapBuilding(prefab, buildingType, GetPosHeightOnTerrain(placementCenter + offset),
                        Quaternion.LookRotation(right, Vector3.up) * Quaternion.Euler(0f, buildingType.YRotationOffset, 0f) * prefabRotation);
                    TryPlaceNodeGapBuilding(prefab, buildingType, GetPosHeightOnTerrain(placementCenter - offset),
                        Quaternion.LookRotation(-right, Vector3.up) * Quaternion.Euler(0f, buildingType.YRotationOffset, 0f) * prefabRotation);
                }
            }
        }

        private void TryPlaceNodeGapBuilding(GameObject prefab, BuildingType buildingType, Vector3 position, Quaternion rotation)
        {
            if (!IsSpaceFree(position, buildingType.size, rotation))
                return;

            InstantiateBuildingAtCenter(prefab, position, rotation);
        }

        private Vector3 GetSideObjectOffset(Vector3 right, BuildingType type, float currentRoadWidth, Roader roader)
        {
            float lateralSize = (type.YRotationOffset % 180 == 90) ? type.size.x : type.size.z;
            float sidewalkInner = currentRoadWidth * 0.5f + roader.sidewalkDistanceFromRoad;
            float minCenter = sidewalkInner + lateralSize * 0.5f + 0.1f;
            float maxCenter = sidewalkInner + roader.sideWalkWidth - lateralSize * 0.5f - 0.1f;
            float sidewalkPosition = Mathf.Clamp(sidewalkInner + type.distanceFromRoad, minCenter, Mathf.Max(minCenter, maxCenter));
            return right * sidewalkPosition;
        }

        private GameObject GetDifferentSideObject(List<GameObject> choices, GameObject opposite)
        {
            if (choices.Count <= 1)
                return choices[0];

            int start = UnityEngine.Random.Range(0, choices.Count);
            for (int i = 0; i < choices.Count; i++)
            {
                GameObject choice = choices[(start + i) % choices.Count];
                if (choice != opposite)
                    return choice;
            }
            return choices[start];
        }

        private Quaternion GetSideObjectRotation(Vector3 facing, BuildingType type, GameObject prefab)
        {
            float randomYaw = randomizeSideObjectRotation
                ? UnityEngine.Random.Range(-sideObjectRandomYawRange, sideObjectRandomYawRange)
                : 0f;
            return Quaternion.LookRotation(facing, Vector3.up) *
                Quaternion.Euler(0f, type.YRotationOffset + randomYaw, 0f) * prefab.transform.rotation;
        }

        private float GetSideObjectPathEndTrim(float currentRoadWidth, Roader roader)
        {
            float trim = currentRoadWidth * 1.25f + sideObjectEndTrimPadding;
            if (roader.SideWalks)
                trim += roader.sidewalkDistanceFromRoad + roader.sideWalkWidth * 3f;
            return trim;
        }

        private bool IsSharpCornerEdge(Edge edge)
        {
            UrbanCurve roadCurve = TryAddCurveForEdge(edge);
            if (roadCurve == null || roadCurve.GetTotalLength() < 0.001f)
                return false;

            if (!roadCurve.SampleByDistance(roadCurve.GetTotalLength() * 0.1f, out _, out Vector3 startTangent) ||
                !roadCurve.SampleByDistance(roadCurve.GetTotalLength() * 0.9f, out _, out Vector3 endTangent))
                return false;

            startTangent.y = 0f;
            endTangent.y = 0f;
            return startTangent.sqrMagnitude > 0.0001f && endTangent.sqrMagnitude > 0.0001f &&
                Vector3.Dot(startTangent.normalized, endTangent.normalized) < 0.9f;
        }

        public void PlaceSideObjects()
        {
            CityBounds.size = mapSize;
            CityBounds.center = transform.position;

            roadsBounds = CityBounds;
            roadsBounds.center = transform.position;
            roadsBounds.size = mapSize * 1f;

            Roader roader = GetComponent<Roader>();

            GameObject[] BuildingsArray = SideObjects;

            // Ensure all buildings have a BuildingType component
            foreach (GameObject gameO in BuildingsArray.Concat(SpecialSideObjects))
            {
                //ensure that gameO is the root
                if (gameO.transform.parent == null)
                {
                    if (gameO.GetComponent<BuildingType>() == null)
                    {
                        BuildingType buildingType = gameO.AddComponent<BuildingType>();
                        buildingType.YRotationOffset = 0;
                        buildingType.size = BoundsUtils.CalculateSize(gameO);
                        buildingType.distanceFromRoad = 3;
                        buildingType.Center = gameO.transform.InverseTransformPoint(BoundsUtils.CalculateBounds(gameO).center);
                    }
                }
            }

            foreach (GameObject gameO in BuildingsArray.Concat(SpecialSideObjects))
            {
                BuildingType buildingType = gameO != null ? gameO.GetComponent<BuildingType>() : null;
                if (buildingType != null)
                {
                    buildingType.isRoadsideObject = true;
                    buildingType.isSign = false;
                    buildingType.isSideObject = true;
                    buildingType.roadsideObjectKind = 2;
                }
            }

            float DGap = sideobjectGap / 2;
            float placementSpacing = Mathf.Max(2f, sideobjectGap * 0.5f);

            //major edges
            foreach (Edge curve in cityGenerator.roadGraph.MajorEdges)
            {
                roadWidth = roader.majorRoadWidth;

                Vector3 nodeA = GetPosHeightOnTerrain(new(curve.NodeA.X * 10f, 0, curve.NodeA.Y * 10f));
                Vector3 nodeB = GetPosHeightOnTerrain(new(curve.NodeB.X * 10f, 0, curve.NodeB.Y * 10f));

                float sGap = intervalForSpecialSideObjects;

                if (curve != null)
                {
                    float CurveSpaceTotal = GetBuildingRoadCurveLength(curve, nodeA, nodeB);
                    float endTrim = GetSideObjectPathEndTrim(roadWidth, roader);
                    float CurveSpace = Mathf.Max(0f, CurveSpaceTotal - endTrim * 2f);

                    Vector3 LerpPos = Vector3.zero;
                    float CurrentPosInCurve = CurveSpaceTotal > 0.001f ? endTrim / CurveSpaceTotal : 0f;

                    int maxAttempts = 500;

                    while (CurveSpace > 0f && maxAttempts > 0)
                    {
                        List<GameObject> fittingBuildings = SideObjects.Where(prefab => prefab != null).ToList();

                        if (sGap <= 0 && SpecialSideObjects != null && SpecialSideObjects.Any(prefab => prefab != null))
                        {
                            sGap = intervalForSpecialSideObjects;
                            fittingBuildings = SpecialSideObjects.Where(prefab => prefab != null).ToList();
                        }

                        if (fittingBuildings.Count == 0)
                            break;

                        GameObject rightBuilding = fittingBuildings[UnityEngine.Random.Range(0, fittingBuildings.Count)];
                        GameObject leftBuilding = GetDifferentSideObject(fittingBuildings, rightBuilding);
                        BuildingType rightType = rightBuilding.GetComponent<BuildingType>();
                        BuildingType leftType = leftBuilding.GetComponent<BuildingType>();

                        SampleBuildingRoadCurve(curve, CurrentPosInCurve, nodeA, nodeB, out LerpPos, out Vector3 forward);
                        Vector3 right = Vector3.Cross(Vector3.up, forward);

                        Vector3 GoPosRight = GetPosHeightOnTerrain(
                            LerpPos + GetSideObjectOffset(right, rightType, roadWidth, roader));
                        Vector3 GoPosLeft = GetPosHeightOnTerrain(
                            LerpPos - GetSideObjectOffset(right, leftType, roadWidth, roader));
                        Quaternion rotationRight = GetSideObjectRotation(right, rightType, rightBuilding);
                        Quaternion rotationLeft = GetSideObjectRotation(-right, leftType, leftBuilding);

                        bool placedBuilding = false;

                        // Place on the right side
                        if (IsSpaceFreeSides(GoPosRight, rightType.size, rotationRight, 0.1f))
                        {
                            GameObject goRight = InstantiateBuildingAtCenter(rightBuilding, GoPosRight, rotationRight);

                            _buildingFlattenPositions.Add(goRight.transform.position);
                            _buildingFlattenSizes.Add(rightType.size);

                            placedBuilding = true;
                        }

                        // Place on the left side
                        if (IsSpaceFreeSides(GoPosLeft, leftType.size, rotationLeft, 0.1f))
                        {
                            GameObject goLeft = InstantiateBuildingAtCenter(leftBuilding, GoPosLeft, rotationLeft);

                            _buildingFlattenPositions.Add(goLeft.transform.position);
                            _buildingFlattenSizes.Add(leftType.size);

                            placedBuilding = true;
                        }

                        if (placedBuilding)
                        {
                            CurrentPosInCurve += placementSpacing / CurveSpaceTotal;
                            CurveSpace -= placementSpacing;
                            sGap -= placementSpacing;
                            maxAttempts = 500;
                        }
                        else
                        {
                            float advanceStep = placementSpacing / CurveSpaceTotal;
                            CurrentPosInCurve += advanceStep;
                            CurveSpace -= placementSpacing;
                            sGap -= placementSpacing;
                            maxAttempts--;
                        }
                    }
                }
            }

            //minor edges
            foreach (Edge curve in cityGenerator.roadGraph.MinorEdges)
            {
                float sGap = intervalForSpecialSideObjects;
                roadWidth = roader.minorRoadWidth;

                Vector3 nodeA = GetPosHeightOnTerrain(new(curve.NodeA.X * 10f, 0, curve.NodeA.Y * 10f));
                Vector3 nodeB = GetPosHeightOnTerrain(new(curve.NodeB.X * 10f, 0, curve.NodeB.Y * 10f));

                if (curve != null)
                {
                    float CurveSpaceTotal = GetBuildingRoadCurveLength(curve, nodeA, nodeB);
                    float endTrim = GetSideObjectPathEndTrim(roadWidth, roader);
                    float CurveSpace = Mathf.Max(0f, CurveSpaceTotal - endTrim * 2f);

                    Vector3 LerpPos = Vector3.zero;
                    float CurrentPosInCurve = CurveSpaceTotal > 0.001f ? endTrim / CurveSpaceTotal : 0f;

                    int maxAttempts = 500;

                    while (CurveSpace > 0f && maxAttempts > 0)
                    {
                        List<GameObject> fittingBuildings = SideObjects.Where(prefab => prefab != null).ToList();

                        if (sGap <= 0 && SpecialSideObjects != null && SpecialSideObjects.Any(prefab => prefab != null))
                        {
                            sGap = intervalForSpecialSideObjects;
                            fittingBuildings = SpecialSideObjects.Where(prefab => prefab != null).ToList();
                        }

                        if (fittingBuildings.Count == 0)
                            break;

                        GameObject rightBuilding = fittingBuildings[UnityEngine.Random.Range(0, fittingBuildings.Count)];
                        GameObject leftBuilding = GetDifferentSideObject(fittingBuildings, rightBuilding);
                        BuildingType rightType = rightBuilding.GetComponent<BuildingType>();
                        BuildingType leftType = leftBuilding.GetComponent<BuildingType>();

                        SampleBuildingRoadCurve(curve, CurrentPosInCurve, nodeA, nodeB, out LerpPos, out Vector3 forward);
                        Vector3 right = Vector3.Cross(Vector3.up, forward);

                        Vector3 GoPosRight = GetPosHeightOnTerrain(
                            LerpPos + GetSideObjectOffset(right, rightType, roadWidth, roader));
                        Vector3 GoPosLeft = GetPosHeightOnTerrain(
                            LerpPos - GetSideObjectOffset(right, leftType, roadWidth, roader));
                        Quaternion rotationRight = GetSideObjectRotation(right, rightType, rightBuilding);
                        Quaternion rotationLeft = GetSideObjectRotation(-right, leftType, leftBuilding);

                        bool placedBuilding = false;

                        // Place on the right side
                        if (IsSpaceFreeSides(GoPosRight, rightType.size, rotationRight, 0.1f))
                        {
                            GameObject goRight = InstantiateBuildingAtCenter(rightBuilding, GoPosRight, rotationRight);

                            _buildingFlattenPositions.Add(goRight.transform.position);
                            _buildingFlattenSizes.Add(rightType.size);

                            placedBuilding = true;
                        }

                        // Place on the left side
                        if (IsSpaceFreeSides(GoPosLeft, leftType.size, rotationLeft, 0.1f))
                        {
                            GameObject goLeft = InstantiateBuildingAtCenter(leftBuilding, GoPosLeft, rotationLeft);

                            _buildingFlattenPositions.Add(goLeft.transform.position);
                            _buildingFlattenSizes.Add(leftType.size);

                            placedBuilding = true;
                        }

                        if (placedBuilding)
                        {
                            CurrentPosInCurve += placementSpacing / CurveSpaceTotal;
                            CurveSpace -= placementSpacing;
                            sGap -= placementSpacing;
                            maxAttempts = 500;
                        }
                        else
                        {
                            float advanceStep = placementSpacing / CurveSpaceTotal;
                            CurrentPosInCurve += advanceStep;
                            CurveSpace -= placementSpacing;
                            sGap -= placementSpacing;
                            maxAttempts--;
                        }
                    }
                }
            }

            ParentRoadsideObjects(2, "UA SideObjects");
            ConformRoadsideObjectsToSidewalks(SideObjects.Concat(SpecialSideObjects));

            //check colliders
            //CheckColliders();
        }

        public void PlaceSigns()
        {
            CityBounds.size = mapSize;
            CityBounds.center = transform.position;

            roadsBounds = CityBounds;
            roadsBounds.center = transform.position;
            roadsBounds.size = mapSize * 1f;

            Roader roader = GetComponent<Roader>();

            GameObject[] BuildingsArray = Signs;

            // Ensure all signs have a BuildingType component
            foreach (GameObject gameO in BuildingsArray.Concat(SpecialBuildings))
            {
                //ensure that gameO is the root
                if (gameO.transform.parent == null)
                {
                    if (gameO.GetComponent<BuildingType>() == null)
                    {
                        BuildingType buildingType = gameO.AddComponent<BuildingType>();
                        buildingType.YRotationOffset = 0;
                        buildingType.size = BoundsUtils.CalculateSize(gameO);
                        buildingType.distanceFromRoad = 0;
                        buildingType.Center = gameO.transform.InverseTransformPoint(BoundsUtils.CalculateBounds(gameO).center);
                    }
                }
            }

            foreach (GameObject gameO in BuildingsArray)
            {
                BuildingType buildingType = gameO != null ? gameO.GetComponent<BuildingType>() : null;
                if (buildingType != null)
                {
                    buildingType.isRoadsideObject = true;
                    buildingType.isSign = true;
                    buildingType.isSideObject = false;
                    buildingType.roadsideObjectKind = 1;
                }
            }

            float DGap = gap / 2;

            //major edges
            foreach (Edge curve in cityGenerator.roadGraph.MajorEdges)
            {
                roadWidth = roader.roadWidth * 2;

                Vector3 nodeA = GetPosHeightOnTerrain(new(curve.NodeA.X * 10f, 0, curve.NodeA.Y * 10f));
                Vector3 nodeB = GetPosHeightOnTerrain(new(curve.NodeB.X * 10f, 0, curve.NodeB.Y * 10f));

                Vector3 nodeALerped = Vector3.Lerp(nodeA, nodeB, 0.0f);
                Vector3 nodeBLerped = Vector3.Lerp(nodeA, nodeB, 1f);

                nodeA = nodeALerped;
                nodeB = nodeBLerped;

                if (roadsBounds.Contains(nodeA))
                {
                    float CurveSpaceTotal = Vector3.Distance(nodeA, nodeB);
                    float CurveSpace = CurveSpaceTotal;

                    Vector3 LerpPos = Vector3.zero;
                    float CurrentPosInCurve = 0f;

                    float smallestBuildingWidth = BuildingsArray.Min(building =>
                    {
                        BuildingType bt = building.GetComponent<BuildingType>();
                        return (bt.YRotationOffset % 180 == 90) ? bt.size.z : bt.size.x;
                    });

                    int maxAttempts = 500;

                    List<GameObject> fittingBuildings = Signs.ToList();

                    GameObject building = fittingBuildings[UnityEngine.Random.Range(0, fittingBuildings.Count - 1)];
                    building = fittingBuildings[UnityEngine.Random.Range(0, fittingBuildings.Count - 1)];

                    BuildingType BT = building.GetComponent<BuildingType>();

                    float BWidth = (BT.YRotationOffset % 180 == 90) ? BT.size.z : BT.size.x;
                    BT.BWidth = BWidth;

                    SampleBuildingRoadCurve(curve, 0.5f, nodeA, nodeB, out LerpPos, out Vector3 forward);
                    Vector3 right = Vector3.Cross(Vector3.up, forward);

                    float actualRoadWidth = curve.width > 0f ? curve.width : roader.roadWidth;
                    Vector3 offset = right * (actualRoadWidth * 0.5f + roader.sidewalkDistanceFromRoad +
                        roader.sideWalkWidth * 0.5f + BT.distanceFromRoad);

                    Vector3 GoPosRight = GetPosHeightOnTerrain(LerpPos + offset);
                    Vector3 GoPosLeft = GetPosHeightOnTerrain(LerpPos - offset);

                    Quaternion prefabRotation = building.transform.rotation;

                    Quaternion rotationRight =
                        Quaternion.LookRotation(right, Vector3.up) *
                        Quaternion.Euler(0f, BT.YRotationOffset, 0f) *
                        prefabRotation;

                    Quaternion rotationLeft =
                        Quaternion.LookRotation(-right, Vector3.up) *
                        Quaternion.Euler(0f, BT.YRotationOffset, 0f) *
                        prefabRotation;

                    bool placedBuilding = false;

                    // Place on the right side
                    if (IsSpaceFree(GoPosRight, BT.size, rotationRight))
                    {
                        GameObject goRight = InstantiateBuildingAtCenter(building, GoPosRight, rotationRight);

                        placedBuilding = true;
                    }

                    // Place on the left side
                    if (IsSpaceFree(GoPosLeft, BT.size, rotationLeft))
                    {
                        GameObject goLeft = InstantiateBuildingAtCenter(building, GoPosLeft, rotationLeft);

                        placedBuilding = true;
                    }

                    if (placedBuilding)
                    {
                        CurrentPosInCurve += gap / CurveSpaceTotal;
                        CurveSpace -= gap;
                        maxAttempts = 500;
                    }
                    else
                    {
                        float advanceStep = gap / CurveSpaceTotal;
                        CurrentPosInCurve += advanceStep;
                        CurveSpace -= gap;
                        maxAttempts--;
                    }
                }
            }

            //minor edges
            foreach (Edge curve in cityGenerator.roadGraph.MinorEdges)
            {
                roadWidth = roader.roadWidth;

                Vector3 nodeA = GetPosHeightOnTerrain(new(curve.NodeA.X * 10f, 0, curve.NodeA.Y * 10f));
                Vector3 nodeB = GetPosHeightOnTerrain(new(curve.NodeB.X * 10f, 0, curve.NodeB.Y * 10f));

                Vector3 nodeALerped = Vector3.Lerp(nodeA, nodeB, 0.0f);
                Vector3 nodeBLerped = Vector3.Lerp(nodeA, nodeB, 1f);

                nodeA = nodeALerped;
                nodeB = nodeBLerped;

                if (roadsBounds.Contains(nodeA))
                {
                    float CurveSpaceTotal = Vector3.Distance(nodeA, nodeB);
                    float CurveSpace = CurveSpaceTotal;

                    Vector3 LerpPos = Vector3.zero;
                    float CurrentPosInCurve = 0f;

                    float smallestBuildingWidth = BuildingsArray.Min(building =>
                    {
                        BuildingType bt = building.GetComponent<BuildingType>();
                        return (bt.YRotationOffset % 180 == 90) ? bt.size.z : bt.size.x;
                    });

                    int maxAttempts = 500;

                    List<GameObject> fittingBuildings = Signs.ToList();

                    GameObject building = fittingBuildings[UnityEngine.Random.Range(0, fittingBuildings.Count - 1)];
                    building = fittingBuildings[UnityEngine.Random.Range(0, fittingBuildings.Count - 1)];

                    BuildingType BT = building.GetComponent<BuildingType>();

                    float BWidth = (BT.YRotationOffset % 180 == 90) ? BT.size.z : BT.size.x;
                    BT.BWidth = BWidth;

                    SampleBuildingRoadCurve(curve, 0.5f, nodeA, nodeB, out LerpPos, out Vector3 forward);
                    Vector3 right = Vector3.Cross(Vector3.up, forward);

                    float actualRoadWidth = curve.width > 0f ? curve.width : roader.roadWidth;
                    Vector3 offset = right * (actualRoadWidth * 0.5f + roader.sidewalkDistanceFromRoad +
                        roader.sideWalkWidth * 0.5f + BT.distanceFromRoad);

                    Vector3 GoPosRight = GetPosHeightOnTerrain(LerpPos + offset);
                    Vector3 GoPosLeft = GetPosHeightOnTerrain(LerpPos - offset);

                    Quaternion prefabRotation = building.transform.rotation;

                    Quaternion rotationRight =
                        Quaternion.LookRotation(right, Vector3.up) *
                        Quaternion.Euler(0f, BT.YRotationOffset, 0f) *
                        prefabRotation;

                    Quaternion rotationLeft =
                        Quaternion.LookRotation(-right, Vector3.up) *
                        Quaternion.Euler(0f, BT.YRotationOffset, 0f) *
                        prefabRotation;

                    bool placedBuilding = false;

                    // Place on the right side
                    if (IsSpaceFree(GoPosRight, BT.size, rotationRight))
                    {
                        GameObject goRight = InstantiateBuildingAtCenter(building, GoPosRight, rotationRight);

                        placedBuilding = true;
                    }

                    // Place on the left side
                    if (IsSpaceFree(GoPosLeft, BT.size, rotationLeft))
                    {
                        GameObject goLeft = InstantiateBuildingAtCenter(building, GoPosLeft, rotationLeft);

                        placedBuilding = true;
                    }

                    if (placedBuilding)
                    {
                        CurrentPosInCurve += gap / CurveSpaceTotal;
                        CurveSpace -= gap;
                        maxAttempts = 500;
                    }
                    else
                    {
                        float advanceStep = gap / CurveSpaceTotal;
                        CurrentPosInCurve += advanceStep;
                        CurveSpace -= gap;
                        maxAttempts--;
                    }
                }
            }

            //GetNewHeightForBuilding();
            ParentRoadsideObjects(1, "UA Signs");
           

            //check colliders
            //CheckColliders();
        }

        private void ParentRoadsideObjects(int kind, string parentName)
        {
            GameObject parentObject = GameObject.Find(parentName);
            if (parentObject == null)
                parentObject = new GameObject(parentName);

            foreach (BuildingType roadsideObject in UnityEngine.Object.FindObjectsByType<BuildingType>(FindObjectsSortMode.None))
            {
                if (roadsideObject.isRoadsideObject && roadsideObject.roadsideObjectKind == kind)
                {
                    roadsideObject.transform.SetParent(parentObject.transform, true);
                    if (!roadsideObject.roadsideHeightOffsetApplied)
                    {
                        Roader roader = GetComponent<Roader>();
                        float heightOffset = roadsideObject.BuildingHeightOffset;
                        if (Terrain.activeTerrain == null && roader != null)
                            heightOffset += roader.sideWalkHeight;
                        roadsideObject.transform.position += Vector3.up * heightOffset;
                        roadsideObject.roadsideHeightOffsetApplied = true;
                    }

                    AlignRoadsideObjectToSidewalk(roadsideObject);
                }
            }
        }

        public void RefreshRoadsideObjectsAfterRoadUpdate()
        {
            Transform signsParent = GameObject.Find("UA Signs")?.transform;
            Transform sideObjectsParent = GameObject.Find("UA SideObjects")?.transform;
            bool refreshSigns = signsParent != null && signsParent.childCount > 0;
            bool refreshSideObjects = sideObjectsParent != null && sideObjectsParent.childCount > 0;

            if (refreshSigns)
                ClearRoadsideObjects(signsParent);
            if (refreshSideObjects)
                ClearRoadsideObjects(sideObjectsParent);

            if (refreshSigns)
                PlaceSigns();
            if (refreshSideObjects)
                PlaceSideObjects();
        }

        private void ClearRoadsideObjects(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
                DestroyGeneratedObject(parent.GetChild(i).gameObject);
        }

        private void ConformRoadsideObjectsToSidewalks(IEnumerable<GameObject> prefabs)
        {
            Roader roader = GetComponent<Roader>();
            if (roader == null) return;

            HashSet<string> prefabNames = new(prefabs.Where(prefab => prefab != null).Select(prefab => prefab.name));
            if (prefabNames.Count == 0) return;

            foreach (BuildingType roadsideObject in UnityEngine.Object.FindObjectsByType<BuildingType>(FindObjectsSortMode.None))
            {
                string instanceName = roadsideObject.gameObject.name;
                if (!prefabNames.Any(prefabName => instanceName == prefabName + "(Clone)" || instanceName.StartsWith(prefabName + "(Clone)")))
                    continue;

                AlignRoadsideObjectToSidewalk(roadsideObject);
            }
        }

        private void AlignRoadsideObjectToSidewalk(BuildingType roadsideObject)
        {
            if (roadsideObject == null)
                return;

            Roader roadGenerator = GetComponent<Roader>();
            if (roadGenerator == null)
                return;

            SyncPlacementPhysics();
            float sidewalkSurface = float.MinValue;
            Vector3 rayOrigin = roadsideObject.transform.position + Vector3.up * 1000f;
            int hitCount = Physics.RaycastNonAlloc(rayOrigin, Vector3.down, _raycastHits, 2000f);
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = _raycastHits[i];
                if (hit.collider != null && IsSidewalkCollider(hit.collider) && hit.point.y > sidewalkSurface)
                    sidewalkSurface = hit.point.y;
            }

            if (sidewalkSurface == float.MinValue)
            {
                Terrain terrain = UrbanTerrainUtility.GetTerrainByPos(roadsideObject.transform.position);
                if (terrain != null)
                    sidewalkSurface = terrain.SampleHeight(roadsideObject.transform.position) + terrain.transform.position.y +
                        roadGenerator.terrainClearance + roadGenerator.sideWalkHeight;
                else
                    sidewalkSurface = roadGenerator.sideWalkHeight;
            }

            Bounds bounds = BoundsUtils.CalculateBounds(roadsideObject.gameObject);
            roadsideObject.transform.position += Vector3.up *
                (sidewalkSurface + roadsideObject.BuildingHeightOffset - bounds.min.y);
        }

        private void GenerateBuildingsAlongContinuePaths(Roader roader, GameObject[] buildingPrefabs)
        {
            if (roader == null || buildingPrefabs == null || buildingPrefabs.Length == 0)
                return;

            foreach ((List<Vector3> centerline, float pathRoadWidth) in continueBuildingPaths)
            {
                if (centerline == null || centerline.Count < 2)
                    continue;

                float pathLength = 0f;
                for (int i = 1; i < centerline.Count; i++)
                    pathLength += Vector3.Distance(centerline[i - 1], centerline[i]);
                if (pathLength < 0.1f)
                    continue;

                float distance = 0f;
                int attempts = 100;
                while (distance < pathLength && attempts-- > 0)
                {
                    GameObject prefab = buildingPrefabs[UnityEngine.Random.Range(0, buildingPrefabs.Length)];
                    BuildingType buildingType = prefab != null ? prefab.GetComponent<BuildingType>() : null;
                    if (buildingType == null)
                        continue;

                    float buildingWidth = buildingType.YRotationOffset % 180 == 90 ? buildingType.size.z : buildingType.size.x;
                    buildingWidth = Mathf.Max(1f, buildingWidth);
                    float sampleDistance = Mathf.Min(distance + buildingWidth * 0.5f, pathLength);
                    if (!SamplePolylineByNormalizedDistance(centerline, sampleDistance / pathLength, out Vector3 roadPosition, out Vector3 forward))
                        break;

                    Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
                    float offsetDistance = buildingType.distanceFromRoad + pathRoadWidth * 0.5f +
                        roader.sidewalkDistanceFromRoad + roader.sideWalkWidth + buildingWidth * 0.5f;
                    Vector3 offset = right * offsetDistance;
                    Quaternion prefabRotation = prefab.transform.rotation;
                    Quaternion rightRotation = Quaternion.LookRotation(right, Vector3.up) *
                        Quaternion.Euler(0f, buildingType.YRotationOffset, 0f) * prefabRotation;
                    Quaternion leftRotation = Quaternion.LookRotation(-right, Vector3.up) *
                        Quaternion.Euler(0f, buildingType.YRotationOffset, 0f) * prefabRotation;

                    TryPlaceContinueBuilding(prefab, buildingType, GetPosHeightOnTerrain(roadPosition + offset), rightRotation);
                    TryPlaceContinueBuilding(prefab, buildingType, GetPosHeightOnTerrain(roadPosition - offset), leftRotation);

                    distance += buildingWidth + Mathf.Max(0f, gap);
                }
            }
        }

        private void GenerateRoadsideObjectsAlongContinuePaths(Roader roader, GameObject[] prefabs, float spacing, bool carveTerrain)
        {
            if (roader == null || prefabs == null || prefabs.Length == 0)
                return;

            spacing = Mathf.Max(1f, spacing);
            foreach ((List<Vector3> centerline, float pathRoadWidth) in continueBuildingPaths)
            {
                if (centerline == null || centerline.Count < 2)
                    continue;

                float pathLength = 0f;
                for (int i = 1; i < centerline.Count; i++)
                    pathLength += Vector3.Distance(centerline[i - 1], centerline[i]);

                int sampleCount = Mathf.Max(1, Mathf.CeilToInt(pathLength / spacing));
                for (int sampleIndex = 0; sampleIndex < sampleCount; sampleIndex++)
                {
                    float distance = pathLength * (sampleIndex + 0.5f) / sampleCount;
                    GameObject prefab = prefabs[UnityEngine.Random.Range(0, prefabs.Length)];
                    BuildingType objectType = prefab != null ? prefab.GetComponent<BuildingType>() : null;
                    if (objectType == null || !SamplePolylineByNormalizedDistance(centerline, distance / pathLength, out Vector3 roadPosition, out Vector3 forward))
                        continue;

                    float objectWidth = objectType.YRotationOffset % 180 == 90 ? objectType.size.z : objectType.size.x;
                    Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
                    Vector3 offset = right * (objectType.distanceFromRoad + pathRoadWidth * 0.5f +
                        roader.sidewalkDistanceFromRoad + roader.sideWalkWidth + objectWidth * 0.5f + 1f);
                    Quaternion prefabRotation = prefab.transform.rotation;
                    Quaternion rightRotation = Quaternion.LookRotation(right, Vector3.up) *
                        Quaternion.Euler(0f, objectType.YRotationOffset, 0f) * prefabRotation;
                    Quaternion leftRotation = Quaternion.LookRotation(-right, Vector3.up) *
                        Quaternion.Euler(0f, objectType.YRotationOffset, 0f) * prefabRotation;

                    TryPlaceRoadsideObject(prefab, objectType, GetPosHeightOnTerrain(roadPosition + offset), rightRotation, carveTerrain);
                    TryPlaceRoadsideObject(prefab, objectType, GetPosHeightOnTerrain(roadPosition - offset), leftRotation, carveTerrain);
                }
            }
        }

        private void TryPlaceRoadsideObject(GameObject prefab, BuildingType objectType, Vector3 position, Quaternion rotation, bool carveTerrain)
        {
            if (!IsSpaceFreeSidesOnContinue(position, objectType.size, rotation))
                return;

            GameObject instance = InstantiateBuildingAtCenter(prefab, position, rotation);

            if (carveTerrain)
            {
                _buildingFlattenPositions.Add(instance.transform.position);
                _buildingFlattenSizes.Add(objectType.size);
            }
        }

        private bool IsSpaceFreeSidesOnContinue(Vector3 position, Vector3 size, Quaternion rotation, float buffer = 0.1f)
        {
            if (position.y <= Sealevel)
                return false;
            if (!IsLogicalBuildingSpaceFree(position, size, rotation, buffer) ||
                !IsFootprintClearOfRoads(position, size, rotation)) return false;

            Vector3 halfExtents = size / 2f + new Vector3(buffer, 0f, buffer);
            SyncPlacementPhysics();
            int numHits = Physics.OverlapBoxNonAlloc(position, halfExtents, _overlapBuffer, rotation,
                Physics.AllLayers, QueryTriggerInteraction.Collide);
            for (int i = 0; i < numHits; i++)
            {
                Collider hit = _overlapBuffer[i];
                if (hit != null && (HasBuildingType(hit.transform) ||
                    hit.GetComponentInParent<UrbanSpline>() != null ||
                    hit.GetComponent<UrbanArchitectRoad>() != null))
                    return false;
            }

            return IsFootprintInsideCityBounds(position, size, rotation, buffer);
        }

        private void TryPlaceContinueBuilding(GameObject prefab, BuildingType buildingType, Vector3 position, Quaternion rotation)
        {
            if (!IsSpaceFree(position, buildingType.size, rotation))
                return;

            GameObject building = InstantiateBuildingAtCenter(prefab, position, rotation);
            _buildingFlattenPositions.Add(building.transform.position);
            _buildingFlattenSizes.Add(buildingType.size);
        }
        [HideInInspector]
        public DirtRoadGraph dirtRoadGraph;
        [HideInInspector]
        public int TextureIndexForDirtRoad;
        [HideInInspector]
        public int TextureIndexForGrass;
        

        public bool ModifyTerrainDetails;





        public void CheckColliders()
        {
            foreach (Edge curve in cityGenerator.roadGraph.MajorEdges)
            {
                for (int i = 0; i < 10; i++)
                {
                    Vector3 nodeA = GetPosHeightOnTerrain(new(curve.NodeA.X * 10f, 0, curve.NodeA.Y * 10f));
                    Vector3 nodeB = GetPosHeightOnTerrain(new(curve.NodeB.X * 10f, 0, curve.NodeB.Y * 10f));
                    Vector3 lerped = Vector3.Lerp(nodeA, nodeB, i / 10);
                    int numHits = Physics.SphereCastNonAlloc(GetPosHeightOnTerrain(lerped), roader.roadWidth, Vector3.down, _raycastHits);
                    for (int j = 0; j < numHits; j++)
                    {
                        RaycastHit hit = _raycastHits[j];
                        if (hit.collider == null)
                        {
                            continue;
                        }

                        if (hit.collider.GetComponent<Terrain>() || hit.collider.gameObject.name.Contains("oad") || hit.collider.gameObject.name.Contains("Sidewalk"))
                        {
                            continue;
                        }
                        DestroyGeneratedObject(hit.collider.gameObject);
                    }
                }
            }
            foreach (Edge curve in cityGenerator.roadGraph.MinorEdges)
            {
                for (int i = 0; i < 10; i++)
                {
                    Vector3 nodeA = GetPosHeightOnTerrain(new(curve.NodeA.X * 10f, 0, curve.NodeA.Y * 10f));
                    Vector3 nodeB = GetPosHeightOnTerrain(new(curve.NodeB.X * 10f, 0, curve.NodeB.Y * 10f));
                    Vector3 lerped = Vector3.Lerp(nodeA, nodeB, i / 10);
                    int numMinorHits = Physics.SphereCastNonAlloc(GetPosHeightOnTerrain(lerped), roader.roadWidth, Vector3.down, _raycastHits);
                    for (int j = 0; j < numMinorHits; j++)
                    {
                        RaycastHit hit = _raycastHits[j];
                        if (hit.collider == null)
                        {
                            continue;
                        }
                        if (hit.collider.GetComponent<Terrain>() || hit.collider.gameObject.name.Contains("oad") || hit.collider.gameObject.name.Contains("Sidewalk"))
                        {
                            continue;
                        }
                        DestroyGeneratedObject(hit.collider.gameObject);
                    }
                }
            }
        }




        private GameObject InstantiateBuildingAtCenter(GameObject prefab, Vector3 centerPosition, Quaternion rotation, float scale = 1f)
        {
            BuildingPrefabData prefabData = GetBuildingPrefabData(prefab);
            BuildingType prefabType = prefabData.Type;
            Vector3 localCenter = prefabData.LocalCenter;
            GameObject instance = Instantiate(prefab, centerPosition, rotation);
            if (!Mathf.Approximately(scale, 1f)) instance.transform.localScale *= scale;
            BuildingType buildingType = instance.GetComponentInChildren<BuildingType>(true);
            if (buildingType != null)
            {
                buildingType.Center = localCenter;
                buildingType.size = prefabData.LocalSize;
                buildingType.sizeIsLocal = true;
                if (buildingType.TryGetComponent(out BoxCollider box)) box.center = localCenter;
                if (buildingType.TryGetComponent(out BoxCollider sizeBox)) sizeBox.size = prefabData.LocalSize;
                instance.transform.position += centerPosition - buildingType.transform.TransformPoint(localCenter);
            }
            Transform[] instanceTransforms = instance.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < instanceTransforms.Length; i++)
                instanceTransforms[i].gameObject.layer = LayerForRoadsAndBuildings;
            RegisterBuildingFootprint(centerPosition, prefabType != null ? prefabData.LocalSize * scale : Vector3.one, rotation);
            placementPhysicsDirty = true;
            return instance;
        }

        private void SyncPlacementPhysics()
        {
            if (!placementPhysicsDirty) return;
            Physics.SyncTransforms();
            placementPhysicsDirty = false;
        }

        private void RegisterBuildingFootprint(Vector3 position, Vector3 size, Quaternion rotation)
        {
            int index = placedBuildingFootprints.Count;
            placedBuildingFootprints.Add(new PlacedBuildingFootprint(position, size, rotation));
            GetFootprintCellRange(position, size, rotation, out Vector2Int min, out Vector2Int max);
            for (int x = min.x; x <= max.x; x++) for (int y = min.y; y <= max.y; y++)
            {
                Vector2Int cell = new(x, y);
                if (!placedBuildingFootprintsByCell.TryGetValue(cell, out List<int> indices))
                    placedBuildingFootprintsByCell.Add(cell, indices = new List<int>());
                indices.Add(index);
            }
        }

        private bool IsLogicalBuildingSpaceFree(Vector3 position, Vector3 size, Quaternion rotation, float buffer)
        {
            GetFootprintCellRange(position, size + new Vector3(buffer * 2f, 0f, buffer * 2f), rotation,
                out Vector2Int min, out Vector2Int max);
            placedBuildingQueryIndices.Clear();
            for (int x = min.x; x <= max.x; x++) for (int y = min.y; y <= max.y; y++)
                if (placedBuildingFootprintsByCell.TryGetValue(new Vector2Int(x, y), out List<int> indices))
                    for (int i = 0; i < indices.Count; i++) placedBuildingQueryIndices.Add(indices[i]);
            foreach (int index in placedBuildingQueryIndices)
            {
                PlacedBuildingFootprint other = placedBuildingFootprints[index];
                if (FootprintsOverlap(position, size, rotation, other.Position, other.Size, other.Rotation, buffer)) return false;
            }
            return true;
        }

        private static bool FootprintsOverlap(Vector3 aPosition, Vector3 aSize, Quaternion aRotation,
            Vector3 bPosition, Vector3 bSize, Quaternion bRotation, float buffer)
        {
            Vector3 delta = bPosition - aPosition; delta.y = 0f;
            Vector3 aRight = aRotation * Vector3.right; aRight.y = 0f; aRight.Normalize();
            Vector3 aForward = aRotation * Vector3.forward; aForward.y = 0f; aForward.Normalize();
            Vector3 bRight = bRotation * Vector3.right; bRight.y = 0f; bRight.Normalize();
            Vector3 bForward = bRotation * Vector3.forward; bForward.y = 0f; bForward.Normalize();
            Vector2 aHalf = new(aSize.x * .5f + buffer, aSize.z * .5f + buffer);
            Vector2 bHalf = new(bSize.x * .5f, bSize.z * .5f);
            return OverlapsOnAxis(delta, aRight, aRight, aForward, aHalf, bRight, bForward, bHalf) &&
                   OverlapsOnAxis(delta, aForward, aRight, aForward, aHalf, bRight, bForward, bHalf) &&
                   OverlapsOnAxis(delta, bRight, aRight, aForward, aHalf, bRight, bForward, bHalf) &&
                   OverlapsOnAxis(delta, bForward, aRight, aForward, aHalf, bRight, bForward, bHalf);
        }

        private static bool OverlapsOnAxis(Vector3 delta, Vector3 axis, Vector3 aRight, Vector3 aForward,
            Vector2 aHalf, Vector3 bRight, Vector3 bForward, Vector2 bHalf)
        {
            float distance = Mathf.Abs(Vector3.Dot(delta, axis));
            float aRadius = aHalf.x * Mathf.Abs(Vector3.Dot(aRight, axis)) + aHalf.y * Mathf.Abs(Vector3.Dot(aForward, axis));
            float bRadius = bHalf.x * Mathf.Abs(Vector3.Dot(bRight, axis)) + bHalf.y * Mathf.Abs(Vector3.Dot(bForward, axis));
            return distance < aRadius + bRadius;
        }

        private static void GetFootprintCellRange(Vector3 position, Vector3 size, Quaternion rotation,
            out Vector2Int min, out Vector2Int max)
        {
            Vector3 right = rotation * Vector3.right * (size.x * .5f);
            Vector3 forward = rotation * Vector3.forward * (size.z * .5f);
            float extentX = Mathf.Abs(right.x) + Mathf.Abs(forward.x);
            float extentZ = Mathf.Abs(right.z) + Mathf.Abs(forward.z);
            min = GetLotRoadCell(new Vector3(position.x - extentX, 0f, position.z - extentZ));
            max = GetLotRoadCell(new Vector3(position.x + extentX, 0f, position.z + extentZ));
        }

        private bool IsFootprintClearOfRoads(Vector3 position, Vector3 size, Quaternion rotation)
        {
            if (lotRoadSegments.Count == 0) BuildLotRoadSpatialIndex();
            if (lotRoadSegments.Count == 0) return true;
            GetFootprintCellRange(position, size + Vector3.one * 20f, rotation, out Vector2Int min, out Vector2Int max);
            lotRoadQueryIndices.Clear();
            for (int x = min.x; x <= max.x; x++) for (int y = min.y; y <= max.y; y++)
                if (lotRoadSegmentsByCell.TryGetValue(new Vector2Int(x, y), out List<int> indices))
                    for (int i = 0; i < indices.Count; i++) lotRoadQueryIndices.Add(indices[i]);
            foreach (int index in lotRoadQueryIndices)
                if (SegmentIntersectsFootprint(lotRoadSegments[index], position, size, rotation)) return false;
            return true;
        }

        private static bool SegmentIntersectsFootprint(LotRoadSegment road, Vector3 position, Vector3 size, Quaternion rotation)
        {
            Quaternion inverse = Quaternion.Inverse(rotation);
            Vector3 a = inverse * (road.A - position);
            Vector3 b = inverse * (road.B - position);
            float margin = road.Width * .5f + .05f;
            Vector2 half = new(size.x * .5f + margin, size.z * .5f + margin);
            Vector2 start = new(a.x, a.z);
            Vector2 delta = new(b.x - a.x, b.z - a.z);
            float tMin = 0f, tMax = 1f;
            return ClipSegmentAxis(start.x, delta.x, -half.x, half.x, ref tMin, ref tMax) &&
                   ClipSegmentAxis(start.y, delta.y, -half.y, half.y, ref tMin, ref tMax);
        }

        private static BuildingPrefabData GetBuildingPrefabData(GameObject prefab)
        {
            if (buildingPrefabDataCache.TryGetValue(prefab, out BuildingPrefabData data)) return data;
            BuildingType type = prefab.GetComponentInChildren<BuildingType>(true);
            Bounds bounds = type != null ? CalculateVisualLocalBounds(type) : new Bounds(Vector3.zero, Vector3.one);
            data = new BuildingPrefabData(type, bounds.center, type != null ? GetLocalConfiguredSize(type) : Vector3.one);
            buildingPrefabDataCache[prefab] = data;
            return data;
        }

        private static Vector3 GetLocalConfiguredSize(BuildingType building)
        {
            Vector3 size = building.size;
            if (building.sizeIsLocal) return size;
            float cardinalYaw = Mathf.Repeat(building.transform.eulerAngles.y, 180f);
            if (cardinalYaw > 45f && cardinalYaw < 135f)
                (size.x, size.z) = (size.z, size.x);
            return size;
        }

        private static Vector3 ResolveBuildingLocalCenter(BuildingType building)
        {
            return CalculateVisualLocalCenter(building);
        }

        private static Vector3 CalculateVisualLocalCenter(BuildingType building)
            => CalculateVisualLocalBounds(building).center;

        private static Bounds CalculateVisualLocalBounds(BuildingType building)
        {
            Renderer[] renderers = building.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = default;
            bool found = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || (renderer is not MeshRenderer && renderer is not SkinnedMeshRenderer) ||
                    renderer.gameObject.name == "Base_UA" || !renderer.enabled ||
                    !IsActiveBelowBuilding(renderer.transform, building.transform)) continue;
                Bounds local = renderer.localBounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 rendererPoint = local.center + Vector3.Scale(local.extents, new Vector3(
                        (corner & 1) == 0 ? -1f : 1f,
                        (corner & 2) == 0 ? -1f : 1f,
                        (corner & 4) == 0 ? -1f : 1f));
                    Vector3 point = building.transform.InverseTransformPoint(renderer.transform.TransformPoint(rendererPoint));
                    if (!found) { bounds = new Bounds(point, Vector3.zero); found = true; } else bounds.Encapsulate(point);
                }
            }
            return found ? bounds : new Bounds(building.Center, building.size);
        }

        private static bool IsActiveBelowBuilding(Transform candidate, Transform building)
        {
            for (Transform current = candidate; current != null && current != building; current = current.parent)
                if (!current.gameObject.activeSelf) return false;
            return true;
        }

        private static void RotateBuildingAroundCenter(BuildingType building, Vector3 localCenter, float angle)
        {
            if (building == null || Mathf.Approximately(angle, 0f)) return;
            building.Center = localCenter;
            Vector3 pivot = building.transform.TransformPoint(localCenter);
            building.transform.RotateAround(pivot, Vector3.up, angle);
        }

        public void ApplyPrefabBuildingRotationOffsets()
        {
            GameObject[] buildingPrefabs = Buildings.Concat(SpecialBuildings)
                .Where(prefab => prefab != null)
                .ToArray();
            BuildingType[] spawnedBuildings = UnityEngine.Object.FindObjectsByType<BuildingType>(FindObjectsSortMode.None);

            foreach (GameObject prefab in buildingPrefabs)
            {
                BuildingType prefabType = prefab.GetComponent<BuildingType>();
                if (prefabType == null) continue;
                Vector3 localCenter = ResolveBuildingLocalCenter(prefabType);

                string cloneName = prefab.name + "(Clone)";
                foreach (BuildingType spawnedBuilding in spawnedBuildings)
                {
                    if (spawnedBuilding.gameObject == prefab || spawnedBuilding.gameObject.name != cloneName)
                        continue;

                    float rotationDelta = Mathf.DeltaAngle(spawnedBuilding.YRotationOffset, prefabType.YRotationOffset);
                    RotateBuildingAroundCenter(spawnedBuilding, localCenter, rotationDelta);
                    spawnedBuilding.YRotationOffset = prefabType.YRotationOffset;
                }
            }
        }

        public void ApplyRotationOffsetToAllBuildings()
        {
            GameObject[] buildingPrefabs = Buildings.Concat(SpecialBuildings)
                .Where(prefab => prefab != null)
                .Distinct()
                .ToArray();
            BuildingType[] spawnedBuildings = UnityEngine.Object.FindObjectsByType<BuildingType>(FindObjectsSortMode.None);

            foreach (GameObject prefab in buildingPrefabs)
            {
                if (!prefab.TryGetComponent(out BuildingType prefabType)) continue;
                Vector3 localCenter = ResolveBuildingLocalCenter(prefabType);
                if (applyBuildingAdjustmentsToPrefabs)
                {
                    prefabType.YRotationOffset = allBuildingsRotationOffset;
                    prefabType.Center = localCenter;
                    SavePrefabBuildingType(prefabType);
                }

                string cloneName = prefab.name + "(Clone)";
                foreach (BuildingType building in spawnedBuildings)
                {
                    if (building.gameObject.name != cloneName)
                        continue;

                    float rotationDelta = Mathf.DeltaAngle(building.YRotationOffset, allBuildingsRotationOffset);
                    RotateBuildingAroundCenter(building, localCenter, rotationDelta);
                    building.YRotationOffset = allBuildingsRotationOffset;
                }
            }

            #if UNITY_EDITOR
            if (applyBuildingAdjustmentsToPrefabs)
                AssetDatabase.SaveAssets();
            #endif
        }

        public void ApplyPrefabBuildingHeightOffsets()
        {
            GameObject[] buildingPrefabs = Buildings.Concat(SpecialBuildings)
                .Where(prefab => prefab != null)
                .ToArray();
            BuildingType[] spawnedBuildings = UnityEngine.Object.FindObjectsByType<BuildingType>(FindObjectsSortMode.None);

            foreach (GameObject prefab in buildingPrefabs)
            {
                BuildingType prefabType = prefab.GetComponent<BuildingType>();
                if (prefabType == null) continue;

                string cloneName = prefab.name + "(Clone)";
                foreach (BuildingType spawnedBuilding in spawnedBuildings)
                {
                    if (spawnedBuilding.gameObject == prefab || spawnedBuilding.gameObject.name != cloneName)
                        continue;

                    float heightDelta = prefabType.BuildingHeightOffset - spawnedBuilding.BuildingHeightOffset;
                    spawnedBuilding.transform.position += Vector3.up * heightDelta;
                    spawnedBuilding.BuildingHeightOffset = prefabType.BuildingHeightOffset;
                }
            }
        }

        public void ApplyHeightOffsetToAllBuildings()
        {
            GameObject[] buildingPrefabs = Buildings.Concat(SpecialBuildings)
                .Where(prefab => prefab != null)
                .Distinct()
                .ToArray();
            BuildingType[] spawnedBuildings = UnityEngine.Object.FindObjectsByType<BuildingType>(FindObjectsSortMode.None);

            foreach (GameObject prefab in buildingPrefabs)
            {
                if (applyBuildingAdjustmentsToPrefabs && prefab.TryGetComponent(out BuildingType prefabType))
                {
                    prefabType.BuildingHeightOffset = allBuildingsHeightOffset;
                    SavePrefabBuildingType(prefabType);
                }

                string cloneName = prefab.name + "(Clone)";
                foreach (BuildingType building in spawnedBuildings)
                {
                    if (building.gameObject.name != cloneName)
                        continue;

                    float heightDelta = allBuildingsHeightOffset - building.BuildingHeightOffset;
                    building.transform.position += Vector3.up * heightDelta;
                    building.BuildingHeightOffset = allBuildingsHeightOffset;
                }
            }

            #if UNITY_EDITOR
            if (applyBuildingAdjustmentsToPrefabs)
                AssetDatabase.SaveAssets();
            #endif
        }

        public void ApplyPrefabBuildingDistanceFromRoad()
        {
            GameObject[] buildingPrefabs = Buildings.Concat(SpecialBuildings)
                .Where(prefab => prefab != null)
                .Distinct()
                .ToArray();
            BuildingType[] spawnedBuildings = UnityEngine.Object.FindObjectsByType<BuildingType>(FindObjectsSortMode.None);

            foreach (GameObject prefab in buildingPrefabs)
            {
                BuildingType prefabType = prefab.GetComponent<BuildingType>();
                if (prefabType == null) continue;

                string cloneName = prefab.name + "(Clone)";
                foreach (BuildingType spawnedBuilding in spawnedBuildings)
                {
                    if (spawnedBuilding.gameObject.name != cloneName)
                        continue;

                    ApplyBuildingDistanceFromRoad(spawnedBuilding, prefabType.distanceFromRoad);
                }
            }
        }

        public void ApplyDistanceFromRoadToAllBuildings()
        {
            GameObject[] buildingPrefabs = Buildings.Concat(SpecialBuildings)
                .Where(prefab => prefab != null)
                .Distinct()
                .ToArray();
            BuildingType[] spawnedBuildings = UnityEngine.Object.FindObjectsByType<BuildingType>(FindObjectsSortMode.None);

            foreach (GameObject prefab in buildingPrefabs)
            {
                if (applyBuildingAdjustmentsToPrefabs && prefab.TryGetComponent(out BuildingType prefabType))
                {
                    prefabType.distanceFromRoad = allBuildingsDistanceFromRoad;
                    SavePrefabBuildingType(prefabType);
                }

                string cloneName = prefab.name + "(Clone)";
                foreach (BuildingType spawnedBuilding in spawnedBuildings)
                {
                    if (spawnedBuilding.gameObject.name == cloneName)
                    {
                        ApplyBuildingDistanceFromRoad(spawnedBuilding, allBuildingsDistanceFromRoad);
                    }
                }
            }

            #if UNITY_EDITOR
            if (applyBuildingAdjustmentsToPrefabs)
                AssetDatabase.SaveAssets();
            #endif
        }

        public void ApplyDistanceFromRoadToSpawnedBuildings()
        {
            GameObject[] buildingPrefabs = Buildings.Concat(SpecialBuildings)
                .Where(prefab => prefab != null)
                .Distinct()
                .ToArray();
            BuildingType[] spawnedBuildings = UnityEngine.Object.FindObjectsByType<BuildingType>(FindObjectsSortMode.None);

            foreach (GameObject prefab in buildingPrefabs)
            {
                string cloneName = prefab.name + "(Clone)";
                foreach (BuildingType spawnedBuilding in spawnedBuildings)
                {
                    if (spawnedBuilding.gameObject.name == cloneName)
                        ApplyBuildingDistanceFromRoad(spawnedBuilding, allBuildingsDistanceFromRoad);
                }
            }
        }

        private void ApplyBuildingDistanceFromRoad(BuildingType building, float targetDistance)
        {
            float distanceDelta = targetDistance - building.distanceFromRoad;
            if (!Mathf.Approximately(distanceDelta, 0f))
            {
                Vector3 outward = Quaternion.Euler(0f, -building.YRotationOffset, 0f) * building.transform.forward;
                outward.y = 0f;
                if (outward.sqrMagnitude < 0.0001f)
                {
                    outward = Vector3.forward;
                }
                else
                {
                    outward.Normalize();
                }
                building.transform.position += outward * distanceDelta;
            }

            building.distanceFromRoad = targetDistance;
        }

        private void SavePrefabBuildingType(BuildingType prefabType)
        {
#if UNITY_EDITOR
            if (PrefabUtility.IsPartOfPrefabInstance(prefabType))
                PrefabUtility.RecordPrefabInstancePropertyModifications(prefabType);

            EditorUtility.SetDirty(prefabType);
#endif
        }

        public void ChangeToSelectedLayer()
        {
            foreach (BuildingType building in UnityEngine.Object.FindObjectsByType<BuildingType>(FindObjectsSortMode.None))
            {
                building.gameObject.layer = LayerForRoadsAndBuildings;
                Transform[] children = building.transform.GetComponentsInChildren<Transform>();
                foreach (Transform child in children)
                {
                    child.gameObject.layer = LayerForRoadsAndBuildings;

                }
            }
            if (gSpline != null)
            {
                foreach (Transform road in gSpline.transform)
                {
                    road.gameObject.layer = LayerForRoadsAndBuildings;
                }
            }

        }


        private float GetHighestBuildingBaseHeightFromSamples(Vector3 position, float sizeX, float sizeZ, Quaternion rotation)
        {
            Vector3 center = position;

            Vector3[] samplePoints =
            {
        center,
        center + rotation * new Vector3(-sizeX * 0.5f, 0f, -sizeZ * 0.5f),
        center + rotation * new Vector3( sizeX * 0.5f, 0f, -sizeZ * 0.5f),
        center + rotation * new Vector3(-sizeX * 0.5f, 0f,  sizeZ * 0.5f),
        center + rotation * new Vector3( sizeX * 0.5f, 0f,  sizeZ * 0.5f)
    };

            float highest = float.MinValue;

            foreach (Vector3 sample in samplePoints)
            {
                Terrain terrain = UrbanTerrainUtility.GetTerrainByPos(sample);
                if (terrain == null)
                    continue;

                float terrainHeight = terrain.SampleHeight(sample) + terrain.transform.position.y;

                if (terrainHeight > highest)
                {
                    highest = terrainHeight;
                    Highest = new(); // only keep this if you truly need it elsewhere
                }
            }

            return highest == float.MinValue ? position.y : highest;
        }


        //dirt paths
        [HideInInspector]
        public float PathWidth;
        [HideInInspector]
        public int dirtRoadDensity;

        

 private float GetHighestBuildingBaseHeightFromSamples(Vector3 position, float sizeX, float sizeZ)
        {
            float high = 0;

            for (int x = 0; x < sizeX; x++)
            {
                for (int y = 0; y < sizeZ; y++)
                {
                    Vector3 rayStart = new Vector3(position.x - sizeX / 2, 0, position.z - sizeZ / 2) + new Vector3(x, 6000, y);
                    int numHits = Physics.RaycastNonAlloc(rayStart, Vector3.down, _raycastHits, Mathf.Infinity);

                    for (int i = 0; i < numHits; i++)
                    {
                        RaycastHit hit = _raycastHits[i];
                        Terrain terrainComponent = hit.collider.GetComponent<Terrain>();
                        if (terrainComponent)
                        {
                            if (hit.point.y > high && hit.point.y > Sealevel + 3)
                            {
                                high = hit.point.y;
                                Highest = hit;
                            }
                            break;  // Once we find the terrain, no need to check other hits
                        }
                    }
                }
            }

            return high;
        }
        public void GetNewHeightForBuilding()
        {





            Roader roader = GetComponent<Roader>();
            GameObject non_Terrain_Parent = null;
            if (Terrain.activeTerrain == null)
            {
                non_Terrain_Parent = GameObject.Find("UA_City");
                if (non_Terrain_Parent == null)
                {
                    non_Terrain_Parent = new GameObject("UA_City");

                }
                //get Spline - Roads and parent to non_Terrain_Parent
                if (gSpline != null)
                {
                    gSpline.transform.parent = non_Terrain_Parent.transform;
                }
            }
            else
            {
                non_Terrain_Parent = GameObject.Find("UA_City");
                if (non_Terrain_Parent == null)
                {
                    non_Terrain_Parent = new GameObject("UA_City");
                }
            }


















            //snap nodes
            foreach (BuildingType building in UnityEngine.Object.FindObjectsByType<BuildingType>(FindObjectsSortMode.None))
            {
                if (building.isRoadsideObject)
                {
                    continue;
                }

                Vector3 buildingCenter = building.transform.TransformPoint(building.Center);
                if(!IsSpaceFreeOnlyRoads(buildingCenter, building.size, building.transform.rotation))
                {
                    //remove building
                    DestroyGeneratedObject(building.gameObject);
                    continue;
                }

                List<(Transform transform, Vector3 worldPosition)> terrainAccessories = new();
                foreach (Transform child in building.transform)
                {
                    if (child.name.StartsWith("Mesh On Terrain"))
                        terrainAccessories.Add((child, child.position));
                }

                Terrain t = UrbanTerrainUtility.GetTerrainByPos(buildingCenter);
                if (t != null)
                {

                    building.transform.parent = t.transform;
                }

                if (t != null)
                {
                    float terrainHeight = GetHighestBuildingBaseHeightFromSamples(
                        buildingCenter,
                        building.size.x,
                        building.size.z,
                        building.transform.rotation);
                    float lowestVertexHeight = GetLowestBaseVertexWorldY(building);
                    building.transform.position += Vector3.up * (terrainHeight - lowestVertexHeight);


                    building.transform.parent = t.transform;
                    if (roader.SideWalks)
                    {
                        building.transform.position += new Vector3(0, (roader.terrainClearance * 0.49f), 0);
                    }

                    building.transform.position += new Vector3(0, building.BuildingHeightOffset, 0);
                    building.ConfigureBuildingBaseForTerrain(Base);

                }
                else
                {
                    building.transform.position = new Vector3(building.transform.position.x, 0, building.transform.position.z);
                    building.transform.parent = non_Terrain_Parent.transform;
                }

                foreach ((Transform accessory, Vector3 worldPosition) in terrainAccessories)
                {
                    if (accessory != null)
                        accessory.position = worldPosition;
                }

            }







        }
        // Helper method to calculate convex hull using Graham scan
        List<Vector2> CalculateConvexHull(List<Vector2> points)
        {
            if (points.Count < 3) return points;

            // Find the bottom-most point (and left-most in case of tie)
            Vector2 pivot = points.OrderBy(p => p.y).ThenBy(p => p.x).First();

            // Sort points by polar angle with respect to pivot
            var sortedPoints = points.Where(p => p != pivot)
                                    .OrderBy(p => Mathf.Atan2(p.y - pivot.y, p.x - pivot.x))
                                    .ToList();

            List<Vector2> hull = new() { pivot };

            foreach (Vector2 point in sortedPoints)
            {
                // Remove points that make clockwise turn
                while (hull.Count > 1 && CrossProduct(hull[^2], hull[^1], point) <= 0)
                {
                    hull.RemoveAt(hull.Count - 1);
                }
                hull.Add(point);
            }

            return hull;
        }

        private bool IsRoadsidePrefab(GameObject instance)
        {
            if (instance == null) return false;

            IEnumerable<GameObject> roadsidePrefabs = Enumerable.Empty<GameObject>();
            if (Signs != null) roadsidePrefabs = roadsidePrefabs.Concat(Signs);
            if (SideObjects != null) roadsidePrefabs = roadsidePrefabs.Concat(SideObjects);
            if (SpecialSideObjects != null) roadsidePrefabs = roadsidePrefabs.Concat(SpecialSideObjects);

            string instanceName = instance.name;
            return roadsidePrefabs.Where(prefab => prefab != null).Any(prefab =>
                instanceName == prefab.name + "(Clone)" || instanceName.StartsWith(prefab.name + "(Clone)"));
        }

        // Helper method to calculate cross product for convex hull
        float CrossProduct(Vector2 a, Vector2 b, Vector2 c)
        {
            return (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
        }

        // Helper method to create extruded mesh from 2D outline
        GameObject CreateExtrudedBase(List<Vector2> outline, float height)
        {
            height = Mathf.Max(height, 0.001f);
            GameObject baseObject = new();
            MeshFilter meshFilter = baseObject.AddComponent<MeshFilter>();
            baseObject.AddComponent<MeshRenderer>();

            Mesh mesh = new();

            List<Vector3> vertices = new();
            List<Vector2> uvs = new();
            List<int> triangles = new();

            // Caps use XZ box projection.
            for (int i = 0; i < outline.Count; i++)
            {
                vertices.Add(new Vector3(outline[i].x, -height * 0.5f, outline[i].y));
                uvs.Add(new Vector2(outline[i].x, outline[i].y));
            }
            for (int i = 0; i < outline.Count; i++)
            {
                vertices.Add(new Vector3(outline[i].x, height * 0.5f, outline[i].y));
                uvs.Add(new Vector2(outline[i].x, outline[i].y));
            }

            // Bottom face (clockwise)
            for (int i = 2; i < outline.Count; i++)
            {
                triangles.Add(0);
                triangles.Add(i - 1);
                triangles.Add(i);
            }

            // Top face (counter-clockwise)
            for (int i = 2; i < outline.Count; i++)
            {
                triangles.Add(outline.Count);
                triangles.Add(outline.Count + i);
                triangles.Add(outline.Count + i - 1);
            }

            // Side faces
            for (int i = 0; i < outline.Count; i++)
            {
                int next = (i + 1) % outline.Count;
                Vector2 edge = outline[next] - outline[i];
                float edgeLength = edge.magnitude;
                int sideStart = vertices.Count;

                // Separate side vertices allow each wall to use its own box projection.
                vertices.Add(new Vector3(outline[i].x, -height * 0.5f, outline[i].y));
                vertices.Add(new Vector3(outline[i].x, height * 0.5f, outline[i].y));
                vertices.Add(new Vector3(outline[next].x, height * 0.5f, outline[next].y));
                vertices.Add(new Vector3(outline[next].x, -height * 0.5f, outline[next].y));
                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(0f, height));
                uvs.Add(new Vector2(edgeLength, height));
                uvs.Add(new Vector2(edgeLength, 0f));

                triangles.Add(sideStart);
                triangles.Add(sideStart + 1);
                triangles.Add(sideStart + 3);
                triangles.Add(sideStart + 3);
                triangles.Add(sideStart + 1);
                triangles.Add(sideStart + 2);
            }

            mesh.SetVertices(vertices);
            mesh.triangles = triangles.ToArray();
            mesh.uv = uvs.ToArray();
            mesh.RecalculateNormals();

            meshFilter.sharedMesh = mesh;

            return baseObject;
        }


        private float GetLowestBaseVertexWorldY(BuildingType building)
        {
            float lowest = float.MaxValue;

            foreach (MeshFilter mf in building.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null)
                    continue;
                if (mf.gameObject.name == "Base_UA")
                    continue;
                if (IsMeshOnTerrainAccessory(mf.transform, building.transform))
                    continue;

                Vector3[] vertices = mf.sharedMesh.vertices;
                Transform meshTransform = mf.transform;

                float minY = float.MaxValue;
                for (int i = 0; i < vertices.Length; i++)
                {
                    float y = meshTransform.TransformPoint(vertices[i]).y;
                    if (y < minY)
                        minY = y;
                }

                float threshold = minY + 0.01f;

                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 worldVertex = meshTransform.TransformPoint(vertices[i]);
                    if (worldVertex.y <= threshold && worldVertex.y < lowest)
                        lowest = worldVertex.y;
                }
            }

            if (lowest != float.MaxValue) return lowest;
            Vector3 localBase = building.Center - Vector3.up * building.size.y * .5f;
            return building.transform.TransformPoint(localBase).y;
        }

        private bool IsMeshOnTerrainAccessory(Transform candidate, Transform buildingRoot)
        {
            Transform current = candidate;
            while (current != null && current != buildingRoot)
            {
                if (current.name.StartsWith("Mesh On Terrain"))
                    return true;
                current = current.parent;
            }

            return false;
        }
        // Helper method to calculate convex hull using Graham scan
      

        // Helper method to create extruded mesh from 2D outline
        // Helper method to create extruded mesh from 2D outline with cube-projected UVs
        GameObject CreateExtrudedBase2(List<Vector2> outline, float height)
        {
            height = Mathf.Max(height, 0.001f);

            GameObject baseObject = new();
            MeshFilter meshFilter = baseObject.AddComponent<MeshFilter>();
            baseObject.AddComponent<MeshRenderer>();

            Mesh mesh = new();

            List<Vector3> vertices = new();
            List<Vector2> uvs = new();
            List<int> triangles = new();

            float bottomY = -height * 0.5f;
            float topY = height * 0.5f;

            int count = outline.Count;

            // -------------------------
            // Bottom face vertices
            // Cube projection: X/Z
            // -------------------------
            int bottomStart = vertices.Count;

            for (int i = 0; i < count; i++)
            {
                Vector3 v = new(outline[i].x, bottomY, outline[i].y);
                vertices.Add(v);

                // Bottom cap UVs use X/Z projection
                uvs.Add(new(v.x, v.z));
            }

            // Bottom face triangles
            for (int i = 2; i < count; i++)
            {
                triangles.Add(bottomStart + 0);
                triangles.Add(bottomStart + i - 1);
                triangles.Add(bottomStart + i);
            }

            // -------------------------
            // Top face vertices
            // Cube projection: X/Z
            // -------------------------
            int topStart = vertices.Count;

            for (int i = 0; i < count; i++)
            {
                Vector3 v = new(outline[i].x, topY, outline[i].y);
                vertices.Add(v);

                // Top cap UVs use X/Z projection
                uvs.Add(new(v.x, v.z));
            }

            // Top face triangles
            for (int i = 2; i < count; i++)
            {
                triangles.Add(topStart + 0);
                triangles.Add(topStart + i);
                triangles.Add(topStart + i - 1);
            }

            // -------------------------
            // Side faces
            // Cube projection per side
            // -------------------------
            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;

                Vector3 bottomA = new(outline[i].x, bottomY, outline[i].y);
                Vector3 topA = new(outline[i].x, topY, outline[i].y);
                Vector3 bottomB = new(outline[next].x, bottomY, outline[next].y);
                Vector3 topB = new(outline[next].x, topY, outline[next].y);

                int sideStart = vertices.Count;

                vertices.Add(bottomA);
                vertices.Add(topA);
                vertices.Add(bottomB);
                vertices.Add(topB);

                Vector3 edge = bottomB - bottomA;

                // Choose projection axis based on dominant direction of the side.
                // If the side moves more along X, use X/Y UVs.
                // If the side moves more along Z, use Z/Y UVs.
                if (Mathf.Abs(edge.x) >= Mathf.Abs(edge.z))
                {
                    // Side projected onto X/Y
                    uvs.Add(new(bottomA.x, bottomA.y));
                    uvs.Add(new(topA.x, topA.y));
                    uvs.Add(new(bottomB.x, bottomB.y));
                    uvs.Add(new(topB.x, topB.y));
                }
                else
                {
                    // Side projected onto Z/Y
                    uvs.Add(new(bottomA.z, bottomA.y));
                    uvs.Add(new(topA.z, topA.y));
                    uvs.Add(new(bottomB.z, bottomB.y));
                    uvs.Add(new(topB.z, topB.y));
                }

                // Two triangles per side
                triangles.Add(sideStart + 0);
                triangles.Add(sideStart + 1);
                triangles.Add(sideStart + 2);

                triangles.Add(sideStart + 2);
                triangles.Add(sideStart + 1);
                triangles.Add(sideStart + 3);
            }

            mesh.vertices = vertices.ToArray();
            mesh.triangles = triangles.ToArray();
            mesh.uv = uvs.ToArray();

            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            meshFilter.sharedMesh = mesh;

            return baseObject;
        }
        private MeshFilter GetLowestUsableMeshFilter(BuildingType building)
        {
            MeshFilter[] meshFilters = building.GetComponentsInChildren<MeshFilter>();

            MeshFilter lowestMeshFilter = null;
            float lowestY = float.MaxValue;

            foreach (MeshFilter meshFilter in meshFilters)
            {
                if (meshFilter == null)
                    continue;

                if (meshFilter.sharedMesh == null)
                    continue;

                if (meshFilter.gameObject.name == "Base_UA")
                    continue;
                if (IsMeshOnTerrainAccessory(meshFilter.transform, building.transform))
                    continue;

                Vector3[] vertices = meshFilter.sharedMesh.vertices;

                if (vertices == null || vertices.Length == 0)
                    continue;

                float meshLowestY = vertices.Min(v => meshFilter.transform.TransformPoint(v).y);

                if (meshLowestY < lowestY)
                {
                    lowestY = meshLowestY;
                    lowestMeshFilter = meshFilter;
                }
            }

            return lowestMeshFilter;
        }
        private Mesh BuildMeshInBuildingLocalSpace(Transform buildingTransform, MeshFilter sourceMeshFilter)
        {
            Mesh sourceMesh = sourceMeshFilter.sharedMesh;

            if (sourceMesh == null)
                return null;

            Vector3[] sourceVertices = sourceMesh.vertices;
            int[] sourceTriangles = sourceMesh.triangles;
            Vector2[] sourceUVs = sourceMesh.uv;

            if (sourceVertices == null || sourceVertices.Length == 0)
                return null;

            if (sourceTriangles == null || sourceTriangles.Length == 0)
                return null;

            Mesh mesh = new();

            if (sourceVertices.Length > 65535)
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

            Vector3[] vertices = new Vector3[sourceVertices.Length];

            for (int i = 0; i < sourceVertices.Length; i++)
            {
                Vector3 worldPoint = sourceMeshFilter.transform.TransformPoint(sourceVertices[i]);
                vertices[i] = buildingTransform.InverseTransformPoint(worldPoint);
            }

            mesh.vertices = vertices;
            mesh.triangles = sourceTriangles;

            if (sourceUVs != null && sourceUVs.Length == sourceVertices.Length)
            {
                mesh.uv = sourceUVs;
            }

            mesh.RecalculateBounds();
            mesh.RecalculateNormals();

            return mesh;
        }

        private struct EdgeData
        {
            public int a;
            public int b;
            public int interior;
            public int count;

            public EdgeData(int a, int b, int interior)
            {
                this.a = a;
                this.b = b;
                this.interior = interior;
                this.count = 1;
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
                    uv0 = (Vector2)v0 * uvScale;
                    uv1 = (Vector2)v1 * uvScale;
                    uv2 = (Vector2)v2 * uvScale;
                }

                uvs[i0] = uv0;
                uvs[i1] = uv1;
                uvs[i2] = uv2;
            }

            mesh.uv = uvs;
        }
        private void AddEdge(Dictionary<EdgeKey, EdgeData> edgeMap, int a, int b, int interior)
        {
            EdgeKey key = new(a, b);

            if (edgeMap.TryGetValue(key, out EdgeData data))
            {
                data.count++;
                edgeMap[key] = data;
            }
            else
            {
                edgeMap[key] = new EdgeData(a, b, interior);
            }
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

            public readonly override bool Equals(object obj)
            {
                if (obj is not EdgeKey)
                    return false;

                EdgeKey other = (EdgeKey)obj;
                return min == other.min && max == other.max;
            }

            public readonly override int GetHashCode()
            {
                unchecked
                {
                    return (min * 397) ^ max;
                }
            }
        }
        private GameObject CreateBuildingBaseFromLowestMesh(BuildingType building)
        {
            MeshFilter sourceMeshFilter = GetLowestUsableMeshFilter(building);

            if (sourceMeshFilter == null || sourceMeshFilter.sharedMesh == null)
                return null;

            Mesh sourceMesh = BuildMeshInBuildingLocalSpace(building.transform, sourceMeshFilter);

            if (sourceMesh == null)
                return null;

            float baseHeight = Mathf.Max(0.1f, building.size.y - 0.5f);
            float heightOffset = building.HeightoffsetForBaseMesh;

            GameObject baseObject = CreateExtrudedBaseFromMesh(sourceMesh, baseHeight, heightOffset);

            if (baseObject != null)
            {
                baseObject.transform.localScale = new Vector3(1.01f, 1f, 1.01f);
            }

            return baseObject;
        }
        private GameObject CreateBuildingBaseFromLowestMesh2(BuildingType building)
        {
            MeshFilter sourceMeshFilter = GetLowestUsableMeshFilter(building);

            if (sourceMeshFilter == null || sourceMeshFilter.sharedMesh == null)
                return null;

            //Mesh sourceMesh = BuildMeshInBuildingLocalSpace(building.transform, sourceMeshFilter);



            float baseHeight = Mathf.Max(0.1f, building.size.y - 0.5f);
            float heightOffset = building.HeightoffsetForBaseMesh;

            GameObject baseObject = CreateExtrudedBaseFromMesh(sourceMeshFilter.sharedMesh, baseHeight, heightOffset);

            if (baseObject != null)
            {
                baseObject.transform.localScale = new Vector3(1.01f, 1f, 1.01f);
            }

            return baseObject;
        }

        private List<Vector2> GenerateUVsR(List<Vector3> vertices)
        {
            List<Vector2> uvs = new();

            for (int vertIdx = 0; vertIdx < vertices.Count; vertIdx++)
            {
                if (vertIdx % 4 == 0)
                {
                    uvs.Add(new(0, 0));
                }
                else if (vertIdx % 4 == 1)
                {
                    uvs.Add(new(0, 1));
                }
                else if (vertIdx % 4 == 2)
                {
                    uvs.Add(new(1, 0));
                }
                else
                {
                    uvs.Add(new(1, 1));
                }
            }
            return uvs;
        }















        private bool IsFootprintInsideCityBounds(Vector3 center, Vector3 size, Quaternion rotation,
            float margin = 0f)
        {
            float halfX = Mathf.Max(0f, size.x * 0.5f + margin);
            float halfZ = Mathf.Max(0f, size.z * 0.5f + margin);
            Vector3 right = rotation * Vector3.right * halfX;
            Vector3 forward = rotation * Vector3.forward * halfZ;
            Vector3 min = roadsBounds.min;
            Vector3 max = roadsBounds.max;

            Vector3[] corners =
            {
                center + right + forward,
                center + right - forward,
                center - right + forward,
                center - right - forward
            };
            foreach (Vector3 corner in corners)
            {
                if (corner.x < min.x || corner.x > max.x || corner.z < min.z || corner.z > max.z)
                    return false;
            }
            return true;
        }

        private bool SegmentIntersectsCityBounds(Vector3 a, Vector3 b)
        {
            float tMin = 0f;
            float tMax = 1f;
            Vector3 delta = b - a;
            return ClipSegmentAxis(a.x, delta.x, roadsBounds.min.x, roadsBounds.max.x, ref tMin, ref tMax) &&
                ClipSegmentAxis(a.z, delta.z, roadsBounds.min.z, roadsBounds.max.z, ref tMin, ref tMax);
        }

        private static bool ClipSegmentAxis(float start, float delta, float min, float max,
            ref float tMin, ref float tMax)
        {
            if (Mathf.Abs(delta) < 0.0001f)
                return start >= min && start <= max;

            float t0 = (min - start) / delta;
            float t1 = (max - start) / delta;
            if (t0 > t1)
                (t0, t1) = (t1, t0);
            tMin = Mathf.Max(tMin, t0);
            tMax = Mathf.Min(tMax, t1);
            return tMin <= tMax;
        }

        public bool IsSpaceFree(Vector3 position, Vector3 size, Quaternion rotation, float buffer = 0.1f)
        {
            // Reserve the full prefab footprint with a near-contact XZ margin.
            Vector3 placementSize = size;
            Vector3 halfExtents = (placementSize / 2f) + new Vector3(buffer + 0.2f, 0, buffer + 0.2f);

            if (position.y <= Sealevel)
                return false;
            if (!IsFootprintInsideCityBounds(position, size, rotation, buffer))
                return false;
            if (!IsLogicalBuildingSpaceFree(position, size, rotation, buffer + .2f) ||
                !IsFootprintClearOfRoads(position, size, rotation)) return false;

            SyncPlacementPhysics();
            int numHits = Physics.OverlapBoxNonAlloc(position, halfExtents, _overlapBuffer, rotation,
                Physics.AllLayers, QueryTriggerInteraction.Collide);
            for (int i = 0; i < numHits; i++)
            {
                Collider hit = _overlapBuffer[i];
                if (hit == null)
                    continue;

                // Ignore objects that are not roads or buildings
                if (HasBuildingType(hit.transform) || IsMeshOnTerrainCollider(hit) ||
                    hit.gameObject.name.Contains("Road"))
                {
                    return false; // Space is NOT free
                }
            }

            return true; // Space is free
        }

        private bool HasMeaningfulBoundsOverlapXZ(Bounds a, Bounds b)
        {
            float overlapX = Mathf.Min(a.max.x, b.max.x) - Mathf.Max(a.min.x, b.min.x);
            float overlapZ = Mathf.Min(a.max.z, b.max.z) - Mathf.Max(a.min.z, b.min.z);
            return overlapX > 0.5f && overlapZ > 0.5f;
        }
        public bool IsSpaceFreeOnlyRoads(Vector3 position, Vector3 size, Quaternion rotation, float buffer = 0.1f)
        {
            // Expand the check area slightly to avoid tight overlaps
            Vector3 halfExtents = (size / 2f) + new Vector3(buffer, 0, buffer);

            // Use OverlapBox to detect potential collisions
            SyncPlacementPhysics();
            int numHits = Physics.OverlapBoxNonAlloc(position, halfExtents, _overlapBuffer, rotation,
                Physics.AllLayers, QueryTriggerInteraction.Collide);

            for (int i = 0; i < numHits; i++)
            {
                Collider hit = _overlapBuffer[i];
                // Every generated road, sidewalk, and intersection is parented to UrbanSpline.
                //only if the hit collider isn't a sidewalk mesh
                if (!hit.gameObject.name.Contains("Sidewalk Mesh"))
                {
                    if (hit.GetComponentInParent<UrbanSpline>() != null || hit.GetComponent<UrbanArchitectRoad>() != null)
                    {
                        return false; // Space is NOT free
                    }
                }
            }           

            return true; // Space is free
        }

        public bool IsSpaceFreeSides(Vector3 position, Vector3 size, Quaternion rotation, float buffer = 2f)
        {
            if (!IsFootprintInsideCityBounds(position, size, rotation, buffer))
                return false;

            // Roadside objects may sit on sidewalks, but must never overlap another
            // spawned building, sign, or side object.
            if (bypassRoadsidePlacementCollision)
            {
                SyncPlacementPhysics();
                int numBuildingHits = Physics.OverlapBoxNonAlloc(position, size / 2f + new Vector3(0.2f, 0f, 0.2f),
                    _overlapBuffer, rotation, Physics.AllLayers, QueryTriggerInteraction.Collide);
                for (int i = 0; i < numBuildingHits; i++)
                {
                    Collider hit = _overlapBuffer[i];
                    if (hit == null || IsSidewalkCollider(hit))
                        continue;

                    if (HasRoadsideObjectType(hit.transform))
                        return false;
                }

                return true;
            }

            // Expand the check area slightly to avoid tight overlaps
            Vector3 halfExtents = (size / 2f) + new Vector3(buffer, 0, buffer);

            // Use OverlapBox to detect potential collisions
            SyncPlacementPhysics();
            int numHits = Physics.OverlapBoxNonAlloc(position, halfExtents, _overlapBuffer, rotation,
                Physics.AllLayers, QueryTriggerInteraction.Collide);

            for (int i = 0; i < numHits; i++)
            {
                Collider hit = _overlapBuffer[i];
                if (hit == null || IsSidewalkCollider(hit))
                    continue;

                // Ignore objects that are not roads or buildings
                if (HasBuildingType(hit.transform) || IsRoadSurfaceCollider(hit))
                {
                    return false; // Space is NOT free
                }

            }
            return true; // Space is free
        }

        private bool IsSidewalkCollider(Collider collider)
        {
            for (Transform current = collider.transform; current != null; current = current.parent)
            {
                if (current.name.IndexOf("sidewalk", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;

                MeshFilter meshFilter = current.GetComponent<MeshFilter>();
                if (meshFilter != null && meshFilter.sharedMesh != null &&
                    meshFilter.sharedMesh.name.IndexOf("sidewalk", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        private bool IsRoadSurfaceCollider(Collider collider)
        {
            if (collider == null || IsSidewalkCollider(collider))
                return false;

            for (Transform current = collider.transform; current != null; current = current.parent)
            {
                if (current.GetComponent<UrbanArchitectRoad>() != null)
                    return true;
                if (current.GetComponent<UrbanSpline>() != null)
                    break;

                string objectName = current.name;
                if (objectName.IndexOf("road", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    objectName.IndexOf("intersection", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;

                MeshFilter meshFilter = current.GetComponent<MeshFilter>();
                if (meshFilter == null || meshFilter.sharedMesh == null)
                    continue;

                string meshName = meshFilter.sharedMesh.name;
                if (meshName.IndexOf("road", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    meshName.IndexOf("intersection", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        private bool IsMeshOnTerrainCollider(Collider collider)
        {
            if (collider == null) return false;

            for (Transform current = collider.transform; current != null; current = current.parent)
            {
                if (current.name.StartsWith("Mesh On Terrain"))
                    return true;
            }

            return false;
        }

        // Check if the given object or its parent has a BuildingType component
        private bool HasBuildingType(Transform transform)
        {
            return transform.GetComponentInParent<BuildingType>() != null;
        }

        private bool HasRoadsideObjectType(Transform transform)
        {
            BuildingType type = transform.GetComponentInParent<BuildingType>();
            return type != null && type.isRoadsideObject;
        }















        public void RemoveCity()
        {

            smoothIt = GetComponent<Smoothit>();





            TerrainRestore();

            //clear nodes
            nodes.Clear();
            activeNodes.Clear();




        }


















        #endregion























        private void OnDrawGizmos()
        {

            if (cityGenerator == null)
            {
                cityGenerator = GetComponent<CityGenerator>();
            }



            if (cityGenerator.roadGraph == null)
            {
                cityGenerator.gameObject.AddComponent<GraphModel.Graph>();
                cityGenerator.roadGraph = GetComponent<GraphModel.Graph>();



                //test

            }

            if (cityGenerator.roadGraph != null)
            {
                if (cityGenerator.previewRoads)
                {
                    if (cityGenerator.roadGraph.MajorEdges.Count > 0)
                    {
                        // Use for loop instead of foreach for major edges
                        for (int i = 0; i < cityGenerator.roadGraph.MajorEdges.Count; i++)
                        {
                            Edge edge = cityGenerator.roadGraph.MajorEdges[i];
                            Vector3 NodeA = GetPosHeightOnTerrain(new(edge.NodeA.X * 10f, 0, edge.NodeA.Y * 10f));
                            Vector3 NodeB = GetPosHeightOnTerrain(new(edge.NodeB.X * 10f, 0, edge.NodeB.Y * 10f));
                            NodeA.y += 100;
                            NodeB.y += 100;

                            Gizmos.color = Color.blue;
                            if (roadsBounds.Contains(NodeA) && roadsBounds.Contains(NodeB))
                            {
                                Gizmos.DrawLine(NodeA, NodeB);
                            }
                        }
                    }

                    if (cityGenerator.roadGraph.MinorEdges.Count > 0)
                    {
                        // Use for loop instead of foreach for minor edges
                        for (int i = 0; i < cityGenerator.roadGraph.MinorEdges.Count; i++)
                        {
                            Edge edge = cityGenerator.roadGraph.MinorEdges[i];
                            Vector3 NodeA = GetPosHeightOnTerrain(new(edge.NodeA.X * 10f, 0, edge.NodeA.Y * 10f));
                            Vector3 NodeB = GetPosHeightOnTerrain(new(edge.NodeB.X * 10f, 0, edge.NodeB.Y * 10f));
                            NodeA.y += 100;
                            NodeB.y += 100;

                            Gizmos.color = Color.red;
                            if (roadsBounds.Contains(NodeA) && roadsBounds.Contains(NodeB))
                            {
                                Gizmos.DrawLine(NodeA, NodeB);
                            }
                        }
                    }
                }
            }
        }



    }






}
namespace RickysSoftware
{

    public class CenterBoolPair
    {
        public Vector3 Center;
        public float width;
        public List<Vector3> pair1 = new();
        public List<Vector3> pair2 = new();
        public List<Vector3> pair3 = new();
        public List<Vector3> pair4 = new();
        public UrbanCurve curve; // null = straight segment
        public bool main;
        public bool buildIntersection;
        public Node Node;
        public GraphModel.Edge edge1;
        public GraphModel.Edge edge2;
        public List<Vector3> arcPoints = new();

    }
}
namespace RickysSoftware
{

    public class NodeToV3
    {

        public bool mainRoad;
        public Node node;
        public Vector3 nodeWorldPosition;
        public GameObject gameObject;
    }
}
