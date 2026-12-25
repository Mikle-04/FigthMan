using NUnit.Framework;
using PutMastera.Core;
using PutMastera.Fighters;

namespace PutMastera.Tests
{
    public class JumpPhysicsTests
    {
        /// <summary>Та же интеграция, что в FighterMotor.</summary>
        private static (float apex, int airFrames) Simulate(float height, int frames)
        {
            const float dt = 1f / FightSimulation.FramesPerSecond;
            var g = JumpPhysics.Gravity(height, frames);
            var vy = JumpPhysics.LaunchVelocity(height, frames);
            float y = 0f, apex = 0f;
            var air = 0;
            do
            {
                y += vy * dt - 0.5f * g * dt * dt;
                vy -= g * dt;
                apex = y > apex ? y : apex;
                air++;
            } while (y > 0f && air < 1000);
            return (apex, air);
        }

        [Test]
        public void Arc_ReachesRequestedHeight()
        {
            var (apex, _) = Simulate(1.3f, 42);
            Assert.AreEqual(1.3f, apex, 0.05f);
        }

        [Test]
        public void Arc_LastsRequestedFrames()
        {
            var (_, air) = Simulate(1.3f, 42);
            Assert.That(air, Is.InRange(41, 43));
        }
    }
}
