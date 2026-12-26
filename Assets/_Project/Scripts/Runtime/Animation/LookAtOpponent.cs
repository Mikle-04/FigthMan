using PutMastera.Fighters;
using PutMastera.Fighters.States;
using UnityEngine;

namespace PutMastera.Animation
{
    /// <summary>
    /// Боец смотрит на соперника: после анимации доворачивает грудь, шею и голову к голове соперника.
    /// Доля поворота на каждую кость и пределы — чтобы стойка (развёрнутый боком корпус) сохранялась,
    /// а взгляд был на противника. Висит на корне манекена.
    /// </summary>
    [DefaultExecutionOrder(90)]
    [RequireComponent(typeof(Animator))]
    public sealed class LookAtOpponent : MonoBehaviour
    {
        [SerializeField] private Fighter fighter;
        [Tooltip("Сколько от нужного поворота берут грудь / шея / голова (в сумме ≈ 1 — голова смотрит прямо на соперника).")]
        [SerializeField] private Vector3 yawShare = new Vector3(0.15f, 0.35f, 0.5f);
        [SerializeField] private float maxYaw = 50f;
        [SerializeField] private float maxPitch = 25f;
        [SerializeField] private float blendSpeed = 8f;

        private Transform chest, neck, head, leftShoulder, rightShoulder;
        private float weight;
        private float smoothYaw, smoothPitch;

        private void Awake()
        {
            var animator = GetComponent<Animator>();
            chest = animator.GetBoneTransform(HumanBodyBones.UpperChest);
            if (chest == null)
                chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            leftShoulder = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            rightShoulder = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        }

        private void LateUpdate()
        {
            if (fighter == null || fighter.StateMachine == null || fighter.Opponent == null || head == null)
                return;

            var allowed = Allows(fighter.StateMachine.Current);
            weight = Mathf.Lerp(weight, allowed ? 1f : 0f, 1f - Mathf.Exp(-blendSpeed * Time.deltaTime));
            if (weight < 0.01f)
                return;

            var target = fighter.Opponent.Motor.VisualPosition + Vector3.up * 1.55f;
            var toTarget = target - head.position;

            // Куда «смотрит» грудь сейчас: перпендикуляр к линии плеч.
            var shoulders = rightShoulder.position - leftShoulder.position;
            var bodyForward = Vector3.Cross(shoulders, Vector3.up);
            var flatTarget = Vector3.ProjectOnPlane(toTarget, Vector3.up);
            if (bodyForward.sqrMagnitude < 1e-6f || flatTarget.sqrMagnitude < 1e-6f)
                return;

            // Соперник за спиной (разворот в подсечке, круговой удар): взгляд плавно отпускается. Раньше на переходе
            // через 180° угол менял знак, и голова за кадр перебрасывалась с +50° на −50°.
            var angle = Vector3.SignedAngle(bodyForward, flatTarget, Vector3.up);
            var inFront = Mathf.InverseLerp(150f, 95f, Mathf.Abs(angle));
            var follow = 1f - Mathf.Exp(-14f * Time.deltaTime);
            smoothYaw = Mathf.Lerp(smoothYaw, Mathf.Clamp(angle, -maxYaw, maxYaw) * inFront, follow);
            smoothPitch = Mathf.Lerp(smoothPitch,
                Mathf.Clamp(-Mathf.Atan2(toTarget.y, flatTarget.magnitude) * Mathf.Rad2Deg, -maxPitch, maxPitch) * inFront, follow);
            var yaw = smoothYaw * weight;
            var pitch = smoothPitch * weight;

            Rotate(chest, yaw * yawShare.x, 0f, shoulders);
            Rotate(neck, yaw * yawShare.y, pitch * 0.4f, shoulders);
            Rotate(head, yaw * yawShare.z, pitch * 0.6f, shoulders);
        }

        private static void Rotate(Transform bone, float yaw, float pitch, Vector3 shoulders)
        {
            if (bone == null)
                return;
            var rotation = Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(pitch, shoulders.normalized);
            bone.rotation = rotation * bone.rotation;
        }

        private static bool Allows(FighterState state) =>
            !(state is ThrownState || state is ThrowingState || state is KnockdownState || state is GetUpState ||
              state is DefeatedState || state is HitstunState || state is ParriedState || state is GuardBrokenState ||
              state is PairedState);
    }
}
