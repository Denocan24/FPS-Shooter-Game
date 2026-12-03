using System;
using System.Collections.Generic;
using System.Linq;
using GraphModel;
using UnityEngine;

namespace RickysSoftware
{
    public enum UAPathType
    {
        Vehicle,
        Pedestrian,
        Custom
    }

    [Serializable]
    public class UAPath
    {
        public string id;
        public string name;
        public string sourceId;
        public UAPathType type;
        public bool generated;
        public bool userEdited;
        public bool loop;
        public float speedLimit = 10f;
        public Color color = Color.white;
        public List<Vector3> points = new();
        public List<string> outgoingPathIds = new();
        public List<string> connectedSourceIds = new();
        public string startNodeId;
        public string endNodeId;
        public UATrafficSignal trafficSignal;
        [Min(0f)] public float stopDistance = 4f;
    }

    [ExecuteAlways]
    public class UAPathNetwork : MonoBehaviour
    {
        private const int CurrentPathGenerationVersion = 3;

        public bool autoRebuildFromRoads = true;
        public bool generateVehiclePaths = true;
        public bool generatePedestrianPaths = true;
        [Min(1)] public int vehicleLanesPerDirection = 1;
        [Min(0.1f)] public float connectionDistance = 18f;
        public float vehiclePathHeight = 0.2f;
        public float pedestrianPathHeight = 0.1f;
        public List<UAPath> paths = new();
        [HideInInspector] public bool editPathPointsInScene;
        [HideInInspector] public int pathGenerationVersion;

        private readonly Dictionary<string, UAPath> pathById = new();
        private readonly List<GameObject> syntheticCrosswalkRoutes = new();

        private class PedestrianMouth
        {
            public string nodeId;
            public Vector3 incoming;
            public Vector3 outgoing;
            public bool hasIncoming;
            public bool hasOutgoing;
        }

        private void OnEnable()
        {
            RebuildIndex();
            // Rebuilding thousands of paths during an editor domain reload makes every
            // script compile hot-reload the entire generated city. Editor rebuilds are
            // explicit; runtime can still repair stale path data when entering play mode.
            if (Application.isPlaying && autoRebuildFromRoads && (pathGenerationVersion < CurrentPathGenerationVersion ||
                paths.Any(path => path != null && path.generated &&
                    (string.IsNullOrEmpty(path.startNodeId) || string.IsNullOrEmpty(path.endNodeId)))))
            {
                RebuildFromGenerator(GetComponent<UrbanArchitectGenerator>());
            }
            BuildSyntheticCrosswalkRoutes();
        }

        private void Start()
        {
            BuildSyntheticCrosswalkRoutes();
        }

