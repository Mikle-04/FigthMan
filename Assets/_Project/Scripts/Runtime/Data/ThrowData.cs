using UnityEngine;

namespace PutMastera.Data
{
    /// <summary>
    /// Захват и бросок (J + K). Кадры — симуляции (60 в секунду).
    /// Движение обоих бойцов задают кривые ниже — это «root motion» броска, но под контролем симуляции:
    /// анимации бросающего и брошенного подстраиваются под это время и не могут разъехаться.
    /// </summary>
    [CreateAssetMenu(fileName = "Throw", menuName = "Путь мастера/Throw Data")]
    public sealed class ThrowData : ScriptableObject
    {
        [Header("Описание")]
        public string displayName = "Бросок";
        [Tooltip("Защитник оказывается за спиной бросающего.")]
        public bool throwsBehind;
        [Tooltip("После броска — сразу партер (сверху сбоку, этап 10Г), а не обычное падение. Нужен граф контекстов у стиля бросающего.")]
        public bool leadsToGround;
        [Tooltip("Бросающий разворачивается спиной к сопернику (бросок через бедро): модель плавно поворачивается на 180° " +
                 "в начале броска и остаётся лицом к упавшему. Только для бросков «за спину».")]
        public bool attackerTurns;
        [Tooltip("Разворот бросающего: доля броска, когда он начинается и заканчивается.")]
        public Vector2 attackerTurnSpan = new Vector2(0.18f, 0.45f);

        [Header("Захват")]
        [Tooltip("Максимальная дистанция между центрами бойцов, м.")]
        [Min(0.3f)] public float range = 0.95f;
        [Tooltip("Кадры до попытки захвата. В это время захват можно прервать ударом.")]
        [Min(1)] public int grabStartupFrames = 5;
        [Tooltip("Восстановление после промаха захвата — окно наказания.")]
        [Min(0)] public int whiffRecoveryFrames = 26;
        [Min(0f)] public float staminaCost = 10f;

        [Header("Бросок")]
        [Tooltip("Длительность броска для обоих бойцов, кадры.")]
        [Min(2)] public int throwFrames = 36;
        [Tooltip("Кадр броска, на котором защитник отпущен: урон и падение.")]
        [Min(1)] public int releaseFrame = 28;
        [Min(0)] public int attackerRecoveryFrames = 12;
        [Tooltip("Сколько первых кадров защитник может вырваться (J + K). 0 — нельзя.")]
        [Min(0)] public int techWindowFrames = 8;
        [Min(0f)] public float damage = 14f;
        [Tooltip("Сколько кадров защитник лежит после броска.")]
        [Min(1)] public int knockdownFrames = 46;

        [Header("Парные анимации (растягиваются на кадры броска — синхронны по построению)")]
        [Tooltip("Бросающий: на весь бросок (throwFrames + attackerRecoveryFrames).")]
        public AnimationClip attackerClip;
        [Tooltip("Брошенный: от захвата до отпускания (releaseFrame).")]
        public AnimationClip defenderClip;

        [Header("Траектория (доля броска 0..1 → метры, в направлении взгляда бросающего)")]
        [Tooltip("Шаг бросающего вперёд.")]
        public AnimationCurve attackerForward = AnimationCurve.EaseInOut(0f, 0f, 1f, 0.15f);
        [Tooltip("Где защитник относительно бросающего: + впереди, − за спиной.")]
        public AnimationCurve defenderForward = AnimationCurve.EaseInOut(0f, 0.7f, 1f, 1.3f);
        [Tooltip("Высота защитника над полом.")]
        public AnimationCurve defenderHeight = new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.45f, 0.9f), new Keyframe(0.8f, 0.25f), new Keyframe(1f, 0f));

        /// <summary>Доля броска для кадра f (0..1).</summary>
        public float Progress(int frame) => Mathf.Clamp01(frame / (float)Mathf.Max(1, throwFrames - 1));

        public int TotalAttackerFrames => throwFrames + attackerRecoveryFrames;

        private void OnValidate()
        {
            releaseFrame = Mathf.Clamp(releaseFrame, 1, throwFrames - 1);
        }
    }
}
