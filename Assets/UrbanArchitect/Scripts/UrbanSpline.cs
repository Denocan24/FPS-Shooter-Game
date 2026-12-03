using System.Collections.Generic;
using UnityEngine;

namespace RickysSoftware
{
    public class UrbanSpline : MonoBehaviour
    {


        public List<UrbanArchitectCurve> Curves = new List<UrbanArchitectCurve>();
        public List<CityCurve> curves = new List<CityCurve>();


        public void Clear()
        {
            Curves.Clear();
        }

        public void AddCurve(UrbanArchitectCurve curve)
        {
            if (curve != null) Curves.Add(curve);
        }

        public void RemoveCurve(UrbanArchitectCurve curve)
        {
            if (curve != null) Curves.Remove(curve);
        }

        public void RebuildAll()
        {
            for (int i = 0; i < Curves.Count; i++)
                Curves[i].Rebuild();
        }

        public float GetTotalLength()
        {
            float total = 0f;
            for (int i = 0; i < Curves.Count; i++)
                total += Curves[i].GetTotalLength();
            return total;
        }

        // Helper method to get curve at index
        public UrbanArchitectCurve GetCurve(int index)
        {
            if (index >= 0 && index < Curves.Count)
                return Curves[index];
            return null;
        }

        // Helper method to get number of curves
        public int CurveCount => Curves.Count;

        // Additional helper methods for UrbanArchitect specific needs:

        public List<UrbanArchitectCurve> GetCurvesConnectedToNode(Vector3 node, float tolerance = 0.1f)
        {
            List<UrbanArchitectCurve> connectedCurves = new List<UrbanArchitectCurve>();

            foreach (UrbanArchitectCurve curve in Curves)
            {
                // Check if node is close to P1 or P2 (start or end of curve)
                if (Vector3.Distance(node, curve.P1) < tolerance ||
                    Vector3.Distance(node, curve.P2) < tolerance)
                {
                    connectedCurves.Add(curve);
                }
            }

            return connectedCurves;
        }

        public List<UrbanArchitectCurve> GetCurvesConnectedToPoint(Vector3 point, float tolerance = 0.1f)
        {
            List<UrbanArchitectCurve> connectedCurves = new List<UrbanArchitectCurve>();

            foreach (UrbanArchitectCurve curve in Curves)
            {
                // Check if point is close to any control point
                if (Vector3.Distance(point, curve.P0) < tolerance ||
                    Vector3.Distance(point, curve.P1) < tolerance ||
                    Vector3.Distance(point, curve.P2) < tolerance ||
                    Vector3.Distance(point, curve.P3) < tolerance)
                {
                    connectedCurves.Add(curve);
                }
            }

            return connectedCurves;
        }

        public void AddCurveBetweenPoints(Vector3 start, Vector3 end, float tension = 0.5f, int segments = 40)
        {
            // Create control points for a straight curve initially
            Vector3 direction = (end - start).normalized;
            float distance = Vector3.Distance(start, end);

            Vector3 p0 = start - direction * distance * 0.25f;
            Vector3 p1 = start;
            Vector3 p2 = end;
            Vector3 p3 = end + direction * distance * 0.25f;

            UrbanArchitectCurve newCurve = new UrbanArchitectCurve(p0, p1, p2, p3, segments, tension);
            AddCurve(newCurve);
        }

        public void UpdateCurve(int index, UrbanArchitectCurve updatedCurve)
        {
            if (index >= 0 && index < Curves.Count)
            {
                Curves[index] = updatedCurve;
                Curves[index].Rebuild();
            }
        }

        public void DrawGizmos()
        {
#if UNITY_EDITOR
            if (Curves == null) return;

            Gizmos.color = Color.green;
            foreach (var curve in Curves)
            {
                var polyline = curve.GetPolyline();
                if (polyline != null && polyline.Count > 1)
                {
                    for (int i = 1; i < polyline.Count; i++)
                    {
                        Gizmos.DrawLine(polyline[i - 1], polyline[i]);
                    }
                }

                // Draw control points
                Gizmos.color = Color.red;
                Gizmos.DrawSphere(curve.P1, 0.5f);
                Gizmos.DrawSphere(curve.P2, 0.5f);

                Gizmos.color = Color.yellow;
                Gizmos.DrawWireSphere(curve.P0, 0.3f);
                Gizmos.DrawWireSphere(curve.P3, 0.3f);
            }
#endif
        }


    }
}