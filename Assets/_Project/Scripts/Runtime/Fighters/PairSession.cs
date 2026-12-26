using System;
using System.Collections.Generic;
using PutMastera.Controls;
using PutMastera.Data;
using PutMastera.Fighters.States;
using UnityEngine;

namespace PutMastera.Fighters
{
    /// <summary>Удар внутри парного контекста (клинч, партер) — для эффектов и отладки.</summary>
    public readonly struct ContextHitInfo
    {
        public readonly Fighter Attacker;
        public readonly Fighter Defender;
        public readonly ContextSkill Skill;
        public readonly float Damage;
        public readonly bool Guarded;
        public readonly bool Defeated;

        public ContextHitInfo(Fighter attacker, Fighter defender, ContextSkill skill, float damage, bool guarded, bool defeated)
        {
            Attacker = attacker;
            Defender = defender;
            Skill = skill;
            Damage = damage;
            Guarded = guarded;
            Defeated = defeated;
        }
    }

    /// <summary>
    /// Парная сессия (этап 10Г): клинч, контроль со спины, партер — единственный владелец позиций, ролей и навыков
    /// обоих бойцов, пока они в контакте. Одна сессия на пару: вторая, несовместимая, открыться не может.
    /// Тикает симуляция (60 Гц) после тиков бойцов: навыки выбираются нажатием (PairedState), здесь — исполнение.
    /// Любой выход контролируемый: оттолкнуть, сбить, передать в бросок, встать; IK, ввод и кинематика очищаются.
    /// </summary>
    public sealed class PairSession
    {
        private sealed class Execution
        {
            public ContextSkill Skill;
            public Fighter Owner;
            public int Frame;
        }

        private readonly HashSet<ContextSkill> usedOnce = new HashSet<ContextSkill>();
        private readonly Dictionary<Fighter, int> guardLeft = new Dictionary<Fighter, int>();
        private Execution controllerAction;
        private Execution defenderAction;
        private float anchorX;
        private bool transitioning;
        private ThreatKind interruptedKind;

        private PairSession(ContextGraph graph, Fighter controller, Fighter defender, ContextNode node, int id)
        {
            Graph = graph;
            Controller = controller;
            Defender = defender;
            Id = id;
            SetNode(node);
        }

        public ContextGraph Graph { get; }
        public Fighter Controller { get; private set; }
        public Fighter Defender { get; private set; }
        public int Id { get; }
        public ContextNode Node { get; private set; }
        public ContextNodeInfo NodeInfo { get; private set; }
        public int FramesInNode { get; private set; }
        public int OffensiveCount { get; private set; }
        public bool Ended { get; private set; }

        /// <summary>Чем была угроза, на которую сейчас отвечают (цепочка контратак).</summary>
        public ThreatKind Threat { get; private set; }

        /// <summary>Сколько раз в этой цепочке инициатива переходила к другому.</summary>
        public int Reversals { get; private set; }

        /// <summary>Сколько кадров осталось до разрыва по времени узла.</summary>
        public int FramesLeft => Mathf.Max(0, NodeInfo.maxFrames - FramesInNode);


        /// <summary>Открыть сессию: оба бойца переходят в PairedState. false — один из них уже в паре.</summary>
        public static bool Begin(ContextGraph graph, Fighter controller, Fighter defender, ContextNode node) =>
            Begin(graph, controller, defender, node, ThreatKind.Any);

        public static bool Begin(ContextGraph graph, Fighter controller, Fighter defender, ContextNode node, ThreatKind threat)
        {
            if (graph == null || controller == null || defender == null || controller.Session != null || defender.Session != null)
                return false;
            if (!graph.TryGetNode(node, out _))
                return false;

            var session = new PairSession(graph, controller, defender, node, controller.SimulationFrame) { Threat = threat };
            controller.Session = session;
            defender.Session = session;
            session.anchorX = controller.Motor.Position.x;
            controller.Motor.SetFacing(Facing(controller, defender));
            if (session.NodeInfo.ground)
                session.anchorX = defender.Motor.Position.x - Facing(controller, defender) * session.NodeInfo.distance;
            controller.Combo.Reset();
            defender.Combo.Reset();
            controller.StateMachine.ChangeState(FighterStateId.Paired);
            defender.StateMachine.ChangeState(FighterStateId.Paired);
            session.Place();
            controller.RaisePairStarted(session);
            defender.RaisePairStarted(session);
            return true;
        }

        public ContextRole RoleOf(Fighter fighter) => fighter == Controller ? ContextRole.Controller : ContextRole.Defender;

        public Fighter OpponentOf(Fighter fighter) => fighter == Controller ? Defender : Controller;

