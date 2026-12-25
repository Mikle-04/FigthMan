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
        Attack,     // этап 4
        Hitstun,    // этап 4
        Block,      // этап 6
        Blockstun,  // этап 6
        Parry,      // этап 6
        Grab,       // этап 8
        Thrown,     // этап 8
        Knockdown,  // этап 8
        GetUp,      // этап 8
        Defeated,   // этап 5
    }
}
