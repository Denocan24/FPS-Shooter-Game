using BlockGeneration;
using MeshGeneration;
using System.Collections.Generic;
using UnityEngine;

namespace RickysSoftware
{
    [ExecuteAlways]
    public  class CustomBlockGenerator : MonoBehaviour
    {
        public bool buildMesh = false;
        public float width = 10f;
        public float length = 10f;
        public float height = 5f;
        public Vector3 position = Vector3.zero;
        public Material material;

        private void Update()
        {
            if (buildMesh)
            {
                buildMesh = false;
               Transform road = CreateAndPlaceMesh(width, length, height, position, material).transform;
                Transform RoadNetwork = GameObject.Find("roads_P").transform;
                if (Terrain.activeTerrain != null)
                    road.GetComponent<MeshFilter>().sharedMesh = MeshSubdivider.SubdivideMesh(road.GetComponent<MeshFilter>().sharedMesh);
                road.parent = RoadNetwork;
                Roader roader = GetComponent<Roader>();
                if (roader != null)
                {
                    roader.UpdateRoads();
                }
            }
        }

        // Create a rectangular block mesh at a specific position
        public BlockMesh CreateRectangularMesh(float width, float length, float height, Vector3 position)
        {
            Block customBlock = new Block();
            customBlock.Height = height;

            // Define corners with position offset
            float halfWidth = width / 2f;
            float halfLength = length / 2f;

            // Add position.x and position.z to offset the block in world space
            customBlock.Nodes.Add(new BlockNode(position.x - halfWidth, position.z - halfLength));
            customBlock.Nodes.Add(new BlockNode(position.x + halfWidth, position.z - halfLength));
            customBlock.Nodes.Add(new BlockNode(position.x + halfWidth, position.z + halfLength));
            customBlock.Nodes.Add(new BlockNode(position.x - halfWidth, position.z + halfLength));

            return GenerateMeshFromBlock(customBlock, position.y); // Pass Y for base height
        }

        // Create a custom polygon mesh at a specific position
        public BlockMesh CreatePolygonMesh(List<Vector2> vertices, float height, Vector3 position)
        {
            Block customBlock = new Block();
            customBlock.Height = height;

            foreach (Vector2 vertex in vertices)
            {
                // Offset each vertex by the position
                customBlock.Nodes.Add(new BlockNode(vertex.x + position.x, vertex.y + position.z));
            }

            return GenerateMeshFromBlock(customBlock, position.y);
        }

        // Create a circular mesh at a specific position
        public BlockMesh CreateCircularMesh(float radius, int segments, float height, Vector3 position)
        {
            Block customBlock = new Block();
            customBlock.Height = height;

            for (int i = 0; i < segments; i++)
            {
                float angle = (float)i / segments * Mathf.PI * 2f;
                float x = Mathf.Cos(angle) * radius + position.x;
                float y = Mathf.Sin(angle) * radius + position.z;
                customBlock.Nodes.Add(new BlockNode(x, y));
            }

            return GenerateMeshFromBlock(customBlock, position.y);
        }

        private BlockMesh GenerateMeshFromBlock(Block block, float baseY)
        {
            List<Block> blocks = new List<Block> { block };
            MeshGenerator meshGen = new MeshGenerator(blocks, block.Height);
            meshGen.GenerateMeshes();

            BlockMesh result = meshGen.BlockMeshes[0];

            return result;
        }

        public Mesh ConvertToUnityMesh(BlockMesh blockMesh, float baseY = 0f)
        {
            Mesh mesh = new Mesh();
            List<Vector3> vertices = new List<Vector3>();
            List<int> triangles = new List<int>();

            int vertexIndex = 0;

            // Add top triangles (at baseY + height)
            foreach (Triangle tri in blockMesh.Triangles)
            {
                vertices.Add(new Vector3(tri.A.x, baseY + blockMesh.Height, tri.A.y));
                vertices.Add(new Vector3(tri.B.x, baseY + blockMesh.Height, tri.B.y));
                vertices.Add(new Vector3(tri.C.x, baseY + blockMesh.Height, tri.C.y));

                triangles.Add(vertexIndex++);
                triangles.Add(vertexIndex++);
                triangles.Add(vertexIndex++);
            }

            // Add side triangles (adjusted for baseY)
            foreach (Triangle tri in blockMesh.SideTriangles)
            {
                // Adjust Y coordinates by baseY
                Vector3 a = new Vector3(tri.A.x, tri.A.y + baseY, tri.A.z);
                Vector3 b = new Vector3(tri.B.x, tri.B.y + baseY, tri.B.z);
                Vector3 c = new Vector3(tri.C.x, tri.C.y + baseY, tri.C.z);

                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);

                triangles.Add(vertexIndex++);
                triangles.Add(vertexIndex++);
                triangles.Add(vertexIndex++);
            }

            mesh.vertices = vertices.ToArray();
            mesh.triangles = triangles.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            return mesh;
        }
        // All-in-one method to create and place a mesh
        public GameObject CreateAndPlaceMesh(float width, float length, float height, Vector3 position, Material material = null)
        {
            BlockMesh blockMesh = CreateRectangularMesh(width, length, height, position);
            Mesh unityMesh = ConvertToUnityMesh(blockMesh, position.y);
            
            
            GameObject meshObject = new GameObject($"Block_{position.x}_{position.z}");
            MeshFilter meshFilter = meshObject.AddComponent<MeshFilter>();
            MeshRenderer meshRenderer = meshObject.AddComponent<MeshRenderer>();
            MeshCollider meshCollider = meshObject.AddComponent<MeshCollider>();

            meshFilter.mesh = unityMesh;
            meshCollider.sharedMesh = unityMesh;

            if (material != null)
                meshRenderer.material = material;

            return meshObject;
        }
    }
}
