using PutMastera.Combat;
using PutMastera.Controls;
using PutMastera.Data;

namespace PutMastera.Fighters.States
{
    /// <summary>Общая логика состояний на земле: из них можно уклониться, ударить, прыгнуть, сделать рывок.</summary>
    public abstract class GroundedState : FighterState
    {
        private static readonly FighterButtons[] AttackButtons = { FighterButtons.Punch, FighterButtons.Kick };

        protected GroundedState(Fighter fighter) : base(fighter) { }

        /// <summary>Запускает действие из буфера ввода. true — состояние сменилось, Tick надо прервать.</summary>
        protected bool TryStartGroundAction(bool allowDash)
        {
            if (!Fighter.Motor.IsGrounded)
                return false;

            var frame = Fighter.SimulationFrame;
            var stats = Fighter.Stats;

            if (Fighter.InputBuffer.TryConsume(FighterButtons.Dodge, frame)
                && Fighter.Resources.TrySpendStamina(stats.dodgeStaminaCost))
            {
                Machine.ChangeState(FighterStateId.Dodge);
                return true;
            }

            if (TryStartAttack(frame))
                return true;

            if (Fighter.InputBuffer.TryConsume(FighterButtons.Up, frame))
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

            return false;
        }

        private bool TryStartAttack(int frame)
        {
            var stance = Fighter.CurrentInput.IsHeld(FighterButtons.Down) ? MoveStance.Crouching : MoveStance.Standing;

            foreach (var button in AttackButtons)
            {
                if (!Fighter.InputBuffer.TryConsume(button, frame))
                    continue;

                var move = MoveSelector.Find(Fighter.Style, button, stance);
                if (move == null || !Fighter.Resources.TrySpendStamina(move.staminaCost))
                    return false;

                Machine.Get<AttackState>().Setup(move);
                Machine.ChangeState(FighterStateId.Attack);
                return true;
            }

            return false;
        }
    }
}
