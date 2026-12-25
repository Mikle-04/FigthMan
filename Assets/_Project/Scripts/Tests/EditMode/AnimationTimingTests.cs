using NUnit.Framework;
using PutMastera.Animation;
using PutMastera.Data;
using UnityEngine;

namespace PutMastera.Tests
{
    public class AnimationTimingTests
    {
        private static MoveData Move(int startup, int active, int recovery)
        {
            var m = ScriptableObject.CreateInstance<MoveData>();
            m.startupFrames = startup;
            m.activeFrames = active;
            m.recoveryFrames = recovery;
            return m;
        }

        [Test]
        public void FirstActiveFrame_LandsOnImpactStart()
        {
            var move = Move(9, 4, 16);
            Assert.AreEqual(0.31f, AnimationTiming.MoveNormalizedTime(move, 9f, 0.31f, 0.45f), 1e-5f);
        }

        [Test]
        public void Phases_MapPiecewise()
        {
            var move = Move(10, 4, 20);
            Assert.AreEqual(0f, AnimationTiming.MoveNormalizedTime(move, 0f, 0.3f, 0.5f), 1e-5f);
            Assert.AreEqual(0.15f, AnimationTiming.MoveNormalizedTime(move, 5f, 0.3f, 0.5f), 1e-5f, "середина замаха");
            Assert.AreEqual(0.4f, AnimationTiming.MoveNormalizedTime(move, 12f, 0.3f, 0.5f), 1e-5f, "середина активных кадров");
            Assert.AreEqual(0.75f, AnimationTiming.MoveNormalizedTime(move, 24f, 0.3f, 0.5f), 1e-5f, "середина восстановления");
            Assert.AreEqual(1f, AnimationTiming.MoveNormalizedTime(move, 40f, 0.3f, 0.5f), 1e-5f);
        }

        [Test]
        public void SlowerMove_StretchesSameClip()
        {
            // Тот же клип на более медленном приёме: попадание всё равно в первый активный кадр.
            var fast = Move(5, 3, 10);
            var slow = Move(12, 3, 10);
            Assert.AreEqual(0.28f, AnimationTiming.MoveNormalizedTime(fast, 5f, 0.28f, 0.44f), 1e-5f);
            Assert.AreEqual(0.28f, AnimationTiming.MoveNormalizedTime(slow, 12f, 0.28f, 0.44f), 1e-5f);
        }

        [Test]
        public void Loop_Wraps_Hold_Clamps()
        {
            Assert.AreEqual(0.5f, AnimationTiming.LoopNormalizedTime(1.5f, 1f), 1e-5f);
            Assert.AreEqual(1f, AnimationTiming.HoldNormalizedTime(5f, 1f), 1e-5f);
            Assert.AreEqual(0.5f, AnimationTiming.StretchedNormalizedTime(10f, 20f), 1e-5f);
        }
    }
}
