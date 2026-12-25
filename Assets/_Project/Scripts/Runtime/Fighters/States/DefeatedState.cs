namespace PutMastera.Fighters.States
{
    /// <summary>Здоровье закончилось: боец лежит и ни на что не реагирует.</summary>
    public sealed class DefeatedState : FighterState
    {
        public DefeatedState(Fighter fighter) : base(fighter) { }

        public override FighterStateId Id => FighterStateId.Defeated;

        public override bool AllowsAutoFacing => false;

        public override void Enter()
        {
            Fighter.Motor.VelocityX = 0f;
        }

        public override void Tick()
        {
            Fighter.Motor.VelocityX = 0f;
        }
    }
}
