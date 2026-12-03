using System.Collections.Generic;
using System.Threading;
using BlockGeneration;
using GraphModel;
using MeshGeneration;
using RoadGeneration;
using BlockDivision;
using Services;
using UnityEngine;
using System;
using RickysSoftware;
using System.IO;
using System.Linq;




namespace Szuszi
{
    [System.Serializable]
    public class BoundsBools
    {
        public bool sideWalks;
        public Bounds bounds;

    }
    [ExecuteAlways]

    public class CityGenerator : MonoBehaviour
    {
       private System.Random randSeed;
        public bool previewRoads;
        public Vector3 WorldSize;
        [Min(0.1f)]
        [HideInInspector]
        public float generationSizeMultiplier = 10f;
        [Min(0.1f)]
        [Tooltip("Multiplier for the maximum generated major and minor road segments.")]
        public float roadGenerationDensityMultiplier = 1.5f;
        [Header("City Size")]
        [Tooltip("Set The Size of your City")]
        public Vector3 Size;
        public GraphModel.Graph roadGraph;
        [HideInInspector]
        public List<BlockNode> blockNodes; //Nodes of the Blocks
        [HideInInspector]
        public List<Block> blocks;
        private List<Block> thinnedBlocks;
        private List<Block> lots;
        public IReadOnlyList<Block> Lots => lots;
        [HideInInspector]
        public int rand;
        public MajorGenerator majorGen;
        public List<MinorGenerator> minorGen = new();
        public List<Edge> minorRoadsExisting = new();
        private List<Block> concaveBlocks;
        private List<Block> convexBlocks;
        private List<BlockMesh> blockMeshes;
        private List<BoundingRectangle> boundingRectangles;
        private readonly RaycastHit[] curbCastHits = new RaycastHit[32];
        private float blockHeight = 10f;
        [HideInInspector]
        public List<BoundsBools> boundsHistory = new();
        [HideInInspector]
        public List<BoundsBools> boundsHistory2 = new();





        public int mapSize = 100;

        [Header("Seed")]
        public int seed = 13;
        public bool RandomSeed;
        [HideInInspector]
        public GameObject GO;

        [Header("Major Road generation")]
        [Range(0.0f, 20f)]
        public int maxDegreeInCurves = 0;
        [Range(0.0f, 0.1f)]
        public float branchingProbability = 0.075f;

        [Header("Minor Road generation")]
        [Range(0.02f, 0.2f)]
        public float crossingDeletionProbability = 0.1f;

        [Header("Maximum Number of Roads")]
        public int maxMajorRoad = 2000;
        public int maxMinorRoad = 10000;

        // [Header("Thickness of Roads")]
        // *** CHANGE: Standardized road width - both major and minor use the same thickness ***
        // This ensures consistent road widths throughout the city
        [Range(0.1f, 2.5f)]
        [HideInInspector]
        [Tooltip("Standardized road thickness - used for both major and minor roads")]
        public float majorThickness = 2f;
        [Range(0.1f, 2.5f)]

        [HideInInspector]
        public float minorThickness = 2f; // *** CHANGED: Now same as majorThickness for uniform widths ***
        
        // *** NEW: Flag to control whether manual nodes should be preserved during generation ***
        [HideInInspector]
        public bool preserveManualNodes = true;

        //  [Header("Sidewalk generation")]
        [Range(0.1f, 1f)]
        [HideInInspector]

        public float sidewalkThickness = 0.5f;

        [HideInInspector]

        public float minBuildHeight = 2;
        [HideInInspector]

        public float maxBuildHeight = 15;

        //  [Header("Gizmos")]
        [HideInInspector]

        public bool drawRoadNodes;
        [HideInInspector]
        public bool drawRoads = true;
        [HideInInspector]
        public bool drawBlockNodes;
        [HideInInspector]
        public bool drawBlocks = true;
        [HideInInspector]
        public bool drawThinnedBlocks;
        [HideInInspector]
        public bool drawConvexBlocks;
        [HideInInspector]
        public bool drawConcaveBlocks;
        [HideInInspector]
        public bool drawTriangulatedMeshes;
        [HideInInspector]
        public bool drawBoundingBoxes;
        [HideInInspector]
        public bool drawLots = true;
        [HideInInspector]
        Roader roader;
        [HideInInspector]
        public UrbanArchitectGenerator urbanArchitectGenerator;

        //Event to call, when the generation is ready
        [HideInInspector]
        public bool genReady;
        [HideInInspector]
        public bool genDone;




        public bool CheckAllBounds(Vector3 point, List<BoundsBools> AllBounds)
        {
            bool check = false;

            foreach (BoundsBools bounds in AllBounds)
            {
                if (bounds.bounds.Contains(point) && bounds.sideWalks)
                {
                    return true;
                }
            }

            return check;
        }

