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

    /// <summary>Чем бьёт приём (этап 10В): по этой кости меряется визуальный контакт, по стороне — реакция.</summary>
    public enum StrikingLimb
    {
        None = 0,
        LeftHand = 1,
        RightHand = 2,
        LeftElbow = 3,
        RightElbow = 4,
        LeftKnee = 5,
        RightKnee = 6,
        LeftFoot = 7,
        RightFoot = 8,
        /// <summary>Оружие (посох): рабочий конец.</summary>
        Weapon = 9,
    }

    /// <summary>Зона тела, в которую пришёлся контакт (этап 10В).</summary>
    public enum HitZone
    {
        Head = 0,
        Body = 1,
        Legs = 2,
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
