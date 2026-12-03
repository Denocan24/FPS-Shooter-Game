using System.Collections;
using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

namespace RickysSoftware
{
    [ExecuteAlways]
    public class BuildingType : MonoBehaviour
    {
        public Vector3 size;
        [HideInInspector] public bool sizeIsLocal;
        public float BuildingHeightOffset;
        public float BWidth;
        public List<Collider> buildingColliders;
        public Vector3 Center;
        public float HeightoffsetForBaseMesh;
        [Header("Building Base")]
        [SerializeField] private Material buildingBaseMaterial;
        [SerializeField, Min(.05f)] private float minimumBaseDepth = .5f;
        public float widthForDriveway;
        public float widthForWalkway;
        public float widthForParkinglot;
        public Material drivewayMaterial;
        public Material walkwayMaterial;
        public Material parkingLotMaterial;

        [Range(-15, 100)]
        public float distanceFromRoad;

        public float ID;
        [HideInInspector] public bool isProceduralGeneratedBuilding;

        [Range(0, 360)]
        public float YRotationOffset;

        [HideInInspector]
        public float heightOfRoad;

        public bool gizmosOff = true;

        [HideInInspector]
        public bool isRoadsideObject;

        [HideInInspector]
        public bool isSign;

        [HideInInspector]
        public bool isSideObject;

        [HideInInspector]
        public int roadsideObjectKind;

        [HideInInspector]
        public bool roadsideHeightOffsetApplied;

        [HideInInspector]
        public bool fits;

        [HideInInspector]
        public GameObject Fence;

        // -------------------------
        // Node-based layout editing
        // -------------------------
        public enum NodeSet
        {
            Driveway,
            Walkway,
            ParkingLot
        }

        [Header("Node Editing")]
        public NodeSet activeNodeSet = NodeSet.Driveway;

        [Tooltip("If true, nodes are placed on a flat plane at nodePlaneY (or heightOfRoad if useHeightOfRoadForNodePlane is true). If false, tries Physics.Raycast first, and falls back to the plane.")]
        public bool useRaycastForPlacement = true;

        public bool useHeightOfRoadForNodePlane = true;

        [Tooltip("Used if useHeightOfRoadForNodePlane is false, or if heightOfRoad is not set.")]
        public float nodePlaneY = 0f;

        [Tooltip("Gizmo/handle size for nodes (in world units).")]
        public float nodeRadius = 0.35f;

        [Tooltip("Draw connecting lines between consecutive nodes.")]
        public bool drawNodeLines = true;

        [Header("Node Lists (stored in local space)")]
        public List<Vector3> drivewayNodes = new List<Vector3>();
        public List<Vector3> walkwayNodes = new List<Vector3>();
        public List<Vector3> parkingLotNodes = new List<Vector3>();

        private BoxCollider _box;
        private const string BoundsColliderName = "UA Bounds Collider";
        private bool colliderAlignmentApplied;

        private void Reset()
        {
            RefreshBoundsFromRenderers();
            EnsureBuildingBase();
        }

        private void OnEnable()
        {
            // In edit mode Start() may not run when you expect, so ensure ID exists.
            if (ID == 0)
                ID = Random.Range(1, 10000000);

            EnsureCollider();
            ApplyColliderSettings();
            EnsureMeshColliders();
        }

        private void Start()
        {
            if (ID == 0)
                ID = Random.Range(1, 10000000);
        }

        private void OnValidate()
        {
            _box = GetComponent<BoxCollider>();
            if (_box != null)
            {
                _box.isTrigger = true;
                _box.center = Center;
                _box.size = size;
            }
        }

        private void Update()
        {
            EnsureCollider();
        }

        private void EnsureCollider()
        {
            Transform holder = transform.Find(BoundsColliderName);
            if (holder != null) DestroyBaseObject(holder.gameObject);

            AlignRootToBuildingMesh();
            _box = GetComponent<BoxCollider>();
            if (_box == null) _box = gameObject.AddComponent<BoxCollider>();
            _box.isTrigger = true;
        }

