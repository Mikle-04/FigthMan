namespace PutMastera.Fighters.States
{
    /// <summary>Блок пробит (кончилась выносливость): боец беззащитен.</summary>
    public sealed class GuardBrokenState : StunState
    {
        public GuardBrokenState(Fighter fighter) : base(fighter) { }

        public override FighterStateId Id => FighterStateId.GuardBroken;
    }
}