        public void StartAgain(bool manual)
        {
            
            minorGen.Clear();

            genDone = false;
            genReady = false;
            
            
            if (RandomSeed)
            {
                seed = UnityEngine.Random.Range(0, 999999);
               
            }

            //only if manual is false
            if (!manual)
            {
                // Clear the road graph
                //roadGraph.ClearGraphData();
            }

            ThreadProcOverExisting();
        }
        private readonly float scaleX;
        private readonly float scaleY;
        private Vector3 WorldSizeFactor;
        void Update()
        {
           
           
            if (roader == null)
            {
                roader = GetComponent<Roader>();
            }

            if (roadGraph == null)
            {
                roadGraph = GetComponent<GraphModel.Graph>();
            }

            if(urbanArchitectGenerator == null)
            {
             urbanArchitectGenerator = GetComponent<UrbanArchitectGenerator>();
            }



            Size.y = 11000;
            if (WorldSize.x > WorldSize.z)
            {
                mapSize = (int)WorldSize.x / 15;

            }
            if (WorldSize.z > WorldSize.x)
            {
                mapSize = (int)WorldSize.z / 15;

            }
            if (WorldSize.z == WorldSize.x)
            {
                mapSize = (int)WorldSize.z / 15;

            }


            GetComponent<UrbanArchitectGenerator>().mapSize = Size;
            if (genReady && !genDone) //This make sure, that this will be only called once
            {
                genDone = true;

            }
        }
        private float GetBlockBoundaryThickness(Roader roader)
        {
            // Road graph coordinates use the configured world-to-node multiplier. Reserve the
            // road half-width and the sidewalk itself, but let its outer edge extend
            // beneath the building to avoid gaps at intersection corners.
            float thickness = roader.roadWidth * 0.15f;
            if (roader.SideWalks)
            {
                
            }

            return thickness;
        }

        private void ClearIntersectionFootprintPoints(List<Vector3> points, Roader roader)
        {
            float clearance = roader.roadWidth * 0.5f;
            if (roader.SideWalks)
            {
                clearance += roader.sideWalkWidth;
            }

            ClearIntersectionFootprintPoints(points, roadGraph.MajorNodes, clearance);
            ClearIntersectionFootprintPoints(points, roadGraph.MinorNodes, clearance);
        }

        private static void ClearIntersectionFootprintPoints(List<Vector3> points, List<Node> nodes, float clearance)
        {
            float clearanceSquared = clearance * clearance;
            foreach (Node node in nodes)
            {
                if (node.Edges.Count < 3)
                {
                    continue;
                }

                Vector3 intersectionCenter = new(node.X * 10f, 0f, node.Y * 10f);
                for (int pointIndex = 0; pointIndex < points.Count; pointIndex++)
                {
                    Vector3 offset = points[pointIndex] - intersectionCenter;
                    offset.y = 0f;
                    float distanceSquared = offset.sqrMagnitude;
                    if (distanceSquared <= 0.0001f || distanceSquared >= clearanceSquared)
                    {
                        continue;
                    }

                    points[pointIndex] = intersectionCenter + offset.normalized * clearance;
                }
            }
        }

       /// <summary>
       /// *** ENHANCED: Multi-threaded road generation with manual node preservation ***
       /// 
       /// KEY CHANGES:
       /// 1. Preserves manually placed nodes (from GraphNodeEditor) during auto-generation
       /// 2. Uses standardized road width for both major and minor roads
       /// 3. Manual nodes/edges are stored and restored after auto-generation
       /// </summary>
         public void StartThreadOverExistingAsync(float sideWalkHeight, float terrainClearance)
        {
            generationSizeMultiplier = 10;
            //override generationPos
            WorldSizeFactor = WorldSize;
            foreach(Terrain t in Terrain.activeTerrains)
            {
                WorldSize += t.terrainData.size ;
            }
           
            blockHeight = sideWalkHeight + terrainClearance - 0.1f;
            // *** NEW: Store manual nodes before clearing the graph ***
            // Manual nodes are those marked by GraphNodeEditor when user creates them via Ctrl+Click
            List<Node> manualMajorNodes = new();
            List<Node> manualMinorNodes = new();
            List<Edge> manualMajorEdges = new();
            List<Edge> manualMinorEdges = new();
            
            if (preserveManualNodes)
            {
                // Store nodes that were manually placed (draw=true indicates manually placed/visible)
                foreach (Node node in roadGraph.MajorNodes)
                {
                   
                    if (node.draw)
                    {
                        manualMajorNodes.Add(node);
                    }
                }
                foreach (Node node in roadGraph.MinorNodes)
                {
                   
                    if (node.draw)
                    {
                        manualMinorNodes.Add(node);
                    }
                }
                // Store edges connected to manual nodes
                foreach (Edge edge in roadGraph.MajorEdges)
                {
                    if ((edge.NodeA.draw || edge.NodeB.draw))
                    {
                        manualMajorEdges.Add(edge);
                    }
                }
                foreach (Edge edge in roadGraph.MinorEdges)
                {
                    if ((edge.NodeA.draw || edge.NodeB.draw))
                    {
                        manualMinorEdges.Add(edge);
                    }
                }
            }
            
            // Collect existing segments for generation
            List<RoadSegment> existingSegments = new();

            foreach (Edge edge in roadGraph.MinorEdges)
            {
                RoadSegment seg = new(edge.NodeA, edge.NodeB, 0) { minor = true };
                existingSegments.Add(seg);
                minorRoadsExisting.Add(edge);
            }
            foreach (Edge edge in roadGraph.MajorEdges)
            {
                RoadSegment seg = new(edge.NodeA, edge.NodeB, 0) { minor = false };
                existingSegments.Add(seg);
            }

            // Clear the road graph for regeneration
            roadGraph.MinorEdges.Clear();
            roadGraph.MajorEdges.Clear();
            roadGraph.MinorNodes.Clear();
            roadGraph.MajorNodes.Clear();
            randSeed = new System.Random(seed);
            // ROAD GENERATION
            majorGen = new MajorGenerator(
                randSeed, mapSize, Mathf.CeilToInt(maxMajorRoad * roadGenerationDensityMultiplier),
                maxDegreeInCurves, branchingProbability, roadGraph);
            if (existingSegments.Count > 0)
            {
                //majorGen.RunAgain(existingSegments);
                minorGen.Add(new MinorGenerator(
                   randSeed, mapSize, Mathf.CeilToInt(maxMinorRoad * roadGenerationDensityMultiplier), crossingDeletionProbability, roadGraph, existingSegments));
                minorGen[^1].Run();
            }
            else
            {
                
                majorGen.Run();
                minorGen.Add(new MinorGenerator(
                 randSeed, mapSize, Mathf.CeilToInt(maxMinorRoad * roadGenerationDensityMultiplier), crossingDeletionProbability, roadGraph, majorGen.GetRoadSegments()));
                minorGen[^1].Run();
            }
            

            // *** NEW: Restore manual nodes after auto-generation ***
            if (preserveManualNodes)
            {
                foreach (Node node in manualMajorNodes)
                {
                    if (!roadGraph.MajorNodes.Contains(node))
                    {
                        roadGraph.MajorNodes.Add(node);
                    }
                }
                foreach (Node node in manualMinorNodes)
                {
                    if (!roadGraph.MinorNodes.Contains(node))
                    {
                        roadGraph.MinorNodes.Add(node);
                    }
                }
                foreach (Edge edge in manualMajorEdges)
                {
                    if (!roadGraph.MajorEdges.Contains(edge))
                    {
                        roadGraph.MajorEdges.Add(edge);
                    }
                }
                foreach (Edge edge in manualMinorEdges)
                {
                    if (!roadGraph.MinorEdges.Contains(edge))
                    {
                        roadGraph.MinorEdges.Add(edge);
                    }
                }
                foreach (Node n in roadGraph.MajorNodes.Concat(roadGraph.MinorNodes))
                {
                    if (!n.StartYSet)
                    {
                        n.startY = 0f;
                        n.StartYSet = true;
                        //add to n.Y
                        n.Y += n.startY;
                    }
                    //now do the same for X
                    if (!n.StartXSet)
                    {
                        n.startX = 0f;
                        n.StartXSet = true;
                        //add to n.X
                        n.X += n.startX;
                    }
                }
            }

            // *** CHANGE: Use standardized thickness for both major and minor roads ***
            // This ensures uniform road widths throughout the city
            //BlockGenerator blockGen = new BlockGenerator(roadGraph, mapSize, standardizedThickness * scalefactor, standardizedThickness * scalefactor, blockHeight);
            //blockGen.Generate();
            //blockNodes = blockGen.BlockNodes;
            //blocks = blockGen.Blocks;
            //SIDEWALK GENERATION
            //blockGen.ThickenBlocks(sidewalkThickness);
            //thinnedBlocks = blockGen.ThinnedBlocks;


            //BLOCK DIVISION

            //BlockDivider blockDiv = new BlockDivider(rand, thinnedBlocks, lots);
            //blockDiv.DivideBlocks();
            //blockDiv.SetBuildingHeights(minBuildHeight, maxBuildHeight, blockHeight, mapSize);
            //boundingRectangles = blockDiv.BoundingRectangles;

            //BLOCK MESH GENERATION
            //MeshGenerator blockMeshGen = new MeshGenerator(blocks, blockHeight);
            //blockMeshGen.GenerateMeshes();
            //blockMeshes = blockMeshGen.BlockMeshes;

            //LOT MESH GENERATION
            //MeshGenerator lotMeshGen = new MeshGenerator(lots, blockHeight + blockHeight / 3);
            //lotMeshGen.GenerateMeshes();

            //convexBlocks = lotMeshGen.ConvexBlocks;
            //concaveBlocks = lotMeshGen.ConcaveBlocks;
            //lotMeshes = lotMeshGen.BlockMeshes;









            WorldSize = WorldSizeFactor;




            genReady = true;
        }

        public void ThreadProcOverExisting()
        {
            generationSizeMultiplier = 10;
            // Get Unity component values on main thread before starting background thread
            float sidewalkHeight = GetComponent<Roader>().sideWalkHeight;
            float terrainClearance = GetComponent<Roader>().terrainClearance;
            if (RandomSeed)
            {
                seed = UnityEngine.Random.Range(0, 999999);

            }
          // Start the method on a separate thread with captured values
             //System.Threading.Thread thread = new System.Threading.Thread(() => StartThreadOverExistingAsync(sidewalkHeight, terrainClearance));
             //thread.Start();
            
             StartThreadOverExistingAsync(sidewalkHeight, terrainClearance);

        }

