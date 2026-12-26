using PutMastera.Combat;
using PutMastera.Fighters;
using UnityEngine;

namespace PutMastera.Animation
{
    /// <summary>
    /// Где сейчас визуально бьющая конечность (этап 10В) — для замера ошибки контакта и отладки.
    /// Только презентация: на исход боя не влияет. Берётся активная модель бойца (человек или манекен).
    /// </summary>
    public static class StrikePoint
    {
        public static bool TryGet(Fighter fighter, StrikingLimb limb, out Vector3 position)
        {
            position = default;
            if (fighter == null || limb == StrikingLimb.None)
                return false;

            Animator animator = null;
            foreach (var candidate in fighter.GetComponentsInChildren<Animator>(false))
            {
                if (candidate.isActiveAndEnabled && candidate.isHuman)
                {
                    animator = candidate;
                    break;
                }
            }

            if (animator == null)
                return false;

            if (limb == StrikingLimb.Weapon)
                return TryWeaponTip(animator, out position);

            var bone = animator.GetBoneTransform(Bone(limb));
            if (bone == null)
                return false;
            position = bone.position;
            return true;
        }

        /// <summary>Кончик бьющей конечности: кость + вынос вперёд (кулак ≈ 8 см от запястья, стопа ≈ 12 см от голеностопа).</summary>
        public static bool TryGetTip(Fighter fighter, StrikingLimb limb, out Vector3 tip)
        {
            if (!TryGet(fighter, limb, out tip))
                return false;
            tip.x += fighter.Motor.Facing * TipOffset(limb);
            return true;
        }

        public static float TipOffset(StrikingLimb limb)
        {
            switch (limb)
            {
                case StrikingLimb.LeftHand:
                case StrikingLimb.RightHand:
                    return 0.08f;
                case StrikingLimb.LeftFoot:
                case StrikingLimb.RightFoot:
                    return 0.12f;
                case StrikingLimb.Weapon:
                    return 0f;
                default:
                    return 0.06f;
            }
        }

        /// <summary>
        /// Зазор визуального контакта: расстояние от кончика конечности до зоны тела, куда засчитан удар (0 — кончик в зоне).
        /// Это и есть «удар визуально дошёл до цели».
        /// </summary>
        public static float Gap(Vector3 tip, Combat.CombatBox zone)
        {
            var dx = Mathf.Max(0f, Mathf.Abs(tip.x - zone.Center.x) - zone.HalfSize.x);
            var dy = Mathf.Max(0f, Mathf.Abs(tip.y - zone.Center.y) - zone.HalfSize.y);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        private static HumanBodyBones Bone(StrikingLimb limb)
        {
            switch (limb)
            {
                case StrikingLimb.LeftHand: return HumanBodyBones.LeftHand;
                case StrikingLimb.RightHand: return HumanBodyBones.RightHand;
                case StrikingLimb.LeftElbow: return HumanBodyBones.LeftLowerArm;
                case StrikingLimb.RightElbow: return HumanBodyBones.RightLowerArm;
                case StrikingLimb.LeftKnee: return HumanBodyBones.LeftLowerLeg;
                case StrikingLimb.RightKnee: return HumanBodyBones.RightLowerLeg;
                case StrikingLimb.LeftFoot: return HumanBodyBones.LeftFoot;
                default: return HumanBodyBones.RightFoot;
            }
        }

        /// <summary>Рабочий конец посоха: дальний от кисти конец меша Staff_Mesh (ось — по bindpose, как в StaffGrip).</summary>
        private static bool TryWeaponTip(Animator animator, out Vector3 position)
        {
            position = default;
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            foreach (var skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            {
                if (skin.name != StaffGrip.StaffMeshName || skin.sharedMesh == null)
                    continue;
                var index = System.Array.IndexOf(skin.bones, hand);
                if (index < 0 || index >= skin.sharedMesh.bindposes.Length)
                    return false;
                var bounds = skin.sharedMesh.bounds;
                var e = bounds.extents;
                var axis = e.x >= e.y && e.x >= e.z ? new Vector3(e.x, 0, 0) : e.y >= e.z ? new Vector3(0, e.y, 0) : new Vector3(0, 0, e.z);
                var bind = skin.sharedMesh.bindposes[index];
                var a = bind.MultiplyPoint3x4(bounds.center + axis);
                var b = bind.MultiplyPoint3x4(bounds.center - axis);
                position = hand.TransformPoint(a.sqrMagnitude > b.sqrMagnitude ? a : b);
                return true;
            }

            return false;
        }
    }
}
