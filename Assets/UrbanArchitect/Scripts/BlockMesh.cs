using System.Collections.Generic;
using BlockGeneration;
using UnityEngine;

namespace MeshGeneration
{
   public class BlockMesh
    {
        public Block Block;
        public List<Triangle> Triangles;
        public List<Triangle> SideTriangles;
        public float Height;

        public BlockMesh (Block blockToUse) 
        {
            Block = blockToUse;
            Triangles = new List<Triangle>();
            SideTriangles = new List<Triangle>();
            Height = blockToUse.Height;
        }

        public void AddTriangle(Vector3 a, Vector3 b, Vector3 c)
        {
            Triangles.Add(new Triangle(a, b, c));
        }
    }

   public class Triangle
    {
        public Vector3 A { get; set; }
        public Vector3 B { get; set; }
        public Vector3 C { get; set; }
        // An array indicating if the corresponding vertex is at the top
        public bool[] TopVertices;

        public Triangle(Vector3 a, Vector3 b, Vector3 c)
        {
            A = a;
            B = b;
            C = c;
            TopVertices = new bool[3];
        }
        public bool IsTopVertex(int index)
        {
            return TopVertices[index];
        }
    }
}
