using System;
using PutMastera.Combat;
using PutMastera.Controls;
using PutMastera.Data;
using PutMastera.Fighters.States;
using UnityEngine;

namespace PutMastera.Fighters
{
    /// <summary>
    /// Боец: связывает источник ввода, состояния, мотор и ресурсы.
    /// Своего FixedUpdate нет — тик идёт из FightSimulation, чтобы порядок обработки бойцов был всегда одинаковым.
    /// </summary>
    [RequireComponent(typeof(FighterMotor))]
    public sealed class Fighter : MonoBehaviour
    {
        [SerializeField] private FighterStats stats;
        [Tooltip("Боевой стиль: набор приёмов. Пусто — боец не атакует.")]
        [SerializeField] private MartialArtStyle style;
        [SerializeField] private Fighter opponent;

        private IFighterInputSource inputSource;

        /// <summary>Кто сейчас управляет бойцом.</summary>
        public IFighterInputSource InputSource => inputSource;

        public FighterStats Stats => stats;
        public MartialArtStyle Style => style;
        public Fighter Opponent => opponent;
        public FighterMotor Motor { get; private set; }
        public FighterResources Resources { get; private set; }
        public FighterStateMachine StateMachine { get; private set; }
        public InputBuffer InputBuffer { get; } = new InputBuffer();
        public DirectionTapDetector DirectionTaps { get; } = new DirectionTapDetector();

        /// <summary>Серия ударов, которую боец сейчас получает (для защиты от бесконечных комбо и счётчика).</summary>
        public ComboTracker Combo { get; } = new ComboTracker();

        /// <summary>Сколько ещё кадров открыто окно контратаки после удачного парирования.</summary>
        public int ParryCounterFramesLeft { get; internal set; }

        public bool IsParryCounterOpen => ParryCounterFramesLeft > 0;

        /// <summary>Неуязвим ли боец в текущем кадре (решает состояние).</summary>
        public bool IsInvulnerable => StateMachine.Current.IsInvulnerable;

        public bool IsDefeated => Resources.IsDefeated;

        public float PushboxHalfWidth => stats.pushboxHalfWidth;

        /// <summary>Зона, по которой можно попасть. В низкой стойке ниже.</summary>
        public CombatBox Hurtbox
        {
            get
            {
                var height = StateMachine.Current.IsLowProfile ? stats.crouchingHeight : stats.standingHeight;
                var p = Motor.Position;
                return CombatBox.FromBottom(p.x, p.y, stats.hurtboxHalfWidth, height);
            }
        }

        /// <summary>Зоны тела (голова / корпус / ноги) — по стойке: стоя, в приседе; в прыжке — на высоте бойца.</summary>
        public HurtZones HurtZones
        {
            get
            {
                var low = StateMachine.Current.IsLowProfile;
                var p = Motor.Position;
                return low
                    ? new HurtZones(p.x, p.y, stats.hurtboxHalfWidth, stats.crouchingHeight, stats.crouchBodyZoneFrom, stats.crouchHeadZoneFrom)
                    : new HurtZones(p.x, p.y, stats.hurtboxHalfWidth, stats.standingHeight, stats.bodyZoneFrom, stats.headZoneFrom);
            }
        }

        /// <summary>Ввод текущего кадра симуляции.</summary>
        public FighterInputFrame CurrentInput { get; private set; }

        /// <summary>Номер текущего кадра симуляции (для буфера ввода и frame data).</summary>
        public int SimulationFrame { get; private set; }

        /// <summary>Ввод «к сопернику»: +1 вперёд, -1 назад, 0 нет.</summary>
        public int RelativeMoveDirection => CurrentInput.MoveDirection * Motor.Facing;

        /// <summary>Чем боец защищается в текущем кадре (решает состояние).</summary>
        public GuardType CurrentGuard => StateMachine.Current.Guard;

        /// <summary>По бойцу попали (приём, был ли этот удар победным). Для визуала и звука.</summary>
        public event Action<MoveData, bool> HitReceived;

        /// <summary>Боец защитился: Blocked, GuardBreak или Parried (он парировал). Для визуала и звука.</summary>
        public event Action<DefenseOutcome> Defended;

