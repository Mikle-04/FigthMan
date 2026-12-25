using NUnit.Framework;
using PutMastera.Combat;
using PutMastera.Controls;
using PutMastera.Data;
using UnityEngine;

namespace PutMastera.Tests
{
    public class CombatTests
    {
        private const float HurtHalfWidth = 0.3f;
        private const float Standing = 1.8f;
        private const float Crouching = 1.15f;

        private static MoveData Move(Vector2 offset, Vector2 size, FighterButtons button = FighterButtons.Punch,
            MoveStance stance = MoveStance.Standing)
        {
            var move = ScriptableObject.CreateInstance<MoveData>();
            move.hitboxOffset = offset;
            move.hitboxSize = size;
            move.button = button;
            move.stance = stance;
            return move;
        }

        private static MoveData Jab() => Move(new Vector2(0.75f, 1.45f), new Vector2(0.4f, 0.25f));
        private static MoveData LowKick() => Move(new Vector2(0.95f, 0.2f), new Vector2(0.7f, 0.25f), FighterButtons.Kick, MoveStance.Crouching);

        [Test]
        public void Jab_HitsStandingOpponentInRange()
        {
            var hitbox = Jab().HitboxAt(Vector3.zero, facing: 1);
            var defender = CombatBox.FromBottom(1.0f, 0f, HurtHalfWidth, Standing);
            Assert.IsTrue(hitbox.Overlaps(defender));
        }

        [Test]
        public void Jab_WhiffsOutOfRange()
        {
            var hitbox = Jab().HitboxAt(Vector3.zero, 1);
            var defender = CombatBox.FromBottom(1.4f, 0f, HurtHalfWidth, Standing);
            Assert.IsFalse(hitbox.Overlaps(defender));
        }

        [Test]
        public void Jab_PassesOverCrouchingOpponent()
        {
            var hitbox = Jab().HitboxAt(Vector3.zero, 1);
            var defender = CombatBox.FromBottom(1.0f, 0f, HurtHalfWidth, Crouching);
            Assert.IsFalse(hitbox.Overlaps(defender), "высокий удар проходит над присевшим");
        }

        [Test]
        public void LowKick_HitsStandingOpponent()
        {
            var hitbox = LowKick().HitboxAt(Vector3.zero, 1);
            var defender = CombatBox.FromBottom(1.2f, 0f, HurtHalfWidth, Standing);
            Assert.IsTrue(hitbox.Overlaps(defender));
        }

        [Test]
        public void Hitbox_MirrorsWithFacing()
        {
            var right = Jab().HitboxAt(new Vector3(2f, 0f, 0f), 1);
            var left = Jab().HitboxAt(new Vector3(2f, 0f, 0f), -1);
            Assert.AreEqual(2.75f, right.Center.x, 1e-5f);
            Assert.AreEqual(1.25f, left.Center.x, 1e-5f);
        }

        [Test]
        public void Trade_HeavierWins_EqualTrades()
        {
            Assert.AreEqual((true, false), HitResolution.ResolveTrade(true, AttackWeight.Medium, true, AttackWeight.Light));
            Assert.AreEqual((false, true), HitResolution.ResolveTrade(true, AttackWeight.Light, true, AttackWeight.Heavy));
            Assert.AreEqual((true, true), HitResolution.ResolveTrade(true, AttackWeight.Light, true, AttackWeight.Light));
            Assert.AreEqual((false, true), HitResolution.ResolveTrade(false, AttackWeight.Heavy, true, AttackWeight.Light));
        }

        [Test]
        public void MoveSelector_PicksByButtonAndStance()
        {
            var jab = Jab();
            var low = LowKick();
            var style = ScriptableObject.CreateInstance<MartialArtStyle>();
            style.moves = new[] { jab, low };

            Assert.AreSame(jab, MoveSelector.Find(style, FighterButtons.Punch, MoveStance.Standing));
            Assert.AreSame(low, MoveSelector.Find(style, FighterButtons.Kick, MoveStance.Crouching));
            Assert.IsNull(MoveSelector.Find(style, FighterButtons.Kick, MoveStance.Standing));
            Assert.IsNull(MoveSelector.Find(null, FighterButtons.Punch, MoveStance.Standing));
        }

        [Test]
        public void MoveSelector_DirectionPicksOtherLimb_FallsBackToNeutral()
        {
            var jab = Jab();
            var cross = Jab();
            cross.direction = MoveDirection.Forward;
            var low = LowKick();
            var style = ScriptableObject.CreateInstance<MartialArtStyle>();
            style.moves = new[] { jab, cross, low };

            Assert.AreSame(cross, MoveSelector.Find(style, FighterButtons.Punch, MoveStance.Standing, MoveDirection.Forward));
            Assert.AreSame(jab, MoveSelector.Find(style, FighterButtons.Punch, MoveStance.Standing, MoveDirection.Neutral));
            Assert.AreSame(jab, MoveSelector.Find(style, FighterButtons.Punch, MoveStance.Standing, MoveDirection.Back), "назад + J — приёма нет, обычный джеб");
            Assert.AreSame(low, MoveSelector.Find(style, FighterButtons.Kick, MoveStance.Crouching, MoveDirection.Forward));
        }

        [Test]
        public void DirectionFromInput_IsRelativeToOpponent()
        {
            Assert.AreEqual(MoveDirection.Forward, MoveSelector.DirectionFromInput(1));
            Assert.AreEqual(MoveDirection.Back, MoveSelector.DirectionFromInput(-1));
            Assert.AreEqual(MoveDirection.Neutral, MoveSelector.DirectionFromInput(0));
        }

        [Test]
        public void MoveFrames_Phases()
        {
            var move = Jab();
            move.startupFrames = 5; move.activeFrames = 3; move.recoveryFrames = 10;
            Assert.IsTrue(move.IsStartup(4));
            Assert.IsTrue(move.IsActive(5));
            Assert.IsTrue(move.IsActive(7));
            Assert.IsTrue(move.IsRecovery(8));
            Assert.AreEqual(18, move.TotalFrames);
        }
    }
}