        private void ApplyColliderSettings()
        {
            if (_box == null) return;
            MeshFilter[] filters = GetComponentsInChildren<MeshFilter>(true);
            Bounds bounds = default;
            bool found = false;
            Transform baseRoot = transform.Find("Base_UA");
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter filter = filters[i];
                if (filter == null || filter.sharedMesh == null || baseRoot != null && filter.transform.IsChildOf(baseRoot)) continue;
                Vector3[] vertices = filter.sharedMesh.vertices;
                for (int vertex = 0; vertex < vertices.Length; vertex++)
                {
                    Vector3 point = transform.InverseTransformPoint(filter.transform.TransformPoint(vertices[vertex]));
                    if (!found) { bounds = new Bounds(point, Vector3.zero); found = true; }
                    else bounds.Encapsulate(point);
                }
            }
            if (!found) return;
            Center = bounds.center;
            size = bounds.size;
            _box.center = Center;
            _box.size = size;
        }

        private void AlignRootToBuildingMesh()
        {
            if (colliderAlignmentApplied) return;
            MeshRenderer[] renderers = GetComponentsInChildren<MeshRenderer>(true);
            MeshRenderer primary = null;
            float largestVolume = 0f;
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer renderer = renderers[i];
                if (renderer == null || renderer.gameObject.name == "Base_UA") continue;
                Vector3 dimensions = renderer.bounds.size;
                float volume = dimensions.x * dimensions.y * dimensions.z;
                if (volume <= largestVolume) continue;
                primary = renderer;
                largestVolume = volume;
            }
            if (primary == null) return;

