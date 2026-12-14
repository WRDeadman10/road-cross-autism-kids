using System.Collections;
using RoadCross.Core;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace RoadCross.Interaction
{
    /// <summary>
    /// Pedestrian crossing push-button with a single Press() path shared by VR poke and FPS interact.
    /// </summary>
    public sealed class PedestrianButton : MonoBehaviour, IPressable
    {
        [Header("References")]
        [SerializeField] private CrossingSessionController sessionController;
        [SerializeField] private XRSimpleInteractable interactable;
        [SerializeField] private Transform buttonCap;
        [SerializeField] private Renderer waitLampRenderer;
        [SerializeField] private AudioSource clickAudioSource;

        [Header("Press Animation & Visuals")]
        [SerializeField] private float pressDepthMeters = 0.008f;
        [SerializeField] private float pressAnimDuration = 0.15f;
        [SerializeField] private Color waitLampOffColor = new Color(0.25f, 0.22f, 0.18f, 1f);
        [SerializeField] private Color waitLampOnColor = new Color(0.95f, 0.68f, 0.18f, 1f);

        public bool IsPressable { get; private set; } = true;

        private Vector3 _capRestLocalPos;
        private Coroutine _pressAnimCoroutine;

        private void Awake()
        {
            if (sessionController == null)
            {
                sessionController = FindFirstObjectByType<CrossingSessionController>();
            }
            if (interactable == null)
            {
                interactable = GetComponent<XRSimpleInteractable>();
            }
            if (buttonCap != null)
            {
                _capRestLocalPos = buttonCap.localPosition;
            }
            SetWaitLamp(false);
        }

        private void OnEnable()
        {
            if (interactable != null)
            {
                interactable.selectEntered.AddListener(OnSelectEntered);
            }
            if (sessionController != null)
            {
                sessionController.StateChanged += OnSessionStateChanged;
            }
        }

        private void OnDisable()
        {
            if (interactable != null)
            {
                interactable.selectEntered.RemoveListener(OnSelectEntered);
            }
            if (sessionController != null)
            {
                sessionController.StateChanged -= OnSessionStateChanged;
            }
        }

        public void Press()
        {
            if (!IsPressable)
            {
                return;
            }

            IsPressable = false;

            if (_pressAnimCoroutine != null)
            {
                StopCoroutine(_pressAnimCoroutine);
            }
            if (buttonCap != null && gameObject.activeInHierarchy)
            {
                _pressAnimCoroutine = StartCoroutine(AnimateCapRoutine());
            }

            if (clickAudioSource != null && clickAudioSource.clip != null)
            {
                clickAudioSource.Play();
            }

            SetWaitLamp(true);
            sessionController?.OnButtonPressed();
        }

        public void ResetButton()
        {
            IsPressable = true;
            if (_pressAnimCoroutine != null)
            {
                StopCoroutine(_pressAnimCoroutine);
                _pressAnimCoroutine = null;
            }
            if (buttonCap != null)
            {
                buttonCap.localPosition = _capRestLocalPos;
            }
            SetWaitLamp(false);
        }

        private void OnSelectEntered(SelectEnterEventArgs args)
        {
            Press();
        }

        private void OnSessionStateChanged(CrossingState oldState, CrossingState newState)
        {
            if (newState == CrossingState.WaitingForPress)
            {
                ResetButton();
            }
        }

        private void SetWaitLamp(bool on)
        {
            if (waitLampRenderer == null) return;
            var mat = waitLampRenderer.material;
            Color c = on ? waitLampOnColor : waitLampOffColor;
            mat.color = c;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_EmissionColor"))
            {
                if (on)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", waitLampOnColor * 0.6f);
                }
                else
                {
                    mat.DisableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", Color.black);
                }
            }
        }

        private IEnumerator AnimateCapRoutine()
        {
            // Move 8mm inward along -Z (into the housing facing +Z)
            Vector3 pressedPos = _capRestLocalPos + new Vector3(0f, 0f, -pressDepthMeters);
            float half = Mathf.Max(0.01f, pressAnimDuration * 0.5f);

            float t = 0f;
            while (t < half)
            {
                t += Time.deltaTime;
                buttonCap.localPosition = Vector3.Lerp(_capRestLocalPos, pressedPos, t / half);
                yield return null;
            }

            t = 0f;
            while (t < half)
            {
                t += Time.deltaTime;
                buttonCap.localPosition = Vector3.Lerp(pressedPos, _capRestLocalPos, t / half);
                yield return null;
            }

            buttonCap.localPosition = _capRestLocalPos;
            _pressAnimCoroutine = null;
        }
    }
}