        /// <summary>Что сейчас идёт у бойца (своё действие) — для анимации и панели.</summary>
        public bool TryGetAction(Fighter fighter, out ContextSkill skill, out int frame, out bool isOwner)
        {
            var own = fighter == Controller ? controllerAction : defenderAction;
            var other = fighter == Controller ? defenderAction : controllerAction;
            var action = own ?? other; // своё действие важнее чужого
            skill = action?.Skill;
            frame = action?.Frame ?? 0;
            isOwner = action != null && action == own;
            return action != null;
        }

        /// <summary>
        /// Что даёт кнопка бойцу сейчас и почему, если нельзя. Источник правды для панели, ввода и ИИ.
        /// </summary>
        public ContextSkill Offer(Fighter fighter, FighterButtons slot, out string unavailable)
        {
            unavailable = null;
            var role = RoleOf(fighter);
            var graph = GraphOf(fighter);
            var skill = graph.Find(Node, role, slot);
            if (skill == null)
            {
                var elsewhere = graph.FindElsewhere(Node, role, slot);
                if (elsewhere != null && Graph.TryGetNode(elsewhere.node, out var where))
                {
                    unavailable = $"нужна позиция: {where.displayName}";
                    return elsewhere;
                }

                unavailable = "не назначено";
                return null;
            }

            var own = role == ContextRole.Controller ? controllerAction : defenderAction;
            if (own != null || transitioning)
                unavailable = "идёт приём";
            else if (role == ContextRole.Controller && defenderAction != null && defenderAction.Skill.interrupts)
                unavailable = "соперник вырывается";
            else if (role == ContextRole.Defender && Node == ContextNode.CounterOffer && controllerAction == null)
                unavailable = "ждите ответа соперника";
            else if (role == ContextRole.Defender && controllerAction != null &&
                     (!skill.interrupts || controllerAction.Frame < controllerAction.Skill.defenseWindowStart ||
                      controllerAction.Frame >= controllerAction.Skill.defenseWindowFrames))
                unavailable = controllerAction.Frame < controllerAction.Skill.defenseWindowStart ? "рано" : "окно закрыто";
            else if (skill.threat != ThreatKind.Any && skill.threat != Threat)
                unavailable = $"только против удара {ThreatName(skill.threat)}";
            else if (skill.result == ContextResult.ReverseRoles && Node == ContextNode.CounterOffer && Reversals >= Graph.maxReversals)
                unavailable = "лимит перехватов";
            else if (skill.oncePerSession && usedOnce.Contains(skill))
                unavailable = "уже использовано";
            else if (skill.offensive && OffensiveCount >= Graph.maxOffensiveActions)
                unavailable = "лимит действий";
            else if (fighter.Resources.Stamina < CostOf(skill))
                unavailable = "мало выносливости";
            return skill;
        }

        public float CostOf(ContextSkill skill) =>
            skill.staminaCost * (skill.offensive ? 1f + Graph.costGrowth * OffensiveCount : 1f)
                              * (skill.result == ContextResult.ReverseRoles && Node == ContextNode.CounterOffer
                                  ? 1f + Graph.reversalCostGrowth * Reversals : 1f);

        /// <summary>
        /// Граф бойца: свои навыки (у бойца с посохом — свои контратаки), если в нём есть текущий узел;
        /// иначе — граф сессии (например, защитник без клинча в своём стиле защищается навыками графа сессии).
        /// </summary>
        public ContextGraph GraphOf(Fighter fighter)
        {
            var own = fighter.Style != null ? fighter.Style.contextGraph : null;
            return own != null && own.TryGetNode(Node, out _) ? own : Graph;
        }

        private static string ThreatName(ThreatKind kind) =>
            kind == ThreatKind.Hand ? "рукой" : kind == ThreatKind.Leg ? "ногой" : kind == ThreatKind.Weapon ? "оружием" : "";

        /// <summary>Нажатие кнопки в паре. false и причина — навык недоступен (нажатие расходуется, ничего не происходит).</summary>
        public bool TryChoose(Fighter fighter, FighterButtons slot, out string unavailable)
        {
            var skill = Offer(fighter, slot, out unavailable);
            if (skill == null || unavailable != null)
                return false;
            if (!fighter.Resources.TrySpendStamina(CostOf(skill)))
            {
                unavailable = "мало выносливости";
                return false;
            }

            if (skill.oncePerSession)
                usedOnce.Add(skill);
            var action = new Execution { Skill = skill, Owner = fighter };
            if (RoleOf(fighter) == ContextRole.Controller)
            {
                if (skill.offensive)
                    OffensiveCount++;
                controllerAction = action;
            }
            else
            {
                if (skill.interrupts && controllerAction != null)
                {
                    interruptedKind = controllerAction.Skill.kind;
                    controllerAction = null; // успел в окне — навык контролирующего прерван
                }
                defenderAction = action;
            }

            return true;
        }

        /// <summary>Кадр сессии. onHit — удары навыков (симуляция: эффекты, hitstop).</summary>
        public void Tick(Action<ContextHitInfo> onHit)
        {
            if (Ended)
                return;

            // Кто-то вне пары (KO, баг) — контролируемый выход.
            if (!(Controller.StateMachine.Current is PairedState) || !(Defender.StateMachine.Current is PairedState))
            {
                Finish(ContextResult.EndPush, null);
                return;
            }

            FramesInNode++;
            foreach (var f in new[] { Controller, Defender })
            {
                if (guardLeft.TryGetValue(f, out var g) && g > 0)
                    guardLeft[f] = g - 1;
            }

            // Защитник первым: его навык может прервать навык контролирующего.
            if (Advance(ref defenderAction, onHit) || Ended)
                return;
            if (Advance(ref controllerAction, onHit) || Ended)
                return;

            if (FramesInNode >= NodeInfo.maxFrames && controllerAction == null && defenderAction == null)
            {
                Finish(NodeInfo.ground ? ContextResult.EndStandUp : ContextResult.EndPush, null);
                return;
            }

            Place();
        }

        /// <summary>Шаг исполнения; true — сессия закончилась или узел сменился (кадр прерван).</summary>
        private bool Advance(ref Execution action, Action<ContextHitInfo> onHit)
        {
            if (action == null)
                return false;

            action.Frame++;
            var skill = action.Skill;
            var owner = action.Owner;
            var target = OpponentOf(owner);

            if (skill.hitFrames != null && skill.damagePerHit > 0f)
            {
                foreach (var hf in skill.hitFrames)
                {
                    if (hf != action.Frame)
                        continue;
                    var guarded = guardLeft.TryGetValue(target, out var g) && g > 0;
                    var damage = skill.damagePerHit * (guarded ? 0.5f : 1f);
                    var defeated = target.ReceiveContextHit(damage);
                    onHit?.Invoke(new ContextHitInfo(owner, target, skill, damage, guarded, defeated));
                    if (defeated)
                    {
                        Finish(ContextResult.EndGround, skill, defeatedTarget: target);
                        return true;
                    }
                }
            }

            if (skill.result == ContextResult.Transition)
                transitioning = true;

            if (action.Frame < skill.durationFrames)
                return false;

            action = null;
            transitioning = false;
            switch (skill.result)
            {
                case ContextResult.Continue:
                    if (skill.guardFrames > 0)
                        guardLeft[owner] = skill.guardFrames;
                    return false;
                case ContextResult.Transition:
                    var behind = skill.nextNode == ContextNode.BackControl && Node != ContextNode.BackControl;
                    var front = Node == ContextNode.BackControl && skill.nextNode == ContextNode.ClinchControl;
                    SetNode(skill.nextNode);
                    if (behind)
                        SwapSides(); // контролирующий обошёл защитника
                    else if (front)
                        anchorX = Controller.Motor.Position.x; // защитник развернулся лицом — двигается только он
                    Place();
                    return true;
                case ContextResult.ReverseRoles:
                    if (Node == ContextNode.CounterOffer)
                    {
                        // Перехват инициативы: теперь отвечает другой — на то, чем его только что пытались достать.
                        Reversals++;
                        Threat = interruptedKind;
                    }
                    (Controller, Defender) = (Defender, Controller);
                    controllerAction = null;
                    defenderAction = null;
                    FramesInNode = 0;
                    OffensiveCount = 0;
                    if (NodeInfo.ground)
                        anchorX = Defender.Motor.Position.x - Facing(Controller, Defender) * NodeInfo.distance;
                    else
                        anchorX = Controller.Motor.Position.x;
                    Place();
                    return true;
                default:
                    Finish(skill.result, skill);
                    return true;
            }
        }

        /// <summary>Зашёл за спину: контролирующий оказывается с другой стороны защитника (стороны меняются).</summary>
        private void SwapSides()
        {
            var facing = Facing(Controller, Defender);
            anchorX = Defender.Motor.Position.x + facing * NodeInfo.distance;
            // Контролирующий смотрит в спину защитнику; защитник не разворачивается.
            Controller.Motor.SetFacing(-facing);
        }

        private void SetNode(ContextNode node)
        {
            Node = node;
            Graph.TryGetNode(node, out var info);
            NodeInfo = info;
            FramesInNode = 0;
        }

