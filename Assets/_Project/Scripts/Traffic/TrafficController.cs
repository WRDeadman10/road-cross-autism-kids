using RoadCross.Core;
using RoadCross.Rigs;
using RoadCross.Signals;
using UnityEngine;

namespace RoadCross.Traffic
{
    /// <summary>
    /// Optional traffic manager. Unticking/disabling this GameObject cleanly removes all traffic
    /// while SignalController continues using CrossingConfig's timer path.
    /// Guarantees an approaching car stops in each active lane on button press before Walk begins.
    /// </summary>
    public sealed class TrafficController : MonoBehaviour
    {
        [SerializeField] private CrossingSessionController sessionController;
        [SerializeField] private CarSignal referenceCarSignal;
        [SerializeField] private SlowCar[] cars;

        [Header("Approach Guarantee (BT-22)")]
        [SerializeField] private float maxUpstreamApproachDistance = 48f;

        public bool AllCarsStopped
        {
            get
            {
                if (cars == null || cars.Length == 0) return true;
                bool hasLaneA = false, laneAStopped = false;
                bool hasLaneB = false, laneBStopped = false;

                for (int i = 0; i < cars.Length; i++)
                {
                    var c = cars[i];
                    if (c == null || !c.gameObject.activeInHierarchy) continue;
                    if (c.DirectionX > 0f)
                    {
                        hasLaneA = true;
                        if (c.IsStoppedAtStopLine) laneAStopped = true;
                    }
                    else
                    {
                        hasLaneB = true;
                        if (c.IsStoppedAtStopLine) laneBStopped = true;
                    }
                }

                return (!hasLaneA || laneAStopped) && (!hasLaneB || laneBStopped);
            }
        }

        private float[] _initialX;
        private bool _notifiedCarsStopped;
        private bool _loggedLaneAStopped;
        private bool _loggedLaneBStopped;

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

        private void Start()
        {
            ApplyCarsPerLane();
            if (sessionController != null && sessionController.Machine != null)
            {
                sessionController.Machine.SetWaitForCarsEvent(true);
            }
        }

        private void OnEnable()
        {
            if (sessionController != null)
            {
                sessionController.StateChanged += OnStateChanged;
                if (sessionController.Machine != null)
                {
                    sessionController.Machine.SetWaitForCarsEvent(true);
                }
            }
        }

        private void OnDisable()
        {
            if (sessionController != null)
            {
                sessionController.StateChanged -= OnStateChanged;
                if (sessionController.Machine != null)
                {
                    sessionController.Machine.SetWaitForCarsEvent(false);
                }
            }
        }

        private void ApplyCarsPerLane()
        {
            int perLane = sessionController != null && sessionController.Config != null
                ? Mathf.Clamp(sessionController.Config.carsPerLane, 1, 2)
                : 2;

            if (cars == null) return;
            int countA = 0, countB = 0;
            for (int i = 0; i < cars.Length; i++)
            {
                if (cars[i] == null) continue;
                if (cars[i].DirectionX > 0f)
                {
                    countA++;
                    cars[i].gameObject.SetActive(countA <= perLane);
                }
                else
                {
                    countB++;
                    cars[i].gameObject.SetActive(countB <= perLane);
                }
            }
        }

