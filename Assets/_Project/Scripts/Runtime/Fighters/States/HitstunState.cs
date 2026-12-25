namespace PutMastera.Fighters.States
{
    /// <summary>Оглушение после пропущенного удара.</summary>
    public sealed class HitstunState : StunState
    {
        public HitstunState(Fighter fighter) : base(fighter) { }

        public override FighterStateId Id => FighterStateId.Hitstun;
    }
}
