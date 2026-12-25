using NUnit.Framework;
using PutMastera.Fighters;

namespace PutMastera.Tests
{
    public class FighterResourcesTests
    {
        [Test]
        public void Damage_StopsAtZero_AndDefeats()
        {
            var res = new FighterResources(maxHealth: 50f, maxStamina: 100f);

            Assert.IsFalse(res.ApplyDamage(20f));
            Assert.IsTrue(res.ApplyDamage(100f));
            Assert.AreEqual(0f, res.Health);
            Assert.IsTrue(res.IsDefeated);
        }

        [Test]
        public void SpendStamina_FailsWhenNotEnough_AndKeepsValue()
        {
            var res = new FighterResources(100f, maxStamina: 10f);

            Assert.IsFalse(res.TrySpendStamina(15f));
            Assert.AreEqual(10f, res.Stamina);
        }

        [Test]
        public void StaminaRegen_WaitsForDelay()
        {
            var res = new FighterResources(100f, 100f);
            res.TrySpendStamina(50f);

            for (var i = 0; i < 3; i++)
                res.TickStaminaRegen(amountPerFrame: 1f, delayFrames: 3);
            Assert.AreEqual(50f, res.Stamina, "во время паузы не восстанавливается");

            res.TickStaminaRegen(1f, 3);
            Assert.AreEqual(51f, res.Stamina);
        }

        [Test]
        public void StaminaRegen_DoesNotExceedMax()
        {
            var res = new FighterResources(100f, 10f);
            res.TrySpendStamina(1f);

            for (var i = 0; i < 100; i++)
                res.TickStaminaRegen(5f, 0);
            Assert.AreEqual(10f, res.Stamina);
        }
    }
}