        public void GenBlocks2(Vector3 NodeA, Vector3 NodeB, float width, float h)
        {
            

            
                Block block = new();
                //get forward direction
                Vector3 dir = (NodeA-NodeB).normalized;
            //get lerped position of nodes
            Vector3 LerpedA = Vector3.Lerp(NodeA, NodeB, 0f);
            Vector3 LerpedB = Vector3.Lerp(NodeA, NodeB, 1f);
            //get right direction
            Vector3 right = Vector3.Cross(dir, Vector3.up).normalized;
            block.Nodes.Add(new BlockNode(LerpedA.x + right.x * width / 2, LerpedA.z + right.z * width / 2));
            block.Nodes.Add(new BlockNode(LerpedA.x - right.x * width / 2, LerpedA.z - right.z * width / 2));
            block.Nodes.Add(new BlockNode(LerpedB.x - right.x * width / 2, LerpedB.z - right.z * width / 2));
            block.Nodes.Add(new BlockNode(LerpedB.x + right.x * width / 2, LerpedB.z + right.z * width / 2));
            //Convert block points back to graph space.
            foreach (BlockNode bn in block.Nodes)
            {
                bn.X /= 10f;
                bn.Y /= 10f;
            }
            
            block.Height = h;
                //add block
                blocks.Add(block);





        }

        public BoxCollider GenBoxCollider(Vector3 NodeA, Vector3 NodeB, float width, float height)
        {
            BoxCollider box = gameObject.AddComponent<BoxCollider>();

            box.center = Vector3.Lerp(NodeA, NodeB, 0.5f);

           
            box.size = new Vector3(width, height, Vector3.Distance(NodeA, NodeB));
            return box;





        }

        public void ToggleNodeType(Node node)
        {
            GraphModel.Graph graph = EnsureRoadGraph();
            

            bool wasMajor = graph.MajorNodes.Contains(node);

            if (wasMajor)
            {
                graph.MajorNodes.Remove(node);
                graph.MinorNodes.Add(node);
                ConvertConnectedEdges(node, true);
            }
            else
            {
                graph.MinorNodes.Remove(node);
                graph.MajorNodes.Add(node);
                ConvertConnectedEdges(node, false);
            }

            
        }

       public void ConvertConnectedEdges(Node node, bool majorToMinor)
        {
            GraphModel.Graph graph = EnsureRoadGraph();
            List<GraphModel.Edge> edgesToMove = new();

            if (majorToMinor)
            {
                foreach (var edge in graph.MajorEdges)
                {
                    if (edge.NodeA == node || edge.NodeB == node)
                        edgesToMove.Add(edge);
                }
                foreach (var edge in edgesToMove)
                {
                    graph.MajorEdges.Remove(edge);
                    graph.MinorEdges.Add(edge);
                }
            }
            else
            {
                foreach (var edge in graph.MinorEdges)
                {
                    if (edge.NodeA == node || edge.NodeB == node)
                        edgesToMove.Add(edge);
                }
                foreach (var edge in edgesToMove)
                {
                    graph.MinorEdges.Remove(edge);
                    graph.MajorEdges.Add(edge);
                }
            }
        }

        public void RedoEdges(List<Edge> minorRoadsExisting)
        {
            //Match the existing roads with the new ones
            for (int i = 0; i < roadGraph.MajorEdges.Count; i++)
            {
                Edge edge = roadGraph.MajorEdges[i];

                Node nodeA = new(edge.NodeA.X, edge.NodeA.Y);
                Node nodeB = new(edge.NodeB.X, edge.NodeB.Y);
                if (minorRoadsExisting.Contains(edge))
                {
                    roadGraph.MajorNodes.Remove(edge.NodeA);
                    roadGraph.MajorNodes.Remove(edge.NodeB);
                    roadGraph.MajorEdges.Remove(edge);
                    roadGraph.MajorEdges.TrimExcess();
                    roadGraph.MinorNodes.Add(nodeA);
                    roadGraph.MinorNodes.Add(nodeB);
                Edge newEdge = new(nodeA, nodeB);
                    roadGraph.MinorEdges.Add(newEdge);




                }

            }
        }

        public void GenBlocks()
        {
            Roader roader = GetComponent<Roader>();
            blockHeight = 0.5f + GetComponent<Roader>().terrainClearance - 0.1f;
            lots ??= new List<Block>();
            lots.Clear();

            // Use the same road-and-sidewalk clearance for major and minor roads.
            float boundaryThickness = GetBlockBoundaryThickness(roader);
            BlockGenerator blockGen = new(roadGraph, mapSize, boundaryThickness, boundaryThickness, blockHeight);
            blockGen.Generate();
            blockNodes = blockGen.BlockNodes;
            blocks = blockGen.Blocks;
            // Lots begin at the sidewalk outer edge, with no additional green-space inset.
            blockGen.ThickenBlocks(0f);
            thinnedBlocks = blockGen.ThinnedBlocks;

            //BLOCK DIVISION
            BlockDivider blockDiv = new(rand, thinnedBlocks, lots);
            blockDiv.DivideBlocks();
            blockDiv.SetBuildingHeights(minBuildHeight, maxBuildHeight, blockHeight, mapSize);
            boundingRectangles = blockDiv.BoundingRectangles;

            GenerateBlockSurfaceMeshes(roader);

        }

