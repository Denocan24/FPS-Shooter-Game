using System.Collections.Generic;
using UnityEngine;
using GraphModel;

namespace RickysSoftware
{
    [System.Serializable]
    public class RoadMouthCorners
    {
        public Node Node;
        public Vector3 Center;
        public Vector3 RoadLeft;
        public Vector3 RoadRight;
        public Vector3 SidewalkRoadLeft;
        public Vector3 SidewalkRoadRight;
        public Vector3 SidewalkLeft;
        public Vector3 SidewalkRight;
    }

    public class RoadNetworkSample
    {
        public RoadNetworkRoad Road;
        public Vector3 Position;
    }

    public class RoadNetworkRoad
    {
        public Edge Edge;
        public Node StartNode;
        public Node EndNode;
        public float RoadWidth;
        public int LaneCount;
        public bool HasSidewalks;
        public float RoadLength;
        public float SidewalkLength;
        public Vector3 Forward;
        public Vector3 Right;
        public UrbanCurve Curve;
        public List<Vector3> Centerline = new();
        public RoadMouthCorners StartMouth;
        public RoadMouthCorners EndMouth;
        public List<RoadNetworkRoad> NextRoads = new();
        public List<RoadNetworkRoad> PreviousRoads = new();

        public Vector3 SampleCurve(float normalizedDistance)
        {
            normalizedDistance = Mathf.Clamp01(normalizedDistance);
            if (Curve != null)
                return Curve.Evaluate(normalizedDistance);

            return Vector3.Lerp(StartMouth.Center, EndMouth.Center, normalizedDistance);
        }

        public List<RoadNetworkSample> SampleAlongRoad(float normalizedDistance, int levels, bool forward)
        {
            if (levels > 0 && (forward ? NextRoads : PreviousRoads).Count == 0)
                return null;

            List<RoadNetworkSample> samples = new();
            SampleAlongRoad(normalizedDistance, Mathf.Max(0, levels), forward, samples, new HashSet<RoadNetworkRoad>());
            return samples.Count > 0 ? samples : null;
        }

        private void SampleAlongRoad(float normalizedDistance, int levels, bool forward, List<RoadNetworkSample> samples, HashSet<RoadNetworkRoad> visited)
        {
            if (!visited.Add(this)) return;

            samples.Add(new RoadNetworkSample
            {
                Road = this,
                Position = SampleCurve(forward ? normalizedDistance : 1f - normalizedDistance)
            });

            if (levels == 0) return;

            List<RoadNetworkRoad> connected = forward ? NextRoads : PreviousRoads;
            Node junction = forward ? EndNode : StartNode;
            foreach (RoadNetworkRoad road in connected)
            {
                bool sampleForward = road.StartNode == junction;
                road.SampleAlongRoad(normalizedDistance, levels - 1, sampleForward, samples, visited);
            }
        }
    }

    public class RoadNetworkRoadComponent : MonoBehaviour
    {
        public RoadNetworkRoad Road;
        public float RoadWidth;
        public int LaneCount;
        public bool HasSidewalks;
        public float RoadLength;
        public float SidewalkLength;
        public Vector3 Forward;
        public Vector3 Right;
        public RoadMouthCorners StartMouth;
        public RoadMouthCorners EndMouth;

        public void Initialize(RoadNetworkRoad road)
        {
            Road = road;
            RoadWidth = road.RoadWidth;
            LaneCount = road.LaneCount;
            HasSidewalks = road.HasSidewalks;
            RoadLength = road.RoadLength;
            SidewalkLength = road.SidewalkLength;
            Forward = road.Forward;
            Right = road.Right;
            StartMouth = road.StartMouth;
            EndMouth = road.EndMouth;
        }
    }
}
