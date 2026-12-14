using NUnit.Framework;
using RoadCross.Core;

namespace RoadCross.Tests
{
    public sealed class CrossingStateMachineTests
    {
        [SetUp]
        public void SetUp()
        {
            // Keep test output clean without requiring Unity Console logs.
            SessionLog.Sink = _ => { };
        }

        [Test]
        public void Hint_FiresAt30Seconds_NotBefore()
        {
            var sm = new CrossingStateMachine(30f, 3f, 1.5f);
            int hintCount = 0;
            sm.HintRequested += () => hintCount++;

            sm.Tick(29.9f);
            Assert.AreEqual(0, hintCount);
            Assert.IsFalse(sm.IsHintActive);

            sm.Tick(0.1f);
            Assert.AreEqual(1, hintCount);
            Assert.IsTrue(sm.IsHintActive);

            // Does not fire a second time
            sm.Tick(10f);
            Assert.AreEqual(1, hintCount);
        }

        [Test]
        public void HintTimer_PausesWhilePaused()
        {
            var sm = new CrossingStateMachine(30f, 3f, 1.5f);
            int hintCount = 0;
            sm.HintRequested += () => hintCount++;

            sm.Tick(20f);
            sm.OnPlayerEnteredRoad();
            Assert.IsTrue(sm.IsPaused);

            sm.Tick(25f);
            Assert.AreEqual(0, hintCount);

            sm.OnPlayerReturnedToSidewalk();
            Assert.IsFalse(sm.IsPaused);

            sm.Tick(9.9f);
            Assert.AreEqual(0, hintCount);

            sm.Tick(0.1f);
            Assert.AreEqual(1, hintCount);
        }

        [Test]
        public void ButtonPress_IgnoredWhenNotWaitingForPress()
        {
            var sm = new CrossingStateMachine(30f, 3f, 1.5f);
            int stateChanges = 0;
            sm.StateChanged += (_, __) => stateChanges++;

            sm.OnButtonPressed(); // WaitingForPress -> SignalChanging
            Assert.AreEqual(CrossingState.SignalChanging, sm.State);
            Assert.AreEqual(1, stateChanges);

            sm.OnButtonPressed(); // Ignored in SignalChanging
            Assert.AreEqual(CrossingState.SignalChanging, sm.State);
            Assert.AreEqual(1, stateChanges);

            sm.Tick(4.5f); // -> Walk
            Assert.AreEqual(CrossingState.Walk, sm.State);
            Assert.AreEqual(2, stateChanges);

            sm.OnButtonPressed(); // Ignored in Walk
            Assert.AreEqual(CrossingState.Walk, sm.State);
            Assert.AreEqual(2, stateChanges);

            sm.OnPlayerReachedGoal(); // -> Completed
            sm.OnButtonPressed(); // Ignored in Completed
            Assert.AreEqual(CrossingState.Completed, sm.State);
            Assert.AreEqual(3, stateChanges);
        }

        [Test]
        public void EarlyStep_PausesAndAutoResumesOnReturn()
        {
            var sm = new CrossingStateMachine(30f, 3f, 1.5f);
            int pauseCount = 0;
            int resumeCount = 0;
            sm.Paused += () => pauseCount++;
            sm.Resumed += () => resumeCount++;

            sm.OnButtonPressed();
            Assert.AreEqual(CrossingState.SignalChanging, sm.State);

            sm.Tick(2f);
            sm.OnPlayerEnteredRoad();
            Assert.IsTrue(sm.IsPaused);
            Assert.AreEqual(1, pauseCount);

            // Signal timer should freeze while paused
            sm.Tick(10f);
            Assert.AreEqual(CrossingState.SignalChanging, sm.State);

            sm.OnPlayerReturnedToSidewalk();
            Assert.IsFalse(sm.IsPaused);
            Assert.AreEqual(1, resumeCount);

            // Remaining 2.5s should now advance to Walk
            sm.Tick(2.5f);
            Assert.AreEqual(CrossingState.Walk, sm.State);
        }