        public void RebuildFromGenerator(UrbanArchitectGenerator generator)
        {
            if (generator == null)
                return;

            Roader roader = generator.GetComponent<Roader>();
            Graph graph = generator.cityGenerator != null ? generator.cityGenerator.roadGraph : generator.GetComponent<Graph>();
            if (roader == null || graph == null)
                return;

            List<Edge> graphEdges = generator.RoadNetworkRoads
                .Where(road => road?.Edge?.NodeA != null && road.Edge.NodeB != null)
                .Select(road => road.Edge)
                .Distinct()
                .ToList();
            HashSet<Edge> generatedEdges = new(graphEdges);
            bool migrateGeneratedPaths = pathGenerationVersion < CurrentPathGenerationVersion;
            Dictionary<string, UAPath> overrides = paths
                .Where(path => !migrateGeneratedPaths && path != null && path.generated && path.userEdited &&
                    !string.IsNullOrEmpty(path.id))
                .GroupBy(path => path.id)
                .ToDictionary(group => group.Key, group => group.First());
            Dictionary<string, UAPath> previousPaths = paths
                .Where(path => path != null && !string.IsNullOrEmpty(path.id))
                .GroupBy(path => path.id)
                .ToDictionary(group => group.Key, group => group.First());
            List<UAPath> rebuilt = paths
                .Where(path => path != null && (!path.generated || (!migrateGeneratedPaths && path.userEdited)))
                .ToList();

            foreach (Edge edge in graphEdges)
            {
                if (!generator.TryGetRoadNetworkRoad(edge, out RoadNetworkRoad generatedRoad))
                    continue;
                float roadWidth = generatedRoad.RoadWidth > 0f ? generatedRoad.RoadWidth : roader.roadWidth;
                List<Vector3> centerline = BuildEdgeCurveCenterline(generator, roader, edge, generatedRoad);
                if (centerline.Count < 2)
                    continue;

                string sourceId = GetEdgeSourceId(edge);
                string nodeAId = GetNodeId(edge.NodeA);
                string nodeBId = GetNodeId(edge.NodeB);
                List<string> connectedAtA = GetConnectedSourceIds(edge.NodeA, edge, generatedEdges);
                List<string> connectedAtB = GetConnectedSourceIds(edge.NodeB, edge, generatedEdges);
                if (generateVehiclePaths)
                {
                    bool majorRoad = graph.MajorEdges.Contains(edge);
                    int meshLaneCount = Mathf.Max(2, roader.GetConfiguredLaneCount(majorRoad));
                    int lanes = Mathf.Max(1, meshLaneCount / 2);
                    float laneWidth = roadWidth / (lanes * 2f);
                    for (int lane = 0; lane < lanes; lane++)
                    {
                        float offset = (lane + 0.5f) * laneWidth;
                        AddGeneratedPath(rebuilt, overrides, sourceId + ":vehicle:forward:" + lane,
                            sourceId, nodeAId, nodeBId, connectedAtB, UAPathType.Vehicle,
                            OffsetPolyline(centerline, offset, vehiclePathHeight),
                            "Vehicle Forward " + lane, 13.9f, new Color(0.1f, 0.65f, 1f));

                        List<Vector3> reverse = new(centerline);
                        reverse.Reverse();
                        AddGeneratedPath(rebuilt, overrides, sourceId + ":vehicle:reverse:" + lane,
                            sourceId, nodeBId, nodeAId, connectedAtA, UAPathType.Vehicle,
                            OffsetPolyline(reverse, offset, vehiclePathHeight),
                            "Vehicle Reverse " + lane, 13.9f, new Color(0.15f, 0.4f, 1f));
                    }
                }

                if (generatePedestrianPaths && roader.SideWalks)
                {
                    float sidewalkOffset = roadWidth * 0.5f + roader.sidewalkDistanceFromRoad +
                        roader.sideWalkWidth * 0.5f;
                    float height = roader.sideWalkHeight + pedestrianPathHeight;
                    AddGeneratedPath(rebuilt, overrides, sourceId + ":pedestrian:right", sourceId,
                        nodeAId, nodeBId, connectedAtB,
                        UAPathType.Pedestrian, OffsetPolyline(centerline, sidewalkOffset, height),
                        "Pedestrian Right", 1.4f, new Color(0.15f, 1f, 0.35f));

                    List<Vector3> reverse = new(centerline);
                    reverse.Reverse();
                    AddGeneratedPath(rebuilt, overrides, sourceId + ":pedestrian:left", sourceId,
                        nodeBId, nodeAId, connectedAtA,
                        UAPathType.Pedestrian, OffsetPolyline(reverse, sidewalkOffset, height),
                        "Pedestrian Left", 1.4f, new Color(0.2f, 0.85f, 0.25f));
                }
            }

            paths = rebuilt;
            foreach (UAPath path in paths)
            {
                if (path != null && previousPaths.TryGetValue(path.id, out UAPath previous))
                {
                    path.trafficSignal = previous.trafficSignal;
                    path.stopDistance = previous.stopDistance;
                }
            }
            RebuildConnections();
            RebuildIndex();
            pathGenerationVersion = CurrentPathGenerationVersion;
            BuildSyntheticCrosswalkRoutes();
        }

        public void BuildSyntheticCrosswalkRoutes()
        {
            if (!Application.isPlaying)
                return;

            foreach (GameObject routeObject in syntheticCrosswalkRoutes)
            {
                if (routeObject == null) continue;
                routeObject.SetActive(false);
                Destroy(routeObject);
            }
            syntheticCrosswalkRoutes.Clear();

            Dictionary<string, PedestrianMouth> mouths = new();
            foreach (UAPath path in paths)
            {
                if (path == null || path.type != UAPathType.Pedestrian || path.points == null || path.points.Count < 2)
                    continue;

                AddPedestrianMouth(mouths, path.startNodeId, path.sourceId,
                    GetWorldPoint(path, 0), false);
                AddPedestrianMouth(mouths, path.endNodeId, path.sourceId,
                    GetWorldPoint(path, path.points.Count - 1), true);
            }

            foreach (PedestrianMouth mouth in mouths.Values)
            {
                if (!mouth.hasIncoming || !mouth.hasOutgoing)
                    continue;

                GameObject routeObject = new("Synthetic Crosswalk Route")
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                UACrosswalkRoute route = routeObject.AddComponent<UACrosswalkRoute>();
                route.nodeId = mouth.nodeId;
                route.nodeCenter = ParseNodeCenter(mouth.nodeId);
                route.start = mouth.incoming;
                route.end = mouth.outgoing;
                float maximumJunctionRadius = Mathf.Max(50f, connectionDistance * 2f);
                if (Vector3.Distance(route.start, route.nodeCenter) > maximumJunctionRadius ||
                    Vector3.Distance(route.end, route.nodeCenter) > maximumJunctionRadius)
                {
                    Destroy(routeObject);
                    continue;
                }
                route.generatedFromSidewalkPaths = true;
                syntheticCrosswalkRoutes.Add(routeObject);
            }
        }

