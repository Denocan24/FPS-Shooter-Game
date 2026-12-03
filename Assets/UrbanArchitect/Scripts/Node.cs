using System;
using System.Collections.Generic;
using BlockGeneration;
using UnityEngine;

namespace GraphModel
{
    public class SidewalkMouth
    {
        public Edge Edge;
        public bool Right;
        public bool Continuation;
        public Vector3 Inner;
        public Vector3 Outer;
    }

    public class Node
    {
        public float X { get; set; }
        public float Y { get; set; }

        public float startX;
        public float startY;
        public bool StartYSet = false;
        public bool StartXSet = false;
        public float Height;

        public bool changed;

        public int Id;

        public float nodeWidth;
        public bool manual = false;

        public bool draw = true;
        public List<Edge> Edges { get; set; }
        public List<BlockNode> BlockNodes { get; set; }

        public bool isMajorNode;
        public bool Intersection;
        public List<SidewalkMouth> SidewalkMouths = new();

        public Node(float x, float y)
        {
            X = x;
            Y = y;

            Id = (int)new System.Random().Next();

            Edges = new List<Edge>();
            BlockNodes = new List<BlockNode>();
        }

        public void AddEdge(Edge edge)
        {
            Edges.Add(edge);
        }

        // ─── Equality overrides (position-based, survives serialization) ───

        public override bool Equals(object obj)
        {
            if (obj is Node other)
            {
                return Mathf.Abs(X - other.X) < 0.001f &&
                       Mathf.Abs(Y - other.Y) < 0.001f;
            }
            return false;
        }

        public override int GetHashCode()
        {
            int hx = Mathf.RoundToInt(X * 1000f);
            int hy = Mathf.RoundToInt(Y * 1000f);
            return hx * 397 ^ hy;
        }

        public static bool operator ==(Node a, Node b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a is null || b is null) return false;
            return a.Equals(b);
        }

        public static bool operator !=(Node a, Node b)
        {
            return !(a == b);
        }

        // ─── Existing methods ───

        public bool IsFree(float dirRad)
        {
            for (int i = 0; i < Edges.Count; i++)
            {
                if (Edges[i].NodeA == this)
                {
                    if (Mathf.Abs(Edges[i].DirRadianFromA - dirRad) < (Mathf.PI / 3))
                    {
                        return false;
                    }
                    if (dirRad > (2.5f * Mathf.PI / 3) && Edges[i].DirRadianFromA < (-2.5f * Mathf.PI / 3) || dirRad < (-2.5f * Mathf.PI / 3) && Edges[i].DirRadianFromA > (2.5f * Mathf.PI / 3))
                    {
                        return false;
                    }
                }
                else if (Edges[i].NodeB == this)
                {
                    if (Mathf.Abs(Edges[i].DirRadianFromB - dirRad) < (Mathf.PI / 3))
                    {
                        return false;
                    }
                    if (dirRad > (2.5f * Mathf.PI / 3) && Edges[i].DirRadianFromB < (-2.5f * Mathf.PI / 3) || dirRad < (-2.5f * Mathf.PI / 3) && Edges[i].DirRadianFromB > (2.5f * Mathf.PI / 3))
                    {
                        return false;
                    }
                }
                else
                {
                    return false;
                }
            }
            return true;
        }

        public Vector2 GetPosition() => new Vector2(X, Y);

        public float getDistance(Node otherNode)
        {
            return (float)Math.Sqrt((Math.Pow(X - otherNode.X, 2) + Math.Pow(Y - otherNode.Y, 2)));
        }
      
    }

}
