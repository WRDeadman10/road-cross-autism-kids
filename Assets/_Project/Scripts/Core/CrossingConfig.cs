using UnityEngine;

namespace RoadCross.Core
{
    [CreateAssetMenu(fileName = "CrossingConfig", menuName = "RoadCross/Crossing Config", order = 0)]
    public sealed class CrossingConfig : ScriptableObject
    {
        [Header("Timings (seconds)")]
        [Tooltip("Seconds without a button press before Stage 1 Guide (arrow + label + vo_02) appears.")]
        [Min(0.5f)]
        public float guideDelaySeconds = 14f;

        [Tooltip("Seconds without a button press before Stage 2 Hint (glow + off-screen helper + vo_03) appears (client #1 requirement: 30s).")]
        [Min(1f)]
        public float hintDelaySeconds = 30f;

        [Tooltip("Pause after pressing the button before cars begin stopping / Walk phase.")]
        [Min(0f)]
        public float signalChangeDelaySeconds = 3f;

        [Tooltip("Extra wait after cars stop before the pedestrian Walk light turns on.")]
        [Min(0f)]
        public float carStopWaitBeforeWalkSeconds = 1.5f;

        [Header("Layout & Interaction")]
        [Tooltip("Road width in meters (2.4 m default; can shrink to 2.0 m for smaller rooms).")]
        [Min(1.5f)]
        public float roadWidthMeters = 2.4f;

        [Tooltip("Maximum reach distance in meters for the desktop FPS fallback interact.")]
        [Min(0.3f)]
        public float pressReachMeters = 0.9f;

        [Header("Traffic (optional)")]
        [Tooltip("Slow vehicle cruise speed in meters per second.")]
        [Min(0.5f)]
        public float carSpeedMetersPerSecond = 4.5f;

        [Tooltip("Gentle braking deceleration in m/s^2 (used for v^2 / 2a stopping distance).")]
        [Min(0.5f)]
        public float carBrakeDeceleration = 1.5f;

        [Tooltip("Number of active cars per lane (1 to 3).")]
        [Range(1, 3)]
        public int carsPerLane = 3;

        [Tooltip("Safety timeout (seconds) for Walk if cars have not finished stopping.")]
        [Min(3f)]
        public float maxWaitForCarsSeconds = 20f;

        [Header("Audio")]
        [Tooltip("Master volume (0..1), kept calm for sensory comfort.")]
        [Range(0f, 1f)]
        public float masterVolume = 0.5f;

        [Tooltip("Ambient street audio volume (0..1).")]
        [Range(0f, 1f)]
        public float ambientVolume = 0.2f;

        [Header("Voice Guidance (BT-20)")]
        [Tooltip("Enable calm spoken voice guidance.")]
        public bool voiceEnabled = true;

        [Tooltip("Voice guidance volume (0..1).")]
        [Range(0f, 1f)]
        public float voiceVolume = 0.8f;

        [Tooltip("Seconds after session start before the intro VO plays.")]
        [Min(0f)]
        public float introDelaySeconds = 1.5f;

        [Tooltip("Seconds after intro VO ends before the find-button VO plays (if still WaitingForPress).")]
        [Min(0f)]
        public float findButtonDelaySeconds = 6f;

        [Header("Calm Messages")]
        [Tooltip("Shown calmly when the child steps onto the road before the Walk signal.")]
        public string earlyStepMessage = "Let's wait on the sidewalk. Please step back.";

        [Tooltip("Shown gently after hintDelaySeconds if the button has not been pressed.")]
        public string hintMessage = "Press the button on the pole.";

        [Tooltip("Shown calmly when the child reaches the far sidewalk safely.")]
        public string completeMessage = "Well done! You crossed safely.";
    }
}