        private void GenerateBlockSurfaceMeshes(Roader roadGenerator)
        {
            GameObject existingParent = GameObject.Find("Blocks_P");
            if (existingParent != null)
                DestroyGeneratedObject(existingParent);

            if (roadGenerator == null || !roadGenerator.generateBlockSurfaces || blocks == null || blocks.Count == 0)
                return;

            MeshGenerator meshGenerator = new(blocks, blockHeight);
            meshGenerator.GenerateMeshes();
            blockMeshes = meshGenerator.BlockMeshes;
            if (blockMeshes == null || blockMeshes.Count == 0)
                return;

            List<Vector3> vertices = new();
            List<Vector2> uvs = new();
            List<int> triangles = new();
            const float graphToWorldScale = 10f;
            const float uvScale = 0.05f;
            const float maxColliderTriangleEdge = 200f;
            const int surfaceTriangleBudget = 1000000;
            bool surfaceTriangleBudgetExceeded = false;
            UrbanArchitectGenerator urbanGenerator = GetComponent<UrbanArchitectGenerator>();
            Bounds cityBounds = urbanGenerator != null
                ? urbanGenerator.roadsBounds
                : new Bounds(transform.position, new Vector3(mapSize, 10000f, mapSize));
            if (cityBounds.size.x <= 0f || cityBounds.size.z <= 0f)
                cityBounds = new Bounds(transform.position, new Vector3(mapSize, 10000f, mapSize));

            bool IsInsideCityBounds(Vector3 point)
            {
                return point.x >= cityBounds.min.x && point.x <= cityBounds.max.x &&
                    point.z >= cityBounds.min.z && point.z <= cityBounds.max.z;
            }

            void AddSurfaceTriangle(Vector3 a, Vector3 b, Vector3 c, int depth = 0)
            {
                if (surfaceTriangleBudgetExceeded || float.IsNaN(a.x) || float.IsInfinity(a.x) ||
                    float.IsNaN(a.y) || float.IsInfinity(a.y) || float.IsNaN(a.z) || float.IsInfinity(a.z) ||
                    float.IsNaN(b.x) || float.IsInfinity(b.x) || float.IsNaN(b.y) || float.IsInfinity(b.y) ||
                    float.IsNaN(b.z) || float.IsInfinity(b.z) || float.IsNaN(c.x) || float.IsInfinity(c.x) ||
                    float.IsNaN(c.y) || float.IsInfinity(c.y) || float.IsNaN(c.z) || float.IsInfinity(c.z))
                    return;

                float ab = (a - b).sqrMagnitude;
                float bc = (b - c).sqrMagnitude;
                float ca = (c - a).sqrMagnitude;
                float maxEdgeSquared = maxColliderTriangleEdge * maxColliderTriangleEdge;
                if (ab <= maxEdgeSquared && bc <= maxEdgeSquared && ca <= maxEdgeSquared)
                {
                    if (triangles.Count / 3 >= surfaceTriangleBudget)
                    {
                        surfaceTriangleBudgetExceeded = true;
                        return;
                    }
                    if (Vector3.Cross(b - a, c - a).y < 0f)
                        (b, c) = (c, b);

                    int start = vertices.Count;
                    vertices.Add(a);
                    vertices.Add(b);
                    vertices.Add(c);
                    uvs.Add(new Vector2(a.x, a.z) * uvScale);
                    uvs.Add(new Vector2(b.x, b.z) * uvScale);
                    uvs.Add(new Vector2(c.x, c.z) * uvScale);
                    triangles.Add(start);
                    triangles.Add(start + 1);
                    triangles.Add(start + 2);
                    return;
                }

                // Never emit an oversized collider triangle. Extremely malformed
                // block geometry is discarded rather than passed to PhysX.
                if (depth >= 32)
                    return;

                if (ab >= bc && ab >= ca)
                {
                    Vector3 midpoint = (a + b) * 0.5f;
                    AddSurfaceTriangle(a, midpoint, c, depth + 1);
                    AddSurfaceTriangle(midpoint, b, c, depth + 1);
                }
                else if (bc >= ca)
                {
                    Vector3 midpoint = (b + c) * 0.5f;
                    AddSurfaceTriangle(a, b, midpoint, depth + 1);
                    AddSurfaceTriangle(a, midpoint, c, depth + 1);
                }
                else
                {
                    Vector3 midpoint = (c + a) * 0.5f;
                    AddSurfaceTriangle(a, b, midpoint, depth + 1);
                    AddSurfaceTriangle(midpoint, b, c, depth + 1);
                }
            }

            foreach (BlockMesh blockMesh in blockMeshes)
            {
                if (blockMesh?.Triangles == null)
                    continue;

                foreach (Triangle triangle in blockMesh.Triangles)
                {
                    Vector3 a = new(triangle.A.x * graphToWorldScale, 0f, triangle.A.z * graphToWorldScale);
                    Vector3 b = new(triangle.B.x * graphToWorldScale, 0f, triangle.B.z * graphToWorldScale);
                    Vector3 c = new(triangle.C.x * graphToWorldScale, 0f, triangle.C.z * graphToWorldScale);
                    if (!IsInsideCityBounds(a) || !IsInsideCityBounds(b) || !IsInsideCityBounds(c))
                        continue;
                    AddSurfaceTriangle(a, b, c);
                }
            }

            if (surfaceTriangleBudgetExceeded || vertices.Count == 0)
                return;

            Mesh surfaceMesh = new()
            {
                name = "Block Surface Mesh",
                indexFormat = vertices.Count > 65535
                    ? UnityEngine.Rendering.IndexFormat.UInt32
                    : UnityEngine.Rendering.IndexFormat.UInt16
            };
            surfaceMesh.SetVertices(vertices);
            surfaceMesh.SetUVs(0, uvs);
            surfaceMesh.SetTriangles(triangles, 0);
            surfaceMesh.RecalculateNormals();
            surfaceMesh.RecalculateBounds();

            GameObject parent = new("Blocks_P");
            roadGenerator.CreateConformingBlockSurface(surfaceMesh, parent.transform);
        }