            float yaw = primary.transform.eulerAngles.y;
            if (Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, yaw)) < .01f)
            {
                colliderAlignmentApplied = true;
                return;
            }

            Transform[] children = new Transform[transform.childCount];
            Vector3[] positions = new Vector3[children.Length];
            Quaternion[] rotations = new Quaternion[children.Length];
            for (int i = 0; i < children.Length; i++)
            {
                children[i] = transform.GetChild(i);
                positions[i] = children[i].position;
                rotations[i] = children[i].rotation;
            }

            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            for (int i = 0; i < children.Length; i++) children[i].SetPositionAndRotation(positions[i], rotations[i]);
            colliderAlignmentApplied = true;
        }

        private void EnsureMeshColliders()
        {
            if (isSideObject || isSign || isRoadsideObject) return;

            buildingColliders ??= new List<Collider>();
            LODGroup lodGroup = GetComponentInChildren<LODGroup>(true);
            if (lodGroup != null)
            {
                LOD[] lods = lodGroup.GetLODs();
                if (lods.Length > 0)
                {
                    for (int i = 0; i < lods[0].renderers.Length; i++)
                        EnsureMeshCollider(lods[0].renderers[i]);
                    return;
                }
            }

            MeshRenderer[] renderers = GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++) EnsureMeshCollider(renderers[i]);
        }

        private void EnsureMeshCollider(Renderer renderer)
        {
            if (renderer == null || renderer.transform == transform || renderer.name == "Base_UA") return;
            if (!renderer.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null) return;

            MeshCollider collider = renderer.GetComponent<MeshCollider>();
            if (collider == null) collider = renderer.gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = filter.sharedMesh;
            collider.convex = false;
            collider.isTrigger = false;
            if (!buildingColliders.Contains(collider)) buildingColliders.Add(collider);
        }

        public GameObject EnsureBuildingBase(Material material = null)
        {
            return GenerateBuildingBaseMeshes(material, false, out _);
        }

        public bool ConfigureBuildingBaseForTerrain(Material material = null)
        {
            GenerateBuildingBaseMeshes(material, true, out bool foundTerrain);
            return foundTerrain;
        }

        public void RemoveBuildingBase()
        {
            GameObject baseObject = FindBuildingBase();
            if (baseObject != null) DestroyBaseObject(baseObject);
        }

        private GameObject FindBuildingBase()
        {
            Transform child = transform.Find("Base_UA");
            return child != null ? child.gameObject : null;
        }

        private GameObject GenerateBuildingBaseMeshes(Material material, bool fitTerrain, out bool foundTerrain)
        {
            RemoveBuildingBase();
            GameObject root = new("Base_UA");
            root.transform.SetParent(transform, false);
            if (material != null) buildingBaseMaterial = material;
            if (buildingBaseMaterial == null)
            {
                UrbanArchitectGenerator generator = FindFirstObjectByType<UrbanArchitectGenerator>();
                if (generator != null) buildingBaseMaterial = generator.Base;
            }
            Material selectedMaterial = buildingBaseMaterial;
            MeshFilter[] filters = GetComponentsInChildren<MeshFilter>(true);
            float buildingBottom = GetLowestMeshVertex(filters);
            float baseTolerance = Mathf.Max(.1f, size.y * .01f);
            foundTerrain = !fitTerrain;
            int partIndex = 0;
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter filter = filters[i];
                if (filter == null || filter.sharedMesh == null || filter.transform.IsChildOf(root.transform)) continue;
                MeshRenderer sourceRenderer = filter.GetComponent<MeshRenderer>();
                if (sourceRenderer == null || !sourceRenderer.enabled) continue;

                List<Vector2> points = new();
                float topY = float.MaxValue;
                Vector3[] sourceVertices = filter.sharedMesh.vertices;
                for (int vertex = 0; vertex < sourceVertices.Length; vertex++)
                {
                    Vector3 local = transform.InverseTransformPoint(filter.transform.TransformPoint(sourceVertices[vertex]));
                    points.Add(new Vector2(local.x, local.z));
                    topY = Mathf.Min(topY, local.y);
                }
                if (topY > buildingBottom + baseTolerance) continue;

                List<Vector2> hull = BuildConvexHull(points);
                if (hull.Count < 3) continue;
                float depth = Mathf.Max(.05f, minimumBaseDepth);
                if (fitTerrain && TryGetDepthToTerrain(hull, topY, out float terrainDepth))
                {
                    depth = Mathf.Max(depth, terrainDepth);
                    foundTerrain = true;
                }

                Mesh mesh = CreateFootprintExtrusion(hull, topY + .05f, topY - depth);
                GameObject part = new($"Base Part {partIndex++}");
                part.transform.SetParent(root.transform, false);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer = part.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = selectedMaterial;
            }

            root.SetActive(foundTerrain);
            return root;
        }

        private float GetLowestMeshVertex(MeshFilter[] filters)
        {
            float lowest = float.MaxValue;
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter filter = filters[i];
                if (filter == null || filter.sharedMesh == null || filter.gameObject.name == "Base_UA") continue;
                Vector3[] vertices = filter.sharedMesh.vertices;
                for (int vertex = 0; vertex < vertices.Length; vertex++)
                {
                    float localY = transform.InverseTransformPoint(filter.transform.TransformPoint(vertices[vertex])).y;
                    if (localY < lowest) lowest = localY;
                }
            }
            return lowest;
        }

        private bool TryGetDepthToTerrain(List<Vector2> hull, float topY, out float depth)
        {
            float lowestTerrain = float.MaxValue;
            bool found = false;
            for (int i = 0; i < hull.Count; i++)
            {
                Vector3 world = transform.TransformPoint(new Vector3(hull[i].x, topY, hull[i].y));
                Terrain terrain = UrbanTerrainUtility.GetTerrainByPos(world);
                if (terrain == null) continue;
                lowestTerrain = Mathf.Min(lowestTerrain, terrain.SampleHeight(world) + terrain.transform.position.y);
                found = true;
            }

            float verticalScale = Mathf.Max(.001f, Mathf.Abs(transform.lossyScale.y));
            float topWorldY = transform.TransformPoint(new Vector3(0f, topY, 0f)).y;
            depth = found ? (topWorldY - lowestTerrain + .25f) / verticalScale : 0f;
            return found;
        }

        private static List<Vector2> BuildConvexHull(List<Vector2> points)
        {
            points.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            List<Vector2> unique = new();
            for (int i = 0; i < points.Count; i++)
                if (unique.Count == 0 || (points[i] - unique[unique.Count - 1]).sqrMagnitude > .0001f) unique.Add(points[i]);
            if (unique.Count < 3) return unique;

            List<Vector2> hull = new();
            for (int pass = 0; pass < 2; pass++)
            {
                int start = hull.Count;
                for (int i = 0; i < unique.Count; i++)
                {
                    Vector2 point = pass == 0 ? unique[i] : unique[unique.Count - 1 - i];
                    while (hull.Count >= start + 2 && Cross(hull[hull.Count - 1] - hull[hull.Count - 2], point - hull[hull.Count - 1]) <= .001f)
                        hull.RemoveAt(hull.Count - 1);
                    hull.Add(point);
                }
                hull.RemoveAt(hull.Count - 1);
            }
            return hull;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        private static Mesh CreateFootprintExtrusion(List<Vector2> hull, float topY, float bottomY)
        {
            int count = hull.Count;
            const float uvScale = .25f;
            List<Vector3> vertices = new(count * 6);
            List<Vector2> uvs = new(count * 6);
            List<int> triangles = new((count - 2) * 6 + count * 6);

            int topStart = vertices.Count;
            for (int i = 0; i < count; i++)
            {
                vertices.Add(new Vector3(hull[i].x, topY, hull[i].y));
                uvs.Add(hull[i] * uvScale);
            }

            int bottomStart = vertices.Count;
            for (int i = 0; i < count; i++)
            {
                vertices.Add(new Vector3(hull[i].x, bottomY, hull[i].y));
                uvs.Add(hull[i] * uvScale);
            }
            for (int i = 1; i < count - 1; i++)
            {
                triangles.Add(topStart); triangles.Add(topStart + i + 1); triangles.Add(topStart + i);
                triangles.Add(bottomStart); triangles.Add(bottomStart + i); triangles.Add(bottomStart + i + 1);
            }

            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                float edgeLength = Vector2.Distance(hull[i], hull[next]) * uvScale;
                float wallHeight = Mathf.Abs(topY - bottomY) * uvScale;
                int side = vertices.Count;
                vertices.Add(new Vector3(hull[i].x, topY, hull[i].y));
                vertices.Add(new Vector3(hull[next].x, topY, hull[next].y));
                vertices.Add(new Vector3(hull[i].x, bottomY, hull[i].y));
                vertices.Add(new Vector3(hull[next].x, bottomY, hull[next].y));
                uvs.Add(new Vector2(0f, wallHeight));
                uvs.Add(new Vector2(edgeLength, wallHeight));
                uvs.Add(Vector2.zero);
                uvs.Add(new Vector2(edgeLength, 0f));

                triangles.Add(side); triangles.Add(side + 1); triangles.Add(side + 2);
                triangles.Add(side + 1); triangles.Add(side + 3); triangles.Add(side + 2);
            }

            Mesh mesh = new() { name = "UA Building Footprint Base" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void RefreshBoundsFromRenderers()
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            Bounds localBounds = default;
            bool found = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || renderer.gameObject.name == "Base_UA") continue;
                Bounds bounds = renderer.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 point = transform.InverseTransformPoint(bounds.center + Vector3.Scale(bounds.extents, new Vector3(
                        (corner & 1) == 0 ? -1f : 1f,
                        (corner & 2) == 0 ? -1f : 1f,
                        (corner & 4) == 0 ? -1f : 1f)));
                    if (!found) { localBounds = new Bounds(point, Vector3.zero); found = true; }
                    else localBounds.Encapsulate(point);
                }
            }
            if (!found) return;
            Center = localBounds.center;
            size = localBounds.size;
            sizeIsLocal = true;
        }

        private static void DestroyBaseObject(Object value)
        {
            if (value == null) return;
            if (Application.isPlaying) Destroy(value); else DestroyImmediate(value);
        }

        public void AddNodeWorld(Vector3 worldPoint)
        {
            var list = GetActiveNodeList();
            Vector3 local = transform.InverseTransformPoint(worldPoint);
            list.Add(local);
        }

        public List<Vector3> GetActiveNodeList()
        {
            switch (activeNodeSet)
            {
                case NodeSet.Driveway: return drivewayNodes;
                case NodeSet.Walkway: return walkwayNodes;
                case NodeSet.ParkingLot: return parkingLotNodes;
                default: return drivewayNodes;
            }
        }

        public float GetNodePlaneY()
        {
            if (useHeightOfRoadForNodePlane && heightOfRoad != 0f)
                return heightOfRoad;

            return nodePlaneY;
        }

        private void OnDrawGizmosSelected()
        {
            
            var q = Quaternion.Euler(0, -YRotationOffset, 0);
            var fwd = q * Vector3.forward;
            var q2 = Quaternion.Euler(0, -YRotationOffset + 270, 0);

            if (!gizmosOff)
            {
                Gizmos.color = Color.yellow;
                //Gizmos.DrawLine(new Vector3(Center.x, 0, Center.z) + new Vector3(distanceFromRoad, 0, 0), new Vector3(distanceFromRoad, 0, 50));
                Gizmos.color = Color.grey;
                //Gizmos.DrawLine(new Vector3(Center.x, 0, Center.z) + new Vector3(-9f + distanceFromRoad, 0, 0), new Vector3(-9f + distanceFromRoad, 0, 50));
                //Gizmos.DrawLine(new Vector3(Center.x, 0, Center.z) + new Vector3(+9f + distanceFromRoad, 0, 0), new Vector3(+9f + distanceFromRoad, 0, 50));
                Gizmos.matrix = Matrix4x4.Rotate(q);
                Gizmos.color = Color.blue;
                Gizmos.DrawSphere(fwd * size.z* distanceFromRoad/2, 4);
                Gizmos.matrix = Matrix4x4.Rotate(q2);
                Gizmos.color = Color.cyan;
            }

            // Node gizmos (green)
            DrawNodeGizmos(drivewayNodes);
            DrawNodeGizmos(walkwayNodes);
            DrawNodeGizmos(parkingLotNodes);
        }

        private void DrawNodeGizmos(List<Vector3> nodesLocal)
        {
            if (nodesLocal == null || nodesLocal.Count == 0) return;

            Gizmos.color = Color.green;

            Vector3 prev = transform.TransformPoint(nodesLocal[0]);
            Gizmos.DrawSphere(prev, nodeRadius);

            for (int i = 1; i < nodesLocal.Count; i++)
            {
                Vector3 p = transform.TransformPoint(nodesLocal[i]);
                Gizmos.DrawSphere(p, nodeRadius);

                if (drawNodeLines)
                    Gizmos.DrawLine(prev, p);

                prev = p;
            }
        }
    }
}

