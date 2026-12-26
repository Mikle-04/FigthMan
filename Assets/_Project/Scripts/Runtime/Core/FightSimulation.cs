using System;
using PutMastera.Combat;
using PutMastera.Data;
using PutMastera.Fighters;
using PutMastera.Fighters.States;
using UnityEngine;

namespace PutMastera.Core
{
    /// <summary>Контакт удара: кто, кого, каким приёмом, чем кончилось и стал ли удар победным.</summary>
    public readonly struct HitInfo
    {
        public readonly Fighter Attacker;
        public readonly Fighter Defender;
        public readonly MoveData Move;
        public readonly DefenseOutcome Outcome;
        public readonly bool Defeated;
        /// <summary>Номер удара в серии (1 — первый). 0 — не попадание (блок, парирование).</summary>
        public readonly int ComboNumber;
        public readonly float Damage;
        public readonly bool CounterHit;
        public readonly bool ParryCounter;
        public readonly bool ComboBroken;
        /// <summary>Зона тела контакта (этап 10В).</summary>
        public readonly HitZone Zone;
        /// <summary>Логическая точка контакта (центр пересечения хитбокса с зоной), плоскость боя X/Y.</summary>
        public readonly Vector2 ContactPoint;
        /// <summary>Направление удара по X: +1 / -1 (куда смотрел атакующий).</summary>
        public readonly int Direction;
        /// <summary>Номер исполнения приёма: одно исполнение — не больше одного контакта.</summary>
        public readonly int AttackInstance;
        /// <summary>Кадр приёма в момент контакта.</summary>
        public readonly int MoveFrame;
        public readonly int SimulationFrame;

        public HitInfo(Fighter attacker, Fighter defender, MoveData move, DefenseOutcome outcome, bool defeated,
            ComboHit combo = default, HitContext context = default)
            : this(attacker, defender, move, outcome, defeated, combo, context, default, default, 0, 0, 0)
        {
        }

        public HitInfo(Fighter attacker, Fighter defender, MoveData move, DefenseOutcome outcome, bool defeated,
            ComboHit combo, HitContext context, HitContact contact, int direction, int attackInstance, int moveFrame,
            int simulationFrame = 0)
        {
            Zone = contact.Zone;
            ContactPoint = contact.Point;
            Direction = direction;
            AttackInstance = attackInstance;
            MoveFrame = moveFrame;
            SimulationFrame = simulationFrame;
            Attacker = attacker;
            Defender = defender;
            Move = move;
            Outcome = outcome;
            Defeated = defeated;
            ComboNumber = combo.Number;
            Damage = combo.Damage;
            CounterHit = context.CounterHit;
            ParryCounter = context.ParryCounter;
            ComboBroken = combo.Broken;
        }
    }

    /// <summary>Бросок приземлился: кто, кого, каким броском.</summary>
    public readonly struct ThrowInfo
    {
        public readonly Fighter Attacker;
        public readonly Fighter Defender;
        public readonly ThrowData Throw;
        public readonly bool Counter;
        public readonly bool Defeated;

        public ThrowInfo(Fighter attacker, Fighter defender, ThrowData data, bool counter, bool defeated)
        {
            Attacker = attacker;
            Defender = defender;
            Throw = data;
            Counter = counter;
            Defeated = defeated;
        }
    }

