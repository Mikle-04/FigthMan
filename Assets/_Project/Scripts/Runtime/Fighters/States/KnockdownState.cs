using PutMastera.Core;

namespace PutMastera.Fighters.States
{
    /// <summary>
    /// Лежит после броска или подсечки. Лежачего не бьют и не хватают (неуязвим), потом — подъём.
    /// Если отпущен в воздухе — сначала падает (гравитация мотора), лежание считается с земли.
    /// </summary>
    public sealed class KnockdownState : FighterState
    {
        private const int SlideFrames = 10;

        private int durationFrames;
        private float slideVelocity;
        private int landedAt = -1;

        public KnockdownState(Fighter fighter) : base(fighter) { }

        public override FighterStateId Id => FighterStateId.Knockdown;

        public override bool AllowsAutoFacing => false;

        public override bool IsInvulnerable => true;

        public override bool IsThrowable => false;

        /// <summary>Сбит подсечкой из стойки (а не брошен) — для выбора анимации падения.</summary>
        public bool FromSweep { get; private set; }

        /// <summary>Вызывается перед ChangeState. slideDistance — на сколько проскользит после падения, direction ±1.</summary>
        public void Setup(int frames, float slideDistance, int direction, bool fromSweep)
        {
            FromSweep = fromSweep;
            durationFrames = frames;
            slideVelocity = direction * slideDistance * FightSimulation.FramesPerSecond / SlideFrames;
        }

        public override void Enter()
        {
            landedAt = -1;
        }

        public override void Tick()
        {
            var motor = Fighter.Motor;
            if (!motor.IsGrounded)
            {
                motor.VelocityX = slideVelocity;
                return;
            }

            if (landedAt < 0)
                landedAt = FramesInState;
            var lying = FramesInState - landedAt;
            motor.VelocityX = lying < SlideFrames ? slideVelocity : 0f;

            if (lying + 1 >= durationFrames)
                Machine.ChangeState(FighterStateId.GetUp);
        }

        public override void Exit()
        {
            Fighter.Motor.VelocityX = 0f;
        }
    }
}
