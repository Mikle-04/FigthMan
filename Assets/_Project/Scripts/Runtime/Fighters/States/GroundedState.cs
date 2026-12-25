using PutMastera.Controls;

namespace PutMastera.Fighters.States
{
    /// <summary>Общая логика состояний на земле: из них можно уклониться, прыгнуть, сделать рывок.</summary>
    public abstract class GroundedState : FighterState
    {
        protected GroundedState(Fighter fighter) : base(fighter) { }

        /// <summary>Запускает действие из буфера ввода. true — состояние сменилось, Tick надо прервать.</summary>
        protected bool TryStartGroundAction(bool allowDash)
        {
            var frame = Fighter.SimulationFrame;
            var stats = Fighter.Stats;

            if (Fighter.InputBuffer.TryConsume(FighterButtons.Dodge, frame)
                && Fighter.Resources.TrySpendStamina(stats.dodgeStaminaCost))
            {
                Machine.ChangeState(FighterStateId.Dodge);
                return true;
            }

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
    }
}
