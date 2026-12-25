using PutMastera.Combat;
using PutMastera.Controls;
using PutMastera.Core;
using PutMastera.Data;

namespace PutMastera.Fighters.States
{
    /// <summary>
    /// Выполнение приёма из MoveData: замах → активные кадры (хитбокс опасен) → восстановление.
    /// Попадание проверяет FightSimulation; приём бьёт не больше одного раза.
    /// </summary>
    public sealed class AttackState : FighterState
    {
        public AttackState(Fighter fighter) : base(fighter) { }

        public override FighterStateId Id => FighterStateId.Attack;

        public override bool AllowsAutoFacing => false;

        public override bool IsLowProfile => Move != null && Move.stance == MoveStance.Crouching;

        public MoveData Move { get; private set; }

        public bool HasHit { get; private set; }

        /// <summary>Хитбокс опасен в этом кадре.</summary>
        public bool IsActive => Move != null && !HasHit && Move.IsActive(FramesInState);

        public CombatBox Hitbox => Move.HitboxAt(Fighter.Motor.Position, Fighter.Motor.Facing);

        /// <summary>Вызывается перед ChangeState(Attack).</summary>
        public void Setup(MoveData move)
        {
            Move = move;
        }

        public void RegisterHit()
        {
            HasHit = true;
        }

        public override void Enter()
        {
            HasHit = false;
            Fighter.Motor.VelocityX = 0f;
        }

        public override void Tick()
        {
            var motor = Fighter.Motor;
            var movingFrames = Move.startupFrames + Move.activeFrames;
            motor.VelocityX = FramesInState < movingFrames
                ? motor.Facing * Move.forwardMovement * FightSimulation.FramesPerSecond / movingFrames
                : 0f;

            if (FramesInState + 1 < Move.TotalFrames)
                return;

            var keepCrouching = Move.stance == MoveStance.Crouching && Fighter.CurrentInput.IsHeld(FighterButtons.Down);
            Machine.ChangeState(keepCrouching ? FighterStateId.Crouch : FighterStateId.Idle);
        }

        public override void Exit()
        {
            Fighter.Motor.VelocityX = 0f;
        }
    }
}