        public void EnsureBlockSurfaceMeshes()
        {
            if (GameObject.Find("Blocks_P") == null && blocks != null && blocks.Count > 0)
                GenerateBlockSurfaceMeshes(GetComponent<Roader>());
        }

        public void GenBlockCustom()
        {
            blockHeight = GetComponent<Roader>().sideWalkHeight + GetComponent<Roader>().terrainClearance - 0.1f;

            // BLOCK GENERATION
            
          
            
          
           
            //SIDEWALK GENERATION
            //blockGen.ThickenBlocks(sidewalkThickness);
            //thinnedBlocks = blockGen.ThinnedBlocks;


            //BLOCK DIVISION

            //BlockDivider blockDiv = new BlockDivider(rand, thinnedBlocks, lots);
            //blockDiv.DivideBlocks();
            //blockDiv.SetBuildingHeights(minBuildHeight, maxBuildHeight, blockHeight, mapSize);
            //boundingRectangles = blockDiv.BoundingRectangles;

            //BLOCK MESH GENERATION
            
            MeshGenerator blockMeshGen = new(blocks, blockHeight);
            blockMeshGen.GenerateMeshes();
            //add to block meshes list
            blockMeshes ??= new();
            blockMeshes.AddRange(blockMeshGen.BlockMeshes);

        }

        public void GenerateBlocksNow(Vector3 NodeA, Vector3 NodeB, float width, float h)
        {
            GenBlocks2(NodeA, NodeB, width, h);

        }
        public void ClearBlockMeshes()
        {
            blockMeshes?.Clear();
            GameObject blockParent = GameObject.Find("Blocks_P");
            if (blockParent != null)
                DestroyGeneratedObject(blockParent);
        }

        public void ThreadProc2()
        {
            blockHeight = GetComponent<Roader>().sideWalkHeight + GetComponent<Roader>().terrainClearance;





            // BLOCK GENERATION
            BlockGenerator blockGen = new(roadGraph, mapSize, minorThickness, minorThickness, blockHeight);
            blockGen.Generate();
            blockNodes = blockGen.BlockNodes;
            blocks = blockGen.Blocks;
            //SIDEWALK GENERATION
            blockGen.ThickenBlocks(sidewalkThickness);
            thinnedBlocks = blockGen.ThinnedBlocks;

            //BLOCK DIVISION
            System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();

            BlockDivider blockDiv = new(rand, thinnedBlocks, lots);
            blockDiv.DivideBlocks();
            //blockDiv.SetBuildingHeights(minBuildHeight, maxBuildHeight, blockHeight, mapSize);
            boundingRectangles = blockDiv.BoundingRectangles;

            //LOT GENERATION TIME, LOT COUNT
            sw.Stop();


            //BLOCK MESH GENERATION
            MeshGenerator blockMeshGen = new(blocks, blockHeight);
            blockMeshGen.GenerateMeshes();
            blockMeshes = blockMeshGen.BlockMeshes;



            genReady = true;
        }

        private void EnsureGraphConnectivity()
        {
            if (roadGraph == null)
                return;

            roadGraph.MajorNodes.RemoveAll(node => node == null || node.Edges == null || node.Edges.Count == 0);
            roadGraph.MinorNodes.RemoveAll(node => node == null || node.Edges == null || node.Edges.Count == 0);
            roadGraph.MajorEdges.RemoveAll(edge => edge == null || edge.NodeA == null || edge.NodeB == null);
            roadGraph.MinorEdges.RemoveAll(edge => edge == null || edge.NodeA == null || edge.NodeB == null);

            List<Node> allNodes = roadGraph.MajorNodes.Concat(roadGraph.MinorNodes).Distinct().ToList();
            if (allNodes.Count < 2)
                return;

            HashSet<Node> visited = new();
            List<HashSet<Node>> components = new();
            foreach (Node start in allNodes)
            {
                if (!visited.Add(start))
                    continue;

                HashSet<Node> component = new();
                Queue<Node> pending = new();
                pending.Enqueue(start);
                while (pending.Count > 0)
                {
                    Node node = pending.Dequeue();
                    component.Add(node);
                    foreach (Edge edge in node.Edges)
                    {
                        Node other = edge.NodeA == node ? edge.NodeB : edge.NodeA;
                        if (other != null && visited.Add(other))
                            pending.Enqueue(other);
                    }
                }
                components.Add(component);
            }

            for (int i = 1; i < components.Count; i++)
            {
                float closest = float.MaxValue;
                Node from = null;
                Node to = null;
                foreach (Node a in components[i - 1])
                foreach (Node b in components[i])
                {
                    float distance = (a.GetPosition() - b.GetPosition()).sqrMagnitude;
                    if (distance < closest)
                    {
                        closest = distance;
                        from = a;
                        to = b;
                    }
                }

                if (from == null || to == null)
                    continue;

                Edge connector = new(from, to) { generated = true, width = minorThickness };
                if (from.isMajorNode || to.isMajorNode)
                    roadGraph.MajorEdges.Add(connector);
                else
                    roadGraph.MinorEdges.Add(connector);
            }
        }

