using System.Collections.Generic;
using UnityEngine;

namespace RickysSoftware
{
    public class UAPathFollower : MonoBehaviour
    {
        public UAPathNetwork network;
        public UAPathType pathType = UAPathType.Vehicle;
        public string pathId;
        public float speed = 8f;
        public float turnSpeed = 8f;
        public float verticalOffset;
        public bool usePathSpeedLimit = true;
        public bool chooseRandomOutgoingPath = true;
        public Animator animator;
        public string animatorSpeedParameter = "Speed";
        public bool avoidOtherVehicles = true;
        [Min(0.1f)] public float vehicleLength = 4f;
        [Min(0f)] public float minimumFollowingDistance = 3f;
        [Min(0.1f)] public float detectionDistance = 15f;
        [Min(0.1f)] public float laneDetectionWidth = 2.5f;
        [Min(0.1f)] public float acceleration = 4f;
        [Min(0.1f)] public float braking = 10f;
        public bool yieldToPedestrians = true;
        [Min(0f)] public float crosswalkStopDistance = 6f;

        private static readonly HashSet<UAPathFollower> ActiveFollowers = new();
        private static readonly Dictionary<string, int> ActivePedestrianJunctions = new();

        private UAPath currentPath;
        private float distance;
        private bool transitioning;
        private Vector3 transitionStart;
        private Vector3 transitionControl;
        private Vector3 transitionEnd;
        private float transitionDistance;
        private float transitionProgress;
        private readonly List<Vector3> transitionPolyline = new();
        private bool useTransitionPolyline;
        private bool movingBackward;
        private float currentSpeed;
        private bool blockedByVehicle;
        private string transitionNodeId;
        private string transitionFromPathId;
        private string registeredPedestrianJunction;
        private Vector3 originalPosition;
        private Quaternion originalRotation;

        public float CurrentSpeed => currentSpeed;

        private void OnEnable()
        {
            ActiveFollowers.Add(this);
        }

        private void OnDisable()
        {
            UnregisterPedestrianTransition();
            ActiveFollowers.Remove(this);
        }

        private void Start()
        {
            originalPosition = transform.position;
            originalRotation = transform.rotation;
            ResolvePath();
        }

        private void Update()
        {
            if (network == null || currentPath == null)
            {
                ResolvePath();
                return;
            }

            float requestedSpeed = usePathSpeedLimit ? currentPath.speedLimit : speed;
            requestedSpeed = Mathf.Max(0f, requestedSpeed);
            float targetSpeed = GetTargetSpeed(requestedSpeed);
            float speedChange = targetSpeed < currentSpeed ? braking : acceleration;
            currentSpeed = blockedByVehicle
                ? 0f
                : Mathf.MoveTowards(currentSpeed, targetSpeed, speedChange * Time.deltaTime);
            float movementSpeed = currentSpeed;
            if (transitioning)
            {
                transitionProgress += movementSpeed * Time.deltaTime;
                float t = transitionDistance > 0.001f ? Mathf.Clamp01(transitionProgress / transitionDistance) : 1f;
                Vector3 position;
                Vector3 tangent;
                if (useTransitionPolyline)
                    SampleTransitionPolyline(transitionProgress, out position, out tangent);
                else
                {
                    position = QuadraticBezier(transitionStart, transitionControl, transitionEnd, t);
                    tangent = 2f * (1f - t) * (transitionControl - transitionStart) +
                        2f * t * (transitionEnd - transitionControl);
                }
                MoveTo(position, tangent);
                if (t >= 1f)
                {
                    transitioning = false;
                    UnregisterPedestrianTransition();
                    distance = 0f;
                }
            }
            else
            {
                float pathLength = network.GetLength(currentPath);
                float proposedDistance = distance + (movingBackward ? -1f : 1f) * movementSpeed * Time.deltaTime;
                if (!movingBackward)
                    proposedDistance = Mathf.Max(distance, Mathf.Min(proposedDistance, GetMaximumLaneDistance()));
                bool mustStop = MustStopAtPathEnd(out float requiredStopDistance);
                float stopPoint = Mathf.Max(0f, pathLength - requiredStopDistance);
                if (!movingBackward && distance <= stopPoint && mustStop)
                {
                    distance = Mathf.Min(proposedDistance, stopPoint);
                }
                else
                {
                    distance = proposedDistance;
                }

                if (!currentPath.loop && !movingBackward && distance >= pathLength)
                {
                    if (MoveToNextPath())
                    {
                        if (animator != null && !string.IsNullOrEmpty(animatorSpeedParameter))
                            animator.SetFloat(animatorSpeedParameter, movementSpeed);
                        return;
                    }
                    distance = pathLength;
                    movingBackward = false;
                    currentSpeed = 0f;
                    movementSpeed = 0f;
                }
                else if (!currentPath.loop && movingBackward && distance <= 0f)
                {
                    distance = 0f;
                    movingBackward = false;
                }

                if (network.Sample(currentPath, distance, out Vector3 position, out Vector3 tangent))
                {
                    if (movingBackward) tangent = -tangent;
                    MoveTo(position + Vector3.up * verticalOffset, tangent);
                }
            }

            if (animator != null && !string.IsNullOrEmpty(animatorSpeedParameter))
                animator.SetFloat(animatorSpeedParameter, movementSpeed);
        }

