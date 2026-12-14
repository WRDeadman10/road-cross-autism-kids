using NUnit.Framework;
using RoadCross.Core;
using UnityEngine;

namespace RoadCross.Tests
{
    public sealed class CrossingZoneTriggerTests
    {
        [Test]
        public void RoadZoneExit_ResumesOnlyWhenSteppingBackTowardStartSide()
        {
            SessionLog.Sink = _ => { };
            var sm = new CrossingStateMachine(30f, 3f, 1.5f);

            // Simulate entering road before Walk -> Paused
            sm.OnPlayerEnteredRoad();
            Assert.IsTrue(sm.IsPaused);

            // Simulate RoadZone bounds: Z 0.8 -> 3.2 (min.z = 0.8)
            float roadMinZ = 0.8f;

            // Stepping further into road (Z = 1.5) should NOT resume
            float playerZForward = 1.5f;
            if (playerZForward <= roadMinZ + 0.05f) sm.OnPlayerReturnedToSidewalk();
            Assert.IsTrue(sm.IsPaused);

            // Stepping back onto start sidewalk (Z = 0.7) SHOULD resume
            float playerZBack = 0.7f;
            if (playerZBack <= roadMinZ + 0.05f) sm.OnPlayerReturnedToSidewalk();
            Assert.IsFalse(sm.IsPaused);
        }
    }
}
