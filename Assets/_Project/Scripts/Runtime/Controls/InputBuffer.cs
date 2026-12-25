namespace PutMastera.Controls
{
    /// <summary>
    /// Буфер ввода: помнит последние нажатия с номером кадра.
    /// Состояние, которое ещё не может выполнить приём (например, идёт recovery),
    /// позже спрашивает TryConsume — и нажатие срабатывает, если оно не старше окна.
    /// </summary>
    public sealed class InputBuffer
    {
        public const int DefaultWindowFrames = 8;

        private struct Entry
        {
            public FighterButtons Button;
            public int Frame;
            public bool Consumed;
        }

        private readonly Entry[] entries;
        private int nextIndex;
        private int count;

        public InputBuffer(int capacity = 32)
        {
            entries = new Entry[capacity];
        }

        /// <summary>Записывает каждую нажатую кнопку отдельной записью.</summary>
        public void Record(FighterButtons pressed, int frame)
        {
            if (pressed == FighterButtons.None)
                return;

            for (var bit = 1; bit <= (int)FighterButtons.Dodge; bit <<= 1)
            {
                var button = (FighterButtons)bit;
                if ((pressed & button) == 0)
                    continue;

                entries[nextIndex] = new Entry { Button = button, Frame = frame };
                nextIndex = (nextIndex + 1) % entries.Length;
                if (count < entries.Length)
                    count++;
            }
        }

        /// <summary>
        /// Ищет самое свежее неиспользованное нажатие кнопки не старше windowFrames.
        /// Найденное нажатие помечается использованным, второй раз оно не сработает.
        /// </summary>
        public bool TryConsume(FighterButtons button, int currentFrame, int windowFrames = DefaultWindowFrames)
        {
            for (var i = 0; i < count; i++)
            {
                var index = (nextIndex - 1 - i + entries.Length) % entries.Length;
                ref var entry = ref entries[index];

                if (currentFrame - entry.Frame > windowFrames)
                    return false; // дальше только более старые записи

                if (entry.Button == button && !entry.Consumed)
                {
                    entry.Consumed = true;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Две кнопки «вместе» (J + K = захват): обе нажаты не дальше maxGapFrames друг от друга,
        /// обе не старше окна буфера. Сработавшая пара расходуется целиком.
        /// </summary>
        public bool TryConsumePair(FighterButtons a, FighterButtons b, int currentFrame,
            int windowFrames = DefaultWindowFrames, int maxGapFrames = 3)
        {
            var indexA = FindFresh(a, currentFrame, windowFrames);
            var indexB = FindFresh(b, currentFrame, windowFrames);
            if (indexA < 0 || indexB < 0)
                return false;
            if (System.Math.Abs(entries[indexA].Frame - entries[indexB].Frame) > maxGapFrames)
                return false;

            entries[indexA].Consumed = true;
            entries[indexB].Consumed = true;
            return true;
        }

        private int FindFresh(FighterButtons button, int currentFrame, int windowFrames)
        {
            for (var i = 0; i < count; i++)
            {
                var index = (nextIndex - 1 - i + entries.Length) % entries.Length;
                var entry = entries[index];
                if (currentFrame - entry.Frame > windowFrames)
                    return -1;
                if (entry.Button == button && !entry.Consumed)
                    return index;
            }

            return -1;
        }

        public void Clear()
        {
            nextIndex = 0;
            count = 0;
        }
    }
}
