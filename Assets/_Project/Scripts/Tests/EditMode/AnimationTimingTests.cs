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
        public void Smooth_HitsKnots_FirstActiveFrameOnImpact()
        {
            var move = Move(9, 4, 16);
            float T(float f) => AnimationTiming.MoveSmoothNormalizedTime(move, f, 0.15f, 0.2f, 0.43f, 0.56f, 0.8f);
            Assert.AreEqual(0.15f, T(0f), 1e-5f, "начало — trimIn, а не начало клипа");
            Assert.AreEqual(0.43f, T(9f), 1e-5f, "первый активный кадр — impactStart");
            Assert.AreEqual(0.56f, T(13f), 1e-5f, "конец активных — impactEnd");
            Assert.AreEqual(0.8f, T(29f), 1e-5f, "конец возврата — trimOut");
            Assert.AreEqual(0.8f, T(100f), 1e-5f);
        }

        [Test]
        public void Smooth_IsMonotonic_AndSpeedIsContinuous()
        {
            var move = Move(5, 3, 10);
            float T(float f) => AnimationTiming.MoveSmoothNormalizedTime(move, f, 0.18f, 0.192f, 0.24f, 0.31f, 0.6f);
            var previous = T(0f);
            var previousSpeed = (T(0.02f) - T(0f)) / 0.02f;
            var maxJump = 0f;
            for (var f = 0.02f; f <= 18f; f += 0.02f)
            {
                var t = T(f);
                Assert.GreaterOrEqual(t, previous - 1e-6f, $"время клипа не идёт назад (кадр {f})");
                var speed = (t - previous) / 0.02f;
                maxJump = Mathf.Max(maxJump, Mathf.Abs(speed - previousSpeed));
                previous = t;
                previousSpeed = speed;
            }

            // У ломаной на границе «замах → удар» скорость прыгала бы с 0,048 до 0,023 за шаг; у кривой — меняется плавно.
            Assert.Less(maxJump, 0.004f, "скорость времени клипа без скачков на границах фаз");
        }

        [Test]
        public void Smooth_WithoutMarks_CoversWholeClip()
        {
            var move = Move(10, 4, 20);
            float T(float f) => AnimationTiming.MoveSmoothNormalizedTime(move, f, 0f, 0f, 0.3f, 0.5f, 0f);
            Assert.AreEqual(0f, T(0f), 1e-5f);
            Assert.AreEqual(0.3f, T(10f), 1e-5f);
            Assert.AreEqual(0.5f, T(14f), 1e-5f);
            Assert.AreEqual(1f, T(34f), 1e-5f, "trimOut = 0 — до конца клипа");
        }

        [Test]
        public void Reaction_PeaksEarly_ReturnsAtNativePace()
        {
            // Клип 1,05 с, пик на 34 %; оглушение 18 кадров.
            float T(float f) => AnimationTiming.ReactionNormalizedTime(f, 18f, 1.05f, 0.34f);
            Assert.AreEqual(0f, T(0f), 1e-5f);
            Assert.AreEqual(0.34f, T(5.4f), 1e-4f, "пик — на 30 % оглушения");
            var previous = 0f;
            for (var f = 0.1f; f <= 18f; f += 0.1f)
            {
                var t = T(f);
                Assert.GreaterOrEqual(t, previous - 1e-6f, "время клипа не идёт назад");
                previous = t;
            }

            // Возврат: 1,25 родной скорости = 1,25 / (1,05 с * 60) доли клипа за кадр.
            Assert.AreEqual(1.25f / 63f, T(12f) - T(11f), 1e-4f);
            Assert.Less(T(18f), 0.7f, "возврат не сжат в остаток оглушения — клип не доигран, остаток гасит переход");
            // Растягивание (прежнее поведение) к концу оглушения доигрывало весь клип.
            Assert.AreEqual(1f, AnimationTiming.StretchedNormalizedTime(18f, 18f), 1e-5f);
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
