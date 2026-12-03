using System.Collections.Generic;
using UnityEngine;

namespace RickysSoftware
{
    public class UrbanRoadSpline
    {
        private readonly List<UrbanCurve> _curves = new List<UrbanCurve>();
        public IReadOnlyList<UrbanCurve> Curves => _curves;

        public void Clear() => _curves.Clear();
        public void AddCurve(UrbanCurve curve) { if (curve != null) _curves.Add(curve); }

        public void RebuildAll()
        {
            for (int i = 0; i < _curves.Count; i++) _curves[i].Rebuild();
        }

        public float GetTotalLength()
        {
            float total = 0f;
            for (int i = 0; i < _curves.Count; i++) total += _curves[i].GetTotalLength();
            return total;
        }
    }
}