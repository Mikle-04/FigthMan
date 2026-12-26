using PutMastera.Core;
using PutMastera.Fighters;
using PutMastera.Fighters.States;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace PutMastera.Animation
{
    /// <summary>
    /// Анимация бойца на Playables с ручным временем: каждый кадр отрисовки время клипа вычисляется
    /// из симуляции (состояние, номер кадра, фазы MoveData). Поэтому:
    ///  — удар в анимации совпадает с активными кадрами логики;
    ///  — в hitstop поза замирает сама (кадры симуляции стоят);
    ///  — Root Motion не используется: бойца двигает FighterMotor.
    /// Два слоя: всё тело и верх тела (маска Avatar) — например, ноги в приседе, руки в блоке.
    /// Плавная анимация (FightSimulation.SmoothAnimation, F3): переходы — инерционные (PoseInertializer), клип удара
    /// играется от trimIn до trimOut по плавной кривой времени. Выключено — прежние смешивание и ломаная.
    /// Висит на корне модели манекена (там Animator с Humanoid Avatar). После него — LookAtOpponent и FootGrounding.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class FighterAnimationDriver : MonoBehaviour
    {
        [SerializeField] private Fighter fighter;
        [SerializeField] private FightSimulation simulation;
        [SerializeField] private FighterAnimationSet animationSet;
        [Tooltip("Переход между клипами по умолчанию, кадры симуляции (у разных состояний — своё время, см. BlendFor).")]
        [SerializeField] private float blendFrames = 5f;

        /// <summary>Что играть в этом кадре: всё тело и, при необходимости, верх тела поверх.</summary>
        private struct Pose
        {
            public AnimationClip Clip;
            public float Time;
            public AnimationClip Upper;
            public float UpperTime;

            public Pose(AnimationClip clip, float time, AnimationClip upper = null, float upperTime = 0f)
            {
                Clip = clip;
                Time = time;
                Upper = upper;
                UpperTime = upperTime;
            }
        }

        /// <summary>Слой с плавным переходом между двумя клипами.</summary>
        private sealed class CrossfadeLayer
        {
            private readonly PlayableGraph graph;
            private readonly AnimationClipPlayable[] slots = new AnimationClipPlayable[2];
            private readonly AnimationClip[] clips = new AnimationClip[2];
            private int active = -1;
            private float blendStart;
            private float blendLength;

            public CrossfadeLayer(PlayableGraph graph)
            {
                this.graph = graph;
                Mixer = AnimationMixerPlayable.Create(graph, 2);
            }

            public AnimationMixerPlayable Mixer { get; }

            public AnimationClip Current => active >= 0 ? clips[active] : null;

            /// <summary>Возвращает true, если в этом кадре начался новый клип (или тот же перезапущен).</summary>
            public bool Show(AnimationClip clip, float normalized, bool restart, float renderFrame, float blend)
            {
                var started = active < 0 || clip != clips[active] || (restart && !clip.isLooping);
                if (started)
                    Start(clip, renderFrame, blend);

                slots[active].SetTime(normalized * clip.length);

                var other = 1 - active;
                var hasPrevious = slots[other].IsValid();
                var weight = !hasPrevious || blendLength <= 0f ? 1f : Mathf.Clamp01((renderFrame - blendStart) / blendLength);
                Mixer.SetInputWeight(active, weight);
                if (hasPrevious)
                    Mixer.SetInputWeight(other, 1f - weight);
                return started;
            }

            private void Start(AnimationClip clip, float renderFrame, float blend)
            {
                var next = active < 0 ? 0 : 1 - active;
                if (slots[next].IsValid())
                {
                    graph.Disconnect(Mixer, next);
                    slots[next].Destroy();
                }

                var playable = AnimationClipPlayable.Create(graph, clip);
                playable.SetApplyFootIK(false);
                playable.SetApplyPlayableIK(false);
                graph.Connect(playable, 0, Mixer, next);

                slots[next] = playable;
                clips[next] = clip;
                active = next;
                blendStart = renderFrame;
                blendLength = blend;
            }
        }

        private Animator animator;
        private PlayableGraph graph;
        private AnimationLayerMixerPlayable layers;
        private CrossfadeLayer body;
        private CrossfadeLayer upper;
        private float upperWeight;
        private PoseInertializer inertializer;
        private bool wasSmooth;
        private bool hadUpper;
        private float lastRootYaw;

        private FighterState lastState;
        private int lastFramesInState;
        private float lastRenderFrame;
        private float walkPhase;

        private FighterAnimationSet.MoveAnimation attackAnimation;
        private bool hasAttackAnimation;

        public AnimationClip CurrentClip => body?.Current;
        public float CurrentNormalizedTime { get; private set; }
        public FighterAnimationSet AnimationSet => animationSet;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            graph = PlayableGraph.Create($"{name} Fighter Animation");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "Fighter", animator);

            body = new CrossfadeLayer(graph);
            upper = new CrossfadeLayer(graph);
            layers = AnimationLayerMixerPlayable.Create(graph, 2);
            graph.Connect(body.Mixer, 0, layers, 0);
            graph.Connect(upper.Mixer, 0, layers, 1);
            layers.SetInputWeight(0, 1f);
            layers.SetInputWeight(1, 0f);
            layers.SetLayerMaskFromAvatarMask(1, UpperBodyMask());
            output.SetSourcePlayable(layers);
            graph.Play();
            inertializer = new PoseInertializer(animator);
        }

        private void OnEnable() => inertializer?.Reset();

        private void OnDestroy()
        {
            if (graph.IsValid())
                graph.Destroy();
        }

        private void LateUpdate()
        {
            if (fighter == null || fighter.StateMachine == null || animationSet == null || simulation == null)
                return;

            var state = fighter.StateMachine.Current;
            var previousState = lastState;
            var renderFrame = simulation.RenderFrame;
            var restarted = state != lastState || state.FramesInState < lastFramesInState;
            if (restarted)
                OnStateStarted(state);

            AdvanceWalkPhase(state, renderFrame - lastRenderFrame);
            lastRenderFrame = renderFrame;

            var pose = Resolve(state);
            lastState = state;
            lastFramesInState = state.FramesInState;
            if (pose.Clip == null)
                return;

            CurrentNormalizedTime = pose.Time;
            var smooth = simulation.SmoothAnimation;
            if (smooth != wasSmooth)
            {
                wasSmooth = smooth;
                inertializer.Reset();
            }

            if (smooth)
            {
                // Клипы переключаются сразу, плавность даёт инерционная поправка поверх готовой позы (до IK).
                var blend = SmoothBlendFor(state, previousState);
                var switched = body.Show(pose.Clip, pose.Time, restarted, renderFrame, 0f);
                if (pose.Upper != null)
                    switched |= upper.Show(pose.Upper, pose.UpperTime, restarted, renderFrame, 0f);
                switched |= hadUpper != (pose.Upper != null);
                hadUpper = pose.Upper != null;
                upperWeight = hadUpper ? 1f : 0f;
                layers.SetInputWeight(1, upperWeight);
                lastBlendFrame = renderFrame;

                graph.Evaluate(0f);
                // Модель мгновенно развернули (после броска за спину): поза меняется вместе с корнем,
                // инерционная поправка в локальных осях костей дала бы оборот тела на месте — не гасим.
                var rootYaw = transform.eulerAngles.y;
                if (Mathf.Abs(Mathf.DeltaAngle(rootYaw, lastRootYaw)) > 60f)
                    inertializer.Reset();
                lastRootYaw = rootYaw;
                inertializer.Apply(renderFrame, switched, blend);
                return;
            }

            var legacyBlend = BlendFor(state);
            body.Show(pose.Clip, pose.Time, restarted, renderFrame, legacyBlend);

            if (pose.Upper != null)
                upper.Show(pose.Upper, pose.UpperTime, restarted, renderFrame, legacyBlend);
            hadUpper = pose.Upper != null;

            // Вес верхнего слоя тоже меняется плавно — по времени боя, чтобы замирать в hitstop.
            var step = legacyBlend > 0f ? Mathf.Abs(renderFrame - lastBlendFrame) / legacyBlend : 1f;
            upperWeight = Mathf.MoveTowards(upperWeight, pose.Upper != null ? 1f : 0f, step);
            lastBlendFrame = renderFrame;
            layers.SetInputWeight(1, upperWeight);

            graph.Evaluate(0f);
        }

        /// <summary>
        /// Время гашения инерционной поправки, кадры боя, по тому, куда и откуда переходим:
        /// реакция на удар — почти сразу (читается попадание); вход в удар — не дольше замаха (к первому активному кадру
        /// конечность уже на своей траектории); серия удар → удар — коротко; возврат в стойку — длинно и мягко.
        /// </summary>
        private static float SmoothBlendFor(FighterState state, FighterState from)
        {
            switch (state)
            {
                case HitstunState _:
                case BlockstunState _:
                case ParriedState _:
                case GuardBrokenState _:
                    return 2f;
                case ThrownState _:
                case ThrowingState _:
                    return 3f;
                case AttackState attack:
                    if (from is AttackState)
                        return 3f;
                    return attack.Move != null ? Mathf.Clamp(attack.Move.startupFrames - 1, 2, 4) : 3f;
                case ParryState _:
                case BlockState _:
                case GrabState _:
                case DodgeState _:
                case DashState _:
                    return 3f;
                case KnockdownState _:
                case DefeatedState _:
                case GetUpState _:
                case JumpState _:
                    return 4f;
                case IdleState _:
                case WalkState _:
                case CrouchState _:
                    // Из реакции — дольше: клип реакции ещё не вернулся в стойку, остаток гасится здесь.
                    return from is HitstunState || from is BlockstunState ? 8f : from is BlockState || from is ParryState ? 5f : 7f;
                default:
                    return 5f;
            }
        }

        private float lastBlendFrame;

        /// <summary>Начало нового состояния: для удара выбираем вариант клипа по дистанции до соперника.</summary>
        private void OnStateStarted(FighterState state)
        {
            hasAttackAnimation = false;
            if (state is AttackState attack && attack.Move != null)
            {
                var distance = fighter.Opponent != null
                    ? Mathf.Abs(fighter.Opponent.Motor.Position.x - fighter.Motor.Position.x)
                    : 0f;
                hasAttackAnimation = animationSet.TryGetMove(attack.Move, distance, out attackAnimation);
            }
        }

        /// <summary>
        /// Шаг идёт по пройденному расстоянию: скорость клипа (средняя скорость корпуса в нём) подгоняется
        /// под скорость бойца — ноги не скользят. Время боя, поэтому в hitstop шаг замирает.
        /// </summary>
        private void AdvanceWalkPhase(FighterState state, float renderFrames)
        {
            if (!(state is WalkState walk) || renderFrames <= 0f)
                return;

            var clip = WalkClip(walk);
            if (clip == null)
                return;

            var clipSpeed = clip.averageSpeed.magnitude;
            var rate = clipSpeed > 0.05f ? Mathf.Abs(fighter.Motor.VelocityX) / clipSpeed : 1f;
            walkPhase = Mathf.Repeat(walkPhase + renderFrames / FightSimulation.FramesPerSecond * rate / clip.length, 1f);
        }

        private AnimationClip WalkClip(WalkState walk) =>
            walk.RelativeDirection >= 0 ? Pick(animationSet.walkForward, animationSet.idle) : Pick(animationSet.walkBackward, animationSet.idle);

        /// <summary>Время перехода под тип состояния: реакции — резко, стойки — мягко.</summary>
        private float BlendFor(FighterState state)
        {
            switch (state)
            {
                case HitstunState _:
                case BlockstunState _:
                case ParriedState _:
                case GuardBrokenState _:
                case ThrownState _:
                case ThrowingState _:
                    return 2f;
                case AttackState _:
                case ParryState _:
                case DodgeState _:
                case DashState _:
                case GrabState _:
                case BlockState _:
                    return 3f;
                case KnockdownState _:
                case DefeatedState _:
                case GetUpState _:
                case JumpState _:
                    return 4f;
                case IdleState _:
                case WalkState _:
                case CrouchState _:
                    return 6f;
                default:
                    return blendFrames;
            }
        }

        private Pose Resolve(FighterState state)
        {
            var set = animationSet;
            var stats = fighter.Stats;
            // Непрерывный номер кадра в состоянии: 0 — первый кадр, с той же интерполяцией, что у позиции.
            var frame = Mathf.Max(0f, state.FramesInState - 1 + simulation.RenderAlpha);
            var seconds = frame / FightSimulation.FramesPerSecond;
            var fightSeconds = simulation.RenderFrame / FightSimulation.FramesPerSecond;
            var crouch = Pick(set.crouch, set.idle);

            switch (state)
            {
                case AttackState attack when attack.Move != null && hasAttackAnimation:
                {
                    // Клипы без разметки (свои, сделанные сразу под кадры приёма) играются как раньше.
                    var t = simulation.SmoothAnimation && (attackAnimation.trimOut > 0f || attackAnimation.trimIn > 0f)
                        ? AnimationTiming.MoveSmoothNormalizedTime(attack.Move, frame, attackAnimation.trimIn, attackAnimation.launch,
                            attackAnimation.impactStart, attackAnimation.impactEnd, attackAnimation.trimOut)
                        : AnimationTiming.MoveNormalizedTime(attack.Move, frame, attackAnimation.impactStart, attackAnimation.impactEnd);
                    if (!attackAnimation.upperBodyOnly)
                        return new Pose(attackAnimation.clip, t);
                    // Удар только руками поверх стойки: из приседа — ноги в приседе.
                    var stance = attack.IsLowProfile ? crouch : set.idle;
                    return new Pose(stance, Loop(stance, fightSeconds), attackAnimation.clip, t);
                }

                case WalkState walk:
                    return WithUpperStance(new Pose(WalkClip(walk), walkPhase), fightSeconds);

                case CrouchState _:
                    return WithUpperStance(new Pose(crouch, Loop(crouch, fightSeconds)), fightSeconds);

                case JumpState _:
                    return Stretched(Pick(set.jump, set.idle), frame, stats.preJumpFrames + stats.jumpAirFrames + stats.landingFrames);

                case DashState dash:
                {
                    // Рывок — один шаг-выпад на всё действие (а не петля шага в родном темпе под скользящим корпусом).
                    var dashClip = dash.IsBack
                        ? Pick(set.dashBack, set.dash, set.walkBackward, set.idle)
                        : Pick(set.dash, set.walkForward, set.idle);
                    float dashFrames = stats.dashFrames + stats.dashRecoveryFrames;
                    var dashPose = simulation.SmoothAnimation
                        ? new Pose(dashClip, AnimationTiming.StretchedNormalizedTime(frame, dashFrames))
                        : Stretched(dashClip, frame, dashFrames);
                    return WithUpperStance(dashPose, fightSeconds);
                }

                case DodgeState dodge:
                    return Spanned(Pick(dodge.IsForward ? set.dodgeForward : set.dodgeBack, set.idle), frame,
                        stats.dodgeFrames + stats.dodgeRecoveryFrames);

                case BlockState block:
                {
                    var guard = Pick(set.block, set.idle);
                    // Короткая петля блока (0,2 с) — это дрожь рук 5 раз в секунду: в плавном режиме держим позу,
                    // жизнь ей даёт слой LivingStance.
                    var guardTime = simulation.SmoothAnimation && guard != null && guard.isLooping && guard.length < 0.5f
                        ? 0f
                        : Hold(guard, seconds);
                    // В приседе: ноги — присед, руки — блок (верхний слой).
                    return block.IsLowProfile
                        ? new Pose(crouch, Loop(crouch, fightSeconds), guard, guardTime)
                        : new Pose(guard, guardTime);
                }

                case BlockstunState blockstun:
                {
                    var hitClip = Pick(set.blockHit, set.block, set.idle);
                    var t = Reaction(hitClip, frame, frame + blockstun.RemainingFrames);
                    return blockstun.IsLowProfile
                        ? new Pose(crouch, Loop(crouch, fightSeconds), hitClip, t)
                        : new Pose(hitClip, t);
                }

                case ParryState parry:
                {
                    var parryClip = Pick(set.parry, set.block, set.idle);
                    var t = Stretch(parryClip, frame, stats.parryTotalFrames);
                    return parry.IsLowProfile
                        ? new Pose(crouch, Loop(crouch, fightSeconds), parryClip, t)
                        : new Pose(parryClip, t);
                }

                case ParriedState parried:
                    return Stretched(Pick(set.stagger, set.hitHigh, set.idle), frame, frame + parried.RemainingFrames);

                case GuardBrokenState broken:
                    return Stretched(Pick(set.guardBroken, set.stagger, set.hitHigh, set.idle), frame, frame + broken.RemainingFrames);

                case HitstunState hitstun:
                {
                    var reaction = HitReaction(hitstun);
                    return new Pose(reaction, Reaction(reaction, frame, frame + hitstun.RemainingFrames));
                }

                case DefeatedState defeated:
                {
                    // Добит броском — уже лежит; иначе падает из стойки.
                    var clip = defeated.AlreadyDown ? Pick(set.knockdown, set.defeated, set.idle) : Pick(set.defeated, set.hitHigh, set.idle);
                    return new Pose(clip, Hold(clip, seconds));
                }

                case GrabState grab when grab.Throw != null:
                    return Stretched(Pick(set.grab, set.block, set.idle), frame, grab.Throw.grabStartupFrames + grab.Throw.whiffRecoveryFrames);

                case ThrowingState throwing when throwing.Throw != null:
                    // Парный клип броска важнее общего клипа набора.
                    return Stretched(Pick(throwing.Throw.attackerClip,
                            throwing.Throw.throwsBehind ? set.throwBack : set.throwForward, set.throwForward, set.grab, set.idle),
                        frame, throwing.Throw.TotalAttackerFrames);

                case ThrownState thrown when thrown.Thrower != null && thrown.Thrower.StateMachine.Current is ThrowingState by && by.Throw != null:
                    // Синхронно с бросающим: клип брошенного растянут до кадра отпускания.
                    return Stretched(Pick(by.Throw.defenderClip, set.thrown, set.hitHigh, set.idle), frame, by.Throw.releaseFrame);

                case KnockdownState down:
                {
                    var clip = down.FromSweep ? Pick(set.sweptDown, set.knockdown, set.defeated, set.idle) : Pick(set.knockdown, set.defeated, set.idle);
                    return new Pose(clip, Hold(clip, seconds));
                }

                case GetUpState _:
                    return Spanned(Pick(set.getUp, set.idle), frame, stats.getUpFrames);

                case ClinchEnterState _ when fighter.Style != null && fighter.Style.contextGraph != null:
                {
                    var graph = fighter.Style.contextGraph;
                    return Stretched(Pick(graph.enterClip, set.grab, set.block, set.idle), frame, graph.enterStartupFrames + graph.enterWhiffFrames);
                }

                case PairedState paired when paired.Session != null:
                    return PairedPose(paired.Session, fightSeconds);

                default:
                    return new Pose(set.idle, Loop(set.idle, fightSeconds));
            }
        }

        /// <summary>
        /// Парный контекст (этап 10Г): поза узла по роли (клинч — держит / держат; партер — на коленях / лежит),
        /// поверх — клип навыка у владельца и у того, по кому он идёт; у ударов в партере — только верх тела.
        /// Время навыка — кадры сессии (60 Гц), с той же интерполяцией, что у позиций.
        /// </summary>
        private Pose PairedPose(PairSession session, float fightSeconds)
        {
            var set = animationSet;
            var controller = session.RoleOf(fighter) == Data.ContextRole.Controller;
            var node = session.NodeInfo;
            var fallback = node.ground ? (controller ? set.crouch : set.knockdown) : (controller ? set.grab : set.stagger);
            var hold = Pick(controller ? node.controllerHold : node.defenderHold, fallback, set.block, set.idle);
            var basePose = new Pose(hold, Hold(hold, fightSeconds));

            if (!session.TryGetAction(fighter, out var skill, out var actionFrame, out var isOwner))
                return basePose;
            var clip = isOwner ? skill.ownerClip : skill.targetClip;
            if (clip == null)
                return basePose;

            var f = Mathf.Max(0f, actionFrame - 1 + simulation.RenderAlpha);
            var repeats = isOwner ? Mathf.Max(1, skill.ownerClipRepeats) : 1;
            var t = repeats > 1
                ? Mathf.Repeat(f / skill.durationFrames * repeats, 1f)
                : Stretch(clip, f, skill.durationFrames);
            return isOwner && skill.ownerUpperBodyOnly
                ? new Pose(hold, Hold(hold, fightSeconds), clip, t)
                : new Pose(clip, t);
        }

        /// <summary>Ноги из клипа передвижения, руки и корпус — стойка набора (если задана).</summary>
        private Pose WithUpperStance(Pose legs, float fightSeconds)
        {
            var upperClip = animationSet.upperBodyStance;
            if (upperClip == null)
                return legs;
            legs.Upper = upperClip;
            legs.UpperTime = Loop(upperClip, fightSeconds);
            return legs;
        }

        /// <summary>Реакция по месту и силе попадания: в приседе — своя, тяжёлый — отбрасывает, высокий — в голову, иначе — в корпус.</summary>
        private AnimationClip HitReaction(HitstunState hitstun)
        {
            var set = animationSet;
            if (hitstun.IsLowProfile)
                return Pick(set.hitLow, set.hitBody, set.hitHigh, set.idle);
            if (hitstun.HitWeight >= Combat.AttackWeight.Heavy)
                return Pick(set.hitHeavy, set.hitBody, set.hitHigh, set.idle);
            // По зоне контакта (этап 10В), а не по заявленной высоте удара.
            switch (hitstun.Zone)
            {
                case Combat.HitZone.Head:
                    return Pick(set.hitHigh, set.hitBody, set.idle);
                case Combat.HitZone.Legs:
                    return Pick(set.hitLegs, set.hitBody, set.hitHigh, set.idle);
                default:
                    return Pick(set.hitBody, set.hitHigh, set.idle);
            }
        }

        /// <summary>Маска верхнего слоя: корпус, голова, руки, кисти. Ноги и корень — от нижнего слоя.</summary>
        private static AvatarMask UpperBodyMask()
        {
            var mask = new AvatarMask();
            for (var part = AvatarMaskBodyPart.Root; part < AvatarMaskBodyPart.LastBodyPart; part++)
                mask.SetHumanoidBodyPartActive(part, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers, true);
            return mask;
        }

        private static AnimationClip Pick(params AnimationClip[] options)
        {
            foreach (var clip in options)
            {
                if (clip != null)
                    return clip;
            }

            return null;
        }

        private static float Loop(AnimationClip clip, float seconds) =>
            clip != null ? AnimationTiming.LoopNormalizedTime(seconds, clip.length) : 0f;

        private static float Hold(AnimationClip clip, float seconds) =>
            clip == null ? 0f
            : clip.isLooping ? AnimationTiming.LoopNormalizedTime(seconds, clip.length)
            : AnimationTiming.HoldNormalizedTime(seconds, clip.length);

        private static float Stretch(AnimationClip clip, float frame, float durationFrames) =>
            clip != null && clip.isLooping
                ? AnimationTiming.LoopNormalizedTime(frame / FightSimulation.FramesPerSecond, clip.length)
                : AnimationTiming.StretchedNormalizedTime(frame, durationFrames);

        /// <summary>
        /// Разовое действие (уклон, подъём): в плавном режиме на его кадры ложится только участок клипа с самим движением
        /// (FighterAnimationSet.spans), а не весь клип с ожиданием до и после.
        /// </summary>
        private Pose Spanned(AnimationClip clip, float frame, float durationFrames)
        {
            if (clip != null && !clip.isLooping && simulation.SmoothAnimation && animationSet.TryGetSpan(clip, out var start, out var end))
                return new Pose(clip, Mathf.Lerp(start, end, AnimationTiming.StretchedNormalizedTime(frame, durationFrames)));
            return Stretched(clip, frame, durationFrames);
        }

        /// <summary>Реакция на удар: в плавном режиме — быстрый пик и неторопливый возврат (если клип размечен), иначе — растянуть.</summary>
        private float Reaction(AnimationClip clip, float frame, float stunFrames)
        {
            var peak = simulation.SmoothAnimation ? animationSet.ReactionPeak(clip) : 0f;
            return peak > 0f && clip != null && !clip.isLooping
                ? AnimationTiming.ReactionNormalizedTime(frame, stunFrames, clip.length, peak)
                : Stretch(clip, frame, stunFrames);
        }

        private static Pose Stretched(AnimationClip clip, float frame, float durationFrames) =>
            new Pose(clip, Stretch(clip, frame, durationFrames));
    }
}
