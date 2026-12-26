using UnityEngine;

namespace PutMastera.Animation
{
    /// <summary>
    /// Аналитический двухзвенный IK (бедро → голень → стопа, плечо → предплечье → кисть).
    /// Сохраняет плоскость сгиба из текущей позы (колено сгибается туда же, куда в анимации)
    /// и мировой поворот конечного звена (стопа не «выворачивается»).
    /// </summary>
    public static class TwoBoneIK
    {
        public static void Solve(Transform upper, Transform lower, Transform end, Vector3 target, float weight)
        {
            if (weight <= 0f || upper == null || lower == null || end == null)
                return;

            var endRotation = end.rotation;
            var a = upper.position;
            var b = lower.position;
            var c = end.position;
            target = Vector3.Lerp(c, target, Mathf.Clamp01(weight));

            var upperLength = (b - a).magnitude;
            var lowerLength = (c - b).magnitude;
            var toTarget = target - a;
            if (toTarget.sqrMagnitude < 1e-8f || upperLength < 1e-5f || lowerLength < 1e-5f)
                return;

            var dir = toTarget.normalized;
            var reach = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(upperLength - lowerLength) + 1e-4f, upperLength + lowerLength - 1e-4f);

            // Направление сгиба — куда сейчас смещено колено от прямой «бедро → стопа».
            var chord = c - a;
            var pole = (b - a) - Vector3.Project(b - a, chord.sqrMagnitude > 1e-8f ? chord : dir);
            pole = Vector3.ProjectOnPlane(pole, dir);
            if (pole.sqrMagnitude < 1e-8f)
                pole = Vector3.ProjectOnPlane(Vector3.forward, dir);
            pole.Normalize();

            // Теорема косинусов: угол в бедре.
            var cosA = Mathf.Clamp((upperLength * upperLength + reach * reach - lowerLength * lowerLength) / (2f * upperLength * reach), -1f, 1f);
            var sinA = Mathf.Sqrt(1f - cosA * cosA);
            var knee = a + dir * (upperLength * cosA) + pole * (upperLength * sinA);

            upper.rotation = Quaternion.FromToRotation(b - a, knee - a) * upper.rotation;
            var newKnee = lower.position;
            var newEnd = end.position;
            lower.rotation = Quaternion.FromToRotation(newEnd - newKnee, a + dir * reach - newKnee) * lower.rotation;
            end.rotation = endRotation;
        }
    }
}