        public void SetPath(UAPathNetwork targetNetwork, UAPath path, float startDistance = 0f)
        {
            network = targetNetwork;
            currentPath = path;
            pathId = path?.id;
            pathType = path != null ? path.type : pathType;
            distance = Mathf.Max(0f, startDistance);
            transitioning = false;
            UnregisterPedestrianTransition();
            movingBackward = false;
            currentSpeed = 0f;
            if (network != null && currentPath != null && network.Sample(currentPath, distance, out Vector3 position, out Vector3 tangent))
                MoveTo(position + Vector3.up * verticalOffset, tangent);
        }

        private void ResolvePath()
        {
            if (network == null)
                network = FindFirstObjectByType<UAPathNetwork>();
            if (network == null) return;

            currentPath = network.GetPath(pathId);
            if (currentPath == null)
                currentPath = network.FindClosestPath(transform.position, pathType, out distance);
            if (currentPath != null)
                pathId = currentPath.id;
        }

        private bool MoveToNextPath()
        {
            if (currentPath.outgoingPathIds == null || currentPath.outgoingPathIds.Count == 0)
                return false;
            if (currentPath.type == UAPathType.Pedestrian && IsVehicleInsideJunction(currentPath.endNodeId))
                return false;

            network.Sample(currentPath, network.GetLength(currentPath), out transitionStart, out Vector3 incomingTangent);
            System.Collections.Generic.List<UAPath> candidates = new();
            List<Vector3> pedestrianRoute = new();
            foreach (string outgoingId in currentPath.outgoingPathIds)
            {
                UAPath candidate = network.GetPath(outgoingId);
                if (candidate == null || candidate.points.Count < 2 || !IsPathEntryClear(candidate))
                    continue;
                if (currentPath.type == UAPathType.Pedestrian)
                {
                    network.Sample(candidate, 0f, out Vector3 candidateStart, out _);
                    if (!UACrosswalkRoute.TryBuildIntersectionPath(
                        currentPath.endNodeId, transitionStart, candidateStart, pedestrianRoute))
                        continue;
                }
                if (currentPath.type == UAPathType.Vehicle && !IsAllowedVehicleTurn(currentPath, candidate))
                    continue;
                candidates.Add(candidate);
            }

            if (candidates.Count == 0)
            {
                if (!IsDeadEnd(currentPath))
                    return false;
                UAPath uTurnPath = FindUTurnPath();
                if (uTurnPath == null)
                {
                    RespawnAtOriginalLocation();
                    return true;
                }
                candidates.Add(uTurnPath);
            }

            int index = chooseRandomOutgoingPath ? Random.Range(0, candidates.Count) : 0;
            UAPath nextPath = candidates[index];

            transitionStart += Vector3.up * verticalOffset;
            transitionEnd = network.GetWorldPoint(nextPath, 0) + Vector3.up * verticalOffset;
            network.Sample(nextPath, 0f, out _, out Vector3 outgoingTangent);
            useTransitionPolyline = false;
            transitionPolyline.Clear();
            if (currentPath.type == UAPathType.Pedestrian && UACrosswalkRoute.TryBuildIntersectionPath(
                currentPath.endNodeId, transitionStart, transitionEnd, pedestrianRoute))
            {
                useTransitionPolyline = true;
                for (int i = 0; i < pedestrianRoute.Count; i++)
                {
                    Vector3 point = pedestrianRoute[i];
                    if (i > 0 && i < pedestrianRoute.Count - 1)
                        point += Vector3.up * verticalOffset;
                    transitionPolyline.Add(point);
                }
            }
            else if (currentPath.type == UAPathType.Pedestrian)
                return false;
            else
                transitionControl = FindTurnControlPoint(
                    transitionStart, incomingTangent, transitionEnd, outgoingTangent);
            transitionDistance = useTransitionPolyline
                ? GetTransitionPolylineLength()
                : Vector3.Distance(transitionStart, transitionControl) +
                    Vector3.Distance(transitionControl, transitionEnd);
            transitionProgress = 0f;
            transitioning = transitionDistance > 0.05f;
            transitionNodeId = currentPath.endNodeId;
            transitionFromPathId = currentPath.id;
            if (currentPath.type == UAPathType.Pedestrian && transitioning)
                RegisterPedestrianTransition(transitionNodeId);
            currentPath = nextPath;
            pathId = nextPath.id;
            distance = 0f;
            movingBackward = false;
            return true;
        }

