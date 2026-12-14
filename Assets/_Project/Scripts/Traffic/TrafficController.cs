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

        [Header("Approach Guarantee (BT-24)")]
        [SerializeField] private float accelerateHiddenIfFartherThan = 30f;

        public bool AllCarsStopped
        {
            get
            {
                if (cars == null || cars.Length == 0) return true;
                bool laneAOk = EvaluateLaneStopped(1f, out _);
                bool laneBOk = EvaluateLaneStopped(-1f, out _);
                return laneAOk && laneBOk;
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
                ? Mathf.Clamp(sessionController.Config.carsPerLane, 1, 3)
                : 3;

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
            float speed = cfg != null ? cfg.carSpeedMetersPerSecond : 5.0f;
            float decel = cfg != null ? cfg.carBrakeDeceleration : 1.5f;
            CarLightState light = referenceCarSignal != null ? referenceCarSignal.CurrentState : CarLightState.Green;
            bool paused = sessionController != null && sessionController.IsPaused;

            if (sessionController != null && sessionController.State == CrossingState.SignalChanging)
            {
                // Re-evaluate lead & followers every frame during SignalChanging so no lane is ever stuck without a lead
                UpdateLaneLeadAndFollowers(1f);
                UpdateLaneLeadAndFollowers(-1f);
            }

            for (int i = 0; i < cars.Length; i++)
            {
                if (cars[i] != null && cars[i].gameObject.activeInHierarchy)
                {
                    cars[i].TickCar(Time.deltaTime, speed, decel, light, paused);
                }
            }

            if (sessionController != null && sessionController.State == CrossingState.SignalChanging && !_notifiedCarsStopped)
            {
                bool laneAOk = EvaluateLaneStopped(1f, out bool hasLaneA);
                bool laneBOk = EvaluateLaneStopped(-1f, out bool hasLaneB);

                if (hasLaneA && laneAOk && !_loggedLaneAStopped)
                {
                    _loggedLaneAStopped = true;
                    SessionLog.Log(sessionController.Machine.SessionTime, "LaneACarStopped");
                }
                if (hasLaneB && laneBOk && !_loggedLaneBStopped)
                {
                    _loggedLaneBStopped = true;
                    SessionLog.Log(sessionController.Machine.SessionTime, "LaneBCarStopped");
                }

                if (laneAOk && laneBOk)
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
                    : 5.0f;
                TryAccelerateHiddenCarForLane(1f, speed);
                TryAccelerateHiddenCarForLane(-1f, speed);
                UpdateLaneLeadAndFollowers(1f);
                UpdateLaneLeadAndFollowers(-1f);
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

        private SlowCar FindNearestUpstreamCar(float dirSign, out float bestDist)
        {
            SlowCar lead = null;
            bestDist = float.MaxValue;
            if (cars == null) return null;

            for (int i = 0; i < cars.Length; i++)
            {
                var c = cars[i];
                if (c == null || !c.gameObject.activeInHierarchy) continue;
                if (Mathf.Sign(c.DirectionX) != Mathf.Sign(dirSign)) continue;

                float d = c.RawDistanceToStopLine;
                if (d >= -0.15f && d < bestDist)
                {
                    bestDist = d;
                    lead = c;
                }
            }
            return lead;
        }

        private bool EvaluateLaneStopped(float dirSign, out bool hasActiveCar)
        {
            hasActiveCar = false;
            if (cars == null) return true;
            for (int i = 0; i < cars.Length; i++)
            {
                var c = cars[i];
                if (c != null && c.gameObject.activeInHierarchy && Mathf.Sign(c.DirectionX) == Mathf.Sign(dirSign))
                {
                    hasActiveCar = true;
                    break;
                }
            }
            if (!hasActiveCar) return true;

            SlowCar lead = FindNearestUpstreamCar(dirSign, out _);
            return lead != null && lead.IsStoppedAtStopLine;
        }

        private void UpdateLaneLeadAndFollowers(float dirSign)
        {
            if (cars == null) return;
            SlowCar lead = FindNearestUpstreamCar(dirSign, out _);
            if (lead == null) return;

            lead.SetStopOffsetUpstream(0f);

            int followerSlot = 1;
            for (int i = 0; i < cars.Length; i++)
            {
                var c = cars[i];
                if (c == null || !c.gameObject.activeInHierarchy) continue;
                if (Mathf.Sign(c.DirectionX) != Mathf.Sign(dirSign)) continue;
                if (c == lead) continue;

                if (c.RawDistanceToStopLine >= -0.15f)
                {
                    c.SetStopOffsetUpstream(6.5f * followerSlot);
                    followerSlot++;
                }
                else
                {
                    c.SetStopOffsetUpstream(0f);
                }
            }
        }

        private void TryAccelerateHiddenCarForLane(float dirSign, float cruiseSpeed)
        {
            if (cars == null) return;
            SlowCar nearest = FindNearestUpstreamCar(dirSign, out float bestDist);
            if (nearest != null && bestDist <= accelerateHiddenIfFartherThan)
            {
                return;
            }

            Camera playerCam = null;
            if (RigBootstrap.CurrentRig != null && RigBootstrap.CurrentRig.Head != null)
            {
                playerCam = RigBootstrap.CurrentRig.Head.GetComponent<Camera>();
                if (playerCam == null) playerCam = RigBootstrap.CurrentRig.Head.GetComponentInChildren<Camera>();
            }
            Plane[] frustum = playerCam != null ? GeometryUtility.CalculateFrustumPlanes(playerCam) : null;
            if (frustum == null) return;

            for (int i = 0; i < cars.Length; i++)
            {
                var c = cars[i];
                if (c == null || !c.gameObject.activeInHierarchy) continue;
                if (Mathf.Sign(c.DirectionX) != Mathf.Sign(dirSign)) continue;

                if (c.IsOnHiddenSegment && !GeometryUtility.TestPlanesAABB(frustum, c.GetWorldBounds()))
                {
                    c.ReleaseFromHiddenSpawn(cruiseSpeed);
                    return;
                }
            }
        }
    }
}
