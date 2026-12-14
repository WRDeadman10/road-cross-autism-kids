using System;

namespace RoadCross.Core
{
    public enum CrossingState
    {
        WaitingForPress = 0,
        SignalChanging = 1,
        Walk = 2,
        Completed = 3
    }

    /// <summary>
    /// Pure C# state machine for the road-crossing practice session.
    /// Unit-tested in EditMode without MonoBehaviour dependencies.
    /// </summary>
    public sealed class CrossingStateMachine
    {
        private readonly float _hintDelaySeconds;
        private readonly float _signalChangeDelaySeconds;
        private readonly float _carStopWaitBeforeWalkSeconds;

        private float _sessionTime;
        private float _hintElapsed;
        private float _signalElapsed;
        private bool _hintActive;

        public CrossingState State { get; private set; }
        public bool IsPaused { get; private set; }
        public bool IsHintActive => _hintActive;
        public float SessionTime => _sessionTime;
        public float SignalChangingProgress =>
            (_signalChangeDelaySeconds + _carStopWaitBeforeWalkSeconds) > 0f
                ? Math.Min(1f, _signalElapsed / (_signalChangeDelaySeconds + _carStopWaitBeforeWalkSeconds))
                : 1f;
        public bool ShouldCarsStop => State == CrossingState.SignalChanging && _signalElapsed >= _signalChangeDelaySeconds;

        public event Action<CrossingState, CrossingState> StateChanged;
        public event Action HintRequested;
        public event Action HintCleared;
        public event Action Paused;
        public event Action Resumed;
        public event Action Completed;

        public CrossingStateMachine(CrossingConfig config)
            : this(
                config != null ? config.hintDelaySeconds : 30f,
                config != null ? config.signalChangeDelaySeconds : 3f,
                config != null ? config.carStopWaitBeforeWalkSeconds : 1.5f)
        {
        }

        public CrossingStateMachine(float hintDelaySeconds, float signalChangeDelaySeconds, float carStopWaitBeforeWalkSeconds)
        {
            _hintDelaySeconds = Math.Max(0.01f, hintDelaySeconds);
            _signalChangeDelaySeconds = Math.Max(0f, signalChangeDelaySeconds);
            _carStopWaitBeforeWalkSeconds = Math.Max(0f, carStopWaitBeforeWalkSeconds);
            State = CrossingState.WaitingForPress;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f || IsPaused || State == CrossingState.Completed)
            {
                return;
            }

            _sessionTime += deltaTime;

            if (State == CrossingState.WaitingForPress)
            {
                if (!_hintActive)
                {
                    _hintElapsed += deltaTime;
                    if (_hintElapsed >= _hintDelaySeconds)
                    {
                        _hintActive = true;
                        SessionLog.Log(_sessionTime, "HintRequested");
                        HintRequested?.Invoke();
                    }
                }
            }
            else if (State == CrossingState.SignalChanging)
            {
                _signalElapsed += deltaTime;
                float totalDelay = _signalChangeDelaySeconds + _carStopWaitBeforeWalkSeconds;
                if (_signalElapsed >= totalDelay)
                {
                    TransitionTo(CrossingState.Walk);
                }
            }
        }

        public void OnButtonPressed()
        {
            if (State != CrossingState.WaitingForPress || IsPaused)
            {
                return;
            }

            if (_hintActive)
            {
                _hintActive = false;
                SessionLog.Log(_sessionTime, "HintCleared");
                HintCleared?.Invoke();
            }

            _signalElapsed = 0f;
            TransitionTo(CrossingState.SignalChanging);
        }

        public void ForceHint()
        {
            if (State != CrossingState.WaitingForPress || IsPaused || _hintActive)
            {
                return;
            }

            _hintActive = true;
            UnityEngine.Debug.Log("[RoadCross] Hint forced (debug)");
            HintRequested?.Invoke();
        }

        public void OnPlayerEnteredRoad()
        {
            if (IsPaused)
            {
                return;
            }

            if (State == CrossingState.WaitingForPress || State == CrossingState.SignalChanging)
            {
                IsPaused = true;
                SessionLog.Log(_sessionTime, "Paused (EarlyStep)");
                Paused?.Invoke();
            }
        }

        public void OnPlayerReturnedToSidewalk()
        {
            if (!IsPaused)
            {
                return;
            }

            IsPaused = false;
            SessionLog.Log(_sessionTime, "Resumed");
            Resumed?.Invoke();
        }

        public void OnPlayerReachedGoal()
        {
            if (State != CrossingState.Walk || IsPaused)
            {
                return;
            }

            TransitionTo(CrossingState.Completed);
            Completed?.Invoke();
        }

        public void Restart()
        {
            CrossingState old = State;
            bool wasPaused = IsPaused;
            bool hadHint = _hintActive;

            _sessionTime = 0f;
            _hintElapsed = 0f;
            _signalElapsed = 0f;
            _hintActive = false;
            IsPaused = false;
            State = CrossingState.WaitingForPress;

            if (hadHint)
            {
                HintCleared?.Invoke();
            }
            if (wasPaused)
            {
                Resumed?.Invoke();
            }
            if (old != CrossingState.WaitingForPress)
            {
                SessionLog.StateTransition(_sessionTime, old, CrossingState.WaitingForPress);
                StateChanged?.Invoke(old, CrossingState.WaitingForPress);
            }
        }

        private void TransitionTo(CrossingState next)
        {
            CrossingState old = State;
            if (old == next)
            {
                return;
            }

            State = next;
            SessionLog.StateTransition(_sessionTime, old, next);
            StateChanged?.Invoke(old, next);
        }
    }
}