        private static void AddPedestrianMouth(Dictionary<string, PedestrianMouth> mouths,
            string nodeId, string sourceId, Vector3 point, bool incoming)
        {
            if (string.IsNullOrEmpty(nodeId) || string.IsNullOrEmpty(sourceId))
                return;
            string key = nodeId + "|" + sourceId;
            if (!mouths.TryGetValue(key, out PedestrianMouth mouth))
            {
                mouth = new PedestrianMouth { nodeId = nodeId };
                mouths.Add(key, mouth);
            }
            if (incoming)
            {
                mouth.incoming = point;
                mouth.hasIncoming = true;
            }
            else
            {
                mouth.outgoing = point;
                mouth.hasOutgoing = true;
            }
        }

        private static Vector3 ParseNodeCenter(string nodeId)
        {
            string[] coordinates = nodeId.Split(',');
            if (coordinates.Length == 2 && int.TryParse(coordinates[0], out int x) &&
                int.TryParse(coordinates[1], out int z))
                return new Vector3(x * 0.01f, 0f, z * 0.01f);
            return Vector3.zero;
        }

        public UAPath AddManualPath(UAPathType type)
        {
            UAPath path = new()
            {
                id = Guid.NewGuid().ToString("N"),
                name = "Manual " + type,
                type = type,
                generated = false,
                userEdited = true,
                speedLimit = type == UAPathType.Vehicle ? 13.9f : 1.4f,
                color = type == UAPathType.Vehicle ? Color.cyan : Color.green
            };
            Vector3 origin = transform.InverseTransformPoint(transform.position);
            path.points.Add(origin);
            path.points.Add(origin + Vector3.forward * 10f);
            paths.Add(path);
            RebuildConnections();
            RebuildIndex();
            return path;
        }

        public void ClearGeneratedPaths()
        {
            paths.RemoveAll(path => path != null && path.generated && !path.userEdited);
            RebuildConnections();
            RebuildIndex();
        }

        public UAPath GetPath(string id)
        {
            if (pathById.Count != paths.Count)
                RebuildIndex();
            return !string.IsNullOrEmpty(id) && pathById.TryGetValue(id, out UAPath path) ? path : null;
        }

        public List<UAPath> GetPaths(UAPathType type)
        {
            return paths.Where(path => path != null && path.type == type && path.points.Count >= 2).ToList();
        }

        public UAPath FindClosestPath(Vector3 worldPosition, UAPathType type, out float distanceAlongPath)
        {
            UAPath bestPath = null;
            float bestDistanceSquared = float.MaxValue;
            distanceAlongPath = 0f;

            foreach (UAPath path in GetPaths(type))
            {
                float traversed = 0f;
                for (int i = 1; i < path.points.Count; i++)
                {
                    Vector3 a = transform.TransformPoint(path.points[i - 1]);
                    Vector3 b = transform.TransformPoint(path.points[i]);
                    Vector3 segment = b - a;
                    float segmentLengthSquared = segment.sqrMagnitude;
                    float t = segmentLengthSquared > 0.0001f
                        ? Mathf.Clamp01(Vector3.Dot(worldPosition - a, segment) / segmentLengthSquared)
                        : 0f;
                    Vector3 closest = Vector3.Lerp(a, b, t);
                    float squaredDistance = (worldPosition - closest).sqrMagnitude;
                    if (squaredDistance < bestDistanceSquared)
                    {
                        bestDistanceSquared = squaredDistance;
                        bestPath = path;
                        distanceAlongPath = traversed + Mathf.Sqrt(segmentLengthSquared) * t;
                    }
                    traversed += Mathf.Sqrt(segmentLengthSquared);
                }
            }

            return bestPath;
        }

