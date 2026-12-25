namespace PutMastera.AI
{
    /// <summary>
    /// Задержка реакции: ИИ видит соперника таким, каким он был delayFrames кадров назад.
    /// Так ИИ физически не успевает ответить на быстрые удары — как человек.
    /// </summary>
    public sealed class PerceptionBuffer
    {
        private readonly FighterSnapshot[] history;
        private int nextIndex;
        private int count;

        public PerceptionBuffer(int capacity = 64)
        {
            history = new FighterSnapshot[capacity];
        }

        public int Count => count;

        public void Push(FighterSnapshot snapshot)
        {
            history[nextIndex] = snapshot;
            nextIndex = (nextIndex + 1) % history.Length;
            if (count < history.Length)
                count++;
        }

        /// <summary>Снимок delayFrames кадров назад (0 — самый свежий). Если истории мало — самый старый.</summary>
        public FighterSnapshot GetDelayed(int delayFrames)
        {
            if (count == 0)
                return default;

            var back = delayFrames < 0 ? 0 : delayFrames >= count ? count - 1 : delayFrames;
            var index = (nextIndex - 1 - back + history.Length * 2) % history.Length;
            return history[index];
        }

        public void Clear()
        {
            nextIndex = 0;
            count = 0;
        }
    }
}
