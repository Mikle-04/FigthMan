namespace PutMastera.Fighters.States
{
    /// <summary>Подъём после падения. Первые getUpInvulnerableFrames кадров — неуязвим (встающего не добить).</summary>
    public sealed class GetUpState : FighterState
    {
        public GetUpState(Fighter fighter) : base(fighter) { }

        public override FighterStateId Id => FighterStateId.GetUp;

        public override bool IsInvulnerable => FramesInState < Fighter.Stats.getUpInvulnerableFrames;

        public override bool IsThrowable => false;

        public override void Tick()
        {
            Fighter.Motor.VelocityX = 0f;
            if (FramesInState + 1 >= Fighter.Stats.getUpFrames)
                Machine.ChangeState(FighterStateId.Idle);
        }
    }
}
