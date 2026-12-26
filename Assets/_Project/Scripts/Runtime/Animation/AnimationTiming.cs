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

        /// <summary>
        /// Плавная подгонка клипа под фазы приёма (вариант A): узлы по кадрам [0, P, S, S+A, S+A+R] ложатся на точки клипа
        /// [trimIn, launch, impactStart, impactEnd, trimOut], между узлами — монотонная кубическая интерполяция Эрмита (PCHIP).
        /// Скорость времени клипа непрерывна на границах фаз (нет рывка «замах → удар → возврат»), время не идёт назад,
        /// удар по-прежнему приходит ровно в первый активный кадр (S → impactStart, S+A → impactEnd).
        /// trimIn/trimOut — где в клипе начинается и кончается само движение (ожидание в стойке не играется);
        /// launch — где трогается ударная конечность (0 или вне (trimIn, impactStart) — узла нет). В конце — мягкая посадка.
        /// </summary>
        public static float MoveSmoothNormalizedTime(MoveData move, float frame,
            float trimIn, float launch, float impactStart, float impactEnd, float trimOut)
        {
            var startup = Mathf.Max(1, move.startupFrames);
            var active = Mathf.Max(1, move.activeFrames);
            var recovery = move.recoveryFrames;
            impactStart = Mathf.Clamp01(impactStart);
            impactEnd = Mathf.Clamp(impactEnd, impactStart, 1f);
            trimIn = Mathf.Clamp(trimIn, 0f, impactStart);
            trimOut = trimOut > impactEnd ? Mathf.Min(trimOut, 1f) : 1f;

            System.Span<float> x = stackalloc float[5];
            System.Span<float> y = stackalloc float[5];
            var n = 0;
            x[n] = 0f;
            y[n++] = trimIn;
            if (launch > trimIn + 1e-4f && launch < impactStart - 1e-4f)
            {
                // Подготовка занимает ту же долю замаха, что и в исходном клипе.
                x[n] = startup * (launch - trimIn) / (impactStart - trimIn);
                y[n++] = launch;
            }

            x[n] = startup;
            y[n++] = impactStart;
            x[n] = startup + active;
            y[n++] = impactEnd;
            if (recovery > 0)
            {
                x[n] = startup + active + recovery;
                y[n++] = trimOut;
            }

            if (frame <= 0f)
                return y[0];
            if (frame >= x[n - 1])
                return y[n - 1];

            var i = 0;
            while (i < n - 2 && frame >= x[i + 1])
                i++;
            var h = x[i + 1] - x[i];
            var u = (frame - x[i]) / h;
            var m0 = Slope(x, y, n, i) * h;
            var m1 = Slope(x, y, n, i + 1) * h;
            var u2 = u * u;
            var u3 = u2 * u;
            return (2f * u3 - 3f * u2 + 1f) * y[i] + (u3 - 2f * u2 + u) * m0 + (-2f * u3 + 3f * u2) * y[i + 1] + (u3 - u2) * m1;
        }

        /// <summary>Наклон в узле для PCHIP: на стыке — взвешенное гармоническое среднее секущих (монотонность), на концах — секущая.</summary>
        private static float Slope(System.Span<float> x, System.Span<float> y, int n, int k)
        {
            if (k == 0)
                return (y[1] - y[0]) / (x[1] - x[0]);
            if (k == n - 1)
                return 0.5f * (y[n - 1] - y[n - 2]) / (x[n - 1] - x[n - 2]); // мягкая посадка в конце возврата
            float hPrev = x[k] - x[k - 1], hNext = x[k + 1] - x[k];
            float dPrev = (y[k] - y[k - 1]) / hPrev, dNext = (y[k + 1] - y[k]) / hNext;
            if (dPrev <= 0f || dNext <= 0f)
                return 0f;
            float w1 = 2f * hNext + hPrev, w2 = hNext + 2f * hPrev;
            return (w1 + w2) / (w1 / dPrev + w2 / dNext);
        }

        /// <summary>
        /// Реакция на удар (плавная анимация): отклонение приходит быстро — пик клипа (peak, доля клипа) на кадре
        /// ~30 % оглушения (не раньше 3-го и не позже 8-го), а возврат идёт почти в родном темпе клипа (×1,25) и
        /// не сжимается в остаток оглушения: когда управление вернётся, остаток гасит переход в стойку.
        /// Скорость времени клипа непрерывна (кубика Эрмита до пика, дальше прямая).
        /// </summary>
        public static float ReactionNormalizedTime(float frame, float stunFrames, float clipLength, float peak)
        {
            if (clipLength <= 0f || peak <= 0f || stunFrames <= 0f)
                return StretchedNormalizedTime(frame, stunFrames);
            var peakFrame = Mathf.Clamp(0.3f * stunFrames, 3f, 8f);
            var returnSlope = 1.25f / (clipLength * FramesPerSecondForClips); // доля клипа за кадр боя
            if (frame <= 0f)
                return 0f;
            if (frame >= peakFrame)
                return Mathf.Min(1f, peak + (frame - peakFrame) * returnSlope);

            var u = frame / peakFrame;
            var secant = peak / peakFrame;
            // Наклоны в пределах 3 секущих — кривая монотонна; старт резкий, к пику скорость сходится к скорости возврата.
            var m0 = Mathf.Min(1.5f * secant, 3f * secant) * peakFrame;
            var m1 = Mathf.Min(returnSlope, 3f * secant) * peakFrame;
            float u2 = u * u, u3 = u2 * u;
            return (u3 - 2f * u2 + u) * m0 + (-2f * u3 + 3f * u2) * peak + (u3 - u2) * m1;
        }

        private const float FramesPerSecondForClips = 60f;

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
