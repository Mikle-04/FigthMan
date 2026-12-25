namespace PutMastera.Fighters.States
{
    /// <summary>Удар парировали: боец потерял равновесие и открыт для контратаки.</summary>
    public sealed class ParriedState : StunState
    {
        public ParriedState(Fighter fighter) : base(fighter) { }

        public override FighterStateId Id => FighterStateId.Parried;

        public override bool AllowsAutoFacing => false;
    }
}
