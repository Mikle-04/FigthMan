using PutMastera.Combat;
using PutMastera.Controls;
using PutMastera.Data;

namespace PutMastera.Fighters.States
{
    /// <summary>
    /// Общая логика состояний на земле: уклониться, парировать, ударить, прыгнуть, сделать рывок, встать в блок.
    /// Нажатия (из буфера ввода) важнее удержания блока: из блока можно сразу ударить.
    /// </summary>
    public abstract class GroundedState : FighterState
    {
        protected GroundedState(Fighter fighter) : base(fighter) { }

        /// <summary>Запускает действие из буфера ввода. true — состояние сменилось, Tick надо прервать.</summary>
        protected bool TryStartGroundAction(bool allowDash, bool allowBlock = true)
        {
            if (!Fighter.Motor.IsGrounded)
                return false;

            var frame = Fighter.SimulationFrame;
            var stats = Fighter.Stats;
            var buffer = Fighter.InputBuffer;

            if (buffer.TryConsume(FighterButtons.Dodge, frame) && Fighter.Resources.TrySpendStamina(stats.dodgeStaminaCost))
            {
                Machine.ChangeState(FighterStateId.Dodge);
                return true;
            }

            if (buffer.TryConsume(FighterButtons.Parry, frame) && Fighter.Resources.TrySpendStamina(stats.parryStaminaCost))
            {
                Machine.ChangeState(FighterStateId.Parry);
                return true;
            }

            // RB + LB (оба удержаны, второе нажатие в окне аккорда) — клинч, не удар и не бросок.
            if (TryClinchChord(frame))
                return true;

            // J + K вместе (геймпад: рука + нога) — захват. Проверяется раньше ударов, иначе J сработал бы как джеб.
            if (buffer.TryConsumePair(FighterButtonGroups.HandPresses, FighterButtonGroups.LegPresses, frame)
                && GrabState.TryBegin(Fighter, MoveSelector.DirectionFromInput(Fighter.RelativeMoveDirection)))
                return true;

            if (TryStartAttack(frame))
                return true;

            if (buffer.TryConsume(FighterButtons.Up, frame))
            {
                Machine.ChangeState(FighterStateId.Jump);
                return true;
            }

            // Дважды вперёд — подскок (рывок), дважды назад — отскок. Без неуязвимости.
            if (allowDash)
            {
                foreach (var relative in new[] { 1, -1 })
                {
                    if (Fighter.DirectionTaps.TryConsumeDoubleTap(Fighter.Motor.Facing * relative, frame, stats.doubleTapWindowFrames)
                        && Fighter.Resources.TrySpendStamina(stats.dashStaminaCost))
                    {
                        Machine.Get<DashState>().Setup(relative);
                        Machine.ChangeState(FighterStateId.Dash);
                        return true;
                    }
                }
            }

            if (allowBlock && Fighter.CurrentInput.IsHeld(FighterButtons.Block))
            {
                Machine.ChangeState(FighterStateId.Block);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Самое раннее нажатие удара (J/K или A/B/X/Y) → приём по обстановке нажатия. Не назначенный слот
        /// расходуется без действия; нехватка выносливости нажатие не тратит (оно подождёт в окне буфера).
        /// </summary>
        private bool TryStartAttack(int frame)
        {
            var buffer = Fighter.InputBuffer;
            if (!buffer.TryPeekOldest(FighterButtonGroups.Attacks, frame, out var press, out var handle))
                return false;

            var move = AttackInput.Resolve(Fighter, press, null);
            if (move == null)
            {
                buffer.Commit(handle);
                Fighter.ReportUnassigned(press);
                return false;
            }

            if (!Fighter.Resources.TrySpendStamina(move.staminaCost))
                return false;

            buffer.Commit(handle);
            Machine.Get<AttackState>().Setup(move, counterAttack: Fighter.IsParryCounterOpen);
            Machine.ChangeState(FighterStateId.Attack);
            return true;
        }

        /// <summary>
        /// Аккорд RB + LB: срабатывает один раз — на второе нажатие в окне аккорда при обеих удержанных кнопках
        /// (удержание не повторяет). Нажатия A/B/X/Y того же момента расходуются: аккорд не даёт ещё и удар.
        /// Дальше — попытка клинча (ClinchEnterState): замах, затем клинч или читаемый промах, без телепорта.
        /// </summary>
        private bool TryClinchChord(int frame)
        {
            var input = Fighter.CurrentInput;
            if (!input.IsHeld(FighterButtons.ModRB) || !input.IsHeld(FighterButtons.ModLB))
                return false;

            var profile = Fighter.Style != null ? Fighter.Style.gamepadBindings : null;
            var window = profile != null ? profile.chordWindowFrames : 4;
            var buffer = Fighter.InputBuffer;
            if (!buffer.TryConsumePair(FighterButtons.ModRB, FighterButtons.ModLB, frame, InputBuffer.DefaultWindowFrames, window))
                return false;

            buffer.ConsumeAll(FighterButtonGroups.Slots, frame, window);
            Fighter.RequestClinch();
            return true; // аккорд израсходован в любом случае: удар не выйдет
        }
    }
}
