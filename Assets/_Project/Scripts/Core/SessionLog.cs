using System;
using System.Globalization;
using UnityEngine;

namespace RoadCross.Core
{
    public static class SessionLog
    {
        public static Action<string> Sink = Debug.Log;

        public static void Log(float sessionTimeSeconds, string message)
        {
            string t = sessionTimeSeconds.ToString("F1", CultureInfo.InvariantCulture);
            Sink?.Invoke($"[RoadCross] t={t}s {message}");
        }

        public static void StateTransition(float sessionTimeSeconds, CrossingState fromState, CrossingState toState)
        {
            Log(sessionTimeSeconds, $"State {fromState} -> {toState}");
        }
    }
}
