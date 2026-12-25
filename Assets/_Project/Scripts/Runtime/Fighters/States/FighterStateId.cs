namespace PutMastera.Fighters.States
{
    /// <summary>Все состояния бойца. Реализованные отмечены, остальные — план по этапам.</summary>
    public enum FighterStateId
    {
        Idle,       // реализовано
        Walk,       // реализовано
        Crouch,     // реализовано
        Jump,       // реализовано
        Dash,       // реализовано
        Dodge,      // реализовано
        Attack,     // реализовано
        Hitstun,    // реализовано
        Block,      // реализовано
        Blockstun,  // реализовано
        Parry,      // реализовано
        Parried,    // реализовано: потерял равновесие после чужого парирования
        GuardBroken,// реализовано: блок пробит
        Grab,       // этап 8
        Thrown,     // этап 8
        Knockdown,  // этап 8
        GetUp,      // этап 8
        Defeated,   // реализовано (упал и лежит)
    }
}