    /// <summary>
    /// Единственный источник времени боя: 60 кадров симуляции в секунду.
    /// Порядок кадра: тик бойцов → расталкивание тел → попадания.
    /// Hitstop — кадры, в которые симуляция стоит целиком (ввод при этом копится).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class FightSimulation : MonoBehaviour
    {
        public const int FramesPerSecond = 60;

        [SerializeField] private Fighter[] fighters;
        [Tooltip("Максимальная дистанция между бойцами, м: оба должны помещаться в кадр.")]
        [SerializeField] private float maxSeparation = 10f;
        [Tooltip("Если один боец выше другого больше чем на это значение, тела не расталкиваются (перепрыгивание).")]
        [SerializeField] private float pushboxHeight = 1.5f;

        [Header("Hitstop по исходу, кадры")]
        [SerializeField] private int guardBreakHitstop = 10;
        [SerializeField] private int parryHitstop = 12;
        [SerializeField] private int throwHitstop = 8;

        private int hitstopFramesLeft;

        // Такт был пропущен из-за hitstop: кадр отрисовки держим на месте до следующего реального продвижения Frame.
        // Без этого на последнем такте паузы (счётчик уже 0, Frame ещё не вырос) время отрисовки откатывалось почти на кадр назад.
        private bool visualHold;

        [Tooltip("Плавная анимация (этап «боевая система», вариант A): часы без отката после hitstop, инерционные переходы, " +
                 "разметка клипов и плавная подгонка времени. Выключено — прежнее поведение для сравнения (F3 в игре).")]
        [SerializeField] private bool smoothAnimation = true;

        /// <summary>Плавная анимация включена (F3 — сравнить с прежней). Только визуал: на симуляцию не влияет.</summary>
        public bool SmoothAnimation
        {
            get => smoothAnimation;
            set => smoothAnimation = value;
        }

        /// <summary>Номер текущего кадра симуляции с начала боя (во время hitstop не растёт).</summary>
        public int Frame { get; private set; }

        public Fighter[] Fighters => fighters;

        public bool IsInHitstop => hitstopFramesLeft > 0;

        /// <summary>
        /// Доля пути от предыдущего кадра симуляции к текущему для кадра отрисовки (0..1).
        /// Совпадает с интерполяцией визуала в FighterMotor; в hitstop — 1 (поза замирает на последнем кадре).
        /// </summary>
        public float RenderAlpha =>
            IsInHitstop || (visualHold && smoothAnimation) || Time.fixedDeltaTime <= 0f
                ? 1f
                : Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);

        /// <summary>Непрерывное «время боя» в кадрах для отрисовки: стоит на месте во время hitstop.</summary>
        public float RenderFrame => Frame - 1 + RenderAlpha;

        public event Action<HitInfo> HitLanded;

        public event Action<ThrowInfo> ThrowLanded;

        /// <summary>Защитник вырвался из захвата: (бросавший, вырвавшийся).</summary>
        public event Action<Fighter, Fighter> ThrowTeched;

        private int lastTechFrame = -1;

        private void Awake()
        {
            Time.fixedDeltaTime = 1f / FramesPerSecond;
        }

        private bool subscribed;

        private void OnEnable()
        {
            if (subscribed)
                return;
            subscribed = true;
            foreach (var fighter in fighters)
            {
                if (fighter == null)
                    continue;
                var defender = fighter;
                defender.ThrowLanded += (thrower, data, defeated) => OnThrowLanded(thrower, defender, data, defeated);
                defender.ThrowTeched += () => OnThrowTeched(defender);
            }
        }

        private void OnThrowLanded(Fighter thrower, Fighter defender, ThrowData data, bool defeated)
        {
            var counter = thrower.StateMachine.Current is ThrowingState throwing && throwing.IsCounter;
            hitstopFramesLeft = Mathf.Max(hitstopFramesLeft, throwHitstop);
            ThrowLanded?.Invoke(new ThrowInfo(thrower, defender, data, counter, defeated));
        }

        private void OnThrowTeched(Fighter fighter)
        {
            // Событие приходит от обоих бойцов — сообщаем один раз за кадр.
            if (lastTechFrame == Frame)
                return;
            lastTechFrame = Frame;
            ThrowTeched?.Invoke(fighter.Opponent, fighter);
        }

