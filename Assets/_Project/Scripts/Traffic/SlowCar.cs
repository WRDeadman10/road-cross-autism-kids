using RoadCross.Core;
using RoadCross.Signals;
using UnityEngine;

namespace RoadCross.Traffic
{
    /// <summary>
    /// Kinematic slow car following a per-lane waypoint path (hidden bend/side-street wraps),
    /// smoothly stopping before its StopLine on Amber/Red using v^2/(2a), rolling wheels,
    /// and gently brightening brake lights when slowing/stopped.
    /// </summary>
    public sealed class SlowCar : MonoBehaviour
    {
        [SerializeField] private float directionX = 1f; // +1 for Lane A, -1 for Lane B
        [SerializeField] private float stopLineX = -2.5f;
        [SerializeField] private float frontBumperOffset = 1.95f;
        [SerializeField] private float decelerationDistance = 4.5f;
        [SerializeField] private AudioSource engineAudioSource;

        [Header("Waypoint Path (BT-22)")]
        [SerializeField] private Vector3[] waypoints;
        [SerializeField] private int initialWaypointIndex = 2;
        [SerializeField] private float initialSegmentT = 0.5f;
        [SerializeField] private float turnSpeedDegPerSec = 140f;

        [Header("Wheels & Brake Lights (BT-17)")]
        [SerializeField] private Transform[] wheels;
        [SerializeField] private float wheelRadius = 0.39f;
        [SerializeField] private Renderer taillightRenderer;
        [SerializeField] private Color taillightNormalEmission = new Color(0.25f, 0.03f, 0.03f, 1f);
        [SerializeField] private Color taillightBrakeEmission = new Color(1.4f, 0.12f, 0.10f, 1f);
        [SerializeField] private float brakeFadeDuration = 0.3f;

        public bool IsStopped { get; private set; }
        public float DirectionX => directionX;
        public bool IsInCrossing => Mathf.Abs(transform.position.x) < 2.4f && Mathf.Abs(transform.position.z - 3.3f) < 3.0f;

        public bool IsOnHiddenSegment =>
            waypoints == null || waypoints.Length < 3 || _segIndex == 0 || _segIndex >= waypoints.Length - 2
            || transform.position.z > 10.5f || transform.position.x < -48f;

        public float DistanceToStopLine => RawDistanceToStopLine - _stopOffsetUpstream;

        public float RawDistanceToStopLine
        {
            get
            {
                if (waypoints == null || waypoints.Length < 5)
                {
                    return (stopLineX - (transform.position.x + directionX * frontBumperOffset)) * directionX;
                }

                // Waypoint index 3 is the stop line; segments 0..2 are upstream, 3..end are downstream
                const int stopWp = 3;
                if (_segIndex >= stopWp)
                {
                    // Already past stop line
                    float past = Vector3.Distance(waypoints[stopWp], transform.position);
                    return -past - frontBumperOffset;
                }

                float dist = Vector3.Distance(transform.position, waypoints[_segIndex + 1]);
                for (int i = _segIndex + 1; i < stopWp; i++)
                {
                    dist += Vector3.Distance(waypoints[i], waypoints[i + 1]);
                }
                return dist - frontBumperOffset;
            }
        }

        public bool IsStoppedAtStopLine => IsStopped && RawDistanceToStopLine >= -0.25f && RawDistanceToStopLine <= 0.5f;

        private int _segIndex;
        private float _currentSpeed;
        private float _brakeBlend;
        private float _stopOffsetUpstream;
        private MaterialPropertyBlock _brakeBlock;
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            _brakeBlock = new MaterialPropertyBlock();
            EnsureDefaultWaypoints();
            ApplyBrakeEmission(0f);
            ResetToInitial();
        }

