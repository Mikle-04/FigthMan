namespace PutMastera.Fighters.States
{
    /// <summary>
    /// Бойца бросают: позицию задаёт бросающий (ThrowingState), сам он ничего не делает.
    /// Неуязвим и не может быть схвачен повторно.
    /// </summary>
    public sealed class ThrownState : FighterState
    {
        private const int SafetyFrames = 300;

        public ThrownState(Fighter fighter) : base(fighter) { }

        public override FighterStateId Id => FighterStateId.Thrown;

        public override bool AllowsAutoFacing => false;

        public override bool IsInvulnerable => true;

        public override bool IsThrowable => false;

        public Fighter Thrower { get; private set; }

        public void Setup(Fighter thrower)
        {
            Thrower = thrower;
        }

        public override void Enter()
        {
            Fighter.InputBuffer.BeginContext(); // нажатия до/во время броска не «просачиваются» дальше
            Fighter.Motor.Kinematic = true;
        }

        public override void Exit()
        {
            Fighter.InputBuffer.BeginContext(); // нажатия до/во время броска не «просачиваются» дальше
            Fighter.Motor.Kinematic = false;
        }

        public override void Tick()
        {
            // Страховка: бросающий почему-то бросил бросок — не застревать навсегда.
            if (FramesInState > SafetyFrames || !(Thrower.StateMachine.Current is ThrowingState throwing) || throwing.Target != Fighter)
                Machine.ChangeState(FighterStateId.Knockdown);
        }
    }
}
