using PutMastera.Combat;
using PutMastera.Controls;

namespace PutMastera.Fighters.States
{
    /// <summary>
    /// Парирование (L). Ловит удар только в окне [parryWindowStart, parryWindowEnd);
    /// после окна — восстановление, боец открыт (промах по таймингу наказуем).
    /// С зажатым «вниз» — низкое парирование (от средних и низких).
    /// </summary>
    public sealed class ParryState : FighterState
    {
        private bool low;

        public ParryState(Fighter fighter) : base(fighter) { }

        public override FighterStateId Id => FighterStateId.Parry;

        public override bool AllowsAutoFacing => false;

        public override bool IsLowProfile => low;

        public bool IsWindowOpen =>
            FramesInState >= Fighter.Stats.parryWindowStart && FramesInState < Fighter.Stats.parryWindowEnd;

        public override GuardType Guard =>
            IsWindowOpen ? (low ? GuardType.CrouchingParry : GuardType.StandingParry) : GuardType.None;

        public override void Enter()
        {
            low = Fighter.CurrentInput.IsHeld(FighterButtons.Down);
            Fighter.Motor.VelocityX = 0f;
        }

        public override void Tick()
        {
            Fighter.Motor.VelocityX = 0f;
            if (FramesInState + 1 < Fighter.Stats.parryTotalFrames)
                return;

            var crouch = low && Fighter.CurrentInput.IsHeld(FighterButtons.Down);
            Machine.ChangeState(crouch ? FighterStateId.Crouch : FighterStateId.Idle);
        }
    }
}
