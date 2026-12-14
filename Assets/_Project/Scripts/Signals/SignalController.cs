using RoadCross.Core;
using UnityEngine;

namespace RoadCross.Signals
{
    /// <summary>
    /// Drives PedestrianSignal and CarSignal instances from CrossingSessionController state.
    /// </summary>
    public sealed class SignalController : MonoBehaviour
    {
        [SerializeField] private CrossingSessionController sessionController;
        [SerializeField] private PedestrianSignal[] pedestrianSignals;
        [SerializeField] private CarSignal[] carSignals;
        [SerializeField] private float amberDurationSeconds = 1.5f;

        private float _signalChangeElapsed;
        private bool _inSignalChange;

        private void Awake()
        {
            if (sessionController == null)
            {
                sessionController = FindFirstObjectByType<CrossingSessionController>();
            }
        }

        private void OnEnable()
        {
            if (sessionController != null)
            {
                sessionController.StateChanged += OnStateChanged;
            }
        }

        private void OnDisable()
        {
            if (sessionController != null)
            {
                sessionController.StateChanged -= OnStateChanged;
            }
        }

        private void Start()
        {
            ApplyState(sessionController != null ? sessionController.State : CrossingState.WaitingForPress, immediate: true);
        }

        private void Update()
        {
            if (!_inSignalChange) return;
            if (sessionController != null && sessionController.IsPaused) return;

            _signalChangeElapsed += Time.deltaTime;
            float amberLimit = sessionController != null && sessionController.Config != null
                ? Mathf.Min(amberDurationSeconds, sessionController.Config.signalChangeDelaySeconds)
                : amberDurationSeconds;

            if (_signalChangeElapsed >= amberLimit)
            {
                SetCars(CarLightState.Red);
            }
        }

        private void OnStateChanged(CrossingState oldState, CrossingState newState)
        {
            ApplyState(newState, immediate: false);
        }

        private void ApplyState(CrossingState state, bool immediate)
        {
            switch (state)
            {
                case CrossingState.WaitingForPress:
                    _inSignalChange = false;
                    _signalChangeElapsed = 0f;
                    SetPedestrians(false, immediate);
                    SetCars(CarLightState.Green, immediate);
                    break;

                case CrossingState.SignalChanging:
                    _inSignalChange = true;
                    _signalChangeElapsed = 0f;
                    SetPedestrians(false, immediate);
                    SetCars(CarLightState.Amber, immediate);
                    break;

                case CrossingState.Walk:
                case CrossingState.Completed:
                    _inSignalChange = false;
                    SetPedestrians(true, immediate);
                    SetCars(CarLightState.Red, immediate);
                    break;
            }
        }

        private void SetPedestrians(bool walk, bool immediate = false)
        {
            if (pedestrianSignals == null) return;
            for (int i = 0; i < pedestrianSignals.Length; i++)
            {
                if (pedestrianSignals[i] == null) continue;
                if (immediate) pedestrianSignals[i].SetWalkImmediate(walk);
                else pedestrianSignals[i].SetWalk(walk);
            }
        }

        private void SetCars(CarLightState state, bool immediate = false)
        {
            if (carSignals == null) return;
            for (int i = 0; i < carSignals.Length; i++)
            {
                if (carSignals[i] == null) continue;
                if (immediate) carSignals[i].SetStateImmediate(state);
                else carSignals[i].SetState(state);
            }
        }
    }
}
