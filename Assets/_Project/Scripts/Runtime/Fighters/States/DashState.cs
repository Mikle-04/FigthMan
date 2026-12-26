using PutMastera.Core;

namespace PutMastera.Fighters.States
{
    /// <summary>Подскок (дважды вперёд) или отскок (дважды назад): быстрый шаг на дистанцию рывка, без неуязвимости.</summary>
    public sealed class DashState : FighterState
    {
        private int worldDirection;
        private int relative = 1;

        public DashState(Fighter fighter) : base(fighter) { }

        public override FighterStateId Id => FighterStateId.Dash;

        public override bool AllowsAutoFacing => false;

        /// <summary>+1 — подскок к сопернику, -1 — отскок. Вызывается перед ChangeState(Dash).</summary>
        public void Setup(int relativeDirection) => relative = relativeDirection >= 0 ? 1 : -1;

        /// <summary>Отскок (назад), а не подскок.</summary>
        public bool IsBack => relative < 0;

        public override void Enter()
        {
            worldDirection = Fighter.Motor.Facing * relative;
        }

        public override void Tick()
        {
            var stats = Fighter.Stats;
            var moving = FramesInState < stats.dashFrames;
            Fighter.Motor.VelocityX = moving
                ? worldDirection * stats.dashDistance * FightSimulation.FramesPerSecond / stats.dashFrames
                : 0f;

            if (FramesInState + 1 >= stats.dashFrames + stats.dashRecoveryFrames)
            {
                relative = 1;
                Machine.ChangeState(FighterStateId.Idle);
            }
        }

        public override void Exit()
        {
            Fighter.Motor.VelocityX = 0f;
        }
    }
}
