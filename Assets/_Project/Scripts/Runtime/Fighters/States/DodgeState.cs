using PutMastera.Core;

namespace PutMastera.Fighters.States
{
    /// <summary>
    /// Уклонение (Space): отскок назад, а с зажатым «вперёд» — шаг вперёд.
    /// В окне [dodgeInvulnerableStart, dodgeInvulnerableEnd) боец неуязвим.
    /// </summary>
    public sealed class DodgeState : FighterState
    {
        private int worldDirection;

        public DodgeState(Fighter fighter) : base(fighter) { }

        public override FighterStateId Id => FighterStateId.Dodge;

        public override bool AllowsAutoFacing => false;

        public bool IsForward { get; private set; }

        public override bool IsInvulnerable =>
            FramesInState >= Fighter.Stats.dodgeInvulnerableStart && FramesInState < Fighter.Stats.dodgeInvulnerableEnd;

        public override void Enter()
        {
            IsForward = Fighter.RelativeMoveDirection > 0;
            worldDirection = (IsForward ? 1 : -1) * Fighter.Motor.Facing;
        }

        public override void Tick()
        {
            var stats = Fighter.Stats;
            var moving = FramesInState < stats.dodgeFrames;
            Fighter.Motor.VelocityX = moving
                ? worldDirection * stats.dodgeDistance * FightSimulation.FramesPerSecond / stats.dodgeFrames
                : 0f;

            if (FramesInState + 1 >= stats.dodgeFrames + stats.dodgeRecoveryFrames)
                Machine.ChangeState(FighterStateId.Idle);
        }

        public override void Exit()
        {
            Fighter.Motor.VelocityX = 0f;
        }
    }
}
