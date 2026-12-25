using NUnit.Framework;
using PutMastera.Controls;

namespace PutMastera.Tests
{
    public class DirectionTapDetectorTests
    {
        private static DirectionTapDetector Feed(params int[] directionsPerFrame)
        {
            var detector = new DirectionTapDetector();
            for (var frame = 0; frame < directionsPerFrame.Length; frame++)
                detector.Record(directionsPerFrame[frame], frame);
            return detector;
        }

        [Test]
        public void TapReleaseTap_IsDoubleTap()
        {
            var detector = Feed(1, 1, 0, 0, 1);
            Assert.IsTrue(detector.TryConsumeDoubleTap(1, currentFrame: 4, windowFrames: 14));
        }

        [Test]
        public void HoldingDirection_IsNotDoubleTap()
        {
            var detector = Feed(1, 1, 1, 1, 1);
            Assert.IsFalse(detector.TryConsumeDoubleTap(1, 4, 14));
        }

        [Test]
        public void TapsTooFarApart_AreIgnored()
        {
            var directions = new int[30];
            directions[0] = 1;
            directions[29] = 1;
            var detector = Feed(directions);
            Assert.IsFalse(detector.TryConsumeDoubleTap(1, 29, 14));
        }

        [Test]
        public void DifferentDirections_AreNotDoubleTap()
        {
            var detector = Feed(1, 0, -1, 0, 1);
            Assert.IsFalse(detector.TryConsumeDoubleTap(1, 4, 14));
        }

        [Test]
        public void DoubleTap_IsConsumedOnce()
        {
            var detector = Feed(-1, 0, -1);
            Assert.IsTrue(detector.TryConsumeDoubleTap(-1, 2, 14));
            Assert.IsFalse(detector.TryConsumeDoubleTap(-1, 3, 14));
        }
    }
}
