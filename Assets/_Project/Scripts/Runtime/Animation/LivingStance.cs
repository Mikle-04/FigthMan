using PutMastera.Core;
using PutMastera.Fighters;
using PutMastera.Fighters.States;
using UnityEngine;

namespace PutMastera.Animation
{
    /// <summary>
    /// «Живая стойка»: дыхание и перенос веса поверх позы аниматора — боец не стоит столбом, даже если клип стойки статичен.
    ///  — дыхание: цикл ~3,7 с, грудь ±1,2°, плечи приподнимаются, таз чуть опускается на вдохе;
    ///  — перенос веса: цикл ~2,3 с, таз ±1,2 см вдоль линии стойки и ±0,6 см поперёк, грудь доворачивается навстречу;
    ///  — руки «дышат» вместе с плечами (±1°), со сдвигом фазы.
    /// Только визуальный скелет: корень, хитбоксы и симуляция не меняются. Работает после позы и инерционной поправки,
    /// до IK (стопы остаются на месте — их держит FootGrounding). Время — время боя: в стоп-кадре замирает.
    /// Сила — FighterAnimationSet.livingStance (у героя меньше: его клип стойки уже покачивается); в ударе слой гаснет.
    /// </summary>
    [DefaultExecutionOrder(50)]
    [RequireComponent(typeof(Animator))]
    public sealed class LivingStance : MonoBehaviour
    {
        [SerializeField] private Fighter fighter;
        [SerializeField] private FightSimulation simulation;
        [Tooltip("Общая сила слоя (умножается на значение из набора анимаций).")]
        [Range(0f, 2f)] [SerializeField] private float strength = 1f;

        [Header("Дыхание")]
        [SerializeField] private float breathSeconds = 3.7f;
        [SerializeField] private float chestDegrees = 1.2f;
        [SerializeField] private float shoulderDegrees = 1f;
        [SerializeField] private float hipsDrop = 0.004f;

        [Header("Перенос веса")]
        [SerializeField] private float swaySeconds = 2.3f;
        [SerializeField] private float swayAlong = 0.012f;
        [SerializeField] private float swayAcross = 0.006f;
        [SerializeField] private float chestYawDegrees = 1.2f;

        private Transform hips, spine, chest, leftShoulder, rightShoulder, leftArm, rightArm;
        private FighterAnimationDriver driver;
        private float weight;
        private float phase;
        private float lastFrame;

        private void Awake()
        {
            var animator = GetComponent<Animator>();
            driver = GetComponent<FighterAnimationDriver>();
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            chest = animator.GetBoneTransform(HumanBodyBones.UpperChest);
            if (chest == null)
                chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            leftShoulder = animator.GetBoneTransform(HumanBodyBones.LeftShoulder);
            rightShoulder = animator.GetBoneTransform(HumanBodyBones.RightShoulder);
            leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            rightArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            // У бойцов разные фазы: не дышат и не качаются в унисон.
            phase = Mathf.Abs(transform.root.name.GetHashCode() % 1000) / 1000f * 10f;
        }

        private void LateUpdate()
        {
            if (fighter == null || fighter.StateMachine == null || simulation == null || hips == null || chest == null)
                return;
            if (!simulation.SmoothAnimation)
            {
                weight = 0f;
                return;
            }

            var frame = simulation.RenderFrame;
            var delta = Mathf.Clamp((frame - lastFrame) / FightSimulation.FramesPerSecond, 0f, 0.1f);
            lastFrame = frame;

            var set = driver != null ? driver.AnimationSet : null;
            var target = TargetWeight(fighter.StateMachine.Current) * strength * (set != null ? set.livingStance : 1f);
            // К удару слой гаснет быстро (не мешает траектории), возвращается плавно.
            weight = Mathf.Lerp(weight, target, 1f - Mathf.Exp(-(target < weight ? 14f : 4f) * delta));
            if (weight < 0.005f)
                return;

            var time = frame / FightSimulation.FramesPerSecond + phase;
            var breath = Mathf.Sin(time * Mathf.PI * 2f / breathSeconds);
            var sway = Mathf.Sin(time * Mathf.PI * 2f / swaySeconds);
            var swaySide = Mathf.Sin(time * Mathf.PI * 2f / swaySeconds + 1.3f);

            // Оси — в пространстве модели: вперёд — куда смотрит боец, вправо — поперёк стойки.
            var right = transform.right;
            var forward = transform.forward;
            var up = transform.up;

            hips.position += (forward * (sway * swayAlong) + right * (swaySide * swayAcross) - up * (Mathf.Max(0f, breath) * hipsDrop)) * weight;
            Rotate(chest, right, -breath * chestDegrees * weight);       // вдох — грудь раскрывается
            Rotate(spine, right, breath * chestDegrees * 0.35f * weight);
            Rotate(chest, up, -sway * chestYawDegrees * weight);         // грудь доворачивается навстречу тазу
            var lift = (breath * 0.5f + 0.5f) * shoulderDegrees * weight;
            Rotate(leftShoulder, forward, -lift);
            Rotate(rightShoulder, forward, lift);
            var arms = Mathf.Sin(time * Mathf.PI * 2f / breathSeconds - 0.6f) * weight;
            Rotate(leftArm, right, arms);
            Rotate(rightArm, right, arms);
        }

        private static void Rotate(Transform bone, Vector3 axis, float degrees)
        {
            if (bone != null)
                bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
        }

        /// <summary>В стойке, шаге, приседе и блоке — полностью; в оглушении блока — слабо; в ударах, бросках и лёжа — нет.</summary>
        private static float TargetWeight(FighterState state)
        {
            switch (state)
            {
                case IdleState _:
                case WalkState _:
                case CrouchState _:
                case BlockState _:
                    return 1f;
                case BlockstunState _:
                case PairedState _:
                    return 0.4f;
                default:
                    return 0f;
            }
        }
    }
}