        public void EnsureDefaultWaypoints()
        {
            if (waypoints != null && waypoints.Length >= 5) return;

            if (directionX > 0f)
            {
                // Lane A (+X): enters from behind -X bend, crosses at -2.5, turns onto +30 side street (+Z)
                waypoints = new[]
                {
                    new Vector3(-62.0f, 0f, 11.8f),
                    new Vector3(-54.0f, 0f, 6.2f),
                    new Vector3(-45.0f, 0f, 2.05f),
                    new Vector3(-2.5f, 0f, 2.05f),
                    new Vector3(31.2f, 0f, 2.05f),
                    new Vector3(31.2f, 0f, 13.5f),
                    new Vector3(31.2f, 0f, 39.0f)
                };
            }
            else
            {
                // Lane B (-X): enters from +30 side street behind buildings, turns onto main road (-X), exits around -X bend
                waypoints = new[]
                {
                    new Vector3(28.8f, 0f, 39.0f),
                    new Vector3(28.8f, 0f, 13.5f),
                    new Vector3(28.8f, 0f, 4.55f),
                    new Vector3(2.5f, 0f, 4.55f),
                    new Vector3(-45.0f, 0f, 4.55f),
                    new Vector3(-54.0f, 0f, 8.8f),
                    new Vector3(-62.0f, 0f, 14.2f)
                };
            }
        }

        public void SetStopOffsetUpstream(float meters) => _stopOffsetUpstream = Mathf.Max(0f, meters);

        public Bounds GetWorldBounds()
        {
            return new Bounds(transform.position + Vector3.up * 0.7f, new Vector3(3.6f, 1.6f, 3.6f));
        }

        public void TickCar(float dt, float maxSpeed, CarLightState lightState, bool isPaused)
        {
            TickCar(dt, maxSpeed, 1.5f, lightState, isPaused);
        }

        public void TickCar(float dt, float maxSpeed, float brakeDecel, CarLightState lightState, bool isPaused)
        {
            if (isPaused)
            {
                if (engineAudioSource != null && engineAudioSource.isPlaying) engineAudioSource.Pause();
                return;
            }
            if (engineAudioSource != null && engineAudioSource.clip != null && !engineAudioSource.isPlaying)
            {
                engineAudioSource.UnPause();
                if (!engineAudioSource.isPlaying) engineAudioSource.Play();
            }

            EnsureDefaultWaypoints();

            float targetSpeed = maxSpeed;
            bool shouldStop = lightState != CarLightState.Green;
            bool braking = false;

            if (shouldStop)
            {
                float distToStop = DistanceToStopLine;
                float stoppingDist = Mathf.Max(decelerationDistance, (maxSpeed * maxSpeed) / (2f * Mathf.Max(0.5f, brakeDecel)));

                if (distToStop >= -0.15f && distToStop <= stoppingDist)
                {
                    braking = true;
                    targetSpeed = Mathf.Min(maxSpeed, Mathf.Sqrt(Mathf.Max(0f, 2f * brakeDecel * distToStop)));
                    if (distToStop <= 0.08f)
                    {
                        targetSpeed = 0f;
                    }
                }
            }

            float accelRate = braking ? Mathf.Max(maxSpeed * 1.5f, brakeDecel * 2.5f) : maxSpeed * 1.5f;
            _currentSpeed = Mathf.MoveTowards(_currentSpeed, targetSpeed, accelRate * dt);
            IsStopped = _currentSpeed <= 0.02f;

            float remaining = _currentSpeed * dt;
            float moved = 0f;
            int safety = 0;
            while (remaining > 0.0001f && safety++ < 8)
            {
                Vector3 target = waypoints[_segIndex + 1];
                Vector3 toTarget = target - transform.position;
                toTarget.y = 0f;
                float segDist = toTarget.magnitude;

                if (segDist <= remaining)
                {
                    transform.position = target;
                    moved += segDist;
                    remaining -= segDist;
                    _segIndex++;
                    if (_segIndex >= waypoints.Length - 1)
                    {
                        // Wrap at end of hidden segment back to hidden start
                        _segIndex = 0;
                        transform.position = waypoints[0];
                        Vector3 startDir = (waypoints[1] - waypoints[0]).normalized;
                        if (startDir.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(startDir, Vector3.up);
                        break;
                    }
                }
                else
                {
                    Vector3 dir = toTarget / segDist;
                    transform.position += dir * remaining;
                    moved += remaining;
                    remaining = 0f;

                    Quaternion desiredRot = Quaternion.LookRotation(dir, Vector3.up);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, desiredRot, turnSpeedDegPerSec * dt);
                }
            }

            // Roll wheels forward around the car's world-space right axle
            if (wheels != null && wheelRadius > 0.01f && moved > 0f)
            {
                float angleDeg = (moved / (2f * Mathf.PI * wheelRadius)) * 360f;
                Vector3 axle = transform.right;
                for (int i = 0; i < wheels.Length; i++)
                {
                    if (wheels[i] != null)
                    {
                        wheels[i].Rotate(axle, angleDeg, Space.World);
                    }
                }
            }

            float targetBrake = (braking || (shouldStop && IsStoppedAtStopLine)) ? 1f : 0f;
            float fadeSpeed = brakeFadeDuration > 0f ? 1f / brakeFadeDuration : 10f;
            if (!Mathf.Approximately(_brakeBlend, targetBrake))
            {
                _brakeBlend = Mathf.MoveTowards(_brakeBlend, targetBrake, fadeSpeed * dt);
                ApplyBrakeEmission(_brakeBlend);
            }
        }

