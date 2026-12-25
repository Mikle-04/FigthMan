using PutMastera.Data;
using UnityEngine;

namespace PutMastera.Animation
{
    /// <summary>
    /// Время клипа из кадров симуляции. Главная — симуляция: анимация подстраивается под frame data, а не наоборот.
    /// </summary>
    public static class AnimationTiming
    {
        /// <summary>
        /// Кусочное соответствие фаз приёма и клипа: замах [0, startup) → [0, impactStart],
        /// активные кадры → [impactStart, impactEnd], восстановление → [impactEnd, 1].
        /// frame — непрерывный номер кадра от начала приёма (0 — первый кадр).
        /// Поэтому удар в анимации «долетает» ровно в первый активный кадр, какой бы длины ни был клип.
        /// </summary>
        public static float MoveNormalizedTime(MoveData move, float frame, float impactStart, float impactEnd)
        {
            var startup = Mathf.Max(1, move.startupFrames);
            var active = Mathf.Max(1, move.activeFrames);
            var recovery = move.recoveryFrames;
            impactEnd = Mathf.Max(impactStart, impactEnd);

            if (frame <= 0f)
                return 0f;
            if (frame < startup)
                return Mathf.Lerp(0f, impactStart, frame / startup);
            if (frame < startup + active)
                return Mathf.Lerp(impactStart, impactEnd, (frame - startup) / active);
            return recovery > 0
                ? Mathf.Lerp(impactEnd, 1f, Mathf.Clamp01((frame - startup - active) / recovery))
                : 1f;
        }

        /// <summary>Клип растянут на всю длительность действия (оглушения, уклонения, парирования).</summary>
        public static float StretchedNormalizedTime(float frame, float durationFrames) =>
            durationFrames > 0f ? Mathf.Clamp01(frame / durationFrames) : 1f;

        /// <summary>Петля (стойка, ходьба): время идёт вместе с боем и замирает в hitstop.</summary>
        public static float LoopNormalizedTime(float seconds, float clipLength) =>
            clipLength > 0f ? Mathf.Repeat(seconds / clipLength, 1f) : 0f;

        /// <summary>Сыграть один раз в родном темпе и держать последний кадр (поза блока, падение).</summary>
        public static float HoldNormalizedTime(float seconds, float clipLength) =>
            clipLength > 0f ? Mathf.Clamp01(seconds / clipLength) : 1f;
    }
}
