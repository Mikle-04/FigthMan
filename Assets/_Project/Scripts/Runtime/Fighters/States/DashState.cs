using PutMastera.Core;

namespace PutMastera.Fighters.States
{
    /// <summary>Рывок вперёд (двойное нажатие): быстрое сокращение дистанции, без неуязвимости.</summary>
    public sealed class DashState : FighterState
    {
        private int worldDirection;

        public DashState(Fighter fighter) : base(fighter) { }

        public override FighterStateId Id => FighterStateId.Dash;

        public override bool AllowsAutoFacing => false;

        public override void Enter()
        {
            worldDirection = Fighter.Motor.Facing;
        }

        public override void Tick()
        {
            var stats = Fighter.Stats;
            var moving = FramesInState < stats.dashFrames;
            Fighter.Motor.VelocityX = moving
                ? worldDirection * stats.dashDistance * FightSimulation.FramesPerSecond / stats.dashFrames
                : 0f;

            if (FramesInState + 1 >= stats.dashFrames + stats.dashRecoveryFrames)
                Machine.ChangeState(FighterStateId.Idle);
        }

        public override void Exit()
        {
            Fighter.Motor.VelocityX = 0f;
        }
    }
}
