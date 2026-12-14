using RoadCross.Core;
using RoadCross.Signals;
using UnityEngine;

namespace RoadCross.Traffic
{
    /// <summary>
    /// Kinematic slow car moving along X on a single lane, wrapping off-screen,
    /// smoothly stopping before its StopLine on Amber/Red, rolling wheels, and
    /// gently brightening brake lights when slowing/stopped.
    /// </summary>
    public sealed class SlowCar : MonoBehaviour
    {
        [SerializeField] private float directionX = 1f; // +1 for Lane A, -1 for Lane B
        [SerializeField] private float stopLineX = -2.5f;
        [SerializeField] private float wrapMinX = -22f;
        [SerializeField] private float wrapMaxX = 22f;
        [SerializeField] private float frontBumperOffset = 1.95f;
        [SerializeField] private float decelerationDistance = 4.5f;
        [SerializeField] private AudioSource engineAudioSource;

        [Header("Wheels & Brake Lights (BT-17)")]
        [SerializeField] private Transform[] wheels;
        [SerializeField] private float wheelRadius = 0.31f;
        [SerializeField] private Renderer taillightRenderer;
        [SerializeField] private Color taillightNormalEmission = new Color(0.25f, 0.03f, 0.03f, 1f);
        [SerializeField] private Color taillightBrakeEmission = new Color(1.4f, 0.12f, 0.10f, 1f);
        [SerializeField] private float brakeFadeDuration = 0.3f;

        public bool IsStopped { get; private set; }
        public bool IsInCrossing => Mathf.Abs(transform.position.x) < 2.4f;

        private float _currentSpeed;
        private float _brakeBlend;
        private MaterialPropertyBlock _brakeBlock;
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            _brakeBlock = new MaterialPropertyBlock();
            ApplyBrakeEmission(0f);
        }

        public void TickCar(float dt, float maxSpeed, CarLightState lightState, bool isPaused)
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

            float targetSpeed = maxSpeed;
            bool shouldStop = lightState != CarLightState.Green;
            bool braking = false;

            if (shouldStop)
            {
                float frontX = transform.position.x + directionX * frontBumperOffset;
                float distToStop = (stopLineX - frontX) * directionX;

                if (distToStop >= -0.15f && distToStop <= decelerationDistance)
                {
                    braking = true;
                    float t = Mathf.Clamp01(distToStop / decelerationDistance);
                    targetSpeed = maxSpeed * Mathf.Sqrt(t);
                    if (distToStop <= 0.08f)
                    {
                        targetSpeed = 0f;
                    }
                }
            }

            _currentSpeed = Mathf.MoveTowards(_currentSpeed, targetSpeed, maxSpeed * 1.5f * dt);
            IsStopped = _currentSpeed <= 0.02f;

            float distance = _currentSpeed * dt;
            Vector3 pos = transform.position;
            pos.x += directionX * distance;

            if (directionX > 0f && pos.x > wrapMaxX) pos.x = wrapMinX;
            else if (directionX < 0f && pos.x < wrapMinX) pos.x = wrapMaxX;

            transform.position = pos;

            // Roll wheels forward around the car's world-space right axle
            if (wheels != null && wheelRadius > 0.01f && distance > 0f)
            {
                float angleDeg = (distance / (2f * Mathf.PI * wheelRadius)) * 360f;
                Vector3 axle = new Vector3(0f, 0f, -Mathf.Sign(directionX));
                for (int i = 0; i < wheels.Length; i++)
                {
                    if (wheels[i] != null)
                    {
                        wheels[i].Rotate(axle, angleDeg, Space.World);
                    }
                }
            }

            // Smooth steady brake-light fade (0.3s, no blinking)
            float targetBrake = (braking || (shouldStop && IsStopped)) ? 1f : 0f;
            float fadeSpeed = brakeFadeDuration > 0f ? 1f / brakeFadeDuration : 10f;
            if (!Mathf.Approximately(_brakeBlend, targetBrake))
            {
                _brakeBlend = Mathf.MoveTowards(_brakeBlend, targetBrake, fadeSpeed * dt);
                ApplyBrakeEmission(_brakeBlend);
            }
        }

        public void ResetTo(float startX)
        {
            Vector3 pos = transform.position;
            pos.x = startX;
            transform.position = pos;
            _currentSpeed = 0f;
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
            Vector3 travelDir = new Vector3(Mathf.Sign(directionX), 0f, 0f);
            float dot = Vector3.Dot(model.forward.normalized, travelDir);
            if (dot <= 0.9f)
            {
                Debug.LogWarning($"[RoadCross] {name}: Model.forward {model.forward} does not match travelDir {travelDir} (dot={dot:F2}). Car may drive backwards!", this);
            }
        }

        private void OnDrawGizmos()
        {
            Vector3 travelDir = new Vector3(Mathf.Sign(directionX), 0f, 0f);
            Vector3 start = transform.position + Vector3.up * 0.6f;
            Vector3 end = start + travelDir * (frontBumperOffset + 0.6f);
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(start, end);
            Vector3 side = new Vector3(0f, 0f, 0.25f);
            Gizmos.DrawLine(end, end - travelDir * 0.35f + side);
            Gizmos.DrawLine(end, end - travelDir * 0.35f - side);
        }
#endif
    }
}
