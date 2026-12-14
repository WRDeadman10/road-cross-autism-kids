using System.Collections;
using NUnit.Framework;
using RoadCross.Core;
using RoadCross.Traffic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RoadCross.Tests.PlayMode
{
    public sealed class TrafficRobustnessTests
    {
        [UnityTest]
        [Timeout(300000)]
        public IEnumerator ThirtyPressTimesAcrossTrafficCycle_BothLanesAlwaysStopBeforeWalk()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/_Project/Scenes/Crossing.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Single);
#endif
            yield return null;

            var session = Object.FindFirstObjectByType<CrossingSessionController>();
            var traffic = Object.FindFirstObjectByType<TrafficController>();
            Assert.IsNotNull(session, "CrossingSessionController missing");
            Assert.IsNotNull(traffic, "TrafficController missing");

            float minStop = float.MaxValue;
            float maxStop = 0f;
            float sumStop = 0f;
            int passed = 0;

            float prevScale = Time.timeScale;
            Time.timeScale = 8f;
            try
            {
                const int trials = 30;
                for (int i = 0; i < trials; i++)
                {
                    session.Restart();
                    yield return null;

                    float waitBeforePress = i * 1.35f; // 0 .. 39.15s across full traffic cycle
                    while (session.Machine.SessionTime < waitBeforePress)
                    {
                        yield return null;
                    }

                    float pressTime = session.Machine.SessionTime;
                    session.OnButtonPressed();
                    Assert.AreEqual(CrossingState.SignalChanging, session.State, $"Trial {i} failed to enter SignalChanging");

                    float stoppedAt = -1f;
                    while (session.State == CrossingState.SignalChanging)
                    {
                        if (stoppedAt < 0f && traffic.AllCarsStopped)
                        {
                            stoppedAt = session.Machine.SessionTime - pressTime;
                        }
                        yield return null;
                    }

                    Assert.IsFalse(session.TimedOutWaitingForCars, $"Trial {i} (press t={pressTime:F2}s) timed out!");
                    Assert.GreaterOrEqual(stoppedAt, 0f, $"Trial {i} (press t={pressTime:F2}s) never reported AllCarsStopped before Walk!");
                    Assert.AreEqual(CrossingState.Walk, session.State);

                    minStop = Mathf.Min(minStop, stoppedAt);
                    maxStop = Mathf.Max(maxStop, stoppedAt);
                    sumStop += stoppedAt;
                    passed++;
                }
            }
            finally
            {
                Time.timeScale = prevScale;
            }

            Debug.Log($"[RoadCross] BT-24 Robustness: {passed}/30 passed | press-to-both-stopped min={minStop:F2}s, avg={sumStop / passed:F2}s, max={maxStop:F2}s");
        }
    }
}