        /// <summary>Позиции обоих по узлу: контролирующий — якорь, защитник — на дистанции узла в сторону взгляда.</summary>
        private void Place()
        {
            var facing = Controller.Motor.Facing;
            var x = anchorX;
            // Заход за спину / возврат лицом: контролирующий плавно обходит защитника за время навыка (без телепорта).
            if (controllerAction != null && controllerAction.Skill.result == ContextResult.Transition &&
                (controllerAction.Skill.nextNode == ContextNode.BackControl) != (Node == ContextNode.BackControl))
            {
                var t = Mathf.Clamp01(controllerAction.Frame / (float)controllerAction.Skill.durationFrames);
                Graph.TryGetNode(controllerAction.Skill.nextNode, out var next);
                var target = anchorX + facing * (NodeInfo.distance + next.distance);
                x = Mathf.Lerp(anchorX, target, Mathf.SmoothStep(0f, 1f, t));
                Controller.Motor.SetPosition(x, 0f);
                Defender.Motor.SetPosition(anchorX + facing * NodeInfo.distance, 0f);
                return;
            }

            Controller.Motor.SetPosition(x, 0f);
            Defender.Motor.SetPosition(anchorX + facing * NodeInfo.distance, 0f);
            if (!NodeInfo.ground && Node == ContextNode.ClinchControl)
                Defender.Motor.SetFacing(-facing);
        }

        private static int Facing(Fighter from, Fighter to) => to.Motor.Position.x >= from.Motor.Position.x ? 1 : -1;

        /// <summary>Конец сессии: каждому — понятное состояние; ввод, кинематика, позиции — под управление бойцов.</summary>
        private void Finish(ContextResult result, ContextSkill skill, Fighter defeatedTarget = null)
        {
            if (Ended)
                return;
            Ended = true;
            var controller = Controller;
            var defender = Defender;
            controller.Session = null;
            defender.Session = null;
            var facing = Facing(controller, defender);

            if (defeatedTarget != null)
            {
                var other = OpponentOf(defeatedTarget);
                defeatedTarget.StateMachine.Get<DefeatedState>().Setup(alreadyDown: NodeInfo.ground);
                defeatedTarget.StateMachine.ChangeState(FighterStateId.Defeated);
                ExitStanding(other, NodeInfo.ground);
                controller.RaisePairFinished(this, ContextResult.EndGround);
                defender.RaisePairFinished(this, ContextResult.EndGround);
                return;
            }

            switch (result)
            {
                case ContextResult.HandOffThrow when skill != null && skill.throwData != null:
                    controller.StateMachine.ChangeState(FighterStateId.Idle);
                    defender.StateMachine.ChangeState(FighterStateId.Idle);
                    controller.Motor.SetFacing(facing);
                    controller.BeginThrow(defender, skill.throwData, false);
                    break;
                case ContextResult.EndGround:
                    defender.StateMachine.Get<KnockdownState>().Setup(30, 0f, facing, fromSweep: false);
                    defender.StateMachine.ChangeState(FighterStateId.Knockdown);
                    ExitStanding(controller, true);
                    break;
                case ContextResult.EndStandUp:
                    ExitStanding(controller, true);
                    ExitStanding(defender, true);
                    break;
                case ContextResult.EndKnockdown:
                    defender.StateMachine.Get<KnockdownState>().Setup(defender.Stats.sweepKnockdownFrames, 0.3f, facing, fromSweep: true);
                    defender.StateMachine.ChangeState(FighterStateId.Knockdown);
                    defender.NotifyKnockedDown();
                    controller.StateMachine.ChangeState(FighterStateId.Idle);
                    break;
                default: // EndPush: оба отлетают и на миг скованы
                    const float push = 0.5f;
                    var frames = controller.Stats.throwTechStunFrames;
                    controller.StateMachine.Get<BlockstunState>().Setup(frames, push, -facing, false);
                    controller.StateMachine.ChangeState(FighterStateId.Blockstun);
                    defender.StateMachine.Get<BlockstunState>().Setup(frames, push, facing, false);
                    defender.StateMachine.ChangeState(FighterStateId.Blockstun);
                    break;
            }

            controller.RaisePairFinished(this, result);
            defender.RaisePairFinished(this, result);
        }

        private static void ExitStanding(Fighter fighter, bool fromGround)
        {
            fighter.StateMachine.ChangeState(fromGround ? FighterStateId.GetUp : FighterStateId.Idle);
        }

        /// <summary>Принудительно закрыть (новый раунд, F5).</summary>
        public void Abort() => Finish(ContextResult.EndPush, null);
    }
}
