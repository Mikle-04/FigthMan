using PutMastera.Combat;
using PutMastera.Data;

namespace PutMastera.Fighters.States
{
    /// <summary>
    /// Попытка захвата (J + K). Пока идёт замах, захват можно прервать ударом — удар бьёт захват.
    /// В последний кадр замаха: соперник рядом и его можно схватить → бросок; иначе промах и долгое восстановление.
    /// </summary>
    public sealed class GrabState : FighterState
    {
        public GrabState(Fighter fighter) : base(fighter) { }

        public override FighterStateId Id => FighterStateId.Grab;

        public override bool AllowsAutoFacing => false;

        public ThrowData Throw { get; private set; }

        public bool IsCounter { get; private set; }

        /// <summary>Захват промахнулся — боец в восстановлении.</summary>
        public bool Whiffed { get; private set; }

        /// <summary>
        /// Начать захват: выбрать бросок по направлению (назад — за спину) или контратаку-бросок
        /// в окне после парирования. false — у стиля нет броска или не хватает выносливости.
        /// </summary>
        public static bool TryBegin(Fighter fighter, MoveDirection direction)
        {
            var style = fighter.Style;
            if (style == null)
                return false;

            var counter = fighter.IsParryCounterOpen && style.counterThrow != null;
            var data = counter ? style.counterThrow
                : direction == MoveDirection.Back && style.backThrow != null ? style.backThrow
                : style.forwardThrow;
            if (data == null || !fighter.Resources.TrySpendStamina(data.staminaCost))
                return false;

            fighter.StateMachine.Get<GrabState>().Setup(data, counter);
            fighter.StateMachine.ChangeState(FighterStateId.Grab);
            return true;
        }

        public void Setup(ThrowData data, bool counter)
        {
            Throw = data;
            IsCounter = counter;
        }

        public override void Enter()
        {
            Whiffed = false;
            Fighter.Motor.VelocityX = 0f;
        }

        public override void Tick()
        {
            Fighter.Motor.VelocityX = 0f;

            if (!Whiffed && FramesInState >= Throw.grabStartupFrames - 1)
            {
                if (ThrowRules.CanGrab(Fighter, Fighter.Opponent, Throw))
                {
                    Fighter.BeginThrow(Fighter.Opponent, Throw, IsCounter);
                    return;
                }

                Whiffed = true;
            }

            if (FramesInState + 1 >= Throw.grabStartupFrames + Throw.whiffRecoveryFrames)
                Machine.ChangeState(FighterStateId.Idle);
        }
    }
}