        public bool CheckCurbMesh(Vector3 pos)
        {
            //raycastAll down

            //boxcast down
            int hitCount = Physics.BoxCastNonAlloc(pos + (Vector3.up * 100f), new Vector3(0.4f, 100f, 0.4f), Vector3.down, curbCastHits, Quaternion.identity, 110f);

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = curbCastHits[i];
                if (hit.collider != null)
                {
                    if (hit.collider.gameObject.name.Contains("Curb"))
                    {
                        DestroyGeneratedObject(hit.collider.gameObject);
                        continue;


                    }
                }
                

            }


            return false;


        }


        private string blocksFilePath;
        private string blockNodesFilePath;

        public void SetBlocksFilePath(string path)
        {
            blocksFilePath = path;
        }

        public void SetBlockNodesFilePath(string path)
        {
            blockNodesFilePath = path;
        }
        public void SaveBlocks()
        {
            try
            {
                if (blocks == null || blocks.Count == 0)
                {
                    return;
                }

                BlocksData blocksData = new()
                {
                    blockNodes = new List<BlockNodeData>(),
                    blocks = new List<BlockData>()
                };

                Dictionary<BlockNode, int> blockNodeToIndex = new();

                // Serialize BlockNodes
                for (int i = 0; i < blockNodes.Count; i++)
                {
                    BlockNode node = blockNodes[i];
                    BlockNodeData nodeData = new()
                    {
                        X = node.X,
                        Y = node.Y,
                        edgeIndices = new List<int>(), // Optional
                        blockIndex = -1 // Will be set later
                    };

                    blocksData.blockNodes.Add(nodeData);
                    blockNodeToIndex[node] = i; // Map BlockNode to its index
                }

                // Serialize Blocks
                for (int i = 0; i < blocks.Count; i++)
                {
                    Block block = blocks[i];
                    BlockData blockData = new()
                    {
                        Height = block.Height,
                        IsPark = block.IsPark,
                        nodeIndices = new List<int>()
                    };

                    // Map BlockNodes to indices
                    foreach (var node in block.Nodes)
                    {
                        int nodeIndex = blockNodeToIndex[node];
                        blockData.nodeIndices.Add(nodeIndex);

                        // Set the block index in BlockNodeData
                        blocksData.blockNodes[nodeIndex].blockIndex = i;
                    }

                    blocksData.blocks.Add(blockData);
                }

                // Serialize to JSON
                string json = JsonUtility.ToJson(blocksData, true);

                // Write to file
                File.WriteAllText(blocksFilePath, json);
            }
            catch (Exception e)
            {
                Debug.LogError("Failed to save blocks: " + e.Message);
            }
        }
        private Graph EnsureRoadGraph()
        {
            if (roadGraph == null)
            {
                roadGraph = GetComponent<GraphModel.Graph>();
                if (roadGraph == null)
                {
                    roadGraph = gameObject.AddComponent<GraphModel.Graph>();
                }
            }

            roadGraph.EnsureCollections();
            return roadGraph;
        }
        public void ResetRuntimeState(bool clearGraphData = true, bool clearBoundsHistory = false)
        {
            Graph graph = EnsureRoadGraph();

            if (clearGraphData)
            {
                graph.ClearGraphData();
            }
            else
            {
                graph.EnsureCollections();
            }

            minorGen ??= new List<MinorGenerator>();
            minorGen.Clear();

            majorGen = null;

            blockNodes ??= new List<BlockNode>();
            blockNodes.Clear();

            blocks ??= new List<Block>();
            blocks.Clear();

            thinnedBlocks ??= new List<Block>();
            thinnedBlocks.Clear();

            lots ??= new List<Block>();
            lots.Clear();

            concaveBlocks ??= new List<Block>();
            concaveBlocks.Clear();

            convexBlocks ??= new List<Block>();
            convexBlocks.Clear();

            boundingRectangles ??= new List<BoundingRectangle>();
            boundingRectangles.Clear();

            blockMeshes = null;

            genReady = false;
            genDone = false;

            if (clearBoundsHistory)
            {
                boundsHistory?.Clear();
                boundsHistory2?.Clear();
            }
        }

        
        public void GenerateGameObjects()
        {


            UrbanArchitectGenerator urbanArchitectGenerator = GetComponent<UrbanArchitectGenerator>();
            Roader roader = GetComponent<Roader>();
            //refresh blocks
            

           



            Bounds boundary = GetComponent<UrbanArchitectGenerator>().roadsBounds;
            BoundsBools b = new() { bounds = boundary, sideWalks = roader.SideWalks };
            b.bounds.Expand(new Vector3(b.bounds.extents.x*4, 100000, b.bounds.extents.z*4));
            boundsHistory2.Add(b);
            if (lots != null)
            {
                for (int i = 0; i < lots.Count; i++)
                {
                    Block lot = lots[i];
                    {
                        if (!lot.IsPark)
                        {
                            // Generate building from block footprint
                            List<Vector3> buildingPoints = new(lot.Nodes.Count);
                            Vector3 buildingCenter;
                            foreach (var bn in lot.Nodes)
                            {
                                Vector3 p = new(bn.X * 10f, 0f, bn.Y * 10f);
                                buildingPoints.Add(p);
                            }
                            if (buildingPoints.Count >= 3)
                            {
                                ClearIntersectionFootprintPoints(buildingPoints, roader);
                                buildingCenter = Vector3.zero;
                                foreach (Vector3 point in buildingPoints)
                                {
                                    buildingCenter += point;
                                }
                                buildingCenter /= buildingPoints.Count;

                                float bHeight = lot.Height;
                                GameObject building = urbanArchitectGenerator.GenerateBuildingFootprint(buildingPoints, buildingCenter, bHeight, false);
                                if (building != null)
                                {
                                    building.layer = urbanArchitectGenerator.LayerForRoadsAndBuildings;
                                    urbanArchitectGenerator.ExtrudeBuildingMesh(building, bHeight, 0f, urbanArchitectGenerator.BuildingWallMat);

                                    BuildingType buildingType = building.AddComponent<BuildingType>();
                                    buildingType.YRotationOffset = 0f;
                                    buildingType.size = BoundsUtils.CalculateSize(building);
                                    buildingType.distanceFromRoad = 0f;
                                    buildingType.Center = building.transform.InverseTransformPoint(BoundsUtils.CalculateBounds(building).center);
                                }
                            }



                        }

                    }
                }

            }


        }

