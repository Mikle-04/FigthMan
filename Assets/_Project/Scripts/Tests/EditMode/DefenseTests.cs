using NUnit.Framework;
using PutMastera.Combat;
using PutMastera.Fighters;

namespace PutMastera.Tests
{
    public class DefenseTests
    {
        private static DefenseOutcome Resolve(GuardType guard, AttackHeight height, bool inFront = true,
            float stamina = 100f, float cost = 10f) =>
            DefenseResolver.Resolve(guard, height, inFront, stamina, cost);

        [Test]
        public void StandingBlock_StopsHighAndMid_NotLow()
        {
            Assert.AreEqual(DefenseOutcome.Blocked, Resolve(GuardType.StandingBlock, AttackHeight.High));
            Assert.AreEqual(DefenseOutcome.Blocked, Resolve(GuardType.StandingBlock, AttackHeight.Mid));
            Assert.AreEqual(DefenseOutcome.Hit, Resolve(GuardType.StandingBlock, AttackHeight.Low));
        }

        [Test]
        public void CrouchingBlock_StopsMidAndLow()
        {
            Assert.AreEqual(DefenseOutcome.Blocked, Resolve(GuardType.CrouchingBlock, AttackHeight.Low));
            Assert.AreEqual(DefenseOutcome.Blocked, Resolve(GuardType.CrouchingBlock, AttackHeight.Mid));
            Assert.AreEqual(DefenseOutcome.Hit, Resolve(GuardType.CrouchingBlock, AttackHeight.High));
        }

        [Test]
        public void NotEnoughStamina_BreaksGuard()
        {
            Assert.AreEqual(DefenseOutcome.GuardBreak, Resolve(GuardType.StandingBlock, AttackHeight.Mid, stamina: 5f, cost: 10f));
            Assert.AreEqual(DefenseOutcome.Blocked, Resolve(GuardType.StandingBlock, AttackHeight.Mid, stamina: 10f, cost: 10f));
        }

        [Test]
        public void Parry_BeatsCoveredHeight_RegardlessOfStamina()
        {
            Assert.AreEqual(DefenseOutcome.Parried, Resolve(GuardType.StandingParry, AttackHeight.High, stamina: 0f));
            Assert.AreEqual(DefenseOutcome.Parried, Resolve(GuardType.CrouchingParry, AttackHeight.Low, stamina: 0f));
            Assert.AreEqual(DefenseOutcome.Hit, Resolve(GuardType.StandingParry, AttackHeight.Low));
        }

        [Test]
        public void AttackFromBehind_IgnoresGuard()
        {
            Assert.AreEqual(DefenseOutcome.Hit, Resolve(GuardType.StandingBlock, AttackHeight.Mid, inFront: false));
            Assert.AreEqual(DefenseOutcome.Hit, Resolve(GuardType.StandingParry, AttackHeight.Mid, inFront: false));
        }

        [Test]
        public void NoGuard_IsHit()
        {
            Assert.AreEqual(DefenseOutcome.Hit, Resolve(GuardType.None, AttackHeight.Mid));
        }

        [Test]
        public void Stamina_DrainAndRestore_StayInBounds()
        {
            var res = new FighterResources(100f, 50f);
            res.DrainStamina(80f);
            Assert.AreEqual(0f, res.Stamina);
            res.RestoreStamina(70f);
            Assert.AreEqual(50f, res.Stamina);
        }
    }
}