        private void Update()
        {
            if (cars == null) return;
            CrossingConfig cfg = sessionController != null ? sessionController.Config : null;
            float speed = cfg != null ? cfg.carSpeedMetersPerSecond : 4.5f;
            float decel = cfg != null ? cfg.carBrakeDeceleration : 1.5f;
            CarLightState light = referenceCarSignal != null ? referenceCarSignal.CurrentState : CarLightState.Green;
            bool paused = sessionController != null && sessionController.IsPaused;

            for (int i = 0; i < cars.Length; i++)
            {
                if (cars[i] != null && cars[i].gameObject.activeInHierarchy)
                {
                    cars[i].TickCar(Time.deltaTime, speed, decel, light, paused);
                }
            }

            if (sessionController != null && sessionController.State == CrossingState.SignalChanging && !_notifiedCarsStopped)
            {
                for (int i = 0; i < cars.Length; i++)
                {
                    var c = cars[i];
                    if (c == null || !c.gameObject.activeInHierarchy) continue;
                    if (c.DirectionX > 0f && !_loggedLaneAStopped && c.IsStoppedAtStopLine)
                    {
                        _loggedLaneAStopped = true;
                        SessionLog.Log(sessionController.Machine.SessionTime, "LaneACarStopped");
                    }
                    else if (c.DirectionX < 0f && !_loggedLaneBStopped && c.IsStoppedAtStopLine)
                    {
                        _loggedLaneBStopped = true;
                        SessionLog.Log(sessionController.Machine.SessionTime, "LaneBCarStopped");
                    }
                }

                if (AllCarsStopped)
                {
                    _notifiedCarsStopped = true;
                    sessionController.Machine?.OnCarsStopped();
                }
            }
        }

        private void OnStateChanged(CrossingState oldState, CrossingState newState)
        {
            if (newState == CrossingState.SignalChanging)
            {
                _notifiedCarsStopped = false;
                _loggedLaneAStopped = false;
                _loggedLaneBStopped = false;
                float speed = sessionController != null && sessionController.Config != null
                    ? sessionController.Config.carSpeedMetersPerSecond
                    : 4.5f;
                EnsureApproachingCarForLane(1f, speed);
                EnsureApproachingCarForLane(-1f, speed);
            }
            else if (newState == CrossingState.WaitingForPress && cars != null)
            {
                _notifiedCarsStopped = false;
                _loggedLaneAStopped = false;
                _loggedLaneBStopped = false;
                ApplyCarsPerLane();
                for (int i = 0; i < cars.Length; i++)
                {
                    if (cars[i] != null) cars[i].ResetToInitial();
                }
            }
        }

        private void EnsureApproachingCarForLane(float dirSign, float cruiseSpeed)
        {
            if (cars == null) return;
            SlowCar leadCar = null;
            float bestUpstreamDist = float.MaxValue;
            SlowCar hiddenCar = null;

            Camera playerCam = null;
            if (RigBootstrap.CurrentRig != null && RigBootstrap.CurrentRig.Head != null)
            {
                playerCam = RigBootstrap.CurrentRig.Head.GetComponent<Camera>();
                if (playerCam == null) playerCam = RigBootstrap.CurrentRig.Head.GetComponentInChildren<Camera>();
            }
            Plane[] frustum = playerCam != null ? GeometryUtility.CalculateFrustumPlanes(playerCam) : null;

            for (int i = 0; i < cars.Length; i++)
            {
                var c = cars[i];
                if (c == null || !c.gameObject.activeInHierarchy) continue;
                if (Mathf.Sign(c.DirectionX) != Mathf.Sign(dirSign)) continue;

                c.SetStopOffsetUpstream(0f);
                float d = c.DistanceToStopLine;
                if (d >= 0f && d <= maxUpstreamApproachDistance && d < bestUpstreamDist)
                {
                    bestUpstreamDist = d;
                    leadCar = c;
                }

                // Only consider releasing a car that is on its hidden segment AND outside player camera frustum (fail safe if no camera)
                if (frustum != null && c.IsOnHiddenSegment && !GeometryUtility.TestPlanesAABB(frustum, c.GetWorldBounds()))
                {
                    hiddenCar = c;
                }
            }

            if (leadCar == null && hiddenCar != null)
            {
                leadCar = hiddenCar;
                leadCar.ReleaseFromHiddenSpawn(cruiseSpeed);
            }

            for (int i = 0; i < cars.Length; i++)
            {
                var c = cars[i];
                if (c == null || !c.gameObject.activeInHierarchy) continue;
                if (Mathf.Sign(c.DirectionX) != Mathf.Sign(dirSign)) continue;
                if (c != leadCar)
                {
                    c.SetStopOffsetUpstream(6.5f);
                }
            }
        }
    }
}