        public void LoadBlocks()
        {
            try
            {
                if (File.Exists(blocksFilePath))
                {
                    string json = File.ReadAllText(blocksFilePath);

                    if (string.IsNullOrWhiteSpace(json))
                    {

                        return;
                    }

                    BlocksData blocksData = JsonUtility.FromJson<BlocksData>(json);

                    if (blocksData == null || (blocksData.blocks.Count == 0 && blocksData.blockNodes.Count == 0))
                    {

                        return;
                    }

                    // Reconstruct BlockNodes
                    blockNodes = new List<BlockNode>();
                    foreach (var nodeData in blocksData.blockNodes)
                    {
                    BlockNode node = new(nodeData.X, nodeData.Y);
                        blockNodes.Add(node);
                    }

                    // Reconstruct Blocks
                    blocks = new List<Block>();
                    foreach (var blockData in blocksData.blocks)
                    {
                    Block block = new()
                        {
                            Height = blockHeight,
                            IsPark = blockData.IsPark
                        };

                        foreach (var nodeIndex in blockData.nodeIndices)
                        {
                            if (nodeIndex >= 0 && nodeIndex < blockNodes.Count)
                            {
                                BlockNode node = blockNodes[nodeIndex];
                                block.Nodes.Add(node);

                                // Set the Block reference in BlockNode
                                node.Block = block;
                            }
                            else
                            {

                            }
                        }

                        blocks.Add(block);
                    }


                    //BLOCK MESH GENERATION
                    MeshGenerator blockMeshGen = new(blocks, blockHeight);
                    blockMeshGen.GenerateMeshes();
                    blockMeshes = blockMeshGen.BlockMeshes;
                    GenerateBlockSurfaceMeshes(GetComponent<Roader>());
                }
                else
                {

                }

            }
            catch (Exception e)
            {
                Debug.LogError("Failed to load blocks: " + e.Message);
            }
        }

        public void DeleteBlocks()
        {
            if (File.Exists(blocksFilePath))
            {
                File.Delete(blocksFilePath);

            }
            else
            {

            }

            // Clear the in-memory data
            blocks = new List<Block>();
            blockNodes = new List<BlockNode>();
            ClearBlockMeshes();
        }

        // Serializable data classes
        [Serializable]
        private class BlocksData
        {
            public List<BlockNodeData> blockNodes;
            public List<BlockData> blocks;
        }

        [Serializable]
        private class BlockNodeData
        {
            public float X;
            public float Y;
            public List<int> edgeIndices;
            public int blockIndex;
        }

        [Serializable]
        private class BlockData
        {
            public float Height;
            public bool IsPark;
            public List<int> nodeIndices;
        }
        private static void DestroyGeneratedObject(UnityEngine.Object value)
        {
            if (value == null) return;
            if (Application.isPlaying) Destroy(value); else DestroyImmediate(value);
        }
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.green;

            Physics.Raycast(new Vector3(transform.position.x, 100, transform.position.z), Vector3.down, out RaycastHit hit0, Mathf.Infinity);
            Gizmos.DrawWireCube(new Vector3(transform.position.x, hit0.point.y, transform.position.z), new Vector3(Size.x, Size.x, Size.z));





        }

    }

}
