using System.Collections.Generic;
using PutMastera.Combat;
using PutMastera.Controls;
using PutMastera.Data;
using PutMastera.Fighters;
using PutMastera.Fighters.States;
using UnityEngine;

namespace PutMastera.AI
{
    /// <summary>
    /// ИИ как источник ввода: «нажимает кнопки» через тот же FighterInputFrame, что и игрок,
    /// поэтому подчиняется тем же правилам (кадры, выносливость, буфер).
    /// Соперника видит только через снимки с задержкой реакции; ввод игрока не читает.
    /// </summary>
    [RequireComponent(typeof(Fighter))]
    public sealed class AiInputSource : MonoBehaviour, IFighterInputSource
    {
        [SerializeField] private AiProfile profile;
        [Tooltip("Выключенный ИИ стоит на месте (тренировка ударов). Переключается F6.")]
        [SerializeField] private bool aiEnabled = true;

        private readonly PerceptionBuffer opponentHistory = new PerceptionBuffer();
        private readonly Queue<FighterInputFrame> scriptedFrames = new Queue<FighterInputFrame>();

        private Fighter self;
        private AiBrain brain;
        private int framesToNextDecision;
        private AiAction heldAction = AiAction.Idle;
        private bool warnedNoProfile;
        private bool perceivedThreatLastFrame;
        private (Data.MoveData move, int chain) decidedChainLink;
        private bool techDecided;

        public AiDecision LastDecision { get; private set; }

        public AiProfile Profile => profile;

        public bool AiEnabled
        {
            get => aiEnabled;
            set => aiEnabled = value;
        }

        private void Awake()
        {
            self = GetComponent<Fighter>();
            // Профиль может прийти позже через SetProfile (автобой добавляет компонент на лету).
            if (profile != null)
                brain = new AiBrain(profile, profile.seed);
        }

        /// <summary>Сменить сложность прямо в бою (F7 на отладочной панели).</summary>
        public void SetProfile(AiProfile newProfile)
        {
            if (newProfile == null)
                return;

            profile = newProfile;
            brain = new AiBrain(profile, profile.seed);
            opponentHistory.Clear();
            scriptedFrames.Clear();
            heldAction = AiAction.Idle;
            framesToNextDecision = 0;
            perceivedThreatLastFrame = false;
            LastDecision = new AiDecision(AiAction.Idle, $"сложность: {profile.name}");
        }

        public FighterInputFrame Sample()
        {
            var opponent = self.Opponent;
            if (brain == null && !warnedNoProfile)
            {
                warnedNoProfile = true;
                Debug.LogWarning($"{name}: не назначен AiProfile — ИИ стоит на месте.", this);
            }

            if (!aiEnabled || brain == null || opponent == null)
            {
                scriptedFrames.Clear();
                heldAction = AiAction.Idle;
                return FighterInputFrame.Neutral;
            }

            var frame = self.SimulationFrame;
            opponentHistory.Push(FighterSnapshot.Capture(opponent, frame));

            if (scriptedFrames.Count > 0)
                return scriptedFrames.Dequeue();

            if (TryContextSkill(out var contextFrame))
                return contextFrame;

            if (TryContinueCombo(out var comboFrame))
                return comboFrame;

            if (TryTechThrow(out var techFrame))
                return techFrame;

            var perceived = opponentHistory.GetDelayed(profile.reactionFrames);

            // Рефлекс: как только (с задержкой реакции) замечена новая атака — решаем сразу, не дожидаясь такта.
            var newThreat = perceived.IsAttackThreat && !perceivedThreatLastFrame;
            perceivedThreatLastFrame = perceived.IsAttackThreat;
            if (newThreat)
                framesToNextDecision = 0;

            if (--framesToNextDecision <= 0 && TryClinch(opponent))
                return scriptedFrames.Count > 0 ? scriptedFrames.Dequeue() : FighterInputFrame.Neutral;

            if (framesToNextDecision <= 0)
            {
                var me = FighterSnapshot.Capture(self, frame);
                var throwRange = self.Style != null && self.Style.forwardThrow != null ? self.Style.forwardThrow.range : 0f;
                LastDecision = brain.Decide(me, perceived, self.Style != null ? self.Style.moves : null, self.Stats.dodgeStaminaCost,
                    self.Stats.parryWindowStart, self.Stats.parryWindowEnd, throwRange);
                framesToNextDecision = profile.decisionIntervalFrames + brain.RollInt(profile.decisionJitterFrames);
                Begin(LastDecision);

                if (scriptedFrames.Count > 0)
                    return scriptedFrames.Dequeue();
            }

            return HeldFrame();
        }

        private void Begin(AiDecision decision)
        {
            var forward = self.Motor.Facing;
            heldAction = AiAction.Idle;

            switch (decision.Action)
            {
                case AiAction.WalkForward:
                case AiAction.WalkBack:
                case AiAction.Block:
                case AiAction.BlockLow:
                    heldAction = decision.Action;
                    break;

                case AiAction.Parry:
                case AiAction.ParryLow:
                    // Выжидаем момент удара, затем нажимаем парирование.
                    for (var i = 0; i < decision.DelayFrames; i++)
                        scriptedFrames.Enqueue(FighterInputFrame.Neutral);
                    var parryHeld = decision.Action == AiAction.ParryLow ? FighterButtons.Parry | FighterButtons.Down : FighterButtons.Parry;
                    scriptedFrames.Enqueue(new FighterInputFrame(0f, parryHeld, FighterButtons.Parry));
                    break;

                case AiAction.Attack when decision.Move != null:
                    scriptedFrames.Enqueue(AttackFrame(decision.Move));
                    break;

                case AiAction.Throw:
                    if (self.Style != null && self.Style.contextGraph != null && self.Style.contextGraph.TryGetNode(ContextNode.ClinchControl, out _) &&
                        brain.Roll() < 0.5f)
                    {
                        // Клинч вместо броска (этап 10Г): аккорд RB + LB, как у игрока.
                        scriptedFrames.Enqueue(new FighterInputFrame(0f, FighterButtons.ModRB, FighterButtons.ModRB));
                        scriptedFrames.Enqueue(new FighterInputFrame(0f, FighterButtons.ModRB | FighterButtons.ModLB, FighterButtons.ModLB));
                        LastDecision = new AiDecision(AiAction.Throw, "входит в клинч");
                        break;
                    }

                    scriptedFrames.Enqueue(new FighterInputFrame(0f, FighterButtons.Punch | FighterButtons.Kick,
                        FighterButtons.Punch | FighterButtons.Kick));
                    break;

                case AiAction.DodgeBack:
                    scriptedFrames.Enqueue(new FighterInputFrame(-forward, FighterButtons.Dodge, FighterButtons.Dodge));
                    break;

                case AiAction.Dash:
                    // Двойное нажатие «вперёд», как у игрока.
                    scriptedFrames.Enqueue(new FighterInputFrame(forward, FighterButtons.None, FighterButtons.None));
                    scriptedFrames.Enqueue(FighterInputFrame.Neutral);
                    scriptedFrames.Enqueue(new FighterInputFrame(forward, FighterButtons.None, FighterButtons.None));
                    break;
            }
        }

        /// <summary>
        /// Свой удар попал и окно отмены открыто — с шансом comboChance «нажать» следующий удар серии.
        /// Это собственное состояние ИИ (не чтение соперника), поэтому без задержки реакции.
        /// Решение принимается один раз на звено серии.
        /// </summary>
        private bool TryContinueCombo(out FighterInputFrame frame)
        {
            frame = default;
            if (!(self.StateMachine.Current is AttackState attack) || !attack.CanChainNow)
                return false;

            var key = (attack.Move, attack.ChainLength);
            if (decidedChainLink.Equals(key))
                return false;
            decidedChainLink = key;

            // В контратаке после парирования сцепляется любой приём стиля.
            var targets = attack.Move.cancelInto != null && attack.Move.cancelInto.Length > 0
                ? attack.Move.cancelInto
                : attack.IsCounterAttack && self.Style != null ? self.Style.moves : null;
            if (targets == null || targets.Length == 0 || brain.Roll() >= profile.comboChance)
                return false;

            var next = targets[brain.RollInt(targets.Length - 1)];
            if (next == null || self.Resources.Stamina - next.staminaCost < profile.staminaReserve)
                return false;

            frame = AttackFrame(next);
            LastDecision = new AiDecision(AiAction.Attack, "продолжает серию", next);
            return true;
        }

