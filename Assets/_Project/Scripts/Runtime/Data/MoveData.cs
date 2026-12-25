using PutMastera.Combat;
using PutMastera.Controls;
using UnityEngine;

namespace PutMastera.Data
{
    /// <summary>
    /// Один приём. Все тайминги — в кадрах симуляции (60 в секунду).
    /// Кадры отсчитываются от начала приёма: [0, startup) — замах, затем active, затем recovery.
    /// Используется начиная с этапа 4.
    /// </summary>
    [CreateAssetMenu(fileName = "Move", menuName = "Путь мастера/Move Data")]
    public sealed class MoveData : ScriptableObject
    {
        [Header("Описание")]
        public string displayName = "Приём";
        [Tooltip("Кнопка, которой выполняется приём.")]
        public FighterButtons button = FighterButtons.Punch;
        public AttackHeight height = AttackHeight.Mid;
        public AttackWeight weight = AttackWeight.Light;

        [Header("Кадры")]
        [Min(1)] public int startupFrames = 6;
        [Min(1)] public int activeFrames = 3;
        [Min(0)] public int recoveryFrames = 12;

        [Header("Попадание")]
        [Min(0f)] public float damage = 6f;
        [Min(0f)] public float staminaCost = 6f;
        [Min(0)] public int hitstunFrames = 16;
        [Min(0)] public int blockstunFrames = 10;
        [Tooltip("Заморозка обоих бойцов при попадании — ощущение веса удара.")]
        [Min(0)] public int hitstopFrames = 4;

        [Header("Окно отмены (cancel) от начала приёма")]
        [Tooltip("С какого кадра этот приём можно прервать следующим. -1 — нельзя.")]
        public int cancelWindowStart = -1;
        public int cancelWindowEnd = -1;

        public int TotalFrames => startupFrames + activeFrames + recoveryFrames;

        public bool IsStartup(int frame) => frame < startupFrames;

        public bool IsActive(int frame) => frame >= startupFrames && frame < startupFrames + activeFrames;

        public bool IsRecovery(int frame) => frame >= startupFrames + activeFrames && frame < TotalFrames;

        public bool IsInCancelWindow(int frame) =>
            cancelWindowStart >= 0 && frame >= cancelWindowStart && frame <= cancelWindowEnd;

        private void OnValidate()
        {
            if (cancelWindowStart >= 0 && cancelWindowEnd < cancelWindowStart)
                cancelWindowEnd = cancelWindowStart;
        }
    }
}
