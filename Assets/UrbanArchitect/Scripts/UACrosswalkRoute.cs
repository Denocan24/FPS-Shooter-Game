using System.Collections.Generic;
using UnityEngine;

namespace RickysSoftware
{
    public class UACrosswalkRoute : MonoBehaviour
    {
        public string nodeId;
        public Vector3 nodeCenter;
        public Vector3 start;
        public Vector3 end;
        public bool generatedFromSidewalkPaths;

        private static readonly HashSet<UACrosswalkRoute> ActiveRoutes = new();

        private void OnEnable() => ActiveRoutes.Add(this);
        private void OnDisable() => ActiveRoutes.Remove(this);

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawLine(start, end);
            Gizmos.DrawSphere(start, 0.2f);
            Gizmos.DrawSphere(end, 0.2f);
        }

        public static bool HasRoutes(string targetNodeId)
        {
            foreach (UACrosswalkRoute route in ActiveRoutes)
            {
                if (route != null && route.nodeId == targetNodeId)
                    return true;
            }
            return false;
        }

        public static bool TryFindClosest(
            string targetNodeId, Vector3 from, Vector3 to, out Vector3 routeStart, out Vector3 routeEnd)
        {
            routeStart = default;
            routeEnd = default;
            float bestCost = float.MaxValue;
            foreach (UACrosswalkRoute route in ActiveRoutes)
            {
                if (route == null || route.nodeId != targetNodeId)
                    continue;

                float forwardCost = Vector3.Distance(from, route.start) + Vector3.Distance(route.end, to);
                if (forwardCost < bestCost)
                {
                    bestCost = forwardCost;
                    routeStart = route.start;
                    routeEnd = route.end;
                }

                float reverseCost = Vector3.Distance(from, route.end) + Vector3.Distance(route.start, to);
                if (reverseCost < bestCost)
                {
                    bestCost = reverseCost;
                    routeStart = route.end;
                    routeEnd = route.start;
                }
            }
            return bestCost < float.MaxValue;
        }

        public static bool TryBuildIntersectionPath(
            string targetNodeId, Vector3 from, Vector3 to, List<Vector3> result)
        {
            result.Clear();
            List<UACrosswalkRoute> routes = new();
            bool hasSidewalkRoutes = false;
            foreach (UACrosswalkRoute route in ActiveRoutes)
            {
                if (route != null && route.nodeId == targetNodeId && route.generatedFromSidewalkPaths)
                {
                    hasSidewalkRoutes = true;
                    break;
                }
            }
            foreach (UACrosswalkRoute route in ActiveRoutes)
            {
                if (route != null && route.nodeId == targetNodeId &&
                    (!hasSidewalkRoutes || route.generatedFromSidewalkPaths))
                    routes.Add(route);
            }
            if (routes.Count == 0)
                return false;

            int pointCount = routes.Count * 2;
            Vector3[] points = new Vector3[pointCount];
            int[] owners = new int[pointCount];
            Vector3 center = routes[0].nodeCenter;
            if (center == Vector3.zero)
            {
                string[] coordinates = targetNodeId.Split(',');
                if (coordinates.Length == 2 && int.TryParse(coordinates[0], out int x) &&
                    int.TryParse(coordinates[1], out int z))
                    center = new Vector3(x * 0.01f, 0f, z * 0.01f);
            }
            for (int i = 0; i < routes.Count; i++)
            {
                points[i * 2] = routes[i].start;
                points[i * 2 + 1] = routes[i].end;
                owners[i * 2] = i;
                owners[i * 2 + 1] = i;
            }

            float[,] costs = new float[pointCount, pointCount];
            Vector3[,] cornerPoints = new Vector3[pointCount, pointCount];
            for (int i = 0; i < pointCount; i++)
            for (int j = 0; j < pointCount; j++)
                costs[i, j] = float.PositiveInfinity;

            for (int i = 0; i < routes.Count; i++)
                AddEdge(costs, i * 2, i * 2 + 1, Vector3.Distance(points[i * 2], points[i * 2 + 1]));

            List<int> radialOrder = new(pointCount);
            for (int i = 0; i < pointCount; i++) radialOrder.Add(i);
            radialOrder.Sort((a, b) =>
                Mathf.Atan2(points[a].z - center.z, points[a].x - center.x).CompareTo(
                    Mathf.Atan2(points[b].z - center.z, points[b].x - center.x)));

            for (int i = 0; i < radialOrder.Count; i++)
            {
                int a = radialOrder[i];
                int b = radialOrder[(i + 1) % radialOrder.Count];
                if (owners[a] == owners[b]) continue;

                float connectorLength = Vector3.Distance(points[a], points[b]);
                float radiusA = Vector3.Distance(points[a], center);
                float radiusB = Vector3.Distance(points[b], center);
                float maximumConnectorLength = Mathf.Max(8f, Mathf.Max(radiusA, radiusB) * 1.5f);
                if (connectorLength <= maximumConnectorLength)
                    AddEdge(costs, a, b, connectorLength);
            }

            int startIndex = FindClosest(points, from);
            int endIndex = FindClosest(points, to);
            float[] distances = new float[pointCount];
            int[] previous = new int[pointCount];
            bool[] visited = new bool[pointCount];
            for (int i = 0; i < pointCount; i++)
            {
                distances[i] = float.PositiveInfinity;
                previous[i] = -1;
            }
            distances[startIndex] = 0f;

            for (int iteration = 0; iteration < pointCount; iteration++)
            {
                int current = -1;
                float currentDistance = float.PositiveInfinity;
                for (int i = 0; i < pointCount; i++)
                {
                    if (!visited[i] && distances[i] < currentDistance)
                    {
                        current = i;
                        currentDistance = distances[i];
                    }
                }
                if (current < 0) break;
                visited[current] = true;
                for (int next = 0; next < pointCount; next++)
                {
                    float candidate = currentDistance + costs[current, next];
                    if (candidate < distances[next])
                    {
                        distances[next] = candidate;
                        previous[next] = current;
                    }
                }
            }
            if (float.IsPositiveInfinity(distances[endIndex]))
                return false;

            List<int> indices = new() { endIndex };
            while (indices[^1] != startIndex)
                indices.Add(previous[indices[^1]]);
            indices.Reverse();

            result.Add(from);
            result.Add(points[indices[0]]);
            for (int i = 1; i < indices.Count; i++)
            {
                Vector3 corner = cornerPoints[indices[i - 1], indices[i]];
                if (corner != Vector3.zero) result.Add(corner);
                result.Add(points[indices[i]]);
            }
            result.Add(to);
            return true;
        }

        private static void AddEdge(float[,] costs, int a, int b, float cost)
        {
            costs[a, b] = cost;
            costs[b, a] = cost;
        }

        private static int FindClosest(Vector3[] points, Vector3 target)
        {
            int closest = 0;
            float closestDistance = float.MaxValue;
            for (int i = 0; i < points.Length; i++)
            {
                float distance = (points[i] - target).sqrMagnitude;
                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closest = i;
                }
            }
            return closest;
        }
    }
}