        /// <summary>Удар бойца парировали — он потерял равновесие.</summary>
        public event Action WasParried;

        /// <summary>Бойца бросили и отпустили (бросающий, бросок, был ли бросок победным). Для эффектов и звука.</summary>
        public event Action<Fighter, ThrowData, bool> ThrowLanded;

        /// <summary>Боец вырвался из захвата (или из его захвата вырвались).</summary>
        public event Action ThrowTeched;

        /// <summary>Сбит с ног подсечкой.</summary>
        public event Action KnockedDown;

        /// <summary>Аккорд RB + LB (клинч — этап 10Г). true — соперник на дистанции захвата.</summary>
        public event Action<bool> ClinchRequested;

        /// <summary>Нажат слот, которому в раскладке ничего не назначено (для отладки и подсказок).</summary>
        public event Action<FighterButtons, BindingModifier> UnassignedPressed;

        /// <summary>Нажата кнопка навыка в паре, но навык недоступен (причина — для панели и отладки).</summary>
        public event Action<FighterButtons, string> ContextRefused;

        /// <summary>Началась парная сессия (клинч, партер) с участием бойца.</summary>
        public event Action<PairSession> PairStarted;

        /// <summary>Парная сессия закончилась (как именно — ContextResult).</summary>
        public event Action<PairSession, ContextResult> PairFinished;

        internal void RaisePairStarted(PairSession session) => PairStarted?.Invoke(session);

        internal void RaisePairFinished(PairSession session, ContextResult result) => PairFinished?.Invoke(session, result);

        /// <summary>Получил удар навыка в паре (клинч, партер).</summary>
        public event Action<float, bool> ContextHitReceived;

        /// <summary>
        /// RB + LB: попытка клинча (замах, этап 10Г). true — боец перешёл в ClinchEnter. У стиля без графа контекстов
        /// (или без выносливости) — только сообщение «вне дистанции» / «клинч», без действия.
        /// </summary>
        public bool RequestClinch()
        {
            var graph = Style != null && Style.contextGraph != null && Style.contextGraph.TryGetNode(ContextNode.ClinchControl, out _)
                ? Style.contextGraph : null;
            if (graph != null && Resources.TrySpendStamina(graph.enterStaminaCost))
            {
                StateMachine.ChangeState(FighterStateId.ClinchEnter);
                return true;
            }

            var range = graph != null ? graph.enterRange : Style != null && Style.forwardThrow != null ? Style.forwardThrow.range : 1f;
            NotifyClinch(opponent != null && Mathf.Abs(opponent.Motor.Position.x - Motor.Position.x) <= range);
            return false;
        }

        public void NotifyClinch(bool inRange) => ClinchRequested?.Invoke(inRange);

        public void ReportContextRefused(FighterButtons slot, string reason) => ContextRefused?.Invoke(slot, reason);

        /// <summary>Удар навыка в паре: только урон (позу и роль ведёт сессия). true — побеждён.</summary>
        public bool ReceiveContextHit(float damage)
        {
            if (IsDefeated)
                return true;
            var defeated = Resources.ApplyDamage(damage);
            ContextHitReceived?.Invoke(damage, defeated);
            return defeated;
        }

        public void ReportUnassigned(in BufferedPress press) =>
            UnassignedPressed?.Invoke(press.Button, MoveBindingProfile.ModifierOf(press.Held));

        /// <summary>Идёт бросок с участием бойца — тела не расталкиваются, позицию ведёт бросок.</summary>
        public bool IsInThrowSequence =>
            StateMachine.Current is ThrownState || StateMachine.Current is PairedState ||
            (StateMachine.Current is ThrowingState throwing && !throwing.Released);

        /// <summary>Парная сессия (клинч, партер), в которой сейчас боец; null — свободен.</summary>
        public PairSession Session { get; internal set; }

