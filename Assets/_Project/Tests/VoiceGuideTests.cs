using NUnit.Framework;
using RoadCross.Audio;
using RoadCross.Core;

namespace RoadCross.Tests
{
    public sealed class VoiceGuideTests
    {
        [Test]
        public void InterruptingLines_PreemptCurrentAndClearStaleQueue()
        {
            var q = new VoiceQueueLogic();
            Assert.IsTrue(q.Enqueue(VoiceLineId.vo_01_intro, out bool interrupted));
            Assert.IsFalse(interrupted);

            // Non-interrupting line queues behind current
            Assert.IsFalse(q.Enqueue(VoiceLineId.vo_02_find_button, out interrupted));
            Assert.IsFalse(interrupted);
            Assert.AreEqual(VoiceLineId.vo_02_find_button, q.Queued);

            // Early step interrupts current and clears stale queue
            Assert.IsTrue(q.Enqueue(VoiceLineId.vo_06_early_step, out interrupted));
            Assert.IsTrue(interrupted);
            Assert.AreEqual(VoiceLineId.vo_06_early_step, q.Current);
            Assert.AreEqual(VoiceLineId.None, q.Queued);
        }

        [Test]
        public void StaleQueuedLine_IsDroppedWhenStateChanges()
        {
            var q = new VoiceQueueLogic();
            q.Enqueue(VoiceLineId.vo_01_intro, out _);
            q.Enqueue(VoiceLineId.vo_02_find_button, out _);

            // State has already moved to SignalChanging -> vo_02_find_button is stale and dropped
            VoiceLineId next = q.OnCurrentFinished(CrossingState.SignalChanging, false);
            Assert.AreEqual(VoiceLineId.None, next);
        }
    }
}
