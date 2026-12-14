using System;
using UnityEngine;

namespace RoadCross.Core
{
    /// <summary>
    /// Scene-level MonoBehaviour wrapper around CrossingStateMachine.
    /// </summary>
    public sealed class CrossingSessionController : MonoBehaviour
    {
        [SerializeField] private CrossingConfig config;

        public CrossingConfig Config => config;
        public CrossingStateMachine Machine { get; private set; }

        public CrossingState State => Machine != null ? Machine.State : CrossingState.WaitingForPress;
        public bool IsPaused => Machine != null && Machine.IsPaused;
        public bool IsGuideActive => Machine != null && Machine.IsGuideActive;
        public bool IsHintActive => Machine != null && Machine.IsHintActive;
        public bool TimedOutWaitingForCars => Machine != null && Machine.TimedOutWaitingForCars;

        public event Action<CrossingState, CrossingState> StateChanged;
        public event Action GuideRequested;
        public event Action HintRequested;
        public event Action HintCleared;
        public event Action Paused;
        public event Action Resumed;
        public event Action Completed;

        private void Awake()
        {
            Machine = new CrossingStateMachine(config);
            Machine.StateChanged += (oldState, newState) => StateChanged?.Invoke(oldState, newState);
            Machine.GuideRequested += () => GuideRequested?.Invoke();
            Machine.HintRequested += () => HintRequested?.Invoke();
            Machine.HintCleared += () => HintCleared?.Invoke();
            Machine.Paused += () => Paused?.Invoke();
            Machine.Resumed += () => Resumed?.Invoke();
            Machine.Completed += () => Completed?.Invoke();
        }

        private void Update()
        {
            Machine?.Tick(Time.deltaTime);
        }

        public void OnButtonPressed() => Machine?.OnButtonPressed();
        public void OnPlayerEnteredRoad() => Machine?.OnPlayerEnteredRoad();
        public void OnPlayerReturnedToSidewalk() => Machine?.OnPlayerReturnedToSidewalk();
        public void OnPlayerReachedGoal() => Machine?.OnPlayerReachedGoal();
        public void ForceHint() => Machine?.ForceHint();
        public void Restart() => Machine?.Restart();
    }
}
