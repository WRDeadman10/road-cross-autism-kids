using RoadCross.Core;
using RoadCross.Signals;
using UnityEngine;

namespace RoadCross.Traffic
{
    /// <summary>
    /// Optional traffic manager. Unticking/disabling this GameObject cleanly removes all traffic
    /// while SignalController continues using CrossingConfig's timer path.
    /// </summary>
    public sealed class TrafficController : MonoBehaviour
    {
        [SerializeField] private CrossingSessionController sessionController;
        [SerializeField] private CarSignal referenceCarSignal;
        [SerializeField] private SlowCar[] cars;

        public bool AllCarsStopped
        {
            get
            {
                if (cars == null || cars.Length == 0) return true;
                for (int i = 0; i < cars.Length; i++)
                {
                    if (cars[i] == null || !cars[i].gameObject.activeInHierarchy) continue;
                    if (!cars[i].IsStopped && cars[i].IsInCrossing) return false;
                }
                return true;
            }
        }

        private float[] _initialX;

        private void Awake()
        {
            if (sessionController == null) sessionController = FindFirstObjectByType<CrossingSessionController>();
            if (referenceCarSignal == null) referenceCarSignal = FindFirstObjectByType<CarSignal>();

            if (cars != null)
            {
                _initialX = new float[cars.Length];
                for (int i = 0; i < cars.Length; i++)
                {
                    if (cars[i] != null) _initialX[i] = cars[i].transform.position.x;
                }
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

        private void Update()
        {
            if (cars == null) return;
            float speed = sessionController != null && sessionController.Config != null
                ? sessionController.Config.carSpeedMetersPerSecond
                : 3f;
            CarLightState light = referenceCarSignal != null ? referenceCarSignal.CurrentState : CarLightState.Green;
            bool paused = sessionController != null && sessionController.IsPaused;

            for (int i = 0; i < cars.Length; i++)
            {
                if (cars[i] != null)
                {
                    cars[i].TickCar(Time.deltaTime, speed, light, paused);
                }
            }
        }

        private void OnStateChanged(CrossingState oldState, CrossingState newState)
        {
            if (newState == CrossingState.WaitingForPress && cars != null && _initialX != null)
            {
                for (int i = 0; i < cars.Length; i++)
                {
                    if (cars[i] != null) cars[i].ResetTo(_initialX[i]);
                }
            }
        }
    }
}