        private void Awake()
        {
            Motor = GetComponent<FighterMotor>();

            if (stats == null)
            {
                Debug.LogError($"{name}: не назначен FighterStats.", this);
                stats = ScriptableObject.CreateInstance<FighterStats>();
            }

            inputSource = GetComponent<IFighterInputSource>();
            if (inputSource == null)
                Debug.LogWarning($"{name}: нет компонента с IFighterInputSource — боец будет стоять.", this);

            Motor.Configure(stats);
            Resources = new FighterResources(stats.maxHealth, stats.maxStamina);

            StateMachine = new FighterStateMachine();
            StateMachine.Register(new IdleState(this));
            StateMachine.Register(new WalkState(this));
            StateMachine.Register(new CrouchState(this));
            StateMachine.Register(new JumpState(this));
            StateMachine.Register(new DashState(this));
            StateMachine.Register(new DodgeState(this));
            StateMachine.Register(new AttackState(this));
            StateMachine.Register(new HitstunState(this));
            StateMachine.Register(new BlockState(this));
            StateMachine.Register(new BlockstunState(this));
            StateMachine.Register(new ParryState(this));
            StateMachine.Register(new ParriedState(this));
            StateMachine.Register(new GuardBrokenState(this));
            StateMachine.Register(new GrabState(this));
            StateMachine.Register(new ThrowingState(this));
            StateMachine.Register(new ThrownState(this));
            StateMachine.Register(new KnockdownState(this));
            StateMachine.Register(new GetUpState(this));
            StateMachine.Register(new DefeatedState(this));
            StateMachine.Register(new PairedState(this));
            StateMachine.Register(new ClinchEnterState(this));
            StateMachine.ChangeState(FighterStateId.Idle);
        }

        private void Start()
        {
            FaceOpponent();
            Motor.SnapVisual();
        }

        /// <summary>Сменить управление на лету (игрок ↔ ИИ, позже — повторы).</summary>
        public void SetInputSource(IFighterInputSource source)
        {
            inputSource = source;
        }

        /// <summary>Один кадр симуляции. Вызывается только FightSimulation.</summary>
        public void SimulationTick(int frame, float deltaTime)
        {
            SimulationFrame = frame;
            CurrentInput = inputSource?.Sample() ?? FighterInputFrame.Neutral;
            // Обстановка нажатия (присед, RB/LB, направление к сопернику) запоминается сейчас, а не при применении.
            InputBuffer.Record(CurrentInput.Pressed, CurrentInput.Held, RelativeMoveDirection, frame);
            DirectionTaps.Record(CurrentInput.MoveDirection, frame);

            if (StateMachine.Current.AllowsAutoFacing)
                FaceOpponent();

            StateMachine.Tick();
            if (ParryCounterFramesLeft > 0)
                ParryCounterFramesLeft--;
            Motor.SimulateStep(deltaTime);
            Resources.TickStaminaRegen(stats.staminaRegenPerSecond * deltaTime, stats.staminaRegenDelayFrames);
        }

        /// <summary>
        /// Попадание по бойцу: урон и оглушение (или поражение). Прерывает любое текущее действие.
        /// attackerFacing — куда смотрит атакующий, в эту сторону боец отлетает.
        /// </summary>
        public ComboHit ReceiveHit(MoveData move, int attackerFacing) => ReceiveHit(move, attackerFacing, default);

        /// <summary>
        /// Попадание с учётом серии (ComboRules): урон и оглушение уменьшаются с длиной серии,
        /// контрудар и контратака их усиливают. Попадание по свободному бойцу начинает новую серию.
        /// </summary>
        public ComboHit ReceiveHit(MoveData move, int attackerFacing, HitContext context) =>
            ReceiveHit(move, attackerFacing, context, ZoneFromHeight(move.height));

        /// <summary>Без геометрии контакта (тесты, старые вызовы) — зона по заявленной высоте удара.</summary>
        public static HitZone ZoneFromHeight(AttackHeight height) =>
            height == AttackHeight.High ? HitZone.Head : height == AttackHeight.Low ? HitZone.Legs : HitZone.Body;

