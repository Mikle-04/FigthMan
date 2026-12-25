using NUnit.Framework;
using PutMastera.Controls;

namespace PutMastera.Tests
{
    public class InputBufferTests
    {
        [Test]
        public void PressInsideWindow_IsConsumed()
        {
            var buffer = new InputBuffer();
            buffer.Record(FighterButtons.Punch, frame: 10);

            Assert.IsTrue(buffer.TryConsume(FighterButtons.Punch, currentFrame: 15, windowFrames: 8));
        }

        [Test]
        public void PressOlderThanWindow_IsIgnored()
        {
            var buffer = new InputBuffer();
            buffer.Record(FighterButtons.Punch, frame: 10);

            Assert.IsFalse(buffer.TryConsume(FighterButtons.Punch, currentFrame: 19, windowFrames: 8));
        }

        [Test]
        public void Press_IsConsumedOnlyOnce()
        {
            var buffer = new InputBuffer();
            buffer.Record(FighterButtons.Kick, frame: 1);

            Assert.IsTrue(buffer.TryConsume(FighterButtons.Kick, 2));
            Assert.IsFalse(buffer.TryConsume(FighterButtons.Kick, 3));
        }

        [Test]
        public void SimultaneousPresses_AreRecordedSeparately()
        {
            var buffer = new InputBuffer();
            buffer.Record(FighterButtons.Punch | FighterButtons.Kick, frame: 5);

            Assert.IsTrue(buffer.TryConsume(FighterButtons.Kick, 6));
            Assert.IsTrue(buffer.TryConsume(FighterButtons.Punch, 6));
            Assert.IsFalse(buffer.TryConsume(FighterButtons.Parry, 6));
        }

        [Test]
        public void Clear_RemovesEverything()
        {
            var buffer = new InputBuffer();
            buffer.Record(FighterButtons.Dodge, frame: 1);
            buffer.Clear();

            Assert.IsFalse(buffer.TryConsume(FighterButtons.Dodge, 1));
        }
    }
}