        private void FixedUpdate()
        {
            if (hitstopFramesLeft > 0)
            {
                hitstopFramesLeft--;
                visualHold = true;
                foreach (var fighter in fighters)
                {
                    if (fighter != null)
                        fighter.Motor.HoldStill();
                }
                return;
            }

            visualHold = false;
            Frame++;
            var deltaTime = Time.fixedDeltaTime;
            foreach (var fighter in fighters)
            {
                if (fighter != null)
                    fighter.SimulationTick(Frame, deltaTime);
            }

            if (fighters.Length >= 2 && fighters[0] != null && fighters[1] != null)
            {
                // Парный контекст (клинч, партер) — после тиков бойцов: они уже выбрали навыки нажатиями.
                var session = fighters[0].Session ?? fighters[1].Session;
                session?.Tick(OnContextHit);
                ResolveBodies(fighters[0], fighters[1]);
                ResolveHits(fighters[0], fighters[1]);
            }
        }

        /// <summary>Удар навыка в паре: короткий hitstop и событие для эффектов (этап 10Г).</summary>
        public event Action<ContextHitInfo> ContextHitLanded;

        [Tooltip("Hitstop удара навыка в клинче / партере, кадры.")]
        [SerializeField] private int contextHitstop = 5;

        private void OnContextHit(ContextHitInfo hit)
        {
            hitstopFramesLeft = Mathf.Max(hitstopFramesLeft, hit.Guarded ? contextHitstop / 2 : contextHitstop);
            ContextHitLanded?.Invoke(hit);
        }

        private void ResolveHits(Fighter a, Fighter b)
        {
            // Сначала логика: кто кого достал, в какую зону и в какой точке. Презентация (реакции, эффекты) — потом, по событию.
            var attackA = ConnectingAttack(a, b, out var contactA);
            var attackB = ConnectingAttack(b, a, out var contactB);
            if (attackA == null && attackB == null)
                return;

            var (aHits, bHits) = HitResolution.ResolveTrade(
                attackA != null, attackA?.Move.weight ?? AttackWeight.Light,
                attackB != null, attackB?.Move.weight ?? AttackWeight.Light);

            // Всё запоминаем до применения: ReceiveHit меняет состояние бойцов.
            var moveA = attackA?.Move;
            var moveB = attackB?.Move;
            var facingA = a.Motor.Facing;
            var facingB = b.Motor.Facing;
            var contextA = aHits ? ContextFor(attackA, b) : default;
            var contextB = bHits ? ContextFor(attackB, a) : default;
            var instanceA = attackA?.InstanceId ?? 0;
            var instanceB = attackB?.InstanceId ?? 0;
            var frameA = attackA?.FramesInState ?? 0;
            var frameB = attackB?.FramesInState ?? 0;

            if (aHits)
                attackA.RegisterHit();
            if (bHits)
                attackB.RegisterHit();

            if (aHits)
                ApplyHit(a, b, moveA, facingA, contextA, contactA, instanceA, frameA);
            if (bHits)
                ApplyHit(b, a, moveB, facingB, contextB, contactB, instanceB, frameB);
        }

        /// <summary>Контрудар — защитник в замахе своего удара; контратака — удар из окна после парирования.</summary>
        private static HitContext ContextFor(AttackState attack, Fighter defender)
        {
            var counterHit = defender.StateMachine.Current is AttackState defenderAttack
                             && defenderAttack.Move != null
                             && defenderAttack.Move.IsStartup(defenderAttack.FramesInState);
            return new HitContext(counterHit, attack.IsCounterAttack);
        }

