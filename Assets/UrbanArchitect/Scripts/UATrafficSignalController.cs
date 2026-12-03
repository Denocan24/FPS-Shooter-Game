using System.Collections.Generic;
using UnityEngine;

namespace RickysSoftware
{
    public class UATrafficSignalController : MonoBehaviour
    {
        public List<UATrafficSignal> groupA = new();
        public List<UATrafficSignal> groupB = new();
        [Min(0.1f)] public float greenDuration = 10f;
        [Min(0.1f)] public float yellowDuration = 2f;
        [Min(0f)] public float allRedDuration = 1f;
        public bool startWithGroupA = true;

        private int phase;
        private float elapsed;

        private void OnEnable()
        {
            if (!Application.isPlaying)
                return;

            phase = startWithGroupA ? 0 : 3;
            elapsed = 0f;
            SetPhase(phase);
        }

        private void Update()
        {
            if (!Application.isPlaying)
                return;

            elapsed += Time.deltaTime;
            float duration = phase switch
            {
                0 or 3 => greenDuration,
                1 or 4 => yellowDuration,
                _ => allRedDuration
            };
            if (elapsed < duration)
                return;

            elapsed = 0f;
            SetPhase((phase + 1) % 6);
        }

        public void SetGroupAGreen()
        {
            elapsed = 0f;
            SetPhase(0);
        }

        public void SetGroupBGreen()
        {
            elapsed = 0f;
            SetPhase(3);
        }

        public void SetAllRed()
        {
            elapsed = 0f;
            SetPhase(2);
        }

        private void SetPhase(int newPhase)
        {
            phase = newPhase;
            SetAutomatic(groupA, false);
            SetAutomatic(groupB, false);

            switch (phase)
            {
                case 0:
                    SetSignals(groupA, UATrafficSignalState.Green);
                    SetSignals(groupB, UATrafficSignalState.Red);
                    break;
                case 1:
                    SetSignals(groupA, UATrafficSignalState.Yellow);
                    SetSignals(groupB, UATrafficSignalState.Red);
                    break;
                case 3:
                    SetSignals(groupA, UATrafficSignalState.Red);
                    SetSignals(groupB, UATrafficSignalState.Green);
                    break;
                case 4:
                    SetSignals(groupA, UATrafficSignalState.Red);
                    SetSignals(groupB, UATrafficSignalState.Yellow);
                    break;
                default:
                    SetSignals(groupA, UATrafficSignalState.Red);
                    SetSignals(groupB, UATrafficSignalState.Red);
                    break;
            }
        }

        private static void SetSignals(List<UATrafficSignal> signals, UATrafficSignalState state)
        {
            foreach (UATrafficSignal signal in signals)
            {
                if (signal != null) signal.SetState(state);
            }
        }

        private static void SetAutomatic(List<UATrafficSignal> signals, bool automatic)
        {
            foreach (UATrafficSignal signal in signals)
            {
                if (signal != null) signal.automatic = automatic;
            }
        }
    }
}
