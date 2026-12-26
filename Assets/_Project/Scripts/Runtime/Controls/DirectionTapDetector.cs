namespace PutMastera.Controls
{
    /// <summary>
    /// Ловит двойное нажатие направления (рывок). «Нажатие» — момент, когда направление стало
    /// -1 или +1 из другого значения. Направления мировые: -1 влево, +1 вправо.
    /// </summary>
    public sealed class DirectionTapDetector
    {
        private const int NoFrame = int.MinValue / 2;

        private int lastDirection;
        private int tapDirection;
        private int tapFrame = NoFrame;
        private int previousTapDirection;
        private int previousTapFrame = NoFrame;

        /// <summary>Стороны поменялись: недоигранный двойной тап больше не значит «вперёд/назад».</summary>
        public void Reset()
        {
            tapDirection = 0;
            previousTapDirection = 0;
            tapFrame = NoFrame;
            previousTapFrame = NoFrame;
        }

        public void Record(int direction, int frame)
        {
            if (direction != 0 && direction != lastDirection)
            {
                previousTapDirection = tapDirection;
                previousTapFrame = tapFrame;
                tapDirection = direction;
                tapFrame = frame;
            }

            lastDirection = direction;
        }

        /// <summary>
        /// Было ли двойное нажатие direction: два нажатия не дальше windowFrames друг от друга,
        /// второе — не старше окна буфера ввода. Сработавшее двойное нажатие сбрасывается.
        /// </summary>
        public bool TryConsumeDoubleTap(int direction, int currentFrame, int windowFrames)
        {
            if (direction == 0 || tapDirection != direction || previousTapDirection != direction)
                return false;
            if (tapFrame - previousTapFrame > windowFrames)
                return false;
            if (currentFrame - tapFrame > InputBuffer.DefaultWindowFrames)
                return false;

            tapDirection = 0;
            previousTapDirection = 0;
            return true;
        }
    }
}
