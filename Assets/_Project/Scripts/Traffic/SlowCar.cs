using RoadCross.Core;
using RoadCross.Signals;
using UnityEngine;

namespace RoadCross.Traffic
{
    /// <summary>
    /// Kinematic slow car moving along X on a single lane, wrapping off-screen,
    /// smoothly stopping before its StopLine on Amber/Red, and freezing when Paused.
    /// </summary>
    public sealed class SlowCar : MonoBehaviour
    {
        [SerializeField] private float directionX = 1f; // +1 for Lane A, -1 for Lane B
        [SerializeField] private float stopLineX = -2.0f;
        [SerializeField] private float wrapMinX = -22f;
        [SerializeField] private float wrapMaxX = 22f;
        [SerializeField] private float frontBumperOffset = 1.6f;
        [SerializeField] private float decelerationDistance = 4.5f;
        [SerializeField] private AudioSource engineAudioSource;

        public bool IsStopped { get; private set; }
        public bool IsInCrossing => Mathf.Abs(transform.position.x) < 2.2f;

        private float _currentSpeed;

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

            if (shouldStop)
            {
                // Distance from front bumper to stop line along travel direction
                float frontX = transform.position.x + directionX * frontBumperOffset;
                float distToStop = (stopLineX - frontX) * directionX;

                // If approaching stop line (within decel distance and not yet past it)
                if (distToStop >= -0.15f && distToStop <= decelerationDistance)
                {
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

            Vector3 pos = transform.position;
            pos.x += directionX * _currentSpeed * dt;

            if (directionX > 0f && pos.x > wrapMaxX) pos.x = wrapMinX;
            else if (directionX < 0f && pos.x < wrapMinX) pos.x = wrapMaxX;

            transform.position = pos;
        }

        public void ResetTo(float startX)
        {
            Vector3 pos = transform.position;
            pos.x = startX;
            transform.position = pos;
            _currentSpeed = 0f;
            IsStopped = false;
        }
    }
}
