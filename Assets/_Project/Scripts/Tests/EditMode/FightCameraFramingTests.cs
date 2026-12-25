using NUnit.Framework;
using PutMastera.Cameras;

namespace PutMastera.Tests
{
    public class FightCameraFramingTests
    {
        private const float Fov = 40f;
        private const float Aspect = 16f / 9f;

        [Test]
        public void FarApart_CameraBacksOff()
        {
            var near = FightCameraFraming.RequiredDistance(2f, 1.8f, Fov, Aspect, 1f, 100f);
            var far = FightCameraFraming.RequiredDistance(8f, 1.8f, Fov, Aspect, 1f, 100f);
            Assert.Greater(far, near);
        }

        [Test]
        public void Distance_IsClamped()
        {
            Assert.AreEqual(6f, FightCameraFraming.RequiredDistance(0f, 0.1f, Fov, Aspect, 6f, 11f));
            Assert.AreEqual(11f, FightCameraFraming.RequiredDistance(50f, 1f, Fov, Aspect, 6f, 11f));
        }

        [Test]
        public void BothFighters_FitInFrame()
        {
            const float separation = 6f, padding = 1.8f;
            var distance = FightCameraFraming.RequiredDistance(separation, padding, Fov, Aspect, 1f, 100f);
            var visibleHalf = distance * FightCameraFraming.HalfHorizontalFovTan(Fov, Aspect);
            Assert.AreEqual(separation / 2f + padding, visibleHalf, 1e-3f);
        }

        [Test]
        public void CenterNearWall_IsClampedInsideArena()
        {
            const float distance = 8f, arena = 9f, margin = 1f;
            var x = FightCameraFraming.ClampCenterX(9f, distance, Fov, Aspect, arena, margin);
            var visibleHalf = distance * FightCameraFraming.HalfHorizontalFovTan(Fov, Aspect);
            Assert.AreEqual(arena + margin, x + visibleHalf, 1e-3f, "правый край кадра = край арены + запас");
        }

        [Test]
        public void ArenaNarrowerThanFrame_CenterIsZero()
        {
            Assert.AreEqual(0f, FightCameraFraming.ClampCenterX(3f, 30f, Fov, Aspect, 5f, 0f));
        }
    }
}