        private bool IsDeadEnd(UAPath path)
        {
            if (path == null || string.IsNullOrEmpty(path.endNodeId))
                return false;

            foreach (UAPath candidate in network.GetPaths(UAPathType.Vehicle))
            {
                if (candidate != null && candidate.generated && candidate.sourceId != path.sourceId &&
                    candidate.startNodeId == path.endNodeId)
                    return false;
            }
            return true;
        }

        private bool IsAllowedVehicleTurn(UAPath incoming, UAPath outgoing)
        {
            if (!incoming.generated || !outgoing.generated ||
                string.IsNullOrEmpty(incoming.sourceId) || string.IsNullOrEmpty(outgoing.sourceId))
                return true;

            string incomingDirection = GetPathDirection(incoming.id);
            int incomingLane = GetLaneIndex(incoming.id);
            int laneCount = GetLaneCount(incoming.sourceId, incomingDirection);
            if (string.IsNullOrEmpty(incomingDirection) || incomingLane < 0 || laneCount <= 1)
                return true;

            bool isInnerLane = incomingLane == 0;
            bool isOuterLane = incomingLane == laneCount - 1;
            if (!isInnerLane && !isOuterLane)
                return true;

            network.Sample(incoming, network.GetLength(incoming), out _, out Vector3 incomingTangent);
            network.Sample(outgoing, 0f, out _, out Vector3 outgoingTangent);
            incomingTangent.y = 0f;
            outgoingTangent.y = 0f;
            if (incomingTangent.sqrMagnitude < 0.0001f || outgoingTangent.sqrMagnitude < 0.0001f)
                return true;

            float turn = Vector3.Cross(incomingTangent.normalized, outgoingTangent.normalized).y;
            bool isLeftTurn = turn < -0.1f;
            bool isRightTurn = turn > 0.1f;
            return (isInnerLane && isLeftTurn) || (isOuterLane && isRightTurn);
        }

        private int GetLaneCount(string sourceId, string direction)
        {
            int count = 0;
            foreach (UAPath path in network.GetPaths(UAPathType.Vehicle))
            {
                if (path.sourceId == sourceId && GetPathDirection(path.id) == direction)
                    count++;
            }
            return count;
        }

        private static string GetPathDirection(string pathId)
        {
            if (string.IsNullOrEmpty(pathId))
                return string.Empty;
            if (pathId.Contains(":vehicle:forward:"))
                return "forward";
            if (pathId.Contains(":vehicle:reverse:"))
                return "reverse";
            return string.Empty;
        }

