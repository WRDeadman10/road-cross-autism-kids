using System;
using System.Collections.Generic;
using RoadCross.Core;
using RoadCross.Rigs;
using UnityEngine;

namespace RoadCross.Audio
{
    public enum VoiceLineId
    {
        None = 0,
        vo_01_intro,
        vo_02_find_button,
        vo_03_hint,
        vo_04_pressed,
        vo_05_walk,
        vo_06_early_step,
        vo_07_resumed,
        vo_08_complete,
        vo_09_restart_vr,
        vo_10_restart_fps
    }

    /// <summary>
    /// Pure-C# queue & priority state for VoiceGuide (max queue = 1, interrupt on early_step/hint, stale-line filtering).
    /// </summary>
    public sealed class VoiceQueueLogic
    {
        public VoiceLineId Current { get; private set; }
        public VoiceLineId Queued { get; private set; }
        public bool IsPlaying => Current != VoiceLineId.None;

        public static bool IsInterrupting(VoiceLineId id)
        {
            return id == VoiceLineId.vo_06_early_step || id == VoiceLineId.vo_03_hint;
        }

        public static bool IsValidForState(VoiceLineId id, CrossingState state, bool isPaused)
        {
            switch (id)
            {
                case VoiceLineId.vo_01_intro:
                case VoiceLineId.vo_02_find_button:
                case VoiceLineId.vo_03_hint:
                    return state == CrossingState.WaitingForPress && !isPaused;
                case VoiceLineId.vo_04_pressed:
                    return state == CrossingState.SignalChanging && !isPaused;
                case VoiceLineId.vo_05_walk:
                    return state == CrossingState.Walk && !isPaused;
                case VoiceLineId.vo_06_early_step:
                    return isPaused;
                case VoiceLineId.vo_07_resumed:
                    return !isPaused && state != CrossingState.Completed;
                case VoiceLineId.vo_08_complete:
                case VoiceLineId.vo_09_restart_vr:
                case VoiceLineId.vo_10_restart_fps:
                    return state == CrossingState.Completed;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Enqueues a line. Returns true if it should start playing immediately (or interrupt current),
        /// false if it was queued behind Current.
        /// </summary>
        public bool Enqueue(VoiceLineId id, out bool interruptedCurrent)
        {
            interruptedCurrent = false;
            if (id == VoiceLineId.None) return false;

            if (!IsPlaying)
            {
                Current = id;
                return true;
            }

            if (IsInterrupting(id))
            {
                interruptedCurrent = true;
                Queued = VoiceLineId.None;
                Current = id;
                return true;
            }

            // Max queue 1: overwrite any older queued non-interrupting line with the latest one.
            Queued = id;
            return false;
        }

        public VoiceLineId OnCurrentFinished(CrossingState state, bool isPaused)
        {
            Current = VoiceLineId.None;
            if (Queued == VoiceLineId.None) return VoiceLineId.None;

            VoiceLineId next = Queued;
            Queued = VoiceLineId.None;
            if (!IsValidForState(next, state, isPaused))
            {
                return VoiceLineId.None;
            }

            Current = next;
            return next;
        }

        public void ClearQueueOnly()
        {
            Queued = VoiceLineId.None;
        }

        public void ClearAll()
        {
            Current = VoiceLineId.None;
            Queued = VoiceLineId.None;
        }
    }

    /// <summary>
    /// Plays the 10 calm ElevenLabs VO clips in response to CrossingSessionController events,
    /// with a single 2D AudioSource, priority interruption, max-1 queue, stale-line dropping, and ambient ducking.
    /// </summary>
    public sealed class VoiceGuide : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private CrossingSessionController sessionController;
        [SerializeField] private CrossingAudioController audioController;
        [SerializeField] private AudioSource voiceAudioSource;

        [Header("VO Clips (01..10)")]
        [SerializeField] private AudioClip introClip;
        [SerializeField] private AudioClip findButtonClip;
        [SerializeField] private AudioClip hintClip;
        [SerializeField] private AudioClip pressedClip;
        [SerializeField] private AudioClip walkClip;
        [SerializeField] private AudioClip earlyStepClip;
        [SerializeField] private AudioClip resumedClip;
        [SerializeField] private AudioClip completeClip;
        [SerializeField] private AudioClip restartVrClip;
        [SerializeField] private AudioClip restartFpsClip;

        private readonly VoiceQueueLogic _queue = new VoiceQueueLogic();
        private readonly Dictionary<VoiceLineId, AudioClip> _clips = new Dictionary<VoiceLineId, AudioClip>();

        private float _fadeOutTimer = -1f;
        private AudioClip _pendingAfterFade;
        private VoiceLineId _pendingIdAfterFade;

        private float _delayedTimer = -1f;
        private VoiceLineId _delayedLine = VoiceLineId.None;

        private bool _waitingFindButtonAfterIntro;
        private bool _playedFindButton;
        private bool _playedHint;
        private bool _playedEarlyStepThisPause;
        private float _duckAlpha; // 0 = full ambient (1.0), 1 = ducked (0.5)

        private void Awake()
        {
            if (sessionController == null) sessionController = FindFirstObjectByType<CrossingSessionController>();
            if (audioController == null) audioController = FindFirstObjectByType<CrossingAudioController>();

            if (voiceAudioSource == null)
            {
                voiceAudioSource = gameObject.AddComponent<AudioSource>();
            }
            voiceAudioSource.playOnAwake = false;
            voiceAudioSource.loop = false;
            voiceAudioSource.spatialBlend = 0f;

            RebuildClipMap();
        }

        private void RebuildClipMap()
        {
            _clips[VoiceLineId.vo_01_intro] = introClip;
            _clips[VoiceLineId.vo_02_find_button] = findButtonClip;
            _clips[VoiceLineId.vo_03_hint] = hintClip;
            _clips[VoiceLineId.vo_04_pressed] = pressedClip;
            _clips[VoiceLineId.vo_05_walk] = walkClip;
            _clips[VoiceLineId.vo_06_early_step] = earlyStepClip;
            _clips[VoiceLineId.vo_07_resumed] = resumedClip;
            _clips[VoiceLineId.vo_08_complete] = completeClip;
            _clips[VoiceLineId.vo_09_restart_vr] = restartVrClip;
            _clips[VoiceLineId.vo_10_restart_fps] = restartFpsClip;
        }

        private void OnEnable()
        {
            if (sessionController == null) return;
            sessionController.StateChanged += OnStateChanged;
            sessionController.GuideRequested += OnGuideRequested;
            sessionController.HintRequested += OnHintRequested;
            sessionController.Paused += OnPaused;
            sessionController.Resumed += OnResumed;
            sessionController.Completed += OnCompleted;
        }

        private void OnDisable()
        {
            if (sessionController == null) return;
            sessionController.StateChanged -= OnStateChanged;
            sessionController.GuideRequested -= OnGuideRequested;
            sessionController.HintRequested -= OnHintRequested;
            sessionController.Paused -= OnPaused;
            sessionController.Resumed -= OnResumed;
            sessionController.Completed -= OnCompleted;
        }

        private void Start()
        {
            StartSessionSequence();
        }

        private void Update()
        {
            CrossingConfig cfg = sessionController != null ? sessionController.Config : null;
            bool enabled = cfg == null || cfg.voiceEnabled;
            float targetVol = cfg != null ? cfg.voiceVolume : 0.8f;

            if (!enabled)
            {
                if (voiceAudioSource != null && voiceAudioSource.isPlaying) voiceAudioSource.Stop();
                _queue.ClearAll();
                _delayedTimer = -1f;
                _fadeOutTimer = -1f;
                UpdateDucking(false);
                return;
            }

            // 1. Handle 0.15 s interrupt fade-out
            if (_fadeOutTimer >= 0f)
            {
                _fadeOutTimer -= Time.deltaTime;
                float t = Mathf.Clamp01(_fadeOutTimer / 0.15f);
                voiceAudioSource.volume = targetVol * t;
                if (_fadeOutTimer <= 0f)
                {
                    voiceAudioSource.Stop();
                    _fadeOutTimer = -1f;
                    if (_pendingIdAfterFade != VoiceLineId.None && _pendingAfterFade != null)
                    {
                        PlayClipNow(_pendingIdAfterFade, _pendingAfterFade, targetVol);
                    }
                    _pendingIdAfterFade = VoiceLineId.None;
                    _pendingAfterFade = null;
                }
            }
            else if (voiceAudioSource.isPlaying)
            {
                voiceAudioSource.volume = targetVol;
            }

            // 2. Check if current clip finished
            if (_queue.IsPlaying && _fadeOutTimer < 0f && !voiceAudioSource.isPlaying)
            {
                VoiceLineId finished = _queue.Current;
                CrossingState st = sessionController != null ? sessionController.State : CrossingState.WaitingForPress;
                bool paused = sessionController != null && sessionController.IsPaused;

                VoiceLineId next = _queue.OnCurrentFinished(st, paused);
                if (next != VoiceLineId.None)
                {
                    PlayClipIfAvailable(next, targetVol);
                }
            }

            // 3. Handle delayed trigger
            if (_delayedTimer >= 0f)
            {
                bool paused = sessionController != null && sessionController.IsPaused;
                if (!paused)
                {
                    _delayedTimer -= Time.deltaTime;
                    if (_delayedTimer <= 0f)
                    {
                        VoiceLineId line = _delayedLine;
                        _delayedTimer = -1f;
                        _delayedLine = VoiceLineId.None;
                        TriggerLine(line);
                    }
                }
            }

            UpdateDucking(_queue.IsPlaying || _fadeOutTimer >= 0f);
        }

        private void UpdateDucking(bool isVoActive)
        {
            if (audioController == null) return;
            float speed = isVoActive ? (1f / 0.3f) : (1f / 0.5f);
            _duckAlpha = Mathf.MoveTowards(_duckAlpha, isVoActive ? 1f : 0f, speed * Time.deltaTime);
            audioController.SetAmbientDuckMultiplier(Mathf.Lerp(1f, 0.5f, _duckAlpha));
        }

        private void StartSessionSequence()
        {
            _playedFindButton = false;
            _playedHint = false;
            _playedEarlyStepThisPause = false;
            _waitingFindButtonAfterIntro = true;
            _queue.ClearAll();
            _fadeOutTimer = -1f;
            if (voiceAudioSource != null && voiceAudioSource.isPlaying) voiceAudioSource.Stop();

            float delay = sessionController != null && sessionController.Config != null
                ? sessionController.Config.introDelaySeconds
                : 1.5f;
            ScheduleDelayed(VoiceLineId.vo_01_intro, delay);
        }

        private void OnStateChanged(CrossingState oldState, CrossingState newState)
        {
            // Cancel any pending delayed line & drop stale queued lines on state transition
            _delayedTimer = -1f;
            _delayedLine = VoiceLineId.None;
            _queue.ClearQueueOnly();

            if (newState == CrossingState.WaitingForPress)
            {
                // Restart
                StartSessionSequence();
                return;
            }

            _waitingFindButtonAfterIntro = false;

            if (oldState == CrossingState.WaitingForPress && newState == CrossingState.SignalChanging)
            {
                TriggerLine(VoiceLineId.vo_04_pressed);
            }
            else if (newState == CrossingState.Walk)
            {
                if (sessionController == null || !sessionController.TimedOutWaitingForCars)
                {
                    ScheduleDelayed(VoiceLineId.vo_05_walk, 0.6f);
                }
            }
        }

        private void OnGuideRequested()
        {
            if (_playedFindButton) return;
            _waitingFindButtonAfterIntro = false;
            TriggerLine(VoiceLineId.vo_02_find_button);
        }

        private void OnHintRequested()
        {
            if (_playedHint) return;
            _playedHint = true;
            _waitingFindButtonAfterIntro = false;
            if (_delayedLine == VoiceLineId.vo_02_find_button || _delayedLine == VoiceLineId.vo_01_intro)
            {
                _delayedTimer = -1f;
                _delayedLine = VoiceLineId.None;
            }
            TriggerLine(VoiceLineId.vo_03_hint);
        }

        private void OnPaused()
        {
            if (_playedEarlyStepThisPause) return;
            _playedEarlyStepThisPause = true;
            TriggerLine(VoiceLineId.vo_06_early_step);
        }

        private void OnResumed()
        {
            _playedEarlyStepThisPause = false;
            TriggerLine(VoiceLineId.vo_07_resumed);
        }

        private void OnCompleted()
        {
            TriggerLine(VoiceLineId.vo_08_complete);
            VoiceLineId restartLine = RigBootstrap.IsVRMode ? VoiceLineId.vo_09_restart_vr : VoiceLineId.vo_10_restart_fps;
            ScheduleDelayed(restartLine, 4f);
        }

        private void ScheduleDelayed(VoiceLineId line, float delay)
        {
            _delayedLine = line;
            _delayedTimer = Mathf.Max(0f, delay);
        }

        private void TriggerLine(VoiceLineId id)
        {
            CrossingConfig cfg = sessionController != null ? sessionController.Config : null;
            if (cfg != null && !cfg.voiceEnabled) return;

            CrossingState st = sessionController != null ? sessionController.State : CrossingState.WaitingForPress;
            bool paused = sessionController != null && sessionController.IsPaused;
            if (!VoiceQueueLogic.IsValidForState(id, st, paused)) return;

            if (id == VoiceLineId.vo_02_find_button)
            {
                if (_playedFindButton) return;
                _playedFindButton = true;
            }

            if (!_clips.TryGetValue(id, out AudioClip clip) || clip == null) return;

            float vol = cfg != null ? cfg.voiceVolume : 0.8f;
            if (_queue.Enqueue(id, out bool interrupted))
            {
                if (interrupted && voiceAudioSource.isPlaying)
                {
                    _pendingIdAfterFade = id;
                    _pendingAfterFade = clip;
                    _fadeOutTimer = 0.15f;
                }
                else
                {
                    PlayClipNow(id, clip, vol);
                }
            }
        }

        private void PlayClipIfAvailable(VoiceLineId id, float vol)
        {
            if (_clips.TryGetValue(id, out AudioClip clip) && clip != null)
            {
                PlayClipNow(id, clip, vol);
            }
            else
            {
                _queue.ClearAll();
            }
        }

        private void PlayClipNow(VoiceLineId id, AudioClip clip, float vol)
        {
            voiceAudioSource.clip = clip;
            voiceAudioSource.volume = vol;
            voiceAudioSource.Play();
            Debug.Log($"[RoadCross] VO {id}");
        }
    }
}
