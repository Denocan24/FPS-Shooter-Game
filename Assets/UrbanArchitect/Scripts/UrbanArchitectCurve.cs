using System;
using System.Collections.Generic;
using UnityEngine;

namespace RickysSoftware
{
    [Serializable]
    public class UrbanArchitectCurve
    {
        public Vector3 P0;
        public Vector3 P1;
        public Vector3 P2;
        public Vector3 P3;

        public int Segments = 40;
        public float Tension = 0.5f;

        private List<Vector3> _polyline;
        private List<float> _cumulativeLengths;
        private float _totalLength;

        public UrbanArchitectCurve(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, int segments = 40, float tension = 0.5f)
        {
            P0 = p0; P1 = p1; P2 = p2; P3 = p3;
            Segments = Mathf.Max(2, segments);
            Tension = tension;
            Rebuild();
        }

        public void Rebuild()
        {
            _polyline = new List<Vector3>(Segments + 1);
            _cumulativeLengths = new List<float>(Segments + 1);

            float total = 0f;
            Vector3 prev = Evaluate(0f);
            _polyline.Add(prev);
            _cumulativeLengths.Add(0f);

            for (int i = 1; i <= Segments; i++)
            {
                float t = i / (float)Segments;
                Vector3 p = Evaluate(t);
                total += Vector3.Distance(prev, p);
                _polyline.Add(p);
                _cumulativeLengths.Add(total);
                prev = p;
            }

            _totalLength = total;
        }

        public List<Vector3> GetPolylineTrimmed(float t0, float t1)
        {
            t0 = Mathf.Clamp01(t0);
            t1 = Mathf.Clamp01(t1);
            if (t1 < t0) { float tmp = t0; t0 = t1; t1 = tmp; }

            int segs = Mathf.Max(2, Mathf.RoundToInt(Segments * (t1 - t0)));
            List<Vector3> pts = new List<Vector3>(segs + 1);

            for (int i = 0; i <= segs; i++)
            {
                float t = Mathf.Lerp(t0, t1, i / (float)segs);
                pts.Add(Evaluate(t));
            }

            return pts;
        }

        public float GetTotalLength()
        {
            return _totalLength;
        }

        public Vector3 Evaluate(float t)
        {
            t = Mathf.Clamp01(t);
            float t2 = t * t;
            float t3 = t2 * t;

            return Tension * (
                (2f * P1) +
                (-P0 + P2) * t +
                (2f * P0 - 5f * P1 + 4f * P2 - P3) * t2 +
                (-P0 + 3f * P1 - 3f * P2 + P3) * t3
            );
        }

        public bool SampleByDistance(float distance, out Vector3 position, out Vector3 tangent)
        {
            position = Vector3.zero;
            tangent = Vector3.forward;

            if (_polyline == null || _polyline.Count < 2)
                return false;

            if (distance <= 0f)
            {
                position = _polyline[0];
                tangent = (_polyline[1] - _polyline[0]).normalized;
                return true;
            }

            if (distance >= _totalLength)
            {
                int last = _polyline.Count - 1;
                position = _polyline[last];
                tangent = (_polyline[last] - _polyline[last - 1]).normalized;
                return true;
            }


            int idx = _cumulativeLengths.BinarySearch(distance);
            if (idx < 0) idx = ~idx;

            int i0 = Mathf.Clamp(idx - 1, 0, _polyline.Count - 2);
            int i1 = i0 + 1;

            float d0 = _cumulativeLengths[i0];
            float d1 = _cumulativeLengths[i1];
            float segLen = Mathf.Max(1e-5f, d1 - d0);
            float t = (distance - d0) / segLen;

            Vector3 a = _polyline[i0];
            Vector3 b = _polyline[i1];

            position = Vector3.Lerp(a, b, t);
            tangent = (b - a).normalized;
            return true;
        }
        public Vector3 GetNormal(float t)
        {
            Vector3 tangent = GetTangent(t);

            // For roads, we typically want the normal to be perpendicular to the tangent and up
            Vector3 normal = Vector3.Cross(tangent, Vector3.up);

            // If tangent is nearly vertical, fall back to a different calculation
            if (normal.magnitude < 0.0001f)
            {
                normal = Vector3.Cross(tangent, Vector3.right);
                if (normal.magnitude < 0.0001f)
                {
                    normal = Vector3.Cross(tangent, Vector3.forward);
                }
            }

            return normal.normalized;
        }

        public Quaternion GetOrientation(float t)
        {
            Vector3 tangent = GetTangent(t);
            Vector3 normal = GetNormal(t);

            // Re-orthogonalize if needed
            Vector3 biNormal = Vector3.Cross(normal, tangent).normalized;
            normal = Vector3.Cross(tangent, biNormal).normalized;

            return Quaternion.LookRotation(tangent, normal);
        }
        public Vector3 GetTangent(float t)
        {
            t = Mathf.Clamp01(t);

            // Handle edge cases with numerical differentiation for stability
            float epsilon = 0.001f;

            if (t < epsilon)
            {
                // Near start: forward difference
                Vector3 p0 = Evaluate(0);
                Vector3 p1 = Evaluate(epsilon);
                return (p1 - p0).normalized;
            }
            else if (t > 1f - epsilon)
            {
                // Near end: backward difference
                Vector3 p0 = Evaluate(1f - epsilon);
                Vector3 p1 = Evaluate(1f);
                return (p1 - p0).normalized;
            }
            else
            {
                // Middle: central difference (more accurate)
                Vector3 p0 = Evaluate(t - epsilon);
                Vector3 p1 = Evaluate(t + epsilon);
                Vector3 tangent = (p1 - p0).normalized;

                // Fall back to analytic derivative if needed
                if (tangent.magnitude < 0.0001f)
                {
                    // Analytic derivative formula
                    float t2 = t * t;

                    tangent = Tension * (
                        (-P0 + P2) +
                        2f * (2f * P0 - 5f * P1 + 4f * P2 - P3) * t +
                        3f * (-P0 + 3f * P1 - 3f * P2 + P3) * t2
                    );

                    if (tangent.magnitude > 0.0001f)
                    {
                        tangent = tangent.normalized;
                    }
                    else
                    {
                        // Ultimate fallback
                        tangent = Vector3.forward;
                    }
                }

                return tangent;
            }
        }

        public IReadOnlyList<Vector3> GetPolyline()
        {
            return _polyline;
        }

        // Helper method to get cumulative lengths for debugging
        public IReadOnlyList<float> GetCumulativeLengths()
        {
            return _cumulativeLengths;
        }
    }
}