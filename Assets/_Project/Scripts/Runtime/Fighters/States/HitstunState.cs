using PutMastera.Controls;
using PutMastera.Core;
using PutMastera.Data;

namespace PutMastera.Fighters.States
{
    /// <summary>
    /// Оглушение после попадания: боец не может действовать hitstunFrames кадров
    /// и отъезжает назад на hitPushback. Новое попадание перезапускает оглушение.
    /// </summary>
    public sealed class HitstunState : FighterState
    {
        private const int PushbackFrames = 8;

        private int durationFrames;
        private float pushbackVelocity;
        private bool wasLowProfile;

        public HitstunState(Fighter fighter) : base(fighter) { }

        public override FighterStateId Id => FighterStateId.Hitstun;

        public override bool IsLowProfile => wasLowProfile;

        public int RemainingFrames => durationFrames - FramesInState;

        /// <summary>Вызывается перед ChangeState(Hitstun). attackerFacing — куда смотрел атакующий (туда и отлетаем).</summary>
        public void Setup(MoveData move, int attackerFacing, bool lowProfile)
        {
            durationFrames = move.hitstunFrames;
            pushbackVelocity = attackerFacing * move.hitPushback * FightSimulation.FramesPerSecond / PushbackFrames;
            wasLowProfile = lowProfile;
        }

        public override void Tick()
        {
            Fighter.Motor.VelocityX = FramesInState < PushbackFrames ? pushbackVelocity : 0f;

            // В воздухе оглушение тянется до приземления.
            if (FramesInState + 1 < durationFrames || !Fighter.Motor.IsGrounded)
                return;

            var crouch = wasLowProfile && Fighter.CurrentInput.IsHeld(FighterButtons.Down);
            Machine.ChangeState(crouch ? FighterStateId.Crouch : FighterStateId.Idle);
        }

        public override void Exit()
        {
            Fighter.Motor.VelocityX = 0f;
        }
    }
}