        public float GetLength(UAPath path)
        {
            if (path?.points == null) return 0f;
            float length = 0f;
            for (int i = 1; i < path.points.Count; i++)
                length += Vector3.Distance(transform.TransformPoint(path.points[i - 1]), transform.TransformPoint(path.points[i]));
            return length;
        }

        public bool Sample(UAPath path, float distance, out Vector3 position, out Vector3 tangent)
        {
            position = transform.position;
            tangent = transform.forward;
            if (path?.points == null || path.points.Count < 2)
                return false;

            float length = GetLength(path);
            if (path.loop && length > 0.001f)
                distance = Mathf.Repeat(distance, length);
            else
                distance = Mathf.Clamp(distance, 0f, length);

            for (int i = 1; i < path.points.Count; i++)
            {
                Vector3 a = transform.TransformPoint(path.points[i - 1]);
                Vector3 b = transform.TransformPoint(path.points[i]);
                float segmentLength = Vector3.Distance(a, b);
                if (segmentLength < 0.0001f) continue;
                if (distance <= segmentLength || i == path.points.Count - 1)
                {
                    position = Vector3.Lerp(a, b, Mathf.Clamp01(distance / segmentLength));
                    tangent = (b - a).normalized;
                    return true;
                }
                distance -= segmentLength;
            }

            return false;
        }

        public Vector3 GetWorldPoint(UAPath path, int pointIndex)
        {
            return transform.TransformPoint(path.points[pointIndex]);
        }

        public void SetWorldPoint(UAPath path, int pointIndex, Vector3 worldPosition)
        {
            path.points[pointIndex] = transform.InverseTransformPoint(worldPosition);
            path.userEdited = true;
            RebuildConnections();
        }

        public void RebuildConnections()
        {
            foreach (UAPath path in paths)
                path?.outgoingPathIds.Clear();

            foreach (UAPath path in paths.Where(IsUsable))
            {
                Vector3 end = GetWorldPoint(path, path.points.Count - 1);
                foreach (UAPath candidate in paths.Where(IsUsable))
                {
                    if (ReferenceEquals(path, candidate) || path.type != candidate.type)
                        continue;
                    bool generatedConnection = path.generated && candidate.generated;
                    if (generatedConnection && path.sourceId == candidate.sourceId)
                        continue;
                    if (generatedConnection && !string.IsNullOrEmpty(path.endNodeId) &&
                        !string.IsNullOrEmpty(candidate.startNodeId))
                    {
                        if (path.endNodeId == candidate.startNodeId &&
                            path.connectedSourceIds != null && path.connectedSourceIds.Contains(candidate.sourceId))
                            path.outgoingPathIds.Add(candidate.id);
                        continue;
                    }
                    if (generatedConnection && (path.connectedSourceIds == null ||
                        !path.connectedSourceIds.Contains(candidate.sourceId)))
                        continue;

                    float maximumDistance = generatedConnection ? connectionDistance * 2f : connectionDistance;
                    if (Vector3.Distance(end, GetWorldPoint(candidate, 0)) <= maximumDistance)
                        path.outgoingPathIds.Add(candidate.id);
                }
            }
        }

        public void ClearPaths()
        {
            paths.Clear();
            pathById.Clear();
            foreach (GameObject routeObject in syntheticCrosswalkRoutes)
            {
                if (routeObject == null) continue;
                if (Application.isPlaying) Destroy(routeObject);
                else DestroyImmediate(routeObject);
            }
            syntheticCrosswalkRoutes.Clear();
        }

        private static bool IsUsable(UAPath path)
        {
            return path != null && !string.IsNullOrEmpty(path.id) && path.points != null && path.points.Count >= 2;
        }

        private void RebuildIndex()
        {
            pathById.Clear();
            foreach (UAPath path in paths)
            {
                if (path != null && !string.IsNullOrEmpty(path.id))
                    pathById[path.id] = path;
            }
        }

