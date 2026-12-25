using NUnit.Framework;
using PutMastera.Combat;
using PutMastera.Controls;
using PutMastera.Data;
using UnityEngine;

namespace PutMastera.Tests
{
    public class ThrowTests
    {
        [Test]
        public void PairPressedTogether_IsGrab()
        {
            var buffer = new InputBuffer();
            buffer.Record(FighterButtons.Punch | FighterButtons.Kick, frame: 10);
            Assert.IsTrue(buffer.TryConsumePair(FighterButtons.Punch, FighterButtons.Kick, 10));
            Assert.IsFalse(buffer.TryConsume(FighterButtons.Punch, 10), "пара израсходована целиком");
        }

        [Test]
        public void PairWithSmallGap_IsGrab_LargeGap_IsNot()
        {
            var near = new InputBuffer();
            near.Record(FighterButtons.Punch, 10);
            near.Record(FighterButtons.Kick, 12);
            Assert.IsTrue(near.TryConsumePair(FighterButtons.Punch, FighterButtons.Kick, 12));

            var far = new InputBuffer();
            far.Record(FighterButtons.Punch, 10);
            far.Record(FighterButtons.Kick, 16);
            Assert.IsFalse(far.TryConsumePair(FighterButtons.Punch, FighterButtons.Kick, 16));
            Assert.IsTrue(far.TryConsume(FighterButtons.Kick, 16), "неудачная пара ничего не расходует");
        }

        [Test]
        public void CannotGrab_StunnedAirborneInvulnerableOrDown()
        {
            Assert.IsTrue(ThrowRules.IsThrowable(grounded: true, invulnerable: false, defeated: false, stateAllows: true));
            Assert.IsFalse(ThrowRules.IsThrowable(false, false, false, true), "в воздухе");
            Assert.IsFalse(ThrowRules.IsThrowable(true, true, false, true), "неуязвим (уклонение, подъём)");
            Assert.IsFalse(ThrowRules.IsThrowable(true, false, true, true), "побеждён");
            Assert.IsFalse(ThrowRules.IsThrowable(true, false, false, false), "оглушён / лежит / уже брошен");
        }

        [Test]
        public void Range_AndProgress()
        {
            var data = ScriptableObject.CreateInstance<ThrowData>();
            data.range = 0.95f;
            data.throwFrames = 36;
            Assert.IsTrue(ThrowRules.InRange(0.9f, data));
            Assert.IsFalse(ThrowRules.InRange(1.0f, data));
            Assert.AreEqual(0f, data.Progress(0));
            Assert.AreEqual(1f, data.Progress(35), 1e-5f);
            Assert.AreEqual(0.5f, data.Progress(17), 0.02f);
        }

        [Test]
        public void BackThrowCurve_EndsBehindAttacker()
        {
            var data = ScriptableObject.CreateInstance<ThrowData>();
            data.throwsBehind = true;
            data.defenderForward = new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.5f, 0.1f), new Keyframe(1f, -1.2f));
            Assert.Greater(data.defenderForward.Evaluate(0f), 0f, "схвачен перед собой");
            Assert.Less(data.defenderForward.Evaluate(1f), 0f, "приземлился за спиной");
        }

        [Test]
        public void CrouchBackKick_IsSweep_PlainCrouchKick_IsLowKick()
        {
            var low = ScriptableObject.CreateInstance<MoveData>();
            low.button = FighterButtons.Kick; low.stance = MoveStance.Crouching;
            var sweep = ScriptableObject.CreateInstance<MoveData>();
            sweep.button = FighterButtons.Kick; sweep.stance = MoveStance.Crouching; sweep.direction = MoveDirection.Back; sweep.knocksDown = true;
            var style = ScriptableObject.CreateInstance<MartialArtStyle>();
            style.moves = new[] { low, sweep };

            Assert.AreSame(sweep, MoveSelector.Find(style, FighterButtons.Kick, MoveStance.Crouching, MoveDirection.Back));
            Assert.AreSame(low, MoveSelector.Find(style, FighterButtons.Kick, MoveStance.Crouching, MoveDirection.Neutral));
        }
    }
}