        private UAPath FindUTurnPath()
        {
            if (currentPath.type != UAPathType.Vehicle || string.IsNullOrEmpty(currentPath.sourceId) ||
                string.IsNullOrEmpty(currentPath.endNodeId))
                return null;

            bool currentIsForward = currentPath.id.Contains(":vehicle:forward:");
            bool currentIsReverse = currentPath.id.Contains(":vehicle:reverse:");
            if (!currentIsForward && !currentIsReverse)
                return null;

            int targetLane = currentIsForward ? GetHighestLaneIndex(currentPath.sourceId, false) : 0;
            string targetDirection = currentIsForward ? ":vehicle:reverse:" : ":vehicle:forward:";
            UAPath selected = null;
            foreach (UAPath candidate in network.GetPaths(UAPathType.Vehicle))
            {
                if (candidate == currentPath || candidate.sourceId != currentPath.sourceId ||
                    candidate.startNodeId != currentPath.endNodeId ||
                    !candidate.id.Contains(targetDirection) || GetLaneIndex(candidate.id) != targetLane)
                    continue;

                selected = candidate;
                break;
            }
            return selected;
        }

        private void RespawnAtOriginalLocation()
        {
            transform.SetPositionAndRotation(originalPosition, originalRotation);
            currentPath = null;
            pathId = null;
            distance = 0f;
            transitioning = false;
            transitionPolyline.Clear();
            movingBackward = false;
            currentSpeed = 0f;
            UnregisterPedestrianTransition();
            ResolvePath();
        }

        private int GetHighestLaneIndex(string sourceId, bool forward)
        {
            string direction = forward ? ":vehicle:forward:" : ":vehicle:reverse:";
            int highestLane = 0;
            foreach (UAPath path in network.GetPaths(UAPathType.Vehicle))
            {
                if (path.sourceId == sourceId && path.id.Contains(direction))
                    highestLane = Mathf.Max(highestLane, GetLaneIndex(path.id));
            }
            return highestLane;
        }

        private static int GetLaneIndex(string pathId)
        {
            if (string.IsNullOrEmpty(pathId))
                return -1;

            int separator = pathId.LastIndexOf(':');
            return separator >= 0 && int.TryParse(pathId[(separator + 1)..], out int laneIndex)
                ? laneIndex
                : -1;
        }

        private bool IsPathEntryClear(UAPath candidate)
        {
            if (!avoidOtherVehicles || candidate.type != UAPathType.Vehicle)
                return true;

            foreach (UAPathFollower other in ActiveFollowers)
            {
                if (other == null || other == this || !other.isActiveAndEnabled || other.network != network ||
                    other.currentPath == null)
                    continue;

                float requiredCenterDistance = minimumFollowingDistance + vehicleLength * 0.5f +
                    other.vehicleLength * 0.5f;
                if (other.transitioning && !string.IsNullOrEmpty(currentPath.endNodeId) &&
                    other.transitionNodeId == currentPath.endNodeId)
                {
                    bool sameIncomingLane = other.transitionFromPathId == currentPath.id;
                    if (!sameIncomingLane || other.transitionProgress < requiredCenterDistance)
                        return false;
                }
                if (!ReferenceEquals(other.currentPath, candidate))
                    continue;

                if (!other.transitioning && other.distance < requiredCenterDistance)
                    return false;
            }
            return true;
        }

        private float GetTargetSpeed(float requestedSpeed)
        {
            blockedByVehicle = false;
            if (!movingBackward && MustStopAtPathEnd(out float requiredStopDistance))
            {
                float stopPoint = Mathf.Max(0f, network.GetLength(currentPath) - requiredStopDistance);
                float distanceToStop = Mathf.Max(0f, stopPoint - distance);
                requestedSpeed *= Mathf.Clamp01(distanceToStop / Mathf.Max(0.1f, detectionDistance));
            }

            if (!avoidOtherVehicles || currentPath.type != UAPathType.Vehicle)
                return requestedSpeed;

            float nearestGap = float.MaxValue;
            foreach (UAPathFollower other in ActiveFollowers)
            {
                if (other == null || other == this || !other.isActiveAndEnabled || other.network != network ||
                    other.currentPath == null || other.currentPath.type != UAPathType.Vehicle)
                    continue;

                if (!transitioning && !other.transitioning && ReferenceEquals(currentPath, other.currentPath) &&
                    movingBackward == other.movingBackward)
                {
                    float pathGap = movingBackward ? distance - other.distance : other.distance - distance;
                    if (pathGap > 0f)
                    {
                        float laneBumperGap = pathGap - vehicleLength * 0.5f - other.vehicleLength * 0.5f;
                        nearestGap = Mathf.Min(nearestGap, laneBumperGap);
                    }
                    continue;
                }
                if (!transitioning && !other.transitioning && !string.IsNullOrEmpty(currentPath.sourceId) &&
                    currentPath.sourceId == other.currentPath.sourceId)
                    continue;

                Vector3 delta = other.transform.position - transform.position;
                delta.y = 0f;
                Vector3 forward = transform.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude < 0.0001f)
                    continue;
                forward.Normalize();
                float forwardDistance = Vector3.Dot(delta, forward);
                if (forwardDistance <= 0f || forwardDistance > detectionDistance)
                    continue;
                float lateralDistance = (delta - forward * forwardDistance).magnitude;
                if (lateralDistance > laneDetectionWidth)
                    continue;

                float bumperGap = delta.magnitude - vehicleLength * 0.5f - other.vehicleLength * 0.5f;
                nearestGap = Mathf.Min(nearestGap, bumperGap);
            }