        /// <summary>
        /// Клинч на решении: соперник на дистанции клинча (видимая с задержкой реакции позиция), свободен, у стиля есть граф —
        /// с шансом clinchChance аккорд RB + LB, как у игрока (тот же замах, тот же промах вне дистанции).
        /// </summary>
        private bool TryClinch(Fighter opponent)
        {
            var graph = self.Style != null ? self.Style.contextGraph : null;
            if (graph == null || !graph.TryGetNode(ContextNode.ClinchControl, out _) || self.Session != null || !(self.StateMachine.Current is IdleState || self.StateMachine.Current is WalkState))
                return false;
            var perceived = opponentHistory.GetDelayed(profile.reactionFrames);
            if (Mathf.Abs(perceived.X - self.Motor.Position.x) > graph.enterRange || perceived.IsAttackThreat || brain.Roll() >= profile.clinchChance)
                return false;

            scriptedFrames.Enqueue(new FighterInputFrame(0f, FighterButtons.ModRB, FighterButtons.ModRB));
            scriptedFrames.Enqueue(new FighterInputFrame(0f, FighterButtons.ModRB | FighterButtons.ModLB, FighterButtons.ModLB));
            LastDecision = new AiDecision(AiAction.Throw, "входит в клинч");
            framesToNextDecision = profile.decisionIntervalFrames + brain.RollInt(profile.decisionJitterFrames);
            return true;
        }

        private int contextDecisionIn = -1;
        private bool counterDecided;
        private ContextSkill incomingSeen;
        private int incomingSeenFrame;
        private int counterJitter;

        /// <summary>
        /// Тренировка контратак (F10, только в редакторе / отладочной сборке): защитник ИИ всегда перехватывает в начале окна,
        /// чтобы показать цепочку. Normal / Hard без него — честные: задержка реакции и шанс.
        /// </summary>
        public bool TrainingCounters { get; set; }

        /// <summary>
        /// В паре (клинч, партер): раз в время реакции выбрать навык из того, что сессия предлагает своей роли, —
        /// тот же источник, что панель игрока; кнопку соперника ИИ не видит. Контролирующий — атакует / переходит;
        /// защитник — с шансом techChance вырывается или перехватывает, иначе закрывается.
        /// </summary>
        private bool TryContextSkill(out FighterInputFrame frame)
        {
            frame = default;
            if (!(self.StateMachine.Current is PairedState) || self.Session == null)
            {
                contextDecisionIn = -1;
                counterDecided = false;
                incomingSeen = null;
                return false;
            }

            var session0 = self.Session;
            // Цепочка контратак (этап 10Д): защитник реагирует на начало чужой контратаки — с задержкой реакции от него,
            // а не по своему такту; тренировочный режим (F10, только отладка) — перехват гарантирован в начале окна.
            if (session0.Node == ContextNode.CounterOffer && session0.RoleOf(self) == ContextRole.Defender)
            {
                frame = FighterInputFrame.Neutral;
                if (!session0.TryGetAction(self, out var incoming, out var incomingFrame, out var mine) || mine)
                {
                    counterDecided = false;
                    incomingSeen = null;
                    return true;
                }

                // Новый чужой приём (другой навык или начался заново) — решаем заново.
                if (incoming != incomingSeen || incomingFrame < incomingSeenFrame)
                    counterDecided = false;
                incomingSeen = incoming;
                incomingSeenFrame = incomingFrame;

                var react = TrainingCounters ? incoming.defenseWindowStart : profile.reactionFrames + counterJitter;
                if (counterDecided || incomingFrame < react)
                    return true;
                counterDecided = true;
                counterJitter = brain.RollInt(profile.decisionJitterFrames);
                if (!TrainingCounters && brain.Roll() >= profile.techChance + 0.25f)
                {
                    LastDecision = new AiDecision(AiAction.Idle, "не стал перехватывать");
                    return true; // не успел / не решился — цепочка закончится по результату
                }
                foreach (var slot in new[] { FighterButtons.SlotX, FighterButtons.SlotA, FighterButtons.SlotB, FighterButtons.SlotY })
                {
                    var reversal = session0.Offer(self, slot, out var why);
                    if (reversal != null && why == null && reversal.result == ContextResult.ReverseRoles)
                    {
                        frame = new FighterInputFrame(0f, slot, slot);
                        LastDecision = new AiDecision(AiAction.Parry, $"перехват: {reversal.displayName}");
                        return true;
                    }
                }

                return true;
            }

            if (contextDecisionIn < 0)
                contextDecisionIn = profile.reactionFrames + brain.RollInt(profile.decisionJitterFrames);
            if (--contextDecisionIn > 0)
            {
                frame = FighterInputFrame.Neutral;
                return true;
            }

            contextDecisionIn = profile.decisionIntervalFrames + profile.reactionFrames / 2 + brain.RollInt(profile.decisionJitterFrames);
            var session = self.Session;
            var options = new List<(FighterButtons slot, ContextSkill skill)>();
            foreach (var slot in new[] { FighterButtons.SlotA, FighterButtons.SlotB, FighterButtons.SlotX, FighterButtons.SlotY })
            {
                var skill = session.Offer(self, slot, out var unavailable);
                if (skill != null && unavailable == null)
                    options.Add((slot, skill));
            }

            frame = FighterInputFrame.Neutral;
            if (options.Count == 0)
                return true;

            (FighterButtons slot, ContextSkill skill) choice;
            if (session.RoleOf(self) == ContextRole.Defender)
            {
                var escapes = options.FindAll(o => o.skill.interrupts || o.skill.result == ContextResult.ReverseRoles);
                var guards = options.FindAll(o => o.skill.guardFrames > 0);
                if (escapes.Count > 0 && brain.Roll() < profile.techChance + 0.25f)
                    choice = escapes[brain.RollInt(escapes.Count - 1)];
                else if (guards.Count > 0)
                    choice = guards[0];
                else
                    return true;
            }
            else
            {
                choice = options[brain.RollInt(options.Count - 1)];
            }

            frame = new FighterInputFrame(0f, choice.slot, choice.slot);
            LastDecision = new AiDecision(AiAction.Attack, $"в паре: {choice.skill.displayName}");
            return true;
        }