#if UNITY_EDITOR

namespace RickysSoftware
{
    [CustomEditor(typeof(BuildingType))]
    public class BuildingTypeEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            BuildingType building = (BuildingType)target;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Building Base", EditorStyles.boldLabel);
            if (GUILayout.Button("Create / Update Base"))
            {
                EditBase(building, true);
            }
            if (GUILayout.Button("Remove Base"))
            {
                EditBase(building, false);
            }
        }

        private static void EditBase(BuildingType building, bool create)
        {
            if (EditorUtility.IsPersistent(building))
            {
                string path = AssetDatabase.GetAssetPath(building);
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    BuildingType prefabBuilding = root.GetComponentInChildren<BuildingType>(true);
                    if (prefabBuilding == null) return;
                    if (create) prefabBuilding.EnsureBuildingBase(); else prefabBuilding.RemoveBuildingBase();
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
                return;
            }

            Undo.RegisterFullObjectHierarchyUndo(building.gameObject, create ? "Create Building Base" : "Remove Building Base");
            if (create) building.EnsureBuildingBase(); else building.RemoveBuildingBase();
            EditorUtility.SetDirty(building);
            PrefabUtility.RecordPrefabInstancePropertyModifications(building);
        }

        private void OnSceneGUI()
        {
            var bt = (BuildingType)target;
            Event e = Event.current;

            // Don�t interfere with normal scene navigation (Alt is used for orbit).
            bool wantsAdd = e != null
                            && e.control
                            && !e.alt
                            && e.type == EventType.MouseDown
                            && e.button == 0;

            // Prevent selection when Ctrl is held (so clicks place nodes instead of selecting things)
            if (e != null && e.control && !e.alt && e.type == EventType.Layout)
            {
                HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
            }

            // Draw a small label showing what we're editing
            Handles.color = Color.green;
            Handles.BeginGUI();
            GUILayout.BeginArea(new Rect(10, 10, 260, 60), "BuildingType Node Edit", GUI.skin.window);
            GUILayout.Label($"Active: {bt.activeNodeSet}");
            GUILayout.Label("Ctrl + LMB: add node (green)");
            GUILayout.EndArea();
            Handles.EndGUI();

            // Add node
            if (wantsAdd)
            {
                if (TryGetPlacementPoint(bt, e.mousePosition, out Vector3 worldPoint))
                {
                    Undo.RecordObject(bt, $"Add {bt.activeNodeSet} Node");
                    bt.AddNodeWorld(worldPoint);
                    EditorUtility.SetDirty(bt);
                    SceneView.RepaintAll();
                    e.Use();
                }
            }

            // Optional: draw handle caps for all nodes (green), even if gizmos are off
            DrawHandlesForNodes(bt.drivewayNodes, bt, "D", new Color(.15f, 1f, .2f));
            DrawHandlesForNodes(bt.walkwayNodes, bt, "W", new Color(.1f, .75f, 1f));
            DrawHandlesForNodes(bt.parkingLotNodes, bt, "P", new Color(1f, .7f, .1f));
        }

        private static void DrawHandlesForNodes(List<Vector3> nodesLocal, BuildingType bt, string prefix, Color color)
        {
            if (nodesLocal == null || nodesLocal.Count == 0) return;

            Handles.color = color;
            Vector3 previous = bt.transform.TransformPoint(nodesLocal[0]);

            for (int i = 0; i < nodesLocal.Count; i++)
            {
                Vector3 wp = bt.transform.TransformPoint(nodesLocal[i]);
                float size = Mathf.Max(bt.nodeRadius * 2f, HandleUtility.GetHandleSize(wp) * .08f);
                Handles.SphereHandleCap(0, wp, Quaternion.identity, size, EventType.Repaint);
                Handles.Label(wp + Vector3.up * size, prefix + (i + 1));
                if (bt.drawNodeLines && i > 0) Handles.DrawAAPolyLine(3f, previous, wp);
                previous = wp;
            }
        }

        private static bool TryGetPlacementPoint(BuildingType bt, Vector2 mousePosition, out Vector3 worldPoint)
        {
            Ray ray = HandleUtility.GUIPointToWorldRay(mousePosition);

            // 1) Try raycast (if enabled)
            if (bt.useRaycastForPlacement)
            {
                if (Physics.Raycast(ray, out RaycastHit hit, 10000f))
                {
                    worldPoint = hit.point;
                    return true;
                }
            }

            // 2) Fallback to plane at configured Y
            float y = bt.GetNodePlaneY();
            Plane plane = new Plane(Vector3.up, new Vector3(0f, y, 0f));
            if (plane.Raycast(ray, out float enter))
            {
                worldPoint = ray.GetPoint(enter);
                return true;
            }

            worldPoint = default;
            return false;
        }
    }
}
#endif
