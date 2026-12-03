using System;
using System.Collections.Generic;
using GraphModel;

namespace BlockGeneration
{
    [Serializable]
    public class BlockNode
    {
        public float X;
        public float Y;

        [NonSerialized]
        public List<Edge> Edges; // Exclude from serialization

        [NonSerialized]
        public Block Block; // Exclude from serialization

        public BlockNode(float x, float y)
        {
            X = x;
            Y = y;
            Edges = new List<Edge>();
        }

        public Node GetNodeForm()
        {
            return new Node(X, Y);
        }

        public bool Equals(BlockNode otherNode)
        {
            return Math.Abs(X - otherNode.X) < 0.0001f && Math.Abs(Y - otherNode.Y) < 0.0001f;
        }
    }
}
