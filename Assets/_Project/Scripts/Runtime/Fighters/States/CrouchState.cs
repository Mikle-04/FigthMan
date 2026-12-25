using PutMastera.Controls;

namespace PutMastera.Fighters.States
{
    public sealed class CrouchState : GroundedState
    {
        public CrouchState(Fighter fighter) : base(fighter) { }

        public override FighterStateId Id => FighterStateId.Crouch;

        public override bool IsLowProfile => true;

        public override void Tick()
        {
            Fighter.Motor.VelocityX = 0f;

            if (TryStartGroundAction(allowDash: false))
                return;

            var input = Fighter.CurrentInput;
            if (input.IsHeld(FighterButtons.Down))
                return;

            Machine.ChangeState(input.MoveDirection != 0 ? FighterStateId.Walk : FighterStateId.Idle);
        }
    }
}
