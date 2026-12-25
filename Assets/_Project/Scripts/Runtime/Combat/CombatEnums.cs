namespace PutMastera.Combat
{
    /// <summary>Уровень атаки: определяет, каким блоком её можно остановить.</summary>
    public enum AttackHeight
    {
        /// <summary>Высокая — проходит над присевшим.</summary>
        High,
        /// <summary>Средняя — блокируется стоя.</summary>
        Mid,
        /// <summary>Низкая (подсечки, лоу-кики) — блокируется только в приседе.</summary>
        Low,
    }

    /// <summary>Из какой стойки выполняется приём.</summary>
    public enum MoveStance
    {
        Standing,
        Crouching,
        /// <summary>В прыжке — воздушные атаки, этап 13.</summary>
        Airborne,
    }

    /// <summary>
    /// Направление вместе с кнопкой удара (относительно соперника). Выбирает, какой рукой/ногой бить:
    /// J — передняя рука, вперёд + J — задняя рука и т.д. Нет приёма для направления — берётся Neutral.
    /// </summary>
    public enum MoveDirection
    {
        Neutral,
        Forward,
        Back,
    }

    /// <summary>Вес атаки. При одновременном попадании побеждает более тяжёлая.</summary>
    public enum AttackWeight
    {
        Light = 0,
        Medium = 1,
        Heavy = 2,
        Special = 3,
    }
}
