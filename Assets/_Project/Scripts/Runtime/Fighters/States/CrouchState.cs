using PutMastera.Controls;

namespace PutMastera.Fighters.States
{
    public sealed class CrouchState : FighterState
    {
        public CrouchState(Fighter fighter) : base(fighter) { }

        public override FighterStateId Id => FighterStateId.Crouch;

        public override void Tick()
        {
            Fighter.Motor.VelocityX = 0f;

            var input = Fighter.CurrentInput;
            if (input.IsHeld(FighterButtons.Down))
                return;

            Machine.ChangeState(input.MoveDirection != 0 ? FighterStateId.Walk : FighterStateId.Idle);
        }
    }
}