            if (nearestGap == float.MaxValue)
                return requestedSpeed;
            if (nearestGap <= minimumFollowingDistance)
            {
                blockedByVehicle = true;
                return 0f;
            }

            float slowingRange = Mathf.Max(0.1f, detectionDistance - minimumFollowingDistance);
            float speedFactor = Mathf.Clamp01((nearestGap - minimumFollowingDistance) / slowingRange);
            return requestedSpeed * speedFactor;
        }

        private float GetMaximumLaneDistance()
        {
            if (!avoidOtherVehicles || currentPath.type != UAPathType.Vehicle || transitioning)
                return float.MaxValue;

            float maximumDistance = float.MaxValue;
            foreach (UAPathFollower other in ActiveFollowers)
            {
                if (other == null || other == this || !other.isActiveAndEnabled || other.network != network ||
                    other.transitioning || !ReferenceEquals(currentPath, other.currentPath) ||
                    movingBackward != other.movingBackward)
                    continue;

                float pathGap = movingBackward ? distance - other.distance : other.distance - distance;
                if (pathGap <= 0f)
                    continue;
                float requiredCenterDistance = minimumFollowingDistance + vehicleLength * 0.5f +
                    other.vehicleLength * 0.5f;
                maximumDistance = Mathf.Min(maximumDistance, other.distance - requiredCenterDistance);
            }
            return maximumDistance;
        }

        private bool MustStopAtPathEnd(out float requiredStopDistance)
        {
            requiredStopDistance = currentPath.stopDistance;
            bool signalStop = currentPath.trafficSignal != null && !currentPath.trafficSignal.CanProceed;
            bool pedestrianStop = yieldToPedestrians && currentPath.type == UAPathType.Vehicle &&
                !string.IsNullOrEmpty(currentPath.endNodeId) &&
                ActivePedestrianJunctions.ContainsKey(currentPath.endNodeId);
            bool blockedJunction = currentPath.type == UAPathType.Vehicle && IsOutgoingJunctionBlocked();
            if (currentPath.type == UAPathType.Vehicle && (signalStop || pedestrianStop || blockedJunction))
                requiredStopDistance = GetCrosswalkQueueStopDistance();
            return signalStop || pedestrianStop || blockedJunction;
        }

        private float GetCrosswalkQueueStopDistance()
        {
            return Mathf.Max(crosswalkStopDistance,
                currentPath.stopDistance + Mathf.Max(4f, vehicleLength) +
                Mathf.Max(3f, minimumFollowingDistance));
        }

        private bool IsOutgoingJunctionBlocked()
        {
            if (currentPath.outgoingPathIds == null || currentPath.outgoingPathIds.Count == 0)
                return false;
            foreach (string outgoingId in currentPath.outgoingPathIds)
            {
                UAPath candidate = network.GetPath(outgoingId);
                if (candidate != null && candidate.type == UAPathType.Vehicle && IsPathEntryClear(candidate))
                    return false;
            }
            return true;
        }

