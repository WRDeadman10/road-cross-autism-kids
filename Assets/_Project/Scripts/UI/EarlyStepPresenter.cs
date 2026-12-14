using RoadCross.Core;
using RoadCross.Rigs;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RoadCross.UI
{
    /// <summary>
    /// Handles early-step safety pause visuals: 1s fade to ~40% calm dim,
    /// calm message panel (screen-centered in FPS, lazy-follow 1.2m world-space in VR),
    /// and 1s audio ducking to 30% with no alert sound or flashing.
    /// </summary>
    public sealed class EarlyStepPresenter : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private CrossingSessionController sessionController;

        [Header("FPS Overlay")]
        [SerializeField] private CanvasGroup fpsOverlayGroup;
        [SerializeField] private Image fpsDimImage;
        [SerializeField] private TMP_Text fpsMessageText;

        [Header("VR World-Space Panel")]
        [SerializeField] private Transform vrPanelRoot;
        [SerializeField] private CanvasGroup vrPanelGroup;
        [SerializeField] private TMP_Text vrMessageText;
        [SerializeField] private Renderer vrDimQuadRenderer;

        [Header("Calm Tuning")]
        [SerializeField] private float fadeDurationSeconds = 1.0f;
        [SerializeField] private float maxDimAlpha = 0.40f;
        [SerializeField] private float duckedVolumeScale = 0.30f;

        private bool _isPaused;
        private float _blend; // 0 = normal, 1 = paused
        private float _baseMasterVolume = 0.5f;
        private MaterialPropertyBlock _vrDimBlock;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private void Awake()
        {
            if (sessionController == null)
            {
                sessionController = FindFirstObjectByType<CrossingSessionController>();
            }
            _vrDimBlock = new MaterialPropertyBlock();

            if (sessionController != null && sessionController.Config != null)
            {
                _baseMasterVolume = sessionController.Config.masterVolume;
                string msg = sessionController.Config.earlyStepMessage;
                if (fpsMessageText != null) fpsMessageText.text = msg;
                if (vrMessageText != null) vrMessageText.text = msg;
            }

            ApplyBlend(0f);
        }

        private void OnEnable()
        {
            if (sessionController != null)
            {
                sessionController.Paused += OnPaused;
                sessionController.Resumed += OnResumed;
            }
        }

        private void OnDisable()
        {
            if (sessionController != null)
            {
                sessionController.Paused -= OnPaused;
                sessionController.Resumed -= OnResumed;
            }
        }

        private void Update()
        {
            float target = _isPaused ? 1f : 0f;
            float speed = fadeDurationSeconds > 0f ? 1f / fadeDurationSeconds : 2f;
            if (!Mathf.Approximately(_blend, target))
            {
                _blend = Mathf.MoveTowards(_blend, target, speed * Time.deltaTime);
                ApplyBlend(_blend);
            }

            if (_blend > 0.001f && RigBootstrap.IsVRMode && vrPanelRoot != null)
            {
                UpdateVrPanelFollow();
            }
        }

        private void OnPaused()
        {
            _isPaused = true;
            if (sessionController != null && sessionController.Config != null)
            {
                _baseMasterVolume = sessionController.Config.masterVolume;
                string msg = sessionController.Config.earlyStepMessage;
                if (fpsMessageText != null) fpsMessageText.text = msg;
                if (vrMessageText != null) vrMessageText.text = msg;
            }
            SnapVrPanelInFront();
        }

        private void OnResumed()
        {
            _isPaused = false;
        }

        private void ApplyBlend(float t)
        {
            bool useVR = RigBootstrap.IsVRMode;

            if (fpsOverlayGroup != null)
            {
                fpsOverlayGroup.alpha = useVR ? 0f : t;
                fpsOverlayGroup.gameObject.SetActive(!useVR && t > 0.001f);
            }
            if (fpsDimImage != null)
            {
                Color c = fpsDimImage.color;
                c.a = maxDimAlpha * t;
                fpsDimImage.color = c;
            }

            if (vrPanelGroup != null)
            {
                vrPanelGroup.alpha = useVR ? t : 0f;
                vrPanelGroup.gameObject.SetActive(useVR && t > 0.001f);
            }
            if (vrDimQuadRenderer != null)
            {
                vrDimQuadRenderer.gameObject.SetActive(useVR && t > 0.001f);
                if (useVR && t > 0.001f)
                {
                    vrDimQuadRenderer.GetPropertyBlock(_vrDimBlock);
                    Color dim = new Color(0.04f, 0.06f, 0.10f, maxDimAlpha * t);
                    _vrDimBlock.SetColor(BaseColorId, dim);
                    _vrDimBlock.SetColor(ColorId, dim);
                    vrDimQuadRenderer.SetPropertyBlock(_vrDimBlock);
                }
            }

            // Duck audio smoothly to 30% while paused
            float volScale = Mathf.Lerp(1f, duckedVolumeScale, t);
            AudioListener.volume = _baseMasterVolume * volScale;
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
