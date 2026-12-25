using PutMastera.Controls;

namespace PutMastera.Fighters.States
{
    public sealed class IdleState : GroundedState
    {
        public IdleState(Fighter fighter) : base(fighter) { }

        public override FighterStateId Id => FighterStateId.Idle;

        public override void Tick()
        {
            Fighter.Motor.VelocityX = 0f;

            if (TryStartGroundAction(allowDash: true))
                return;

            var input = Fighter.CurrentInput;
            if (input.IsHeld(FighterButtons.Down))
                Machine.ChangeState(FighterStateId.Crouch);
            else if (input.MoveDirection != 0)
                Machine.ChangeState(FighterStateId.Walk);
        }
    }
}
