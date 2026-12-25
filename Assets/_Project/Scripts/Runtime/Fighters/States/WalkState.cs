using PutMastera.Controls;

namespace PutMastera.Fighters.States
{
    /// <summary>Шаг вперёд/назад. Вперёд — к сопернику, быстрее; назад — медленнее.</summary>
    public sealed class WalkState : GroundedState
    {
        public WalkState(Fighter fighter) : base(fighter) { }

        public override FighterStateId Id => FighterStateId.Walk;

        /// <summary>+1 — идёт вперёд, -1 — пятится. Для будущего выбора анимации.</summary>
        public int RelativeDirection { get; private set; }

        public override void Tick()
        {
            if (TryStartGroundAction(allowDash: true))
                return;

            var input = Fighter.CurrentInput;
            if (input.IsHeld(FighterButtons.Down))
            {
                Machine.ChangeState(FighterStateId.Crouch);
                return;
            }

            var direction = input.MoveDirection;
            if (direction == 0)
            {
                Machine.ChangeState(FighterStateId.Idle);
                return;
            }

            RelativeDirection = Fighter.RelativeMoveDirection;
            var speed = RelativeDirection > 0 ? Fighter.Stats.walkForwardSpeed : Fighter.Stats.walkBackwardSpeed;
            Fighter.Motor.VelocityX = direction * speed;
        }

        public override void Exit()
        {
            Fighter.Motor.VelocityX = 0f;
        }
    }
}
