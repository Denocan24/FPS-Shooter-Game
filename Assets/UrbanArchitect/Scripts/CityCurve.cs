using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RickysSoftware
{
    public class CityCurve : MonoBehaviour
    {
        public Vector3 NodeA;
        public Vector3 NodeB;
        public Vector3 NodeAOffset;
        public Vector3 NodeBOffset;
        public bool major;
        public bool minor;
        public List<CityCurve> ConnectedCurves = new List<CityCurve>();
        public Vector3 ConnectorNode;
        public bool sideWalk;
        public CityCurve ConnectedCurveLeftTurn;
        public CityCurve ConnectedCurveRightTurn;
        public CityCurve ConnectedCurveForward;
        public CityCurve ConnectedCurveBackward;

        // Direction of this curve (NodeB relative to NodeA)
        private Vector3 GetDirection()
        {
            return (NodeB - NodeA).normalized;
        }

        public CityCurve GetConnectedCurveBackward()
        {
            Vector3 thisDirection = GetDirection();
            
            foreach (CityCurve curve in ConnectedCurves)
            {
                if (curve == this)
                    continue;
                
                // Check if curves share the same NodeA (junction point)
                if (Vector3.Distance(NodeA, curve.NodeA) < 0.1f)
                {
                    Vector3 otherDirection = (curve.NodeB - curve.NodeA).normalized;
                    
                    // For backward, we want close to 180 degrees (approximately opposite direction)
                    float angle = Vector3.Angle(thisDirection, otherDirection);
                    
                    if (angle > 135f) // Opposite direction with some tolerance
                    {
                        return curve;
                    }
                }
                // Check if curves share the same NodeA (junction point)
                if (Vector3.Distance(NodeA, curve.NodeB) < 0.1f)
                {
                    Vector3 otherDirection = (curve.NodeB - curve.NodeA).normalized;

                    // For backward, we want close to 180 degrees (approximately opposite direction)
                    float angle = Vector3.Angle(thisDirection, otherDirection);

                    if (angle > 135f) // Opposite direction with some tolerance
                    {
                        return curve;
                    }
                }
                // Check if curves share the same NodeA (junction point)
                if (Vector3.Distance(NodeB, curve.NodeA) < 0.1f)
                {
                    Vector3 otherDirection = (curve.NodeB - curve.NodeA).normalized;

                    // For backward, we want close to 180 degrees (approximately opposite direction)
                    float angle = Vector3.Angle(thisDirection, otherDirection);

                    if (angle > 135f) // Opposite direction with some tolerance
                    {
                        return curve;
                    }
                }
                // Check if curves share the same NodeA (junction point)
                if (Vector3.Distance(NodeB, curve.NodeB) < 0.1f)
                {
                    Vector3 otherDirection = (curve.NodeB - curve.NodeA).normalized;

                    // For backward, we want close to 180 degrees (approximately opposite direction)
                    float angle = Vector3.Angle(thisDirection, otherDirection);

                    if (angle > 135f) // Opposite direction with some tolerance
                    {
                        return curve;
                    }
                }
            }
            
            return null;
        }

        public CityCurve GetConnectedCurveForward()
        {
            Vector3 thisDirection = GetDirection();
            
            foreach (CityCurve curve in ConnectedCurves)
            {
                if (curve == this)
                    continue;
                
                // Check if curves share the same NodeA (junction point)
                if (Vector3.Distance(NodeA, curve.NodeA) < 0.1f)
                {
                    Vector3 otherDirection = (curve.NodeB - curve.NodeA).normalized;
                    
                    // For forward, we want close to 0 degrees (approximately same direction)
                    float angle = Vector3.Angle(thisDirection, otherDirection);
                    
                    if (angle < 45f) // Same direction with some tolerance
                    {
                        return curve;
                    }
                }
                // Check if curves share the same NodeA (junction point)
                if (Vector3.Distance(NodeB, curve.NodeA) < 0.1f)
                {
                    Vector3 otherDirection = (curve.NodeB - curve.NodeA).normalized;

                    // For forward, we want close to 0 degrees (approximately same direction)
                    float angle = Vector3.Angle(thisDirection, otherDirection);

                    if (angle < 45f) // Same direction with some tolerance
                    {
                        return curve;
                    }
                }
                // Check if curves share the same NodeA (junction point)
                if (Vector3.Distance(NodeA, curve.NodeB) < 0.1f)
                {
                    Vector3 otherDirection = (curve.NodeB - curve.NodeA).normalized;

                    // For forward, we want close to 0 degrees (approximately same direction)
                    float angle = Vector3.Angle(thisDirection, otherDirection);

                    if (angle < 45f) // Same direction with some tolerance
                    {
                        return curve;
                    }
                }
                // Check if curves share the same NodeA (junction point)
                if (Vector3.Distance(NodeB, curve.NodeB) < 0.1f)
                {
                    Vector3 otherDirection = (curve.NodeB - curve.NodeA).normalized;

                    // For forward, we want close to 0 degrees (approximately same direction)
                    float angle = Vector3.Angle(thisDirection, otherDirection);

                    if (angle < 45f) // Same direction with some tolerance
                    {
                        return curve;
                    }
                }
            }
            
            return null;
        }

        public CityCurve GetConnectedCurveRight()
        {
            Vector3 thisDirection = GetDirection();
            
            foreach (CityCurve curve in ConnectedCurves)
            {
                if (curve == this)
                    continue;
                
                // Check if curves share the same NodeA (junction point)
                if (Vector3.Distance(NodeA, curve.NodeA) < 0.1f)
                {
                    Vector3 otherDirection = (curve.NodeB - curve.NodeA).normalized;
                    
                    // For right turn, we need approximately 90 degrees
                    float angle = Vector3.Angle(thisDirection, otherDirection);
                    
                    // Check if the angle is around 90 degrees (right turn)
                    if (angle >= 45f && angle <= 135f)
                    {
                        // Use cross product to determine if it's actually to the right
                        // In Unity's Y-up coordinate system, negative Y in cross product means right turn
                        Vector3 cross = Vector3.Cross(thisDirection, otherDirection);
                        
                        if (cross.y < 0) // Right turn
                        {
                            return curve;
                        }
                    }
                }
                // Check if curves share the same NodeA (junction point)
                if (Vector3.Distance(NodeA, curve.NodeB) < 0.1f)
                {
                    Vector3 otherDirection = (curve.NodeB - curve.NodeA).normalized;

                    // For right turn, we need approximately 90 degrees
                    float angle = Vector3.Angle(thisDirection, otherDirection);

                    // Check if the angle is around 90 degrees (right turn)
                    if (angle >= 45f && angle <= 135f)
                    {
                        // Use cross product to determine if it's actually to the right
                        // In Unity's Y-up coordinate system, negative Y in cross product means right turn
                        Vector3 cross = Vector3.Cross(thisDirection, otherDirection);

                        if (cross.y < 0) // Right turn
                        {
                            return curve;
                        }
                    }
                }
                // Check if curves share the same NodeA (junction point)
                if (Vector3.Distance(NodeB, curve.NodeB) < 0.1f)
                {
                    Vector3 otherDirection = (curve.NodeB - curve.NodeA).normalized;

                    // For right turn, we need approximately 90 degrees
                    float angle = Vector3.Angle(thisDirection, otherDirection);

                    // Check if the angle is around 90 degrees (right turn)
                    if (angle >= 45f && angle <= 135f)
                    {
                        // Use cross product to determine if it's actually to the right
                        // In Unity's Y-up coordinate system, negative Y in cross product means right turn
                        Vector3 cross = Vector3.Cross(thisDirection, otherDirection);

                        if (cross.y < 0) // Right turn
                        {
                            return curve;
                        }
                    }
                }
                // Check if curves share the same NodeA (junction point)
                if (Vector3.Distance(NodeB, curve.NodeA) < 0.1f)
                {
                    Vector3 otherDirection = (curve.NodeB - curve.NodeA).normalized;

                    // For right turn, we need approximately 90 degrees
                    float angle = Vector3.Angle(thisDirection, otherDirection);

                    // Check if the angle is around 90 degrees (right turn)
                    if (angle >= 45f && angle <= 135f)
                    {
                        // Use cross product to determine if it's actually to the right
                        // In Unity's Y-up coordinate system, negative Y in cross product means right turn
                        Vector3 cross = Vector3.Cross(thisDirection, otherDirection);

                        if (cross.y < 0) // Right turn
                        {
                            return curve;
                        }
                    }
                }
            }
            
            return null;
        }

        public CityCurve GetConnectedCurveLeft()
        {
            Vector3 thisDirection = GetDirection();
            
            foreach (CityCurve curve in ConnectedCurves)
            {
                if (curve == this)
                    continue;
                
                // Check if curves share the same NodeA (junction point)
                if (Vector3.Distance(NodeA, curve.NodeA) < 0.1f)
                {
                    Vector3 otherDirection = (curve.NodeB - curve.NodeA).normalized;
                    
                    // For left turn, we need approximately 90 degrees
                    float angle = Vector3.Angle(thisDirection, otherDirection);
                    
                    // Check if the angle is around 90 degrees (left turn)
                    if (angle >= 45f && angle <= 135f)
                    {
                        // Use cross product to determine if it's actually to the left
                        // In Unity's Y-up coordinate system, positive Y in cross product means left turn
                        Vector3 cross = Vector3.Cross(thisDirection, otherDirection);
                        
                        if (cross.y > 0) // Left turn
                        {
                            return curve;
                        }
                    }
                }
                // Check if curves share the same NodeB (junction point)
                if (Vector3.Distance(NodeB, curve.NodeB) < 0.1f)
                {
                    Vector3 otherDirection = (curve.NodeB - curve.NodeA).normalized;

                    // For left turn, we need approximately 90 degrees
                    float angle = Vector3.Angle(thisDirection, otherDirection);

                    // Check if the angle is around 90 degrees (left turn)
                    if (angle >= 45f && angle <= 135f)
                    {
                        // Use cross product to determine if it's actually to the left
                        // In Unity's Y-up coordinate system, positive Y in cross product means left turn
                        Vector3 cross = Vector3.Cross(thisDirection, otherDirection);

                        if (cross.y > 0) // Left turn
                        {
                            return curve;
                        }
                    }
                }
                // Check if curves share the same NodeB (junction point)
                if (Vector3.Distance(NodeA, curve.NodeB) < 0.1f)
                {
                    Vector3 otherDirection = (curve.NodeB - curve.NodeA).normalized;

                    // For left turn, we need approximately 90 degrees
                    float angle = Vector3.Angle(thisDirection, otherDirection);

                    // Check if the angle is around 90 degrees (left turn)
                    if (angle >= 45f && angle <= 135f)
                    {
                        // Use cross product to determine if it's actually to the left
                        // In Unity's Y-up coordinate system, positive Y in cross product means left turn
                        Vector3 cross = Vector3.Cross(thisDirection, otherDirection);

                        if (cross.y > 0) // Left turn
                        {
                            return curve;
                        }
                    }
                }
                // Check if curves share the same NodeB (junction point)
                if (Vector3.Distance(NodeB, curve.NodeA) < 0.1f)
                {
                    Vector3 otherDirection = (curve.NodeB - curve.NodeA).normalized;

                    // For left turn, we need approximately 90 degrees
                    float angle = Vector3.Angle(thisDirection, otherDirection);

                    // Check if the angle is around 90 degrees (left turn)
                    if (angle >= 45f && angle <= 135f)
                    {
                        // Use cross product to determine if it's actually to the left
                        // In Unity's Y-up coordinate system, positive Y in cross product means left turn
                        Vector3 cross = Vector3.Cross(thisDirection, otherDirection);

                        if (cross.y > 0) // Left turn
                        {
                            return curve;
                        }
                    }
                }
            }
            
            return null;
        }

        public void GetAllConnectedCurves()
        {
            ConnectedCurveForward = GetConnectedCurveForward();
            ConnectedCurveBackward = GetConnectedCurveBackward();
            ConnectedCurveLeftTurn = GetConnectedCurveLeft();
            ConnectedCurveRightTurn = GetConnectedCurveRight();
            
           
        }

        public void snapNodes()
        {
            NodeA = GetPosHeightOnTerrain(NodeA);
            NodeB = GetPosHeightOnTerrain(NodeB);
        }

        public Vector3 GetPosHeightOnTerrain(Vector3 Center)
        {
            Vector3 Pos = Center;
            float rayHeight = 1000f;
            float rayMaxDistance = 2000f; // Ensure the ray is long enough
            
            // Cast ray from above the position
            RaycastHit[] hits = Physics.RaycastAll(Center + (Vector3.up * rayHeight), Vector3.down, rayMaxDistance);
            
            foreach (RaycastHit hit in hits)
            {
                // Check if we hit terrain
                if (hit.collider.GetComponent<Terrain>())
                {
                    Pos.y = hit.point.y;
                    break; // Exit once we found terrain
                }
            }
            
            return Pos;
        }

       
    }
}