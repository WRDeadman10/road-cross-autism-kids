using RoadCross.Core;
using RoadCross.Input;
using RoadCross.Rigs;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RoadCross.UI
{
    /// <summary>
    /// Client #1 priority: gentle 30-second hint pointing to the pedestrian button.
    /// Includes slow-breathing button glow, bobbing 3D arrow, world-space label,
    /// VR/FPS off-screen directional helper, and H debug key.
    /// </summary>
    public sealed class HintPresenter : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private CrossingSessionController sessionController;
        [SerializeField] private Renderer buttonCapRenderer;
        [SerializeField] private Transform arrowRoot;
        [SerializeField] private CanvasGroup worldLabelGroup;
        [SerializeField] private TMP_Text worldLabelText;

        [Header("Button Halo (BT-23)")]
        [SerializeField] private Renderer haloRenderer;
        [SerializeField] private bool haloEnabled = true;
        [ColorUsage(true, true)]
        [SerializeField] private Color haloColor = new Color(1.8f, 1.483f, 0.860f, 1f); // #FFD27A * 1.8 HDR
        [SerializeField] private float haloStage1Alpha = 0.35f;
        [SerializeField] private float haloMaxAlpha = 1.0f;

        [Header("Off-Screen Helper")]
        [SerializeField] private float offscreenAngleDegrees = 50f;
        [SerializeField] private RectTransform fpsOffscreenContainer;
        [SerializeField] private CanvasGroup fpsOffscreenGroup;
        [SerializeField] private TMP_Text fpsOffscreenArrowText;
        [SerializeField] private Transform vrOffscreenPanel;
        [SerializeField] private CanvasGroup vrOffscreenGroup;
        [SerializeField] private TMP_Text vrOffscreenArrowText;

        [Header("Audio Hook (BT-13)")]
        [SerializeField] private AudioSource chimeAudioSource;

        [Header("Calm Tuning")]
        [SerializeField] private Color glowColor = new Color(1f, 0.824f, 0.478f, 1f); // #FFD27A
        [SerializeField] private float fadeInSeconds = 1.0f;
        [SerializeField] private float fadeOutSeconds = 0.5f;
        [SerializeField] private float pulsePeriodSeconds = 2.8f;
        [SerializeField] private float bobAmplitudeMeters = 0.03f;
        [SerializeField] private float bobPeriodSeconds = 2.0f;

        private CrossingInput _input;
        private MaterialPropertyBlock _capBlock;
        private MaterialPropertyBlock _haloBlock;
        private Renderer[] _arrowRenderers;
        private MaterialPropertyBlock _arrowBlock;
        private Vector3 _arrowRestLocalPos;
        private Vector3 _arrowRestLocalScale;
        private bool _guideVisible;
        private bool _hintVisible;
        private bool _paused;
        private float _visibilityAlpha;
        private float _glowAlpha;
        private float _hintElapsed;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private void Awake()
        {
            if (sessionController == null)
            {
                sessionController = FindFirstObjectByType<CrossingSessionController>();
            }
            _input = new CrossingInput();
            _capBlock = new MaterialPropertyBlock();
            _haloBlock = new MaterialPropertyBlock();
            _arrowBlock = new MaterialPropertyBlock();

            if (arrowRoot != null)
            {
                _arrowRestLocalPos = arrowRoot.localPosition;
                _arrowRestLocalScale = arrowRoot.localScale;
                _arrowRenderers = arrowRoot.GetComponentsInChildren<Renderer>(true);
            }
            if (worldLabelText != null && sessionController != null && sessionController.Config != null)
            {
                worldLabelText.text = sessionController.Config.hintMessage;
            }
            ApplyAlpha(0f, 0f, 0f);
            SetOffscreenVisible(false, true);
        }

        private void OnEnable()
        {
            _input.Common.Enable();
            _input.Common.ForceHint.performed += OnForceHintPerformed;

            if (sessionController != null)
            {
                sessionController.GuideRequested += OnGuideRequested;
                sessionController.HintRequested += OnHintRequested;
                sessionController.HintCleared += OnHintCleared;
                sessionController.Paused += OnPaused;
                sessionController.Resumed += OnResumed;
                sessionController.StateChanged += OnStateChanged;
            }
        }

        private void OnDisable()
        {
            _input.Common.ForceHint.performed -= OnForceHintPerformed;
            _input.Common.Disable();

            if (sessionController != null)
            {
                sessionController.GuideRequested -= OnGuideRequested;
                sessionController.HintRequested -= OnHintRequested;
                sessionController.HintCleared -= OnHintCleared;
                sessionController.Paused -= OnPaused;
                sessionController.Resumed -= OnResumed;
                sessionController.StateChanged -= OnStateChanged;
            }
        }

        private void OnDestroy()
        {
            _input?.Dispose();
        }

        private void Update()
        {
            bool showStage1 = (_guideVisible || _hintVisible) && !_paused;
            bool showStage2 = _hintVisible && !_paused;

            float dur = showStage1 ? fadeInSeconds : fadeOutSeconds;
            float speed = dur > 0f ? 1f / dur : 100f;
            _visibilityAlpha = Mathf.MoveTowards(_visibilityAlpha, showStage1 ? 1f : 0f, speed * Time.deltaTime);

            float glowDur = showStage2 ? fadeInSeconds : fadeOutSeconds;
            float glowSpeed = glowDur > 0f ? 1f / glowDur : 100f;
            _glowAlpha = Mathf.MoveTowards(_glowAlpha, showStage2 ? 1f : 0f, glowSpeed * Time.deltaTime);

            if (_visibilityAlpha <= 0.001f && !showStage1)
            {
                if (arrowRoot != null && arrowRoot.gameObject.activeSelf) arrowRoot.gameObject.SetActive(false);
                if (worldLabelGroup != null && worldLabelGroup.gameObject.activeSelf) worldLabelGroup.gameObject.SetActive(false);
                if (haloRenderer != null && haloRenderer.gameObject.activeSelf) haloRenderer.gameObject.SetActive(false);
                SetOffscreenVisible(false, true);
                ApplyButtonGlow(0f);
                return;
            }

            _hintElapsed += Time.deltaTime;

            // Slow breathing pulse: 60%..100% intensity (sine, never flashing)
            float pulseT = 0.5f + 0.5f * Mathf.Sin((_hintElapsed / Mathf.Max(2.5f, pulsePeriodSeconds)) * Mathf.PI * 2f);
            float pulseIntensity = Mathf.Lerp(0.6f, 1.0f, pulseT);

            ApplyAlpha(_visibilityAlpha, _glowAlpha, pulseIntensity, pulseT);
            UpdateArrowTransform();
            UpdateOffscreenHelper(showStage2);
        }

        private void OnForceHintPerformed(InputAction.CallbackContext ctx)
        {
            sessionController?.ForceHint();
        }

        private void OnGuideRequested()
        {
            _guideVisible = true;
            if (_visibilityAlpha <= 0.001f) _hintElapsed = 0f;

            if (worldLabelText != null && sessionController != null && sessionController.Config != null)
            {
                worldLabelText.text = sessionController.Config.hintMessage;
            }
            if (arrowRoot != null) arrowRoot.gameObject.SetActive(true);
            if (worldLabelGroup != null) worldLabelGroup.gameObject.SetActive(true);
        }

        private void OnHintRequested()
        {
            bool wasStage1 = _guideVisible && _visibilityAlpha > 0.01f;
            _guideVisible = true;
            _hintVisible = true;
            if (!wasStage1) _hintElapsed = 0f;

            if (worldLabelText != null && sessionController != null && sessionController.Config != null)
            {
                worldLabelText.text = sessionController.Config.hintMessage;
            }
            if (arrowRoot != null) arrowRoot.gameObject.SetActive(true);
            if (worldLabelGroup != null) worldLabelGroup.gameObject.SetActive(true);

            if (chimeAudioSource != null && chimeAudioSource.clip != null)
            {
                chimeAudioSource.volume = Mathf.Min(0.3f, chimeAudioSource.volume);
                chimeAudioSource.Play();
            }
        }

        private void OnHintCleared()
        {
            _guideVisible = false;
            _hintVisible = false;
        }

        private void OnPaused()
        {
            _paused = true;
        }

        private void OnResumed()
        {
            _paused = false;
            if (sessionController != null && sessionController.State == CrossingState.WaitingForPress && (_guideVisible || _hintVisible))
            {
                if (arrowRoot != null) arrowRoot.gameObject.SetActive(true);
                if (worldLabelGroup != null) worldLabelGroup.gameObject.SetActive(true);
            }
        }

        private void OnStateChanged(CrossingState oldState, CrossingState newState)
        {
            if (newState != CrossingState.WaitingForPress)
            {
                _guideVisible = false;
                _hintVisible = false;
            }
        }

        private void ApplyAlpha(float alpha, float glowAlpha, float pulseIntensity, float pulseT = 0f)
        {
            ApplyButtonGlow(glowAlpha * pulseIntensity);
            ApplyButtonHalo(alpha, glowAlpha, pulseT);

            if (worldLabelGroup != null)
            {
                worldLabelGroup.alpha = alpha;
            }

            if (arrowRoot != null)
            {
                arrowRoot.localScale = _arrowRestLocalScale * Mathf.Lerp(0.75f, 1f, alpha);
            }

            if (_arrowRenderers != null)
            {
                Color c = glowColor;
                c.a = alpha;
                for (int i = 0; i < _arrowRenderers.Length; i++)
                {
                    var r = _arrowRenderers[i];
                    if (r == null) continue;
                    r.GetPropertyBlock(_arrowBlock);
                    _arrowBlock.SetColor(BaseColorId, c);
                    _arrowBlock.SetColor(ColorId, c);
                    _arrowBlock.SetColor(EmissionColorId, glowColor * (alpha * 0.55f));
                    r.SetPropertyBlock(_arrowBlock);
                }
            }
        }

        private void ApplyButtonGlow(float strength)
        {
            if (buttonCapRenderer == null) return;
            buttonCapRenderer.GetPropertyBlock(_capBlock);
            _capBlock.SetColor(EmissionColorId, glowColor * (strength * 0.9f));
            buttonCapRenderer.SetPropertyBlock(_capBlock);
        }

        private void ApplyButtonHalo(float stage1Alpha, float stage2Alpha, float pulseT)
        {
            if (haloRenderer == null) return;
            if (!haloEnabled || stage1Alpha <= 0.001f)
            {
                if (haloRenderer.gameObject.activeSelf) haloRenderer.gameObject.SetActive(false);
                return;
            }

            if (!haloRenderer.gameObject.activeSelf) haloRenderer.gameObject.SetActive(true);
            float stage2Breath = Mathf.Lerp(0.55f, haloMaxAlpha, pulseT);
            float targetAlpha = Mathf.Lerp(haloStage1Alpha, stage2Breath, stage2Alpha) * stage1Alpha;
            float hdrBoost = Mathf.Lerp(0.75f, 1.8f, stage2Alpha * pulseT);

            Color c = new Color(haloColor.r * hdrBoost, haloColor.g * hdrBoost, haloColor.b * hdrBoost, Mathf.Clamp01(targetAlpha));
            haloRenderer.GetPropertyBlock(_haloBlock);
            _haloBlock.SetColor(BaseColorId, c);
            _haloBlock.SetColor(ColorId, c);
            haloRenderer.SetPropertyBlock(_haloBlock);
        }

        private void UpdateArrowTransform()
        {
            if (arrowRoot == null) return;

            float bobOffset = Mathf.Sin((_hintElapsed / Mathf.Max(0.5f, bobPeriodSeconds)) * Mathf.PI * 2f) * (bobAmplitudeMeters * 0.5f);
            arrowRoot.localPosition = _arrowRestLocalPos + new Vector3(0f, bobOffset, 0f);

            Transform head = GetHeadTransform();
            if (head != null)
            {
                Vector3 toHead = head.position - arrowRoot.position;
                toHead.y = 0f;
                if (toHead.sqrMagnitude > 0.001f)
                {
                    arrowRoot.rotation = Quaternion.LookRotation(-toHead.normalized, Vector3.up);
                }
            }
        }

        private void UpdateOffscreenHelper(bool showHelper)
        {
            Transform head = GetHeadTransform();
            Transform target = buttonCapRenderer != null ? buttonCapRenderer.transform : transform;
            if (head == null || target == null || !showHelper)
            {
                SetOffscreenVisible(false, true);
                return;
            }

            Vector3 toTarget = (target.position - head.position).normalized;
            float angle = Vector3.Angle(head.forward, toTarget);
            if (angle <= offscreenAngleDegrees)
            {
                SetOffscreenVisible(false, true);
                return;
            }

            bool isRight = Vector3.Dot(head.right, toTarget) >= 0f;
            SetOffscreenVisible(true, isRight);

            if (RigBootstrap.IsVRMode && vrOffscreenPanel != null)
            {
                Vector3 desiredPos = head.position + head.forward * 1.5f + head.right * (isRight ? 0.45f : -0.45f);
                vrOffscreenPanel.position = Vector3.Lerp(vrOffscreenPanel.position, desiredPos, 5f * Time.deltaTime);
                vrOffscreenPanel.rotation = Quaternion.LookRotation(vrOffscreenPanel.position - head.position, Vector3.up);
            }
            else if (fpsOffscreenContainer != null)
            {
                float xPos = isRight ? -60f : 60f;
                fpsOffscreenContainer.anchorMin = new Vector2(isRight ? 1f : 0f, 0.5f);
                fpsOffscreenContainer.anchorMax = new Vector2(isRight ? 1f : 0f, 0.5f);
                fpsOffscreenContainer.anchoredPosition = new Vector2(xPos, 0f);
            }
        }

        private void SetOffscreenVisible(bool visible, bool isRight)
        {
            bool useVR = RigBootstrap.IsVRMode;
            string glyph = isRight ? ">" : "<";

            if (fpsOffscreenGroup != null)
            {
                bool showFps = visible && !useVR;
                fpsOffscreenGroup.alpha = showFps ? _glowAlpha : 0f;
                if (fpsOffscreenArrowText != null && showFps) fpsOffscreenArrowText.text = glyph;
            }

            if (vrOffscreenGroup != null)
            {
                bool showVr = visible && useVR;
                vrOffscreenGroup.alpha = showVr ? _glowAlpha : 0f;
                if (vrOffscreenArrowText != null && showVr) vrOffscreenArrowText.text = glyph;
            }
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
