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
    /// Висит на корне модели манекена (там Animator с Humanoid Avatar).
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class FighterAnimationDriver : MonoBehaviour
    {
        [SerializeField] private Fighter fighter;
        [SerializeField] private FightSimulation simulation;
        [SerializeField] private FighterAnimationSet animationSet;
        [Tooltip("Длительность перехода между клипами, кадры симуляции.")]
        [SerializeField] private float blendFrames = 5f;

        private Animator animator;
        private PlayableGraph graph;
        private AnimationMixerPlayable mixer;
        private readonly AnimationClipPlayable[] slots = new AnimationClipPlayable[2];
        private readonly AnimationClip[] slotClips = new AnimationClip[2];
        private int active = -1;
        private float blendStartFrame;
        private FighterState lastState;
        private int lastFramesInState;

        public AnimationClip CurrentClip => active >= 0 ? slotClips[active] : null;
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
            mixer = AnimationMixerPlayable.Create(graph, 2);
            output.SetSourcePlayable(mixer);
            graph.Play();
        }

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
            var (clip, normalized) = Resolve(state);
            if (clip == null)
                return;

            // Новый клип — или тот же, но действие началось заново (джеб после джеба).
            var restarted = state != lastState || state.FramesInState < lastFramesInState;
            if (active < 0 || clip != slotClips[active] || (restarted && !clip.isLooping))
                StartClip(clip);
            lastState = state;
            lastFramesInState = state.FramesInState;

            CurrentNormalizedTime = normalized;
            slots[active].SetTime(normalized * clip.length);

            var other = 1 - active;
            var hasPrevious = slots[other].IsValid();
            var weight = !hasPrevious || blendFrames <= 0f
                ? 1f
                : Mathf.Clamp01((simulation.RenderFrame - blendStartFrame) / blendFrames);
            mixer.SetInputWeight(active, weight);
            if (hasPrevious)
                mixer.SetInputWeight(other, 1f - weight);

            graph.Evaluate(0f);
        }

        private void StartClip(AnimationClip clip)
        {
            var next = active < 0 ? 0 : 1 - active;
            if (slots[next].IsValid())
            {
                graph.Disconnect(mixer, next);
                slots[next].Destroy();
            }

            var playable = AnimationClipPlayable.Create(graph, clip);
            playable.SetApplyFootIK(false);
            playable.SetApplyPlayableIK(false);
            graph.Connect(playable, 0, mixer, next);

            slots[next] = playable;
            slotClips[next] = clip;
            active = next;
            blendStartFrame = simulation.RenderFrame;
        }

        private (AnimationClip clip, float normalized) Resolve(FighterState state)
        {
            var set = animationSet;
            var stats = fighter.Stats;
            // Непрерывный номер кадра в состоянии: 0 — первый кадр, с той же интерполяцией, что у позиции.
            var frame = Mathf.Max(0f, state.FramesInState - 1 + simulation.RenderAlpha);
            var seconds = frame / FightSimulation.FramesPerSecond;
            var fightSeconds = simulation.RenderFrame / FightSimulation.FramesPerSecond;

            switch (state)
            {
                case AttackState attack when attack.Move != null && set.TryGetMove(attack.Move, out var move):
                    return (move.clip, AnimationTiming.MoveNormalizedTime(attack.Move, frame, move.impactStart, move.impactEnd));

                case WalkState walk:
                    return Loop(walk.RelativeDirection >= 0 ? Pick(set.walkForward, set.idle) : Pick(set.walkBackward, set.idle), fightSeconds);

                case CrouchState _:
                    return Loop(Pick(set.crouch, set.idle), fightSeconds);

                case JumpState _:
                    return Stretch(Pick(set.jump, set.idle), frame, stats.preJumpFrames + stats.jumpAirFrames + stats.landingFrames);

                case DashState _:
                    return Stretch(Pick(set.dash, set.walkForward, set.idle), frame, stats.dashFrames + stats.dashRecoveryFrames);

                case DodgeState dodge:
                    return Stretch(Pick(dodge.IsForward ? set.dodgeForward : set.dodgeBack, set.idle), frame,
                        stats.dodgeFrames + stats.dodgeRecoveryFrames);

                case BlockState block:
                    return Hold(block.IsLowProfile ? Pick(set.crouchBlock, set.block, set.idle) : Pick(set.block, set.idle), seconds);

                case BlockstunState blockstun:
                    return Stretch(Pick(set.blockHit, blockstun.IsLowProfile ? set.crouchBlock : set.block, set.idle), frame,
                        frame + blockstun.RemainingFrames);

                case ParryState _:
                    return Stretch(Pick(set.parry, set.block, set.idle), frame, stats.parryTotalFrames);

                case ParriedState parried:
                    return Stretch(Pick(set.stagger, set.hitHigh, set.idle), frame, frame + parried.RemainingFrames);

                case GuardBrokenState broken:
                    return Stretch(Pick(set.guardBroken, set.stagger, set.hitHigh, set.idle), frame, frame + broken.RemainingFrames);

                case HitstunState hitstun:
                    return Stretch(hitstun.IsLowProfile ? Pick(set.hitLow, set.hitHigh, set.idle) : Pick(set.hitHigh, set.idle),
                        frame, frame + hitstun.RemainingFrames);

                case DefeatedState defeated:
                    // Добит броском — уже лежит; иначе падает из стойки.
                    return Hold(defeated.AlreadyDown ? Pick(set.knockdown, set.defeated, set.idle) : Pick(set.defeated, set.hitHigh, set.idle), seconds);

                case GrabState grab when grab.Throw != null:
                    return Stretch(Pick(set.grab, set.block, set.idle), frame, grab.Throw.grabStartupFrames + grab.Throw.whiffRecoveryFrames);

                case ThrowingState throwing when throwing.Throw != null:
                    // Парный клип броска важнее общего клипа набора.
                    return Stretch(Pick(throwing.Throw.attackerClip,
                            throwing.Throw.throwsBehind ? set.throwBack : set.throwForward, set.throwForward, set.grab, set.idle),
                        frame, throwing.Throw.TotalAttackerFrames);

                case ThrownState thrown when thrown.Thrower != null && thrown.Thrower.StateMachine.Current is ThrowingState by && by.Throw != null:
                    // Синхронно с бросающим: клип брошенного растянут до кадра отпускания.
                    return Stretch(Pick(by.Throw.defenderClip, set.thrown, set.hitHigh, set.idle), frame, by.Throw.releaseFrame);

                case KnockdownState down:
                    return Hold(down.FromSweep ? Pick(set.sweptDown, set.knockdown, set.defeated, set.idle)
                        : Pick(set.knockdown, set.defeated, set.idle), seconds);

                case GetUpState _:
                    return Stretch(Pick(set.getUp, set.idle), frame, stats.getUpFrames);

                default:
                    return Loop(set.idle, fightSeconds);
            }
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

        private static (AnimationClip, float) Loop(AnimationClip clip, float seconds) =>
            (clip, clip != null ? AnimationTiming.LoopNormalizedTime(seconds, clip.length) : 0f);

        private static (AnimationClip, float) Stretch(AnimationClip clip, float frame, float durationFrames) =>
            (clip, clip != null && clip.isLooping
                ? AnimationTiming.LoopNormalizedTime(frame / FightSimulation.FramesPerSecond, clip.length)
                : AnimationTiming.StretchedNormalizedTime(frame, durationFrames));

        private static (AnimationClip, float) Hold(AnimationClip clip, float seconds) =>
            (clip, clip != null && clip.isLooping
                ? AnimationTiming.LoopNormalizedTime(seconds, clip.length)
                : AnimationTiming.HoldNormalizedTime(seconds, clip != null ? clip.length : 0f));
    }
}
