using PutMastera.Fighters;
using PutMastera.Fighters.States;
using UnityEngine;

namespace PutMastera.Animation
{
    /// <summary>
    /// Захват в броске: после анимации кисти бросающего держат соперника — передняя за грудь (ворот),
    /// задняя за пояс. Двухзвенный IK рук, пока соперник в руках (до кадра отпускания); затем руки
    /// плавно возвращаются к анимации. Клипы бросков сделаны без соперника, поэтому без этого руки
    /// хватали бы воздух. Висит на корне манекена (после анимации обоих бойцов).
    /// </summary>
    [DefaultExecutionOrder(96)]
    [RequireComponent(typeof(Animator))]
    public sealed class ThrowGrip : MonoBehaviour
    {
        [SerializeField] private Fighter fighter;
        [Tooltip("Насколько точка хвата вынесена из кости соперника к бросающему (толщина тела), м.")]
        [SerializeField] private float bodySurface = 0.12f;
        [SerializeField] private float blendSpeed = 18f;

        private Transform leftUpper, leftLower, leftHand, leftMiddle;
        private Transform rightUpper, rightLower, rightHand, rightMiddle;
        private float weight;
        private Fighter target;
        private Transform targetChest, targetHips;

        private void Awake()
        {
            var animator = GetComponent<Animator>();
            leftUpper = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            leftLower = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            leftMiddle = animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
            rightUpper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            rightLower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            rightMiddle = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        }

        private void LateUpdate()
        {
            if (fighter == null || fighter.StateMachine == null || leftHand == null || rightHand == null)
                return;

            var holding = fighter.StateMachine.Current is ThrowingState throwing && throwing.Target != null &&
                          throwing.Throw != null && throwing.FramesInState <= throwing.Throw.releaseFrame;
            if (holding)
                Bind(((ThrowingState)fighter.StateMachine.Current).Target, clinch: false);

            // Клинч (этап 10Г): контролирующий держит соперника за шею и грудь; в партере руки свободны (ведёт клип).
            var session = fighter.Session;
            if (!holding && fighter.StateMachine.Current is PairedState && session != null &&
                session.Controller == fighter && !session.NodeInfo.ground)
            {
                holding = true;
                Bind(session.Defender, clinch: true);
            }

            weight = Mathf.Lerp(weight, holding ? 1f : 0f, 1f - Mathf.Exp(-blendSpeed * Time.deltaTime));
            if (weight < 0.01f || targetChest == null || targetHips == null)
                return;

            Reach(leftUpper, leftLower, leftHand, leftMiddle, Surface(targetChest));
            Reach(rightUpper, rightLower, rightHand, rightMiddle, Surface(targetHips));
        }

        private bool boundClinch;

        private void Bind(Fighter opponent, bool clinch)
        {
            if (opponent == target && clinch == boundClinch && targetChest != null)
                return;
            target = opponent;
            boundClinch = clinch;
            Animator animator = null;
            foreach (var candidate in opponent.GetComponentsInChildren<Animator>(false))
            {
                if (candidate.isActiveAndEnabled && candidate.isHuman)
                {
                    animator = candidate;
                    break;
                }
            }

            if (animator == null)
                return;
            // Бросок: грудь (ворот) и пояс. Клинч: шея и грудь.
            targetChest = animator.GetBoneTransform(clinch ? HumanBodyBones.Neck : HumanBodyBones.UpperChest);
            if (targetChest == null)
                targetChest = animator.GetBoneTransform(HumanBodyBones.Chest);
            targetHips = animator.GetBoneTransform(clinch ? HumanBodyBones.UpperChest : HumanBodyBones.Hips);
        }

        /// <summary>Точка на поверхности тела соперника со стороны бросающего.</summary>
        private Vector3 Surface(Transform bone)
        {
            var toMe = Vector3.ProjectOnPlane(fighter.Motor.VisualPosition - bone.position, Vector3.up);
            return bone.position + (toMe.sqrMagnitude > 1e-6f ? toMe.normalized * bodySurface : Vector3.zero);
        }

        /// <summary>IK ведёт запястье: точка хвата минус смещение запястье → кулак в текущей позе.</summary>
        private void Reach(Transform upper, Transform lower, Transform hand, Transform middle, Vector3 grip)
        {
            var fist = middle != null ? Vector3.Lerp(hand.position, middle.position, 0.6f) : hand.position;
            TwoBoneIK.Solve(upper, lower, hand, grip - (fist - hand.position), weight);
        }
    }
}
