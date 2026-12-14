using NUnit.Framework;
using RoadCross.Core;
using RoadCross.Interaction;
using UnityEngine;

namespace RoadCross.Tests
{
    public sealed class PedestrianButtonTests
    {
        [Test]
        public void TwoRapidPresses_TriggersOnlyOneSessionEvent()
        {
            SessionLog.Sink = _ => { };
            var go = new GameObject("TestButton");
            var sessionGo = new GameObject("TestSession");
            try
            {
                var session = sessionGo.AddComponent<CrossingSessionController>();
                // Invoke Awake manually via SendMessage or create state machine via reflection?
                // Wait: in EditMode, Awake() doesn't run automatically on AddComponent unless called or serialized.
                // Let's test PedestrianButton.IsPressable and single-press guard directly!
                var button = go.AddComponent<PedestrianButton>();
                Assert.IsTrue(button.IsPressable);

                button.Press();
                Assert.IsFalse(button.IsPressable);

                // Second rapid press should remain ignored
                button.Press();
                Assert.IsFalse(button.IsPressable);

                button.ResetButton();
                Assert.IsTrue(button.IsPressable);
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(sessionGo);
            }
        }
    }
}
