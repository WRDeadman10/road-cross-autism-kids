using RoadCross.Core;
using RoadCross.Input;
using RoadCross.Rigs;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RoadCross.UI
{
    /// <summary>
    /// Displays the calm completion message when the child reaches GoalZone during Walk,
    /// plays the completion chime, and handles Restart (R/A in FPS, or walking back to PlayerStart in VR).
    /// </summary>
    public sealed class CompletionPresenter : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private CrossingSessionController sessionController;
        [SerializeField] private Transform playerStart;
        [SerializeField] private AudioSource completionAudioSource;

        [Header("FPS Overlay")]
        [SerializeField] private CanvasGroup fpsCompletionGroup;
        [SerializeField] private TMP_Text fpsMessageText;
        [SerializeField] private TMP_Text fpsSubText;

        [Header("VR World-Space Panel & Start Marker")]
        [SerializeField] private Transform vrPanelRoot;
        [SerializeField] private CanvasGroup vrCompletionGroup;
        [SerializeField] private TMP_Text vrMessageText;
        [SerializeField] private TMP_Text vrSubText;
        [SerializeField] private GameObject vrStartFloorMarker;

        [Header("Fade")]
        [SerializeField] private float fadeDurationSeconds = 0.8f;

        private CrossingInput _input;
        private bool _isCompleted;
        private float _alpha;

        private void Awake()
        {
            if (sessionController == null)
            {
                sessionController = FindFirstObjectByType<CrossingSessionController>();
            }
            _input = new CrossingInput();
            ApplyAlpha(0f);
            if (vrStartFloorMarker != null) vrStartFloorMarker.SetActive(false);
        }

        private void OnEnable()
        {
            _input.Common.Enable();
            _input.Common.Restart.performed += OnRestartPerformed;

            if (sessionController != null)
            {
                sessionController.Completed += OnCompleted;
                sessionController.StateChanged += OnStateChanged;
            }
        }

        private void OnDisable()
        {
            _input.Common.Restart.performed -= OnRestartPerformed;
            _input.Common.Disable();

            if (sessionController != null)
            {
                sessionController.Completed -= OnCompleted;
                sessionController.StateChanged -= OnStateChanged;
            }
        }

        private void OnDestroy()
        {
            _input?.Dispose();
        }

        private void Update()
        {
            float target = _isCompleted ? 1f : 0f;
            float speed = fadeDurationSeconds > 0f ? 1f / fadeDurationSeconds : 2f;
            if (!Mathf.Approximately(_alpha, target))
            {
                _alpha = Mathf.MoveTowards(_alpha, target, speed * Time.deltaTime);
                ApplyAlpha(_alpha);
            }

            if (_alpha > 0.001f && RigBootstrap.IsVRMode && vrPanelRoot != null)
            {
                UpdateVrPanelFollow();
            }
        }

        private void OnRestartPerformed(InputAction.CallbackContext ctx)
        {
            TriggerRestart();
        }

        public void TriggerRestart()
        {
            if (sessionController == null) return;
            sessionController.Restart();

            var rig = RigBootstrap.CurrentRig;
            if (rig != null)
            {
                if (!RigBootstrap.IsVRMode && playerStart != null)
                {
                    rig.PlaceAt(new Pose(playerStart.position, playerStart.rotation));
                }
                rig.SetLocomotionEnabled(true);
            }
        }

        private void OnCompleted()
        {
            _isCompleted = true;

            string msg = sessionController != null && sessionController.Config != null
                ? sessionController.Config.completeMessage
                : "Well done! You crossed safely.";

            if (fpsMessageText != null) fpsMessageText.text = $"★  {msg}";
            if (fpsSubText != null) fpsSubText.text = "Press R to practice again";
            if (vrMessageText != null) vrMessageText.text = $"★  {msg}";
            if (vrSubText != null) vrSubText.text = "Walk back to the start";

            if (RigBootstrap.IsVRMode)
            {
                if (vrStartFloorMarker != null) vrStartFloorMarker.SetActive(true);
                SnapVrPanelInFront();
            }
            else
            {
                RigBootstrap.CurrentRig?.SetLocomotionEnabled(false);
            }

            if (completionAudioSource != null && completionAudioSource.clip != null)
            {
                completionAudioSource.Play();
            }
        }

        private void OnStateChanged(CrossingState oldState, CrossingState newState)
        {
            if (newState == CrossingState.WaitingForPress)
            {
                _isCompleted = false;
                if (vrStartFloorMarker != null) vrStartFloorMarker.SetActive(false);
                RigBootstrap.CurrentRig?.SetLocomotionEnabled(true);
            }
        }

        private void ApplyAlpha(float a)
        {
            bool useVR = RigBootstrap.IsVRMode;

            if (fpsCompletionGroup != null)
            {
                fpsCompletionGroup.alpha = useVR ? 0f : a;
                fpsCompletionGroup.gameObject.SetActive(!useVR && a > 0.001f);
            }
            if (vrCompletionGroup != null)
            {
                vrCompletionGroup.alpha = useVR ? a : 0f;
                vrCompletionGroup.gameObject.SetActive(useVR && a > 0.001f);
            }
        }

        private void SnapVrPanelInFront()
        {
            Transform head = GetHeadTransform();
            if (head == null || vrPanelRoot == null) return;
            Vector3 flatForward = new Vector3(head.forward.x, 0f, head.forward.z).normalized;
            if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
            vrPanelRoot.position = head.position + flatForward * 1.2f;
            vrPanelRoot.rotation = Quaternion.LookRotation(vrPanelRoot.position - head.position, Vector3.up);
        }

        private void UpdateVrPanelFollow()
        {
            Transform head = GetHeadTransform();
            if (head == null || vrPanelRoot == null) return;
            Vector3 flatForward = new Vector3(head.forward.x, 0f, head.forward.z).normalized;
            if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
            Vector3 targetPos = head.position + flatForward * 1.2f;
            targetPos.y = head.position.y;
            vrPanelRoot.position = Vector3.Lerp(vrPanelRoot.position, targetPos, 3f * Time.deltaTime);
            vrPanelRoot.rotation = Quaternion.LookRotation(vrPanelRoot.position - head.position, Vector3.up);
        }

        private static Transform GetHeadTransform()
        {
            if (RigBootstrap.CurrentRig != null && RigBootstrap.CurrentRig.Head != null)
            {
                return RigBootstrap.CurrentRig.Head;
            }
            return Camera.main != null ? Camera.main.transform : null;
        }
    }
}
