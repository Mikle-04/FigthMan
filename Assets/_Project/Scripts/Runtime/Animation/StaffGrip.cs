using PutMastera.Fighters;
using PutMastera.Fighters.States;
using UnityEngine;

namespace PutMastera.Animation
{
    /// <summary>
    /// Хват посоха двумя руками: посох — меш модели, жёстко на правой кисти; левая рука после анимации
    /// подтягивается к точке хвата (двухзвенный IK). В оглушениях, падениях и бросках левая рука свободна.
    /// Ось посоха берётся из меша (bindpose), поэтому совпадает с Blender. Висит на корне манекена.
    /// </summary>
    [DefaultExecutionOrder(95)]
    [RequireComponent(typeof(Animator))]
    public sealed class StaffGrip : MonoBehaviour
    {
        public const string StaffMeshName = "Staff_Mesh";

        [SerializeField] private Fighter fighter;
        [Tooltip("Левая рука — на столько дальше правой по посоху к рабочему концу, м (как STAFF_GRIP в Blender).")]
        [SerializeField] private float gripDistance = 0.45f;
        [SerializeField] private float blendSpeed = 12f;

        private Transform rightHand, leftUpper, leftLower, leftHand, leftMiddle;
        private Vector3 gripLocal;
        private bool ready;
        private float weight;

        private void Awake()
        {
            var animator = GetComponent<Animator>();
            rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            leftUpper = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            leftLower = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            leftMiddle = animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
            ready = rightHand != null && leftHand != null && TryFindGrip(out gripLocal);
        }

        /// <summary>Точка хвата в пространстве правой кисти: ось посоха — самая длинная сторона границ меша.</summary>
        private bool TryFindGrip(out Vector3 grip)
        {
            grip = Vector3.zero;
            foreach (var skin in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skin.name != StaffMeshName || skin.sharedMesh == null)
                    continue;

                var index = System.Array.IndexOf(skin.bones, rightHand);
                var bindposes = skin.sharedMesh.bindposes;
                if (index < 0 || index >= bindposes.Length)
                    return false;

                var bounds = skin.sharedMesh.bounds;
                var e = bounds.extents;
                var axis = e.x >= e.y && e.x >= e.z ? new Vector3(e.x, 0, 0) : e.y >= e.z ? new Vector3(0, e.y, 0) : new Vector3(0, 0, e.z);
                var a = bindposes[index].MultiplyPoint3x4(bounds.center + axis);
                var b = bindposes[index].MultiplyPoint3x4(bounds.center - axis);
                // Рабочий конец — дальний от кисти; кулак — ближайшая к началу кисти точка оси.
                var tip = a.sqrMagnitude > b.sqrMagnitude ? a : b;
                var butt = tip == a ? b : a;
                var dir = (tip - butt).normalized;
                var fist = butt + dir * Vector3.Dot(-butt, dir);
                grip = fist + dir * gripDistance;
                return true;
            }

            return false;
        }

        private void LateUpdate()
        {
            if (!ready || fighter == null || fighter.StateMachine == null)
                return;

            var active = Allows(fighter.StateMachine.Current);
            weight = Mathf.Lerp(weight, active ? 1f : 0f, 1f - Mathf.Exp(-blendSpeed * Time.deltaTime));
            if (weight < 0.01f)
                return;

            // IK ведёт запястье: точка хвата минус смещение запястье → кулак в текущей позе.
            var fist = leftMiddle != null ? Vector3.Lerp(leftHand.position, leftMiddle.position, 0.6f) : leftHand.position;
            var target = rightHand.TransformPoint(gripLocal) - (fist - leftHand.position);
            TwoBoneIK.Solve(leftUpper, leftLower, leftHand, target, weight);
        }

        private static bool Allows(FighterState state) =>
            !(state is HitstunState || state is ParriedState || state is GuardBrokenState || state is ThrownState ||
              state is KnockdownState || state is GetUpState || state is DefeatedState);
    }
}