        public void ReleaseFromHiddenSpawn(float initialSpeed)
        {
            EnsureDefaultWaypoints();
            _segIndex = 1;
            transform.position = waypoints[1];
            Vector3 dir = (waypoints[2] - waypoints[1]).normalized;
            if (dir.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            _currentSpeed = initialSpeed;
            IsStopped = false;
            _brakeBlend = 0f;
            ApplyBrakeEmission(0f);
        }

        public void ResetToInitial()
        {
            EnsureDefaultWaypoints();
            _segIndex = Mathf.Clamp(initialWaypointIndex, 0, waypoints.Length - 2);
            transform.position = Vector3.Lerp(waypoints[_segIndex], waypoints[_segIndex + 1], Mathf.Clamp01(initialSegmentT));
            Vector3 dir = (waypoints[_segIndex + 1] - waypoints[_segIndex]).normalized;
            if (dir.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            _currentSpeed = 0f;
            _stopOffsetUpstream = 0f;
            IsStopped = false;
            _brakeBlend = 0f;
            ApplyBrakeEmission(0f);
        }

        private void ApplyBrakeEmission(float t)
        {
            if (taillightRenderer == null) return;
            if (_brakeBlock == null) _brakeBlock = new MaterialPropertyBlock();
            taillightRenderer.GetPropertyBlock(_brakeBlock);
            _brakeBlock.SetColor(EmissionColorId, Color.Lerp(taillightNormalEmission, taillightBrakeEmission, t));
            taillightRenderer.SetPropertyBlock(_brakeBlock);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            Transform model = transform.Find("Model");
            if (model == null) return;
            float dot = Vector3.Dot(model.forward.normalized, transform.forward.normalized);
            if (dot <= 0.9f)
            {
                Debug.LogWarning($"[RoadCross] {name}: Model.forward {model.forward} does not match root forward {transform.forward} (dot={dot:F2}).", this);
            }
        }

        private void OnDrawGizmos()
        {
            EnsureDefaultWaypoints();
            Gizmos.color = directionX > 0f ? Color.green : Color.cyan;
            for (int i = 0; i < waypoints.Length - 1; i++)
            {
                Gizmos.DrawLine(waypoints[i] + Vector3.up * 0.25f, waypoints[i + 1] + Vector3.up * 0.25f);
                Gizmos.DrawSphere(waypoints[i] + Vector3.up * 0.25f, 0.35f);
            }
            Gizmos.DrawSphere(waypoints[waypoints.Length - 1] + Vector3.up * 0.25f, 0.35f);

            Vector3 start = transform.position + Vector3.up * 0.6f;
            Vector3 end = start + transform.forward * (frontBumperOffset + 0.6f);
            Gizmos.DrawLine(start, end);
        }
#endif
    }
}