        private void ApplyHit(Fighter attacker, Fighter defender, MoveData move, int attackerFacing, HitContext context,
            HitContact contact, int attackInstance, int moveFrame)
        {
            var blockCost = move.damage * defender.Stats.blockStaminaMultiplier;
            var outcome = DefenseResolver.Resolve(defender.CurrentGuard, move.height, IsInFront(attacker, defender),
                defender.Resources.Stamina, blockCost);

            int hitstop;
            ComboHit combo = default;
            switch (outcome)
            {
                case DefenseOutcome.Blocked:
                    defender.ReceiveBlock(move, attackerFacing, blockCost);
                    hitstop = Mathf.Max(1, move.hitstopFrames / 2);
                    break;
                case DefenseOutcome.GuardBreak:
                    defender.ReceiveGuardBreak(move, attackerFacing);
                    hitstop = guardBreakHitstop;
                    break;
                case DefenseOutcome.Parried:
                    // Этап 10Д: у стиля с окном ответа — цепочка контратак (A/B/X/Y); иначе — прежнее окно усиленных ударов.
                    if (!defender.TryOpenCounterChain(attacker, move))
                    {
                        defender.ParrySucceeded();
                        attacker.ReceiveParried(defender.Stats.parryStaggerFrames);
                    }
                    hitstop = parryHitstop;
                    break;
                default:
                    combo = defender.ReceiveHit(move, attackerFacing, context, contact.Zone);
                    hitstop = move.hitstopFrames + (context.CounterHit || context.ParryCounter ? 2 : 0);
                    break;
            }

            hitstopFramesLeft = Mathf.Max(hitstopFramesLeft, hitstop);
            HitLanded?.Invoke(new HitInfo(attacker, defender, move, outcome, defender.IsDefeated, combo, context,
                contact, attackerFacing, attackInstance, moveFrame, Frame));
        }

        /// <summary>Атакующий перед защитником (защита работает только от удара спереди).</summary>
        private static bool IsInFront(Fighter attacker, Fighter defender)
        {
            var dx = attacker.Motor.Position.x - defender.Motor.Position.x;
            return Mathf.Abs(dx) < 0.01f || Mathf.Sign(dx) == defender.Motor.Facing;
        }

        /// <summary>
        /// Атака attacker, которая в этом кадре достаёт defender, или null. Хитбокс — со «следом» между
        /// логическими кадрами; контакт — с зонами тела (зона и точка). Только 60 Гц симуляции, без render FPS.
        /// </summary>
        private static AttackState ConnectingAttack(Fighter attacker, Fighter defender, out HitContact contact)
        {
            contact = default;
            if (!(attacker.StateMachine.Current is AttackState attack) || !attack.IsActive)
                return null;
            var hitbox = attack.ContactHitbox();
            if (defender.IsDefeated || defender.IsInvulnerable)
                return null;
            return HitZoneRules.TryContact(hitbox, defender.HurtZones, out contact) ? attack : null;
        }

        private void ResolveBodies(Fighter a, Fighter b)
        {
            // Во время броска позиции ведёт бросок — расталкивание тел его бы ломало.
            if (a.IsInThrowSequence || b.IsInThrowSequence)
                return;

            var posA = a.Motor.Position;
            var posB = b.Motor.Position;

            if (Mathf.Abs(posA.y - posB.y) < pushboxHeight)
            {
                var (pushA, pushB) = Pushbox.Resolve(posA.x, posB.x, a.PushboxHalfWidth, b.PushboxHalfWidth, a.Motor.Facing);
                ApplyPair(a, b, pushA, pushB);
            }

            var (pullA, pullB) = Pushbox.LimitSeparation(a.Motor.Position.x, b.Motor.Position.x, maxSeparation);
            ApplyPair(a, b, pullA, pullB);
        }

        /// <summary>Сдвигает обоих; то, что один не смог пройти из-за края арены, достаётся второму.</summary>
        private static void ApplyPair(Fighter a, Fighter b, float deltaA, float deltaB)
        {
            if (deltaA == 0f && deltaB == 0f)
                return;

            var missedA = deltaA - a.Motor.ApplyPush(deltaA);
            var missedB = deltaB - b.Motor.ApplyPush(deltaB);
            if (missedA != 0f)
                b.Motor.ApplyPush(-missedA);
            if (missedB != 0f)
                a.Motor.ApplyPush(-missedB);
        }
    }
}
