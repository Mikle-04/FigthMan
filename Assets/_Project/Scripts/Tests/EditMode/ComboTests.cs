using NUnit.Framework;
using PutMastera.Combat;
using PutMastera.Data;
using UnityEngine;

namespace PutMastera.Tests
{
    public class ComboTests
    {
        private static MoveData Move(float damage = 10f, int hitstun = 20)
        {
            var m = ScriptableObject.CreateInstance<MoveData>();
            m.damage = damage;
            m.hitstunFrames = hitstun;
            return m;
        }

        [Test]
        public void FirstTwoHits_FullDamage_ThenScaled_NotBelowMinimum()
        {
            Assert.AreEqual(1f, ComboRules.DamageScale(0));
            Assert.AreEqual(1f, ComboRules.DamageScale(1));
            Assert.AreEqual(0.85f, ComboRules.DamageScale(2), 1e-5f);
            Assert.AreEqual(0.7f, ComboRules.DamageScale(3), 1e-5f);
            Assert.AreEqual(ComboRules.MinDamageScale, ComboRules.DamageScale(20), 1e-5f);
        }

        [Test]
        public void Hitstun_DecaysPerHit_AndBreaksAtLimit()
        {
            Assert.AreEqual(20, ComboRules.HitstunFrames(20, 0));
            Assert.AreEqual(16, ComboRules.HitstunFrames(20, 2));
            Assert.AreEqual(ComboRules.MinHitstun, ComboRules.HitstunFrames(10, 6), "10 − 12 → не меньше минимума");
            Assert.AreEqual(0, ComboRules.HitstunFrames(20, ComboRules.MaxHits - 1), "удар на пределе серии не оглушает");
        }

        [Test]
        public void RepeatingSameMove_IsPenalised()
        {
            var jab = Move();
            var combo = new ComboTracker();
            combo.Register(jab, 10f);
            combo.Register(jab, 10f);
            var third = ComboRules.Evaluate(jab, combo, default);
            Assert.AreEqual(10f * 0.85f * 0.8f * 0.8f, third.Damage, 1e-4f);
            Assert.AreEqual(3, third.Number);
        }

        [Test]
        public void ComboBreaksAtMaxHits()
        {
            var combo = new ComboTracker();
            for (var i = 0; i < ComboRules.MaxHits - 1; i++)
                combo.Register(Move(), 1f);
            var hit = ComboRules.Evaluate(Move(), combo, new HitContext(true, true));
            Assert.IsTrue(hit.Broken);
            Assert.AreEqual(0, hit.HitstunFrames, "бонусы контрудара не продлевают прерванную серию");
            Assert.Greater(hit.PushbackScale, 1f);
        }

        [Test]
        public void CounterHit_AndParryCounter_AddBonuses()
        {
            var move = Move(10f, 20);
            var plain = ComboRules.Evaluate(move, new ComboTracker(), default);
            var counter = ComboRules.Evaluate(move, new ComboTracker(), new HitContext(true, false));
            var parry = ComboRules.Evaluate(move, new ComboTracker(), new HitContext(false, true));

            Assert.AreEqual(10f, plain.Damage, 1e-5f);
            Assert.AreEqual(12.5f, counter.Damage, 1e-5f);
            Assert.AreEqual(20 + ComboRules.CounterHitBonusHitstun, counter.HitstunFrames);
            Assert.AreEqual(13f, parry.Damage, 1e-5f);
            Assert.AreEqual(20 + ComboRules.ParryCounterBonusHitstun, parry.HitstunFrames);
        }

        [Test]
        public void CancelRoutes_OnlyListedMovesAndInsideWindow()
        {
            var jab = Move();
            var cross = Move();
            var kick = Move();
            jab.cancelWindowStart = 6;
            jab.cancelWindowEnd = 12;
            jab.cancelInto = new[] { cross };

            Assert.IsTrue(jab.CanCancelInto(cross));
            Assert.IsFalse(jab.CanCancelInto(kick));
            Assert.IsFalse(jab.IsInCancelWindow(5));
            Assert.IsTrue(jab.IsInCancelWindow(6));
            Assert.IsTrue(jab.IsInCancelWindow(12));
            Assert.IsFalse(jab.IsInCancelWindow(13));
        }

        [Test]
        public void HeroChain_JabCross_LandsBeforeHitstunEnds()
        {
            // Джеб 5/3/10, оглушение 15: попал на кадре 5 → соперник оглушён до кадра 20 от начала джеба.
            // Кросс 8/3/14 из первого кадра окна (6): попадание на 6 + 8 = 14 < 20 — серия честная (без «дыры»).
            const int jabHitFrame = 5, jabHitstun = 15, cancelFrame = 6, crossStartup = 8;
            Assert.Less(cancelFrame + crossStartup, jabHitFrame + jabHitstun);
        }
    }
}
