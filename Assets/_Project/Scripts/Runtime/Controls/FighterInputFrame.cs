namespace PutMastera.Controls
{
    /// <summary>
    /// Снимок ввода за один кадр симуляции. Одинаков для игрока и ИИ.
    /// MoveX — в мировых координатах: -1 влево, +1 вправо.
    /// </summary>
    public readonly struct FighterInputFrame
    {
        public const float MoveDeadZone = 0.25f;

        public static readonly FighterInputFrame Neutral = new FighterInputFrame(0f, FighterButtons.None, FighterButtons.None);

        public readonly float MoveX;
        /// <summary>Кнопки, удерживаемые в этом кадре.</summary>
        public readonly FighterButtons Held;
        /// <summary>Кнопки, нажатые с прошлого кадра симуляции.</summary>
        public readonly FighterButtons Pressed;

        public FighterInputFrame(float moveX, FighterButtons held, FighterButtons pressed)
        {
            MoveX = moveX;
            Held = held;
            Pressed = pressed;
        }

        public bool IsHeld(FighterButtons button) => (Held & button) != 0;

        public bool WasPressed(FighterButtons button) => (Pressed & button) != 0;

        /// <summary>-1, 0 или +1 с учётом мёртвой зоны стика.</summary>
        public int MoveDirection => MoveX > MoveDeadZone ? 1 : MoveX < -MoveDeadZone ? -1 : 0;

        public override string ToString() => $"x={MoveX:0.00} held=[{Held}] pressed=[{Pressed}]";
    }
}
