namespace PutMastera.Controls
{
    /// <summary>
    /// Нажатие из буфера: кнопка, кадр и обстановка в момент нажатия (не в момент применения):
    /// удерживались ли «вниз» и модификаторы RB/LB, куда было направление относительно соперника,
    /// в каком контексте ввода (свободный бой, захват…) оно сделано.
    /// </summary>
    public readonly struct BufferedPress
    {
        public readonly FighterButtons Button;
        public readonly int Frame;
        /// <summary>Удержанные в момент нажатия: Down, ModRB, ModLB.</summary>
        public readonly FighterButtons Held;
        /// <summary>-1 назад, 0, +1 к сопернику — в момент нажатия.</summary>
        public readonly int RelativeDirection;
        public readonly int Context;

        public BufferedPress(FighterButtons button, int frame, FighterButtons held, int relativeDirection, int context)
        {
            Button = button;
            Frame = frame;
            Held = held;
            RelativeDirection = relativeDirection;
            Context = context;
        }

        public bool Crouching => (Held & FighterButtons.Down) != 0;

        public FighterButtons Modifiers => Held & FighterButtonGroups.Modifiers;
    }

    /// <summary>
    /// Буфер ввода: помнит последние нажатия с номером кадра и обстановкой нажатия.
    /// Состояние, которое ещё не может выполнить приём (например, идёт recovery),
    /// позже спрашивает его — и нажатие срабатывает, если оно не старше окна.
    /// Peek + Commit: сначала проверить, можно ли выполнить, и только потом израсходовать нажатие
    /// (отказ не тратит ни нажатие, ни выносливость). Нажатия из другого контекста ввода не видны.
    /// </summary>
    public sealed class InputBuffer
    {
        public const int DefaultWindowFrames = 8;

        /// <summary>Какие удержания запоминаются вместе с нажатием.</summary>
        private const FighterButtons ContextHeld = FighterButtons.Down | FighterButtonGroups.Modifiers;

        private struct Entry
        {
            public BufferedPress Press;
            public bool Consumed;
        }

        private readonly Entry[] entries;
        private int nextIndex;
        private int count;

        public InputBuffer(int capacity = 32)
        {
            entries = new Entry[capacity];
        }

        /// <summary>Текущий контекст ввода; нажатия старого контекста больше не срабатывают.</summary>
        public int Context { get; private set; }

        /// <summary>Сменить контекст (захват начался / закончился и т. п.): всё, что было в буфере, устаревает.</summary>
        public void BeginContext() => Context++;

        public void Record(FighterButtons pressed, int frame) => Record(pressed, FighterButtons.None, 0, frame);

        /// <summary>Записывает каждую нажатую кнопку отдельной записью — все биты, в порядке возрастания.</summary>
        public void Record(FighterButtons pressed, FighterButtons held, int relativeDirection, int frame)
        {
            if (pressed == FighterButtons.None)
                return;

            var bits = (uint)pressed;
            for (var bit = 0; bit < 32; bit++)
            {
                var mask = 1u << bit;
                if ((bits & mask) == 0)
                    continue;

                entries[nextIndex] = new Entry
                {
                    Press = new BufferedPress((FighterButtons)mask, frame, held & ContextHeld, relativeDirection, Context),
                };
                nextIndex = (nextIndex + 1) % entries.Length;
                if (count < entries.Length)
                    count++;
            }
        }

        /// <summary>Стороны поменялись (перепрыгнули, бросок): «вперёд/назад» старых нажатий больше не верны — становятся нейтралью.</summary>
        public void ClearDirections()
        {
            for (var i = 0; i < count; i++)
            {
                ref var entry = ref entries[i];
                var p = entry.Press;
                entry.Press = new BufferedPress(p.Button, p.Frame, p.Held, 0, p.Context);
            }
        }

        /// <summary>
        /// Ищет самое свежее неиспользованное нажатие кнопки не старше windowFrames.
        /// Найденное нажатие помечается использованным, второй раз оно не сработает.
        /// </summary>
        public bool TryConsume(FighterButtons button, int currentFrame, int windowFrames = DefaultWindowFrames)
        {
            var index = FindFresh(button, currentFrame, windowFrames);
            if (index < 0)
                return false;
            entries[index].Consumed = true;
            return true;
        }

        /// <summary>Самое раннее неиспользованное нажатие из маски (очередь — в исходном порядке), не тратя его.</summary>
        public bool TryPeekOldest(FighterButtons mask, int currentFrame, out BufferedPress press, out int handle,
            int windowFrames = DefaultWindowFrames)
        {
            press = default;
            handle = -1;
            for (var i = 0; i < count; i++)
            {
                var index = (nextIndex - 1 - i + entries.Length) % entries.Length;
                var entry = entries[index];
                if (currentFrame - entry.Press.Frame > windowFrames)
                    break; // дальше только более старые записи
                if ((entry.Press.Button & mask) != 0 && !entry.Consumed && entry.Press.Context == Context)
                {
                    press = entry.Press;
                    handle = index; // продолжаем: ищем ещё более раннее
                }
            }

            return handle >= 0;
        }

        /// <summary>Израсходовать нажатие, найденное TryPeekOldest.</summary>
        public void Commit(int handle)
        {
            if (handle >= 0 && handle < entries.Length)
                entries[handle].Consumed = true;
        }

        /// <summary>
        /// Две кнопки «вместе» (J + K = захват): обе нажаты не дальше maxGapFrames друг от друга,
        /// обе не старше окна буфера. Сработавшая пара расходуется целиком.
        /// a и b — маски: подходит любая кнопка из маски (рука A/B/J + нога X/Y/K).
        /// </summary>
        public bool TryConsumePair(FighterButtons a, FighterButtons b, int currentFrame,
            int windowFrames = DefaultWindowFrames, int maxGapFrames = 3)
        {
            var indexA = FindFresh(a, currentFrame, windowFrames);
            var indexB = FindFresh(b, currentFrame, windowFrames);
            if (indexA < 0 || indexB < 0 || indexA == indexB)
                return false;
            if (System.Math.Abs(entries[indexA].Press.Frame - entries[indexB].Press.Frame) > maxGapFrames)
                return false;

            entries[indexA].Consumed = true;
            entries[indexB].Consumed = true;
            return true;
        }

        /// <summary>Израсходовать все неиспользованные нажатия из маски не старше окна (аккорд не должен дать ещё и удар).</summary>
        public void ConsumeAll(FighterButtons mask, int currentFrame, int windowFrames = DefaultWindowFrames)
        {
            for (var i = 0; i < count; i++)
            {
                var index = (nextIndex - 1 - i + entries.Length) % entries.Length;
                ref var entry = ref entries[index];
                if (currentFrame - entry.Press.Frame > windowFrames)
                    return;
                if ((entry.Press.Button & mask) != 0)
                    entry.Consumed = true;
            }
        }

        private int FindFresh(FighterButtons mask, int currentFrame, int windowFrames)
        {
            for (var i = 0; i < count; i++)
            {
                var index = (nextIndex - 1 - i + entries.Length) % entries.Length;
                var entry = entries[index];
                if (currentFrame - entry.Press.Frame > windowFrames)
                    return -1;
                if ((entry.Press.Button & mask) != 0 && !entry.Consumed && entry.Press.Context == Context)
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
