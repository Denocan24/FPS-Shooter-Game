using System;
using System.Collections.Generic;
using UnityEngine;

namespace RickysSoftware
{
    [Serializable]
    public class UrbanCurve
    {
        public Vector3 P0, P1, P2, P3;
        public int Segments = 40;
        public float Tension = 0.5f;

        private List<Vector3> _polyline;
        private List<float> _cumulativeLengths;
        private float _totalLength;

        public UrbanCurve(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, int segments = 40, float tension = 0.5f)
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

        public List<Vector3> GetPolylineTrimmed(float t0, float t1)
        {
            t0 = Mathf.Clamp01(t0);
            t1 = Mathf.Clamp01(t1);
            if (t1 < t0) { float tmp = t0; t0 = t1; t1 = tmp; }

            int segs = Mathf.Max(2, Mathf.RoundToInt(Segments * (t1 - t0)));
            var pts = new List<Vector3>(segs + 1);
            for (int i = 0; i <= segs; i++)
                pts.Add(Evaluate(Mathf.Lerp(t0, t1, i / (float)segs)));
            return pts;
        }

        /// <summary>
        /// Builds a road-ready centerline between two explicit endpoints (the shifted
        /// pair centers from BuildRoadsV2). The first/last 'straightRatio' of the span
        /// is straight so road mouths stay aligned with intersection geometry.
        /// tStart/tEnd map the endpoints onto the full node-to-node curve (0.12 / 0.88).
        /// </summary>
        public List<Vector3> BuildTrimmedCenterline(
    Vector3 start,
    Vector3 end,
    float tStart,
    float tEnd,
    float straightRatio,
    int midSegments,
    float curveStrength)
        {
            List<Vector3> pts = new List<Vector3>();

            tStart = Mathf.Clamp01(tStart);
            tEnd = Mathf.Clamp01(tEnd);

            if (tEnd < tStart)
            {
                float temp = tStart;
                tStart = tEnd;
                tEnd = temp;
            }

            straightRatio = Mathf.Clamp(straightRatio, 0f, 0.45f);
            curveStrength = Mathf.Clamp01(curveStrength);

            Vector3 chord = end - start;
            chord.y = 0f;

            if (chord.sqrMagnitude < 0.0001f)
            {
                pts.Add(start);
                pts.Add(end);
                return pts;
            }

            Vector3 chordDir = chord.normalized;

            float chordLength = Vector3.Distance(
                new Vector3(start.x, 0f, start.z),
                new Vector3(end.x, 0f, end.z)
            );

            float straightLength = chordLength * straightRatio;

            Vector3 straightStartEnd = start + chordDir * straightLength;
            Vector3 straightEndStart = end - chordDir * straightLength;

            straightStartEnd.y = Mathf.Lerp(start.y, end.y, straightRatio);
            straightEndStart.y = Mathf.Lerp(start.y, end.y, 1f - straightRatio);

            pts.Add(start);

            if ((straightStartEnd - start).sqrMagnitude > 0.01f)
            {
                pts.Add(straightStartEnd);
            }

            int curvedSegments = Mathf.Max(4, midSegments);

            for (int i = 1; i < curvedSegments; i++)
            {
                float u = i / (float)curvedSegments;

                float t = Mathf.Lerp(tStart, tEnd, u);

                Vector3 curvePoint = Evaluate(t);

                Vector3 baseLinePoint = Vector3.Lerp(straightStartEnd, straightEndStart, u);

                Vector3 chordPoint = Vector3.Lerp(start, end, u);

                Vector3 offset = curvePoint - chordPoint;
                offset.y = 0f;

                // Smoothly fade the curve in and out so the straight mouths stay clean.
                float fade = Mathf.Sin(u * Mathf.PI);

                Vector3 finalPoint = baseLinePoint + offset * fade * curveStrength;

                finalPoint.y = Mathf.Lerp(straightStartEnd.y, straightEndStart.y, u);

                Vector3 fromStart = finalPoint - start;
                Vector3 fromEnd = end - finalPoint;

                fromStart.y = 0f;
                fromEnd.y = 0f;

                if (Vector3.Dot(fromStart, chordDir) > straightLength * 0.95f &&
                    Vector3.Dot(fromEnd, chordDir) > straightLength * 0.95f)
                {
                    pts.Add(finalPoint);
                }
            }

            if ((end - straightEndStart).sqrMagnitude > 0.01f)
            {
                pts.Add(straightEndStart);
            }

            pts.Add(end);

            return pts;
        }

        public float GetTotalLength() => _totalLength;
        public IReadOnlyList<Vector3> GetPolyline() => _polyline;

        public bool SampleByDistance(float distance, out Vector3 position, out Vector3 tangent)
        {
            position = Vector3.zero;
            tangent = Vector3.forward;
            if (_polyline == null || _polyline.Count < 2) return false;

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
            float segLen = Mathf.Max(1e-5f, _cumulativeLengths[i1] - d0);
            float t = (distance - d0) / segLen;

            position = Vector3.Lerp(_polyline[i0], _polyline[i1], t);
            tangent = (_polyline[i1] - _polyline[i0]).normalized;
            return true;
        }
    }
}