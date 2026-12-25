namespace PutMastera.Fighters.States
{
    /// <summary>
    /// Прыжок по фиксированной дуге: присадка → полёт → приземление.
    /// Направление (вперёд/назад/вертикально) выбирается в последний кадр присадки и в воздухе не меняется.
    /// </summary>
    public sealed class JumpState : FighterState
    {
        public enum Phase
        {
            PreJump,
            Air,
            Landing,
        }

        private int landingStartFrame;

        public JumpState(Fighter fighter) : base(fighter) { }

        public override FighterStateId Id => FighterStateId.Jump;

        public override bool AllowsAutoFacing => false;

        public Phase CurrentPhase { get; private set; }

        /// <summary>+1 вперёд, -1 назад, 0 вертикально — относительно соперника в момент отрыва.</summary>
        public int RelativeDirection { get; private set; }

        public override void Enter()
        {
            CurrentPhase = Phase.PreJump;
            RelativeDirection = 0;
            Fighter.Motor.VelocityX = 0f;
        }

        public override void Tick()
        {
            var stats = Fighter.Stats;
            var motor = Fighter.Motor;

            switch (CurrentPhase)
            {
                case Phase.PreJump:
                    motor.VelocityX = 0f;
                    if (FramesInState >= stats.preJumpFrames - 1)
                        TakeOff();
                    break;

                case Phase.Air:
                    if (motor.JustLanded)
                    {
                        CurrentPhase = Phase.Landing;
                        landingStartFrame = FramesInState;
                        motor.VelocityX = 0f;
                    }
                    break;

                case Phase.Landing:
                    motor.VelocityX = 0f;
                    if (FramesInState - landingStartFrame >= stats.landingFrames)
                        Machine.ChangeState(FighterStateId.Idle);
                    break;
            }
        }

        public override void Exit()
        {
            Fighter.Motor.VelocityX = 0f;
        }

        private void TakeOff()
        {
            var stats = Fighter.Stats;
            var motor = Fighter.Motor;

            RelativeDirection = Fighter.RelativeMoveDirection;
            var speed = RelativeDirection > 0 ? stats.jumpForwardSpeed
                : RelativeDirection < 0 ? stats.jumpBackwardSpeed
                : 0f;

            motor.VelocityX = RelativeDirection * motor.Facing * speed;
            motor.VelocityY = JumpPhysics.LaunchVelocity(stats.jumpHeight, stats.jumpAirFrames);
            CurrentPhase = Phase.Air;
        }
    }
}
