using PutMastera.Fighters;
using PutMastera.Fighters.States;
using UnityEngine;

namespace PutMastera.Animation
{
    /// <summary>
    /// Стопы на полу: после анимации (драйвер) — двухзвенный IK ног.
    ///  — опорная стопа фиксируется в мире, пока стоит на полу (нет скольжения),
    ///  — стопа не проваливается в пол;
    ///  — отпущенная стопа не перескакивает к анимации, а доезжает до неё плавно (смещение гаснет за ~0,15 с),
    ///    и новая фиксация начинается там, где стопа сейчас показана. Раньше отпускание давало скачок до 22 см за кадр.
    /// Отключается в воздухе, в бросках, лёжа и при подъёме. Висит на корне манекена.
    /// </summary>
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(Animator))]
    public sealed class FootGrounding : MonoBehaviour
    {
        [SerializeField] private Fighter fighter;
        [Tooltip("Насколько выше обычной высоты лодыжки стопа ещё считается стоящей на полу, м.")]
        [SerializeField] private float plantTolerance = 0.04f;
        [Tooltip("Если анимация увела стопу дальше этого от точки фиксации — отпускаем, м.")]
        [SerializeField] private float releaseDistance = 0.22f;
        [Tooltip("Разворот модели быстрее этого (градусов за кадр) отпускает стопы, чтобы ноги не перекручивало.")]
        [SerializeField] private float releaseTurnDegrees = 1.5f;
        [SerializeField] private float blendSpeed = 10f;
        [Tooltip("Как быстро отпущенная стопа доезжает до анимации (1/с): 18 — почти вся разница за 0,15 с.")]
        [SerializeField] private float releaseSpeed = 18f;

        private sealed class Leg
        {
            public Transform Upper, Lower, Foot;
            public float AnkleHeight;
            public bool Locked;
            public Vector3 LockPosition;
            public float Weight;
            /// <summary>Насколько показанная стопа смещена от анимации (мир). В фиксации — до точки фиксации, после — гаснет.</summary>
            public Vector3 Offset;
        }

        private Leg[] legs;
        private Quaternion lastRotation;
        private PutMastera.Core.FightSimulation simulation;
        private float lastRenderFrame;

        private void Awake()
        {
            var animator = GetComponent<Animator>();
            legs = new[]
            {
                MakeLeg(animator, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot),
                MakeLeg(animator, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot),
            };
            lastRotation = transform.rotation;
            simulation = FindAnyObjectByType<PutMastera.Core.FightSimulation>();
        }

        /// <summary>Шаг времени боя: в стоп-кадре (hitstop) поза замирает — стопы тоже не доезжают и не плывут.</summary>
        private float FightDeltaTime()
        {
            if (simulation == null)
                return Time.deltaTime;
            var frame = simulation.RenderFrame;
            var delta = Mathf.Clamp((frame - lastRenderFrame) / PutMastera.Core.FightSimulation.FramesPerSecond, 0f, 0.1f);
            lastRenderFrame = frame;
            return delta;
        }

        private Leg MakeLeg(Animator animator, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones foot)
        {
            var leg = new Leg
            {
                Upper = animator.GetBoneTransform(upper),
                Lower = animator.GetBoneTransform(lower),
                Foot = animator.GetBoneTransform(foot),
            };
            // Модель в сцене стоит в стойке на полу — отсюда высота лодыжки над полом.
            leg.AnkleHeight = leg.Foot != null ? Mathf.Max(0.02f, leg.Foot.position.y - transform.position.y) : 0.08f;
            return leg;
        }

        private void LateUpdate()
        {
            if (fighter == null || fighter.StateMachine == null || legs == null)
                return;

            var active = AllowsGrounding(fighter.StateMachine.Current) && fighter.Motor.IsGrounded;
            var turning = Quaternion.Angle(lastRotation, transform.rotation) > releaseTurnDegrees;
            lastRotation = transform.rotation;
            var floor = fighter.Motor.Position.y;
            var deltaTime = FightDeltaTime();
            var blend = 1f - Mathf.Exp(-blendSpeed * deltaTime);
            var release = Mathf.Exp(-releaseSpeed * deltaTime);

            foreach (var leg in legs)
            {
                if (leg.Foot == null)
                    continue;

                var animated = leg.Foot.position;
                var ground = floor + leg.AnkleHeight;
                var onFloor = animated.y < ground + plantTolerance;

                if (!active || !onFloor || turning)
                {
                    leg.Locked = false;
                }
                else if (!leg.Locked)
                {
                    // Фиксируем там, где стопа показана сейчас (анимация + ещё не погасшее смещение), — без скачка.
                    leg.Locked = true;
                    var shown = animated + leg.Offset;
                    leg.LockPosition = new Vector3(shown.x, ground, shown.z);
                }
                else if (HorizontalDistance(leg.LockPosition, animated) > releaseDistance)
                {
                    leg.Locked = false;
                }

                if (leg.Locked)
                    leg.Offset = leg.LockPosition - animated;
                else
                    leg.Offset *= release;
                if (!active && leg.Weight < 0.01f)
                    leg.Offset = Vector3.zero;

                var target = animated + leg.Offset;
                if (active)
                    target.y = Mathf.Max(target.y, ground);

                leg.Weight = Mathf.Lerp(leg.Weight, active ? 1f : 0f, blend);
                TwoBoneIK.Solve(leg.Upper, leg.Lower, leg.Foot, target, leg.Weight);
            }
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        private static bool AllowsGrounding(FighterState state) =>
            !(state is ThrownState || state is ThrowingState || state is KnockdownState || state is GetUpState ||
              state is DefeatedState || state is JumpState || state is PairedState); // в паре позу ведёт сессия
    }
}