        [Test]
        public void Goal_IgnoredBeforeWalk()
        {
            var sm = new CrossingStateMachine(30f, 3f, 1.5f);
            int completedCount = 0;
            sm.Completed += () => completedCount++;

            sm.OnPlayerReachedGoal();
            Assert.AreEqual(CrossingState.WaitingForPress, sm.State);
            Assert.AreEqual(0, completedCount);

            sm.OnButtonPressed();
            sm.OnPlayerReachedGoal();
            Assert.AreEqual(CrossingState.SignalChanging, sm.State);
            Assert.AreEqual(0, completedCount);
        }

        [Test]
        public void FullHappyPath_WithHintAndClear()
        {
            var sm = new CrossingStateMachine(30f, 3f, 1.5f);
            bool hintRequested = false;
            bool hintCleared = false;
            bool completed = false;
            sm.HintRequested += () => hintRequested = true;
            sm.HintCleared += () => hintCleared = true;
            sm.Completed += () => completed = true;

            sm.Tick(30f);
            Assert.IsTrue(hintRequested);
            Assert.IsTrue(sm.IsHintActive);

            sm.OnButtonPressed();
            Assert.IsTrue(hintCleared);
            Assert.IsFalse(sm.IsHintActive);
            Assert.AreEqual(CrossingState.SignalChanging, sm.State);

            sm.Tick(4.5f);
            Assert.AreEqual(CrossingState.Walk, sm.State);

            // Entering road during Walk should NOT pause
            sm.OnPlayerEnteredRoad();
            Assert.IsFalse(sm.IsPaused);

            sm.OnPlayerReachedGoal();
            Assert.AreEqual(CrossingState.Completed, sm.State);
            Assert.IsTrue(completed);
        }

        [Test]
        public void OnCarsStopped_WaitsForCarsPlusDelay_AndTimesOutAtMaxWait()
        {
            // 1. Event-driven path: Walk waits for OnCarsStopped + carStopWaitBeforeWalkSeconds (1.5s)
            var sm = new CrossingStateMachine(30f, 3f, 1.5f, 12f);
            sm.SetWaitForCarsEvent(true);
            sm.OnButtonPressed();
            Assert.AreEqual(CrossingState.SignalChanging, sm.State);

            sm.Tick(6f);
            Assert.AreEqual(CrossingState.SignalChanging, sm.State); // Still waiting for cars

            sm.OnCarsStopped();
            sm.Tick(1.0f);
            Assert.AreEqual(CrossingState.SignalChanging, sm.State); // Waiting 1.5s after cars stopped
            sm.Tick(0.6f);
            Assert.AreEqual(CrossingState.Walk, sm.State);

            // 2. Timeout path: if cars never report stopped, transitions at maxWaitForCarsSeconds (12s)
            sm.Restart();
            sm.OnButtonPressed();
            sm.Tick(11.9f);
            Assert.AreEqual(CrossingState.SignalChanging, sm.State);
            sm.Tick(0.2f);
            Assert.AreEqual(CrossingState.Walk, sm.State);

            // 3. Traffic-disabled path: pure timer (4.5s)
            sm.Restart();
            sm.SetWaitForCarsEvent(false);
            sm.OnButtonPressed();
            sm.Tick(4.5f);
            Assert.AreEqual(CrossingState.Walk, sm.State);
        }

        [Test]
        public void GuideRequested_FiresOnceAtGuideDelay_NotWhilePausedOrAfterPress()
        {
            var sm = new CrossingStateMachine(30f, 3f, 1.5f, 12f, 14f);
            int guideCount = 0;
            int hintCount = 0;
            sm.GuideRequested += () => guideCount++;
            sm.HintRequested += () => hintCount++;

            sm.Tick(13.9f);
            Assert.AreEqual(0, guideCount);

            // Paused -> does not advance guide timer
            sm.OnPlayerEnteredRoad();
            sm.Tick(5f);
            Assert.AreEqual(0, guideCount);

            sm.OnPlayerReturnedToSidewalk();
            sm.Tick(0.2f);
            Assert.AreEqual(1, guideCount);
            Assert.IsTrue(sm.IsGuideActive);
            Assert.AreEqual(0, hintCount);

            // HintRequested still fires at 30s
            sm.Tick(16f);
            Assert.AreEqual(1, guideCount);
            Assert.AreEqual(1, hintCount);
            Assert.IsTrue(sm.IsHintActive);

            // Does not fire after press
            sm.Restart();
            sm.OnButtonPressed();
            sm.Tick(20f);
            Assert.AreEqual(1, guideCount);
        }
    }
}
