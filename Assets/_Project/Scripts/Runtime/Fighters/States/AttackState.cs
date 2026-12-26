using PutMastera.Combat;
using PutMastera.Controls;
using PutMastera.Core;
using PutMastera.Data;

namespace PutMastera.Fighters.States
{
    /// <summary>
    /// Выполнение приёма из MoveData: замах → активные кадры (хитбокс опасен) → восстановление.
    /// Попадание проверяет FightSimulation; приём бьёт не больше одного раза.
    /// В окне отмены нажатие удара переводит в следующий приём серии (MoveData.cancelInto),
    /// если этот удар достиг цели. В контратаке после парирования сцепляется любой приём.
    /// </summary>
    public sealed class AttackState : FighterState
    {
        private static readonly FighterButtons[] AttackButtons = { FighterButtons.Punch, FighterButtons.Kick };

        public AttackState(Fighter fighter) : base(fighter) { }

        public override FighterStateId Id => FighterStateId.Attack;

        public override bool AllowsAutoFacing => false;

        public override bool IsLowProfile => Move != null && Move.stance == MoveStance.Crouching;

        public MoveData Move { get; private set; }

        public bool HasHit { get; private set; }

        /// <summary>Приём — часть контратаки после удачного парирования (усиленный, сцепляется с любым).</summary>
        public bool IsCounterAttack { get; private set; }

        /// <summary>Сколько приёмов в текущей серии этого бойца (1 — одиночный удар).</summary>
        public int ChainLength { get; private set; }

        /// <summary>Хитбокс опасен в этом кадре.</summary>
        public bool IsActive => Move != null && !HasHit && Move.IsActive(FramesInState);

        /// <summary>Можно продолжить серию прямо сейчас (для ИИ и подсказок).</summary>
        public bool CanChainNow =>
            Move != null && Move.IsInCancelWindow(FramesInState) && (HasHit || Move.cancelOnWhiff || IsCounterAttack);

        public CombatBox Hitbox => Move.HitboxAt(Fighter.Motor.Position, Fighter.Motor.Facing);

        /// <summary>Вызывается перед ChangeState(Attack). counterAttack — удар начат в окне контратаки.</summary>
        public void Setup(MoveData move, bool counterAttack = false)
        {
            Move = move;
            IsCounterAttack = counterAttack;
            ChainLength = 0;
        }

        public void RegisterHit()
        {
            HasHit = true;
        }

        public override void Enter()
        {
            HasHit = false;
            ChainLength++;
            Fighter.Motor.VelocityX = 0f;
        }

        /// <summary>Вторая кнопка захвата успевает прийти за столько кадров после первой — удар превращается в захват.</summary>
        private const int GrabConversionFrames = 2;

        public override void Tick()
        {
            if (TryConvertToGrab())
                return;
            if (TryChain())
                return;

            var motor = Fighter.Motor;
            var movingFrames = Move.startupFrames + Move.activeFrames;
            motor.VelocityX = FramesInState < movingFrames
                ? motor.Facing * Move.forwardMovement * FightSimulation.FramesPerSecond / movingFrames
                : 0f;

            if (FramesInState + 1 < Move.TotalFrames)
                return;

            var keepCrouching = Move.stance == MoveStance.Crouching && Fighter.CurrentInput.IsHeld(FighterButtons.Down);
            Machine.ChangeState(keepCrouching ? FighterStateId.Crouch : FighterStateId.Idle);
        }

        public override void Exit()
        {
            Fighter.Motor.VelocityX = 0f;
        }

        /// <summary>
        /// J, а через 1–2 кадра K (или наоборот) — это захват, а не удар: начатый удар превращается в захват,
        /// выносливость удара возвращается. Так игроку не нужно нажимать кнопки строго в один кадр.
        /// </summary>
        private bool TryConvertToGrab()
        {
            if (ChainLength != 1 || FramesInState > GrabConversionFrames || Move.stance != MoveStance.Standing)
                return false;

            var style = Fighter.Style;
            if (style == null || style.forwardThrow == null)
                return false;

            var partner = Move.button == FighterButtons.Punch ? FighterButtons.Kick : FighterButtons.Punch;
            if (!Fighter.InputBuffer.TryConsume(partner, Fighter.SimulationFrame, GrabConversionFrames + 1))
                return false;

            var strikeCost = Move.staminaCost;
            if (!GrabState.TryBegin(Fighter, MoveSelector.DirectionFromInput(Fighter.RelativeMoveDirection)))
                return false;

            Fighter.Resources.RestoreStamina(strikeCost);
            return true;
        }

        /// <summary>Отмена в следующий приём серии по нажатию из буфера ввода.</summary>
        private bool TryChain()
        {
            if (!CanChainNow)
                return false;

            var frame = Fighter.SimulationFrame;
            var stance = Fighter.CurrentInput.IsHeld(FighterButtons.Down) ? MoveStance.Crouching : MoveStance.Standing;
            var direction = MoveSelector.DirectionFromInput(Fighter.RelativeMoveDirection);

            foreach (var button in AttackButtons)
            {
                if (!Fighter.InputBuffer.TryConsume(button, frame))
                    continue;

                var next = MoveSelector.FindChainOnly(Move, button, stance, direction) ?? MoveSelector.Find(Fighter.Style, button, stance, direction);
                if (next == null || !(IsCounterAttack || Move.CanCancelInto(next)))
                    return false;
                if (!Fighter.Resources.TrySpendStamina(next.staminaCost))
                    return false;

                // Тот же объект состояния: Setup меняет приём, ChangeState перезапускает отсчёт кадров.
                var chain = ChainLength;
                var counter = IsCounterAttack;
                Setup(next, counter);
                ChainLength = chain;
                Machine.ChangeState(FighterStateId.Attack);
                return true;
            }

            return false;
        }
    }
}
