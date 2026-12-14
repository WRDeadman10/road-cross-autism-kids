using RoadCross.Core;
using RoadCross.Input;
using RoadCross.Interaction;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RoadCross.Rigs
{
    /// <summary>
    /// Desktop FPS fallback rig: calm 1.2 m/s walk, clamped mouse look, and close-range (0.9 m) interact.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class FpsPlayerRig : MonoBehaviour, IPlayerRig
    {
        [Header("References")]
        [SerializeField] private Transform headTransform;
        [SerializeField] private CrossingConfig config;
        [SerializeField] private RectTransform crosshairDot;

        [Header("Movement & Look")]
        [SerializeField] private float walkSpeed = 1.2f;
        [SerializeField] private float acceleration = 10f;
        [SerializeField] private float mouseSensitivity = 0.15f;
        [SerializeField] private float minPitch = -60f;
        [SerializeField] private float maxPitch = 60f;

        [Header("Interact")]
        [SerializeField] private float interactSphereRadius = 0.08f;
        [SerializeField] private float crosshairNormalScale = 1f;
        [SerializeField] private float crosshairHoverScale = 1.6f;

        public Transform Head => headTransform;
        public Vector3 FeetPosition => transform.position;

        private CharacterController _controller;
        private CrossingInput _input;
        private Vector3 _horizontalVelocity;
        private float _verticalVelocity;
        private float _pitch;
        private bool _locomotionEnabled = true;
        private bool _cursorLocked = true;
        private Pose _startPose;
        private bool _hasStartPose;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _input = new CrossingInput();

            if (config == null)
            {
                var session = FindFirstObjectByType<CrossingSessionController>();
                if (session != null) config = session.Config;
            }
        }

        private void OnEnable()
        {
            _input.Desktop.Enable();
            _input.Desktop.Interact.performed += OnInteractPerformed;
            SetCursorLocked(true);
        }

        private void OnDisable()
        {
            _input.Desktop.Interact.performed -= OnInteractPerformed;
            _input.Desktop.Disable();
            SetCursorLocked(false);
        }

        private void OnDestroy()
        {
            _input?.Dispose();
        }

        private void Update()
        {
            HandleCursorToggle();
            if (_cursorLocked)
            {
                HandleLook();
            }
            HandleMovement();
            CheckFallRecovery();
            UpdateCrosshair();
        }

        public void PlaceAt(Pose start)
        {
            _startPose = start;
            _hasStartPose = true;
            if (_controller != null) _controller.enabled = false;
            transform.SetPositionAndRotation(start.position, Quaternion.Euler(0f, start.rotation.eulerAngles.y, 0f));
            _pitch = 0f;
            if (headTransform != null) headTransform.localRotation = Quaternion.identity;
            _horizontalVelocity = Vector3.zero;
            _verticalVelocity = 0f;
            if (_controller != null) _controller.enabled = true;
        }

        public void SetLocomotionEnabled(bool on)
        {
            _locomotionEnabled = on;
            if (!on)
            {
                _horizontalVelocity = Vector3.zero;
            }
        }

        private void HandleCursorToggle()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                SetCursorLocked(false);
            }
            else if (!_cursorLocked && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                SetCursorLocked(true);
            }
        }

        private void SetCursorLocked(bool locked)
        {
            _cursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void HandleLook()
        {
            if (headTransform == null) return;
            Vector2 delta = _input.Desktop.Look.ReadValue<Vector2>() * mouseSensitivity;
            transform.Rotate(Vector3.up, delta.x, Space.World);
            _pitch = Mathf.Clamp(_pitch - delta.y, minPitch, maxPitch);
            headTransform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        private void HandleMovement()
        {
            Vector2 moveInput = _locomotionEnabled ? _input.Desktop.Move.ReadValue<Vector2>() : Vector2.zero;
            if (moveInput.sqrMagnitude > 1f) moveInput.Normalize();

            Vector3 desiredDir = transform.right * moveInput.x + transform.forward * moveInput.y;
            Vector3 targetVel = desiredDir * walkSpeed;
            _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, targetVel, acceleration * Time.deltaTime);

            if (_controller.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -1f;
            }
            else
            {
                _verticalVelocity += -9.81f * Time.deltaTime;
            }

            Vector3 motion = _horizontalVelocity + Vector3.up * _verticalVelocity;
            _controller.Move(motion * Time.deltaTime);
        }

        private void CheckFallRecovery()
        {
            if (transform.position.y >= -2f) return;

            Debug.Log("[RoadCross] Fall recovery");
            if (_hasStartPose)
            {
                PlaceAt(_startPose);
                return;
            }

            var startObj = GameObject.Find("PlayerStart");
            var pose = startObj != null
                ? new Pose(startObj.transform.position, startObj.transform.rotation)
                : new Pose(new Vector3(0f, 0.05f, -0.4f), Quaternion.identity);
            PlaceAt(pose);
        }

        private void OnInteractPerformed(InputAction.CallbackContext ctx)
        {
            if (TryFindPressableInReach(out IPressable pressable))
            {
                pressable.Press();
            }
        }

        private void UpdateCrosshair()
        {
            if (crosshairDot == null) return;
            bool inReach = TryFindPressableInReach(out _);
            float targetScale = inReach ? crosshairHoverScale : crosshairNormalScale;
            float current = crosshairDot.localScale.x;
            float next = Mathf.Lerp(current, targetScale, 12f * Time.deltaTime);
            crosshairDot.localScale = new Vector3(next, next, 1f);
        }

        private bool TryFindPressableInReach(out IPressable pressable)
        {
            pressable = null;
            if (headTransform == null) return false;

            float reach = config != null ? config.pressReachMeters : 0.9f;
            Ray ray = new Ray(headTransform.position, headTransform.forward);
            if (Physics.SphereCast(ray, interactSphereRadius, out RaycastHit hit, reach, ~0, QueryTriggerInteraction.Ignore))
            {
                pressable = hit.collider.GetComponentInParent<IPressable>();
                return pressable != null;
            }
            return false;
        }
    }
}
