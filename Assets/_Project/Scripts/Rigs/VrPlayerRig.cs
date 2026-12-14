using System.Collections;
using System.Collections.Generic;
using RoadCross.Input;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace RoadCross.Rigs
{
    /// <summary>
    /// Room-scale VR rig implementing IPlayerRig.
    /// Physical walking only (no artificial locomotion), poke-only interaction,
    /// async/tracking-aware yaw-only room alignment, and asset-backed URP start fade.
    /// </summary>
    public sealed class VrPlayerRig : MonoBehaviour, IPlayerRig
    {
        [SerializeField] private XROrigin xrOrigin;
        [SerializeField] private Transform headTransform;
        [SerializeField] private Material fadeMaterial;
        [SerializeField] private float startFadeDuration = 0.6f;
        [SerializeField] private float trackingWaitTimeoutSeconds = 2.0f;

        public Transform Head => headTransform != null ? headTransform : (xrOrigin != null && xrOrigin.Camera != null ? xrOrigin.Camera.transform : null);

        public Vector3 FeetPosition
        {
            get
            {
                Transform h = Head;
                float y = xrOrigin != null ? xrOrigin.transform.position.y : transform.position.y;
                return h != null ? new Vector3(h.position.x, y, h.position.z) : transform.position;
            }
        }

        private CrossingInput _input;
        private Pose _lastStartPose = new Pose(Vector3.zero, Quaternion.identity);
        private bool _hasStartPose;
        private bool _fadeStarted;
        private Coroutine _alignCoroutine;
        private readonly List<XRInputSubsystem> _inputSubsystems = new List<XRInputSubsystem>();

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private void Awake()
        {
            if (xrOrigin == null) xrOrigin = GetComponentInChildren<XROrigin>();
            _input = new CrossingInput();
        }

        private void OnEnable()
        {
            _input.Common.Enable();
            _input.Common.Recenter.performed += OnRecenterPerformed;
            SubscribeTrackingOriginUpdated(true);
        }

        private void OnDisable()
        {
            _input.Common.Recenter.performed -= OnRecenterPerformed;
            _input.Common.Disable();
            SubscribeTrackingOriginUpdated(false);
        }

        private void Start()
        {
            // Fade-from-black starts only after the first alignment is applied (in ApplyAlignmentNow)
            // so any late HMD tracking alignment snap is hidden.
        }

        private void OnDestroy()
        {
            _input?.Dispose();
        }

        public void PlaceAt(Pose start)
        {
            _lastStartPose = start;
            _hasStartPose = true;

            if (_alignCoroutine != null)
            {
                StopCoroutine(_alignCoroutine);
            }
            if (gameObject.activeInHierarchy)
            {
                _alignCoroutine = StartCoroutine(AlignWhenTrackedRoutine(start));
            }
            else
            {
                ApplyAlignmentNow(start, "inactive-immediate");
            }
        }

        public void SetLocomotionEnabled(bool on)
        {
            // Comfort rule: never move or restrict the VR camera/physical walking.
        }

        private void OnRecenterPerformed(InputAction.CallbackContext ctx)
        {
            if (_hasStartPose)
            {
                ApplyAlignmentNow(_lastStartPose, "recenter");
            }
        }

        private void OnTrackingOriginUpdated(XRInputSubsystem subsystem)
        {
            if (_hasStartPose)
            {
                ApplyAlignmentNow(_lastStartPose, "trackingOriginUpdated");
            }
        }

        private void SubscribeTrackingOriginUpdated(bool subscribe)
        {
            _inputSubsystems.Clear();
            SubsystemManager.GetSubsystems(_inputSubsystems);
            for (int i = 0; i < _inputSubsystems.Count; i++)
            {
                if (_inputSubsystems[i] == null) continue;
                if (subscribe)
                {
                    _inputSubsystems[i].trackingOriginUpdated -= OnTrackingOriginUpdated;
                    _inputSubsystems[i].trackingOriginUpdated += OnTrackingOriginUpdated;
                }
                else
                {
                    _inputSubsystems[i].trackingOriginUpdated -= OnTrackingOriginUpdated;
                }
            }
        }

        private IEnumerator AlignWhenTrackedRoutine(Pose start)
        {
            float elapsed = 0f;
            while (elapsed < trackingWaitTimeoutSeconds)
            {
                if (IsHeadTracked())
                {
                    ApplyAlignmentNow(start, "tracked");
                    _alignCoroutine = null;
                    yield break;
                }
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            ApplyAlignmentNow(start, "timeout-fallback");
            _alignCoroutine = null;
        }

        private bool IsHeadTracked()
        {
            var headDevice = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (headDevice.isValid &&
                headDevice.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trackingState, out InputTrackingState state) &&
                (state & InputTrackingState.Position) != 0)
            {
                return true;
            }

            Transform h = Head;
            return h != null && h.localPosition.y > 0.3f && (h.localPosition.sqrMagnitude > 0.0001f || Quaternion.Angle(h.localRotation, Quaternion.identity) > 0.1f);
        }

        private void ApplyAlignmentNow(Pose start, string reason)
        {
            if (xrOrigin == null)
            {
                transform.SetPositionAndRotation(start.position, Quaternion.Euler(0f, start.rotation.eulerAngles.y, 0f));
                return;
            }

            Transform cam = xrOrigin.Camera != null ? xrOrigin.Camera.transform : Head;
            float camYaw = cam != null ? cam.localEulerAngles.y : 0f;
            float targetYaw = start.rotation.eulerAngles.y;
            float yawOffset = Mathf.DeltaAngle(camYaw, targetYaw);

            xrOrigin.transform.rotation = Quaternion.Euler(0f, yawOffset, 0f);

            Vector3 camWorld = cam != null ? cam.position : xrOrigin.transform.position;
            Vector3 originToCamXZ = new Vector3(camWorld.x - xrOrigin.transform.position.x, 0f, camWorld.z - xrOrigin.transform.position.z);
            Vector3 newOriginPos = start.position - originToCamXZ;
            newOriginPos.y = start.position.y;
            xrOrigin.transform.position = newOriginPos;

            Debug.Log($"[RoadCross] VR room alignment applied ({reason}): originPos={newOriginPos}, yaw={yawOffset:F1}deg");

            if (!_fadeStarted && startFadeDuration > 0f && Head != null && fadeMaterial != null && gameObject.activeInHierarchy)
            {
                _fadeStarted = true;
                StartCoroutine(FadeFromBlackRoutine(startFadeDuration));
            }
        }

        private IEnumerator FadeFromBlackRoutine(float duration)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "StartFadeQuad";
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(Head, false);
            quad.transform.localPosition = new Vector3(0f, 0f, 0.15f);
            quad.transform.localScale = Vector3.one;

            var mat = new Material(fadeMaterial);
            var mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float a = Mathf.Clamp01(1f - (elapsed / duration));
                var c = new Color(0f, 0f, 0f, a);
                mat.color = c;
                if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, c);
                if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, c);
                yield return null;
            }

            Destroy(mat);
            Destroy(quad);
        }
    }
}
