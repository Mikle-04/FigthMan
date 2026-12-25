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
        private static readonly FighterButtons[] AttackButtons = { FighterButtons.Punch, FighterButtons.Kick };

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

            // J + K вместе — захват. Проверяется раньше ударов, иначе J сработал бы как джеб.
            if (buffer.TryConsumePair(FighterButtons.Punch, FighterButtons.Kick, frame)
                && GrabState.TryBegin(Fighter, MoveSelector.DirectionFromInput(Fighter.RelativeMoveDirection)))
                return true;

            if (TryStartAttack(frame))
                return true;

            if (buffer.TryConsume(FighterButtons.Up, frame))
            {
                Machine.ChangeState(FighterStateId.Jump);
                return true;
            }

            if (allowDash
                && Fighter.DirectionTaps.TryConsumeDoubleTap(Fighter.Motor.Facing, frame, stats.doubleTapWindowFrames)
                && Fighter.Resources.TrySpendStamina(stats.dashStaminaCost))
            {
                Machine.ChangeState(FighterStateId.Dash);
                return true;
            }

            if (allowBlock && Fighter.CurrentInput.IsHeld(FighterButtons.Block))
            {
                Machine.ChangeState(FighterStateId.Block);
                return true;
            }

            return false;
        }

        private bool TryStartAttack(int frame)
        {
            var stance = Fighter.CurrentInput.IsHeld(FighterButtons.Down) ? MoveStance.Crouching : MoveStance.Standing;
            var direction = MoveSelector.DirectionFromInput(Fighter.RelativeMoveDirection);

            foreach (var button in AttackButtons)
            {
                if (!Fighter.InputBuffer.TryConsume(button, frame))
                    continue;

                var move = MoveSelector.Find(Fighter.Style, button, stance, direction);
                if (move == null || !Fighter.Resources.TrySpendStamina(move.staminaCost))
                    return false;

                Machine.Get<AttackState>().Setup(move, counterAttack: Fighter.IsParryCounterOpen);
                Machine.ChangeState(FighterStateId.Attack);
                return true;
            }

            return false;
        }
    }
}
