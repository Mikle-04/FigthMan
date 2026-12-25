namespace PutMastera.Combat
{
    /// <summary>Чем боец защищается в текущем кадре.</summary>
    public enum GuardType
    {
        None,
        StandingBlock,
        CrouchingBlock,
        StandingParry,
        CrouchingParry,
    }

    /// <summary>Чем закончилось попадание хитбокса в хёртбокс.</summary>
    public enum DefenseOutcome
    {
        Hit,
        Blocked,
        GuardBreak,
        Parried,
    }

    /// <summary>
    /// Правила защиты. Стоя защищают от высоких и средних ударов, в приседе — от средних и низких.
    /// Защита работает только против удара спереди. Блок стоит выносливости; не хватает — пробитие.
    /// </summary>
    public static class DefenseResolver
    {
        public static bool Covers(GuardType guard, AttackHeight height)
        {
            switch (guard)
            {
                case GuardType.StandingBlock:
                case GuardType.StandingParry:
                    return height == AttackHeight.High || height == AttackHeight.Mid;
                case GuardType.CrouchingBlock:
                case GuardType.CrouchingParry:
                    return height == AttackHeight.Mid || height == AttackHeight.Low;
                default:
                    return false;
            }
        }

        public static bool IsParry(GuardType guard) =>
            guard == GuardType.StandingParry || guard == GuardType.CrouchingParry;

        public static bool IsBlock(GuardType guard) =>
            guard == GuardType.StandingBlock || guard == GuardType.CrouchingBlock;

        public static DefenseOutcome Resolve(GuardType guard, AttackHeight height, bool attackerInFront,
            float defenderStamina, float blockStaminaCost)
        {
            if (!attackerInFront || !Covers(guard, height))
                return DefenseOutcome.Hit;
            if (IsParry(guard))
                return DefenseOutcome.Parried;
            return defenderStamina >= blockStaminaCost ? DefenseOutcome.Blocked : DefenseOutcome.GuardBreak;
        }
    }
}
