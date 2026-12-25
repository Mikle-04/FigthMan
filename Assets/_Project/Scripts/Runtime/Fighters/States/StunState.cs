using PutMastera.Controls;
using PutMastera.Core;

namespace PutMastera.Fighters.States
{
    /// <summary>
    /// Общая основа оглушений: боец не может действовать durationFrames кадров
    /// и отъезжает на pushbackDistance за первые кадры. Повторное оглушение перезапускает отсчёт.
    /// В воздухе оглушение тянется до приземления.
    /// </summary>
    public abstract class StunState : FighterState
    {
        private const int PushbackFrames = 8;

        private int durationFrames;
        private float pushbackVelocity;
        private bool lowProfile;

        protected StunState(Fighter fighter) : base(fighter) { }

        public override bool IsLowProfile => lowProfile;

        public override bool IsThrowable => false;

        public int RemainingFrames => durationFrames - FramesInState;

        /// <summary>Вызывается перед ChangeState. direction — куда отлетает боец (±1).</summary>
        public void Setup(int frames, float pushbackDistance, int direction, bool isLowProfile)
        {
            durationFrames = frames;
            pushbackVelocity = direction * pushbackDistance * FightSimulation.FramesPerSecond / PushbackFrames;
            lowProfile = isLowProfile;
        }

        public override void Tick()
        {
            Fighter.Motor.VelocityX = FramesInState < PushbackFrames ? pushbackVelocity : 0f;

            if (FramesInState + 1 < durationFrames || !Fighter.Motor.IsGrounded)
                return;

            Machine.ChangeState(NextState());
        }

        public override void Exit()
        {
            Fighter.Motor.VelocityX = 0f;
        }

        /// <summary>Куда выйти по окончании оглушения.</summary>
        protected virtual FighterStateId NextState()
        {
            var crouch = lowProfile && Fighter.CurrentInput.IsHeld(FighterButtons.Down);
            return crouch ? FighterStateId.Crouch : FighterStateId.Idle;
        }
    }
}