        private void AddGeneratedPath(List<UAPath> destination, Dictionary<string, UAPath> overrides,
            string id, string sourceId, string startNodeId, string endNodeId,
            List<string> connectedSourceIds, UAPathType type,
            List<Vector3> worldPoints, string pathName,
            float speed, Color color)
        {
            if (worldPoints.Count < 2)
                return;

            if (overrides.TryGetValue(id, out UAPath existing))
            {
                existing.sourceId = sourceId;
                existing.startNodeId = startNodeId;
                existing.endNodeId = endNodeId;
                existing.connectedSourceIds = new List<string>(connectedSourceIds);
                return;
            }

            destination.Add(new UAPath
            {
                id = id,
                sourceId = sourceId,
                startNodeId = startNodeId,
                endNodeId = endNodeId,
                connectedSourceIds = new List<string>(connectedSourceIds),
                name = pathName,
                type = type,
                generated = true,
                speedLimit = speed,
                color = color,
                points = worldPoints.Select(point => transform.InverseTransformPoint(point)).ToList()
            });
        }

        private static string GetEdgeSourceId(Edge edge)
        {
            string a = Mathf.RoundToInt(edge.NodeA.X * 1000f) + "," + Mathf.RoundToInt(edge.NodeA.Y * 1000f);
            string b = Mathf.RoundToInt(edge.NodeB.X * 1000f) + "," + Mathf.RoundToInt(edge.NodeB.Y * 1000f);
            return string.CompareOrdinal(a, b) <= 0 ? a + "|" + b : b + "|" + a;
        }

        private static string GetNodeId(Node node)
        {
            return Mathf.RoundToInt(node.X * 1000f) + "," + Mathf.RoundToInt(node.Y * 1000f);
        }

        private static List<string> GetConnectedSourceIds(Node node, Edge currentEdge,
            HashSet<Edge> generatedEdges)
        {
            if (node?.Edges == null)
                return new List<string>();

            return node.Edges
                .Where(edge => edge != null && edge.NodeA != null && edge.NodeB != null &&
                    !edge.Equals(currentEdge) && generatedEdges.Contains(edge))
                .Select(GetEdgeSourceId)
                .Distinct()
                .ToList();
        }

        private static List<Vector3> BuildEdgeCurveCenterline(UrbanArchitectGenerator generator, Roader roader,
            Edge edge, RoadNetworkRoad generatedRoad)
        {
            Vector3 pointA = generatedRoad?.StartMouth != null
                ? generatedRoad.StartMouth.Center
                : generator.GetPosHeightOnTerrain(new Vector3(edge.NodeA.X * 10f, 0f, edge.NodeA.Y * 10f));
            Vector3 pointB = generatedRoad?.EndMouth != null
                ? generatedRoad.EndMouth.Center
                : generator.GetPosHeightOnTerrain(new Vector3(edge.NodeB.X * 10f, 0f, edge.NodeB.Y * 10f));
            Vector3 forward = pointB - pointA;
            forward.y = 0f;
            float edgeLength = forward.magnitude;
            if (edgeLength < 0.01f)
                return new List<Vector3>();
            forward /= edgeLength;

            Vector3 startMouth = pointA;
            Vector3 endMouth = pointB;

            UrbanCurve edgeCurve = generatedRoad?.Curve ?? generator.TryAddCurveForEdge(edge);
            if (roader != null && roader.curvedRoads && edgeCurve != null)
            {
                return edgeCurve.BuildTrimmedCenterline(
                    startMouth,
                    endMouth,
                    0.05f,
                    0.95f,
                    roader.curveEndStraightRatio,
                    Mathf.Max(2, roader.curveSegments),
                    roader.curveStrength);
            }

            return new List<Vector3> { startMouth, endMouth };
        }

        private static List<Vector3> OffsetPolyline(List<Vector3> points, float offset, float heightOffset)
        {
            List<Vector3> result = new(points.Count);
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 tangent;
                if (i == 0) tangent = points[1] - points[0];
                else if (i == points.Count - 1) tangent = points[^1] - points[^2];
                else tangent = points[i + 1] - points[i - 1];
                tangent.y = 0f;
                tangent = tangent.sqrMagnitude > 0.0001f ? tangent.normalized : Vector3.forward;
                Vector3 right = Vector3.Cross(Vector3.up, tangent).normalized;
                result.Add(points[i] + right * offset + Vector3.up * heightOffset);
            }
            return result;
        }

        private void OnDrawGizmosSelected()
        {
            foreach (UAPath path in paths.Where(IsUsable))
            {
                Gizmos.color = path.color;
                for (int i = 1; i < path.points.Count; i++)
                    Gizmos.DrawLine(GetWorldPoint(path, i - 1), GetWorldPoint(path, i));
            }
        }
    }
}
