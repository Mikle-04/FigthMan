using PutMastera.Controls;

namespace PutMastera.Fighters.States
{
    /// <summary>
    /// Боец в парном контексте (клинч, партер; этап 10Г). Позицию и навыки ведёт PairSession; обычные удары
    /// не запускаются — кнопки A/B/X/Y (клавиатура: J / K / L / Space) выбирают контекстный навык.
    /// Обычные удары по нему не проходят (он в контакте). Вход и выход меняют контекст ввода.
    /// </summary>
    public sealed class PairedState : FighterState
    {
        /// <summary>Нажатия, которые в паре значат кнопки навыков.</summary>
        public const FighterButtons ContextPresses = FighterButtonGroups.Slots | FighterButtons.Punch | FighterButtons.Kick |
                                                      FighterButtons.Parry | FighterButtons.Dodge;

        public PairedState(Fighter fighter) : base(fighter) { }

        public override FighterStateId Id => FighterStateId.Paired;

        public override bool AllowsAutoFacing => false;

        public override bool IsInvulnerable => true;

        public override bool IsThrowable => false;

        public PairSession Session => Fighter.Session;

        public override void Enter()
        {
            Fighter.InputBuffer.BeginContext(); // нажатия обычного боя не превращаются в навыки
            Fighter.Motor.Kinematic = true;
            Fighter.Motor.VelocityX = 0f;
        }

        public override void Exit()
        {
            Fighter.InputBuffer.BeginContext(); // и наоборот: нажатия навыков не просачиваются в обычный бой
            Fighter.Motor.Kinematic = false;
        }

        public override void Tick()
        {
            var session = Session;
            if (session == null || session.Ended)
            {
                Machine.ChangeState(FighterStateId.Idle);
                return;
            }

            var buffer = Fighter.InputBuffer;
            if (!buffer.TryPeekOldest(ContextPresses, Fighter.SimulationFrame, out var press, out var handle))
                return;

            buffer.Commit(handle);
            var slot = ToSlot(press.Button);
            if (!session.TryChoose(Fighter, slot, out var reason))
                Fighter.ReportContextRefused(slot, reason);
        }

        /// <summary>Клавиатура в паре: J — A, K — B, L — X, Space — Y.</summary>
        public static FighterButtons ToSlot(FighterButtons button)
        {
            switch (button)
            {
                case FighterButtons.Punch: return FighterButtons.SlotA;
                case FighterButtons.Kick: return FighterButtons.SlotB;
                case FighterButtons.Parry: return FighterButtons.SlotX;
                case FighterButtons.Dodge: return FighterButtons.SlotY;
                default: return button;
            }
        }
    }
}
