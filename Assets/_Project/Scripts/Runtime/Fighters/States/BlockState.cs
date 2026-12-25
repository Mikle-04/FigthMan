using PutMastera.Combat;
using PutMastera.Controls;

namespace PutMastera.Fighters.States
{
    /// <summary>
    /// Блок, пока зажат Shift. Стоя — от высоких и средних ударов, с зажатым «вниз» — от средних и низких.
    /// Из блока можно сразу ударить, уклониться, парировать или прыгнуть.
    /// </summary>
    public sealed class BlockState : GroundedState
    {
        public BlockState(Fighter fighter) : base(fighter) { }

        public override FighterStateId Id => FighterStateId.Block;

        public override bool IsLowProfile => Fighter.CurrentInput.IsHeld(FighterButtons.Down);

        public override GuardType Guard => IsLowProfile ? GuardType.CrouchingBlock : GuardType.StandingBlock;

        public override void Tick()
        {
            Fighter.Motor.VelocityX = 0f;

            if (TryStartGroundAction(allowDash: false, allowBlock: false))
                return;

            var input = Fighter.CurrentInput;
            if (input.IsHeld(FighterButtons.Block))
                return;

            Machine.ChangeState(input.IsHeld(FighterButtons.Down) ? FighterStateId.Crouch : FighterStateId.Idle);
        }
    }
}
