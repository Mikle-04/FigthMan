using PutMastera.Animation;
using PutMastera.Combat;
using UnityEngine;

namespace PutMastera.EditorTools
{
    /// <summary>
    /// Разметка клипа удара по самому движению (плавная анимация, вариант A): где ударная конечность трогается с места
    /// и где возвращается в стойку. Всё до и после — ожидание и покачивание в стойке; если его сжимать в кадры приёма,
    /// само движение достаётся одному-двум кадрам и рука «выстреливает».
    /// Меряется на модели героя: положение ударной точки относительно таза по 240 выборкам клипа.
    /// </summary>
    public static class ClipMotionAnalysis
    {
        private const int Samples = 240;

        /// <summary>Запас перед запуском конечности: подготовка корпуса, не больше 0,1 с и четверти замаха.</summary>
        private const float MaxLeadSeconds = 0.10f;

        /// <summary>Запас после возврата: посадка в стойку.</summary>
        private const float TailSeconds = 0.08f;

        public struct Result
        {
            public float TrimIn, Launch, TrimOut;
            /// <summary>Секунды исходного клипа: подготовка+выход, удар, возврат (для отчёта о скорости).</summary>
            public float PrepSeconds, ActiveSeconds, ReturnSeconds;
        }

        /// <summary>Модель должна быть Humanoid (Animator с аватаром). Зеркальные клипы («… (mirror)») меряются по противоположной конечности.</summary>
        public static bool TryMeasure(GameObject modelAsset, AnimationClip clip, StrikingLimb limb, float impactStart, float impactEnd, out Result result)
        {
            result = default;
            if (modelAsset == null || clip == null || limb == StrikingLimb.None || limb == StrikingLimb.Weapon)
                return false;

            var go = Object.Instantiate(modelAsset);
            go.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var animator = go.GetComponent<Animator>();
                if (animator == null || !animator.isHuman)
                    return false;
                var tipBone = animator.GetBoneTransform(Bone(limb, clip.name.Contains("(mirror)")));
                var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                if (tipBone == null || hips == null)
                    return false;

                var length = clip.length;
                var dt = length / Samples;
                var rel = new Vector3[Samples + 1];
                for (var i = 0; i <= Samples; i++)
                {
                    clip.SampleAnimation(go, i * dt);
                    rel[i] = go.transform.InverseTransformPoint(tipBone.position) - go.transform.InverseTransformPoint(hips.position);
                }

                var excursion = 0f;
                for (var i = 0; i <= Samples; i++)
                    excursion = Mathf.Max(excursion, (rel[i] - rel[0]).magnitude);
                if (excursion < 0.05f)
                    return false;

                int iStart = Mathf.Clamp(Mathf.RoundToInt(impactStart * Samples), 1, Samples - 1);
                int iEnd = Mathf.Clamp(Mathf.RoundToInt(impactEnd * Samples), iStart, Samples - 1);

                // Запуск: последний момент до удара, когда конечность ещё у исходной позы (ближе 10 % размаха).
                var launch = 0;
                for (var i = iStart; i >= 0; i--)
                {
                    if ((rel[i] - rel[0]).magnitude < 0.1f * excursion)
                    {
                        launch = i;
                        break;
                    }
                }

                // Возврат: первый момент после удара, когда конечность у конечной позы (ближе 15 %) и больше не уходит (дальше 25 %).
                var back = Samples;
                for (var i = iEnd; i <= Samples; i++)
                {
                    if ((rel[i] - rel[Samples]).magnitude >= 0.15f * excursion)
                        continue;
                    var stays = true;
                    for (var j = i; j <= Samples; j++)
                    {
                        if ((rel[j] - rel[Samples]).magnitude > 0.25f * excursion)
                        {
                            stays = false;
                            break;
                        }
                    }

                    if (stays)
                    {
                        back = i;
                        break;
                    }
                }

                var strikeSeconds = (iStart - launch) * dt;
                var lead = Mathf.Min(MaxLeadSeconds, 0.25f * strikeSeconds);
                result.Launch = launch / (float)Samples;
                result.TrimIn = Mathf.Max(0f, result.Launch - lead / length);
                result.TrimOut = Mathf.Min(1f, back / (float)Samples + TailSeconds / length);
                result.PrepSeconds = (impactStart - result.TrimIn) * length;
                result.ActiveSeconds = (impactEnd - impactStart) * length;
                result.ReturnSeconds = (result.TrimOut - impactEnd) * length;
                return result.TrimOut > impactEnd && result.TrimIn < impactStart;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>
        /// Пик отклонения в клипе реакции (доля клипа): момент наибольшего смещения головы и груди от начальной позы.
        /// 0 — если клип не возвращается (пик в последних 20 %: пошатывание, падение) — такой растягивается как раньше.
        /// </summary>
        public static float ReactionPeak(GameObject modelAsset, AnimationClip clip)
        {
            if (modelAsset == null || clip == null || clip.isLooping)
                return 0f;
            var go = Object.Instantiate(modelAsset);
            go.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var animator = go.GetComponent<Animator>();
                if (animator == null || !animator.isHuman)
                    return 0f;
                var head = animator.GetBoneTransform(HumanBodyBones.Head);
                var chest = animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Spine);
                const int n = 120;
                var start = Vector3.zero;
                float best = 0f;
                var bestIndex = 0;
                for (var i = 0; i <= n; i++)
                {
                    clip.SampleAnimation(go, clip.length * i / n);
                    var p = go.transform.InverseTransformPoint(head.position) + go.transform.InverseTransformPoint(chest.position);
                    if (i == 0)
                        start = p;
                    var d = (p - start).magnitude;
                    if (d > best)
                    {
                        best = d;
                        bestIndex = i;
                    }
                }

                var peak = bestIndex / (float)n;
                return best > 0.02f && peak > 0.02f && peak < 0.8f ? peak : 0f;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>
        /// Участок клипа с самим движением (уклон, подъём): от первого до последнего момента, когда тело движется быстрее
        /// 35 % своей пиковой скорости (сумма скоростей кистей, стоп, головы и таза), с запасом 0,05 с до и 0,1 с после.
        /// Порог высокий намеренно: покачивание после уклона и ворочание перед подъёмом — это 20–30 % пика.
        /// false — клип и так почти весь движение (обрезать нечего) или не Humanoid.
        /// </summary>
        public static bool TryMeasureSpan(GameObject modelAsset, AnimationClip clip, out float start, out float end)
        {
            start = 0f;
            end = 1f;
            if (modelAsset == null || clip == null || clip.isLooping)
                return false;
            var go = Object.Instantiate(modelAsset);
            go.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var animator = go.GetComponent<Animator>();
                if (animator == null || !animator.isHuman)
                    return false;
                var tracked = new[]
                {
                    HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
                    HumanBodyBones.Head, HumanBodyBones.Hips,
                };
                const int n = 240;
                var dt = clip.length / n;
                var previous = new Vector3[tracked.Length];
                var speed = new float[n];
                var peak = 0f;
                for (var i = 0; i <= n; i++)
                {
                    clip.SampleAnimation(go, i * dt);
                    var sum = 0f;
                    for (var k = 0; k < tracked.Length; k++)
                    {
                        var p = go.transform.InverseTransformPoint(animator.GetBoneTransform(tracked[k]).position);
                        if (i > 0)
                            sum += (p - previous[k]).magnitude / dt;
                        previous[k] = p;
                    }

                    if (i > 0)
                    {
                        speed[i - 1] = sum;
                        peak = Mathf.Max(peak, sum);
                    }
                }

                if (peak <= 0f)
                    return false;
                int first = 0, last = n - 1;
                while (first < n - 1 && speed[first] < 0.35f * peak)
                    first++;
                while (last > first && speed[last] < 0.35f * peak)
                    last--;
                start = Mathf.Max(0f, first / (float)n - 0.05f / clip.length);
                end = Mathf.Min(1f, (last + 1) / (float)n + 0.1f / clip.length);
                return end - start < 0.92f;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>Заполнить разметку варианта клипа; не получилось измерить — метки нулевые (клип играется целиком, как раньше).</summary>
        public static FighterAnimationSet.MoveAnimation Mark(FighterAnimationSet.MoveAnimation entry, GameObject modelAsset)
        {
            entry.trimIn = entry.launch = entry.trimOut = 0f;
            if (entry.move != null && TryMeasure(modelAsset, entry.clip, entry.move.strikingLimb, entry.impactStart, entry.impactEnd, out var r))
            {
                entry.trimIn = r.TrimIn;
                entry.launch = r.Launch;
                entry.trimOut = r.TrimOut;
            }

            return entry;
        }

        private static HumanBodyBones Bone(StrikingLimb limb, bool mirrored)
        {
            var left = limb == StrikingLimb.LeftHand || limb == StrikingLimb.LeftElbow || limb == StrikingLimb.LeftKnee || limb == StrikingLimb.LeftFoot;
            if (mirrored)
                left = !left; // SampleAnimation играет исходник без зеркала
            switch (limb)
            {
                case StrikingLimb.LeftHand:
                case StrikingLimb.RightHand:
                    return left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand;
                case StrikingLimb.LeftElbow:
                case StrikingLimb.RightElbow:
                    return left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm;
                case StrikingLimb.LeftKnee:
                case StrikingLimb.RightKnee:
                    return left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg;
                default:
                    return left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot;
            }
        }
    }
}
