using RoadCross.Core;
using UnityEngine;

namespace RoadCross.Audio
{
    /// <summary>
    /// Calm audio controller: plays looping ambient audio at CrossingConfig.ambientVolume,
    /// caps master volume by CrossingConfig.masterVolume, and plays gentle Walk tone.
    /// </summary>
    public sealed class CrossingAudioController : MonoBehaviour
    {
        [SerializeField] private CrossingSessionController sessionController;
        [SerializeField] private AudioSource ambientAudioSource;
        [SerializeField] private AudioSource walkToneAudioSource;

        private float _ambientDuckMultiplier = 1f;

        private void Awake()
        {
            if (sessionController == null)
            {
                sessionController = FindFirstObjectByType<CrossingSessionController>();
            }
            ApplyVolumes();
        }

        private void OnEnable()
        {
            if (sessionController != null)
            {
                sessionController.StateChanged += OnStateChanged;
            }
        }

        private void OnDisable()
        {
            if (sessionController != null)
            {
                sessionController.StateChanged -= OnStateChanged;
            }
        }

        private void Start()
        {
            ApplyVolumes();
            if (ambientAudioSource != null && ambientAudioSource.clip != null && !ambientAudioSource.isPlaying)
            {
                ambientAudioSource.loop = true;
                ambientAudioSource.Play();
            }
        }

        public void ApplyVolumes()
        {
            if (sessionController == null || sessionController.Config == null) return;
            AudioListener.volume = sessionController.Config.masterVolume;
            if (ambientAudioSource != null)
            {
                ambientAudioSource.volume = sessionController.Config.ambientVolume * _ambientDuckMultiplier;
            }
        }

        public void SetAmbientDuckMultiplier(float multiplier)
        {
            _ambientDuckMultiplier = Mathf.Clamp01(multiplier);
            if (sessionController != null && sessionController.Config != null && ambientAudioSource != null)
            {
                ambientAudioSource.volume = sessionController.Config.ambientVolume * _ambientDuckMultiplier;
            }
        }

        private void OnStateChanged(CrossingState oldState, CrossingState newState)
        {
            if (newState == CrossingState.Walk && walkToneAudioSource != null && walkToneAudioSource.clip != null)
            {
                walkToneAudioSource.Play();
            }
        }
    }
}