        /// <summary>Попадание в зону тела (этап 10В): реакция — по зоне контакта, а не по заявленной высоте удара.</summary>
        public ComboHit ReceiveHit(MoveData move, int attackerFacing, HitContext context, HitZone zone)
        {
            if (IsDefeated)
                return default; // по лежащему не бьём: иначе оглушение «поднимет» его

            if (!(StateMachine.Current is HitstunState))
                Combo.Reset();

            var hit = ComboRules.Evaluate(move, Combo, context);
            Combo.Register(move, hit.Damage);
            ParryCounterFramesLeft = 0;

            var defeated = Resources.ApplyDamage(hit.Damage);
            if (defeated)
            {
                StateMachine.Get<DefeatedState>().Setup(alreadyDown: false);
                StateMachine.ChangeState(FighterStateId.Defeated);
            }
            else if (move.knocksDown)
            {
                // Подсечка: падает и встаёт; серия на этом заканчивается (лежачего не бьют).
                StateMachine.Get<KnockdownState>().Setup(stats.sweepKnockdownFrames, move.hitPushback, attackerFacing, fromSweep: true);
                StateMachine.ChangeState(FighterStateId.Knockdown);
                KnockedDown?.Invoke();
            }
            else
            {
                var hitstun = StateMachine.Get<HitstunState>();
                hitstun.Setup(hit.HitstunFrames, move.hitPushback * hit.PushbackScale, attackerFacing, StateMachine.Current.IsLowProfile);
                hitstun.SetImpact(move.height, move.weight, zone);
                StateMachine.ChangeState(FighterStateId.Hitstun);
            }

            HitReceived?.Invoke(move, defeated);
            return hit;
        }

        /// <summary>Захват удался: этот боец бросает target.</summary>
        public void BeginThrow(Fighter target, ThrowData data, bool counter)
        {
            target.Combo.Reset();
            target.ParryCounterFramesLeft = 0;
            target.StateMachine.Get<ThrownState>().Setup(this);
            target.StateMachine.ChangeState(FighterStateId.Thrown);
            StateMachine.Get<ThrowingState>().Setup(target, data, counter);
            StateMachine.ChangeState(FighterStateId.Throwing);
        }

        /// <summary>Защитник вырвался: оба отскакивают и на миг скованы.</summary>
        public void TechThrow(Fighter target)
        {
            const float push = 0.5f;
            var frames = stats.throwTechStunFrames;
            StateMachine.Get<BlockstunState>().Setup(frames, push, -Motor.Facing, false);
            StateMachine.ChangeState(FighterStateId.Blockstun);
            target.StateMachine.Get<BlockstunState>().Setup(frames, push, Motor.Facing, false);
            target.StateMachine.ChangeState(FighterStateId.Blockstun);
            ThrowTeched?.Invoke();
            target.ThrowTeched?.Invoke();
        }

        /// <summary>Бросок завершён: урон и падение. Контратака-бросок наносит ×1,5 урона.</summary>
        public void ReceiveThrow(Fighter thrower, ThrowData data, int throwerFacing, bool counter)
        {
            if (IsDefeated)
                return;

            var damage = data.damage * (counter ? 1.5f : 1f);
            var defeated = Resources.ApplyDamage(damage);
            if (data.throwsBehind && thrower != null)
            {
                // Перелетел за спину бросающему: сразу лежит ногами к нему (клип брошенного заканчивается именно так).
                // Поворот — мгновенно вместе с моделью, иначе тело проворачивалось бы на полу при подъёме.
                Motor.SetFacing(thrower.Motor.Position.x >= Motor.Position.x ? 1 : -1);
                Motor.SnapVisual();
            }
            var graph = thrower != null && thrower.Style != null ? thrower.Style.contextGraph : null;
            if (!defeated && data.leadsToGround && graph != null && PairSession.Begin(graph, thrower, this, ContextNode.GroundSide))
            {
                // Бросок на прогиб — сразу в партер (сверху сбоку), а не обычное падение.
            }
            else if (defeated)
            {
                StateMachine.Get<DefeatedState>().Setup(alreadyDown: true);
                StateMachine.ChangeState(FighterStateId.Defeated);
            }
            else
            {
                // Отлетает дальше в сторону броска: вперёд от бросающего или ему за спину.
                var direction = data.throwsBehind ? -throwerFacing : throwerFacing;
                StateMachine.Get<KnockdownState>().Setup(data.knockdownFrames, 0.4f, direction, fromSweep: false);
                StateMachine.ChangeState(FighterStateId.Knockdown);
            }

            ThrowLanded?.Invoke(thrower, data, defeated);
        }

