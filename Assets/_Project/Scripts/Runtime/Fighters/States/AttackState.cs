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

        /// <summary>Номер исполнения приёма (растёт с каждым началом удара) — «один контакт — одно событие».</summary>
        public int InstanceId { get; private set; }

        private int instanceCounter; // номер уникален в пределах бойца
        private CombatBox previousActiveHitbox;
        private bool hasPreviousActiveHitbox;
        private int previousActiveFrame = -1;

        /// <summary>
        /// Хитбокс для проверки контакта: со второго активного кадра — «след» между прошлым и текущим
        /// логическим кадром (быстрый удар не проскакивает цель). Вызывается симуляцией раз в кадр.
        /// </summary>
        public CombatBox ContactHitbox()
        {
            var current = Hitbox;
            var result = hasPreviousActiveHitbox && previousActiveFrame == FramesInState - 1
                ? HitZoneRules.Sweep(previousActiveHitbox, current)
                : current;
            previousActiveHitbox = current;
            previousActiveFrame = FramesInState;
            hasPreviousActiveHitbox = true;
            return result;
        }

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
            InstanceId = ++instanceCounter;
            hasPreviousActiveHitbox = false;
            previousActiveFrame = -1;
            HasHit = false;
            ChainLength++;
            Fighter.Motor.VelocityX = 0f;
            // В серии и в контратаке подготовка пропускается: приём начинается с кадра chainSkipFrames
            // (машина состояний поставила -1 перед Enter; первый Tick увидит skippedFrames).
            skippedFrames = Move != null && (ChainLength > 1 || IsCounterAttack) ? Move.startupFrames - Move.ChainedStartupFrames : 0;
            FramesInState = skippedFrames - 1;
        }

        private int skippedFrames;

        /// <summary>Вторая кнопка захвата успевает прийти за столько кадров после первой — удар превращается в захват.</summary>
        private const int GrabConversionFrames = 2;

        public override void Tick()
        {
            if (TryConvertToGrab())
                return;
            if (TryChain())
                return;

            var motor = Fighter.Motor;
            // Шаг вперёд — за замах и активную фазу; в серии замах короче, а шаг тот же.
            var movingFrames = Move.startupFrames + Move.activeFrames;
            motor.VelocityX = FramesInState < movingFrames
                ? motor.Facing * Move.forwardMovement * FightSimulation.FramesPerSecond / (movingFrames - skippedFrames)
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

            // Вторая половина пары: к удару рукой — нога (K / X / Y), к удару ногой — рука (J / A / B).
            var partner = Move.button == FighterButtons.Punch ? FighterButtonGroups.LegPresses : FighterButtonGroups.HandPresses;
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
            var buffer = Fighter.InputBuffer;
            if (!buffer.TryPeekOldest(FighterButtonGroups.Attacks, frame, out var press, out var handle))
                return false;

            var next = AttackInput.Resolve(Fighter, press, Move);
            if (next == null)
            {
                buffer.Commit(handle); // слот не назначен
                Fighter.ReportUnassigned(press);
                return false;
            }

            // Не продолжает серию — нажатие остаётся в буфере и сработает после приёма (обычная буферизация).
            if (!(IsCounterAttack || Move.CanCancelInto(next)))
                return false;
            if (!Fighter.Resources.TrySpendStamina(next.staminaCost))
                return false;

            buffer.Commit(handle);
            // Тот же объект состояния: Setup меняет приём, ChangeState перезапускает отсчёт кадров.
            var chain = ChainLength;
            var counter = IsCounterAttack;
            Setup(next, counter);
            ChainLength = chain;
            Machine.ChangeState(FighterStateId.Attack);
            return true;
        }
    }
}
