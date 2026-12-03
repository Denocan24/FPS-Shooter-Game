using UnityEngine;
using UnityEngine.Events;

namespace RickysSoftware
{
    public enum UATrafficSignalState
    {
        Red,
        Yellow,
        Green
    }

    public class UATrafficSignal : MonoBehaviour
    {
        public UATrafficSignalState state = UATrafficSignalState.Red;
        public bool automatic = true;
        [Min(0.1f)] public float greenDuration = 10f;
        [Min(0.1f)] public float yellowDuration = 2f;
        [Min(0.1f)] public float redDuration = 10f;
        [Min(0f)] public float cycleOffset;
        [Min(0.1f)] public float pathAssignmentRadius = 15f;
        public GameObject redVisual;
        public GameObject yellowVisual;
        public GameObject greenVisual;
        public UnityEvent onRed;
        public UnityEvent onYellow;
        public UnityEvent onGreen;

        private float elapsed;

        public bool CanProceed => state == UATrafficSignalState.Green;

        private void OnEnable()
        {
            elapsed = Mathf.Repeat(Mathf.Max(0f, cycleOffset), greenDuration + yellowDuration + redDuration);
            while (elapsed >= GetDuration(state))
            {
                elapsed -= GetDuration(state);
                state = GetNextState(state);
            }
            ApplyVisuals();
        }

        private void Update()
        {
            if (!automatic || !Application.isPlaying)
                return;

            elapsed += Time.deltaTime;
            float duration = GetDuration(state);
            if (elapsed < duration)
                return;

            elapsed = 0f;
            SetState(GetNextState(state));
        }

        public void SetState(UATrafficSignalState newState)
        {
            if (state == newState)
            {
                ApplyVisuals();
                return;
            }

            state = newState;
            elapsed = 0f;
            ApplyVisuals();
            switch (state)
            {
                case UATrafficSignalState.Red: onRed?.Invoke(); break;
                case UATrafficSignalState.Yellow: onYellow?.Invoke(); break;
                case UATrafficSignalState.Green: onGreen?.Invoke(); break;
            }
        }

        public void SetRed() => SetState(UATrafficSignalState.Red);
        public void SetYellow() => SetState(UATrafficSignalState.Yellow);
        public void SetGreen() => SetState(UATrafficSignalState.Green);

        public int AssignNearbyVehiclePaths(UAPathNetwork network)
        {
            if (network == null) return 0;

            int assigned = 0;
            foreach (UAPath path in network.GetPaths(UAPathType.Vehicle))
            {
                Vector3 pathEnd = network.GetWorldPoint(path, path.points.Count - 1);
                if (Vector3.Distance(transform.position, pathEnd) <= pathAssignmentRadius)
                {
                    path.trafficSignal = this;
                    assigned++;
                }
            }
            return assigned;
        }

        public void ClearPathAssignments(UAPathNetwork network)
        {
            if (network == null) return;
            foreach (UAPath path in network.paths)
            {
                if (path != null && path.trafficSignal == this)
                    path.trafficSignal = null;
            }
        }

        private float GetDuration(UATrafficSignalState signalState)
        {
            return signalState switch
            {
                UATrafficSignalState.Green => greenDuration,
                UATrafficSignalState.Yellow => yellowDuration,
                _ => redDuration
            };
        }

        private static UATrafficSignalState GetNextState(UATrafficSignalState signalState)
        {
            return signalState switch
            {
                UATrafficSignalState.Green => UATrafficSignalState.Yellow,
                UATrafficSignalState.Yellow => UATrafficSignalState.Red,
                _ => UATrafficSignalState.Green
            };
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = state switch
            {
                UATrafficSignalState.Green => Color.green,
                UATrafficSignalState.Yellow => Color.yellow,
                _ => Color.red
            };
            Gizmos.DrawWireSphere(transform.position, pathAssignmentRadius);
        }

        private void ApplyVisuals()
        {
            if (redVisual != null) redVisual.SetActive(state == UATrafficSignalState.Red);
            if (yellowVisual != null) yellowVisual.SetActive(state == UATrafficSignalState.Yellow);
            if (greenVisual != null) greenVisual.SetActive(state == UATrafficSignalState.Green);
        }
    }
}
