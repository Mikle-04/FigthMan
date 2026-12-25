using NUnit.Framework;
using PutMastera.Fighters;

namespace PutMastera.Tests
{
    public class PushboxTests
    {
        [Test]
        public void Overlap_IsSplitInHalf()
        {
            var (a, b) = Pushbox.Resolve(0f, 0.5f, 0.35f, 0.35f, 1);
            Assert.AreEqual(-0.1f, a, 1e-5f);
            Assert.AreEqual(0.1f, b, 1e-5f);
        }

        [Test]
        public void NoOverlap_NoPush()
        {
            var (a, b) = Pushbox.Resolve(0f, 1f, 0.35f, 0.35f, 1);
            Assert.AreEqual(0f, a);
            Assert.AreEqual(0f, b);
        }

        [Test]
        public void SamePoint_UsesFallbackSide()
        {
            var (a, b) = Pushbox.Resolve(2f, 2f, 0.35f, 0.35f, -1);
            Assert.Greater(a, 0f, "B слева — A уходит вправо");
            Assert.Less(b, 0f);
        }

        [Test]
        public void TooFarApart_PulledTogether()
        {
            var (a, b) = Pushbox.LimitSeparation(-6f, 6f, 10f);
            Assert.AreEqual(1f, a, 1e-5f);
            Assert.AreEqual(-1f, b, 1e-5f);
        }
    }
}