        /// <summary>
        /// Кадр ввода для приёма — та же смысловая команда, что у игрока: по раскладке геймпада
        /// (слот + удержанные модификатор и «вниз» + направление), если приём в ней есть; иначе — J/K + направление.
        /// Направление и модификаторы зажаты в том же кадре, что и кнопка.
        /// </summary>
        private FighterInputFrame AttackFrame(MoveData move)
        {
            var forward = self.Motor.Facing;
            int Direction(MoveDirection d) => d == MoveDirection.Forward ? forward : d == MoveDirection.Back ? -forward : 0;

            var profile = self.Style != null ? self.Style.gamepadBindings : null;
            if (profile != null && profile.TryFindBinding(move, InputContextKind.Normal, out var binding))
            {
                var slotHeld = binding.slot;
                if (binding.stance == MoveStance.Crouching)
                    slotHeld |= FighterButtons.Down;
                if (binding.modifier == BindingModifier.RB)
                    slotHeld |= FighterButtons.ModRB;
                else if (binding.modifier == BindingModifier.LB)
                    slotHeld |= FighterButtons.ModLB;
                return new FighterInputFrame(Direction(binding.direction), slotHeld, binding.slot);
            }

            var held = move.button;
            if (move.stance == MoveStance.Crouching)
                held |= FighterButtons.Down;
            return new FighterInputFrame(Direction(move.direction), held, move.button);
        }

        /// <summary>
        /// Схватили — с шансом techChance вырваться (J + K). Решение одно на каждый захват:
        /// это ощущение собственного тела, а не наблюдение за соперником.
        /// </summary>
        private bool TryTechThrow(out FighterInputFrame frame)
        {
            frame = default;
            if (!(self.StateMachine.Current is ThrownState))
            {
                techDecided = false;
                return false;
            }

            if (techDecided)
                return false;
            techDecided = true;

            if (brain.Roll() >= profile.techChance)
                return false;

            frame = new FighterInputFrame(0f, FighterButtons.Punch | FighterButtons.Kick, FighterButtons.Punch | FighterButtons.Kick);
            LastDecision = new AiDecision(AiAction.Throw, "вырывается из захвата");
            return true;
        }

        private FighterInputFrame HeldFrame()
        {
            switch (heldAction)
            {
                case AiAction.WalkForward:
                    return new FighterInputFrame(self.Motor.Facing, FighterButtons.None, FighterButtons.None);
                case AiAction.WalkBack:
                    return new FighterInputFrame(-self.Motor.Facing, FighterButtons.None, FighterButtons.None);
                case AiAction.Block:
                    return new FighterInputFrame(0f, FighterButtons.Block, FighterButtons.None);
                case AiAction.BlockLow:
                    return new FighterInputFrame(0f, FighterButtons.Block | FighterButtons.Down, FighterButtons.None);
                default:
                    return FighterInputFrame.Neutral;
            }
        }
    }
}