        private static bool IsVehicleInsideJunction(string nodeId)
        {
            if (string.IsNullOrEmpty(nodeId))
                return false;
            foreach (UAPathFollower follower in ActiveFollowers)
            {
                if (follower == null || follower.network == null || follower.currentPath == null ||
                    follower.currentPath.type != UAPathType.Vehicle)
                    continue;
                if (follower.transitioning && follower.transitionNodeId == nodeId)
                    return true;
                if (!follower.transitioning && !follower.movingBackward &&
                    follower.currentPath.endNodeId == nodeId && follower.currentSpeed > 0.1f)
                {
                    float pathLength = follower.network.GetLength(follower.currentPath);
                    float stopPoint = Mathf.Max(0f, pathLength - follower.GetCrosswalkQueueStopDistance());
                    if (follower.distance >= stopPoint)
                        return true;
                }
            }
            return false;
        }

        private void RegisterPedestrianTransition(string nodeId)
        {
            UnregisterPedestrianTransition();
            if (string.IsNullOrEmpty(nodeId))
                return;
            registeredPedestrianJunction = nodeId;
            ActivePedestrianJunctions.TryGetValue(nodeId, out int count);
            ActivePedestrianJunctions[nodeId] = count + 1;
        }

        private void UnregisterPedestrianTransition()
        {
            if (string.IsNullOrEmpty(registeredPedestrianJunction))
                return;
            if (ActivePedestrianJunctions.TryGetValue(registeredPedestrianJunction, out int count))
            {
                if (count <= 1) ActivePedestrianJunctions.Remove(registeredPedestrianJunction);
                else ActivePedestrianJunctions[registeredPedestrianJunction] = count - 1;
            }
            registeredPedestrianJunction = null;
        }

        private float GetTransitionPolylineLength()
        {
            float length = 0f;
            for (int i = 1; i < transitionPolyline.Count; i++)
                length += Vector3.Distance(transitionPolyline[i - 1], transitionPolyline[i]);
            return length;
        }

        private void SampleTransitionPolyline(float targetDistance, out Vector3 position, out Vector3 tangent)
        {
            position = transitionPolyline.Count > 0 ? transitionPolyline[^1] : transform.position;
            tangent = transform.forward;
            for (int i = 1; i < transitionPolyline.Count; i++)
            {
                Vector3 start = transitionPolyline[i - 1];
                Vector3 end = transitionPolyline[i];
                float segmentLength = Vector3.Distance(start, end);
                if (segmentLength < 0.001f) continue;
                if (targetDistance <= segmentLength)
                {
                    position = Vector3.Lerp(start, end, Mathf.Clamp01(targetDistance / segmentLength));
                    tangent = end - start;
                    return;
                }
                targetDistance -= segmentLength;
            }
        }

        private static Vector3 QuadraticBezier(Vector3 start, Vector3 control, Vector3 end, float t)
        {
            float inverse = 1f - t;
            return inverse * inverse * start + 2f * inverse * t * control + t * t * end;
        }

        private static Vector3 FindTurnControlPoint(
            Vector3 start, Vector3 incoming, Vector3 end, Vector3 outgoing)
        {
            incoming.y = 0f;
            outgoing.y = 0f;
            if (incoming.sqrMagnitude < 0.0001f || outgoing.sqrMagnitude < 0.0001f)
                return Vector3.Lerp(start, end, 0.5f);

            incoming.Normalize();
            outgoing.Normalize();
            Vector2 firstDirection = new(incoming.x, incoming.z);
            Vector2 secondDirection = new(-outgoing.x, -outgoing.z);
            Vector2 difference = new(end.x - start.x, end.z - start.z);
            float cross = firstDirection.x * secondDirection.y - firstDirection.y * secondDirection.x;
            if (Mathf.Abs(cross) < 0.001f)
                return Vector3.Lerp(start, end, 0.5f);

            float distance = (difference.x * secondDirection.y - difference.y * secondDirection.x) / cross;
            Vector3 control = start + incoming * distance;
            float maximumControlDistance = Vector3.Distance(start, end) * 2f;
            if (distance < 0f || Vector3.Distance(start, control) > maximumControlDistance)
                return Vector3.Lerp(start, end, 0.5f);

            control.y = (start.y + end.y) * 0.5f;
            return control;
        }

        private void MoveTo(Vector3 position, Vector3 direction)
        {
            transform.position = position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.0001f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
            }
        }
    }
}