        /// <summary>Удар пришёл в блок: выносливость, скованность (blockstun), отталкивание.</summary>
        public void ReceiveBlock(MoveData move, int attackerFacing, float staminaCost)
        {
            Resources.DrainStamina(staminaCost);
            var low = CurrentGuard == GuardType.CrouchingBlock;
            StateMachine.Get<BlockstunState>().Setup(move.blockstunFrames, move.hitPushback * stats.blockPushbackScale, attackerFacing, low);
            StateMachine.ChangeState(FighterStateId.Blockstun);
            Defended?.Invoke(DefenseOutcome.Blocked);
        }

        /// <summary>Выносливости на блок не хватило: блок пробит, боец беззащитен.</summary>
        public void ReceiveGuardBreak(MoveData move, int attackerFacing)
        {
            Resources.DrainStamina(Resources.Stamina);
            StateMachine.Get<GuardBrokenState>().Setup(stats.guardBreakFrames, move.hitPushback, attackerFacing, false);
            StateMachine.ChangeState(FighterStateId.GuardBroken);
            Defended?.Invoke(DefenseOutcome.GuardBreak);
        }

        /// <summary>Боец парировал удар: сразу свободен и получает выносливость.</summary>
        /// <summary>
        /// Парирование удачно (этап 10Д): если у стиля есть окно ответа (CounterOffer) — цепочка контратак в парной сессии
        /// (выбор A/B/X/Y по типу угрозы); иначе — прежнее окно усиленных ударов. true — открыта цепочка.
        /// </summary>
        public bool TryOpenCounterChain(Fighter attacker, MoveData parriedMove)
        {
            var graph = Style != null ? Style.contextGraph : null;
            if (graph == null || !graph.TryGetNode(ContextNode.CounterOffer, out _) || attacker == null || attacker.IsDefeated)
                return false;
            var threat = parriedMove == null ? ThreatKind.Any
                : parriedMove.strikingLimb == StrikingLimb.Weapon ? ThreatKind.Weapon
                : parriedMove.button == FighterButtons.Kick ? ThreatKind.Leg : ThreatKind.Hand;
            Resources.RestoreStamina(stats.parryStaminaReward);
            Defended?.Invoke(DefenseOutcome.Parried);
            attacker.WasParried?.Invoke();
            return PairSession.Begin(graph, this, attacker, ContextNode.CounterOffer, threat);
        }

        internal void NotifyKnockedDown() => KnockedDown?.Invoke();

        public void ParrySucceeded()
        {
            var low = StateMachine.Current.IsLowProfile;
            Resources.RestoreStamina(stats.parryStaminaReward);
            ParryCounterFramesLeft = stats.parryCounterWindowFrames;
            StateMachine.ChangeState(low && CurrentInput.IsHeld(FighterButtons.Down) ? FighterStateId.Crouch : FighterStateId.Idle);
            Defended?.Invoke(DefenseOutcome.Parried);
        }

        /// <summary>Удар бойца парировали: теряет равновесие на staggerFrames, отшатывается назад.</summary>
        public void ReceiveParried(int staggerFrames)
        {
            if (IsDefeated)
                return;

            StateMachine.Get<ParriedState>().Setup(staggerFrames, 0.3f, -Motor.Facing, false);
            StateMachine.ChangeState(FighterStateId.Parried);
            WasParried?.Invoke();
        }

        private void FaceOpponent()
        {
            if (opponent == null)
                return;
            var dx = opponent.Motor.Position.x - Motor.Position.x;
            if (Mathf.Abs(dx) <= 0.01f)
                return;
            var facing = dx > 0f ? 1 : -1;
            if (facing == Motor.Facing)
                return;
            Motor.SetFacing(facing);
            // Стороны поменялись: «вперёд/назад» буферизованных нажатий и недоигранный двойной тап больше не верны.
            InputBuffer.ClearDirections();
            DirectionTaps.Reset();
        }
    }
}
