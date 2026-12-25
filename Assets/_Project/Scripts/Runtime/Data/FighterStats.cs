using UnityEngine;

namespace PutMastera.Data
{
    /// <summary>Характеристики бойца. Один ассет на тип бойца (герой, противник с посохом и т.д.).</summary>
    [CreateAssetMenu(fileName = "FighterStats", menuName = "Путь мастера/Fighter Stats")]
    public sealed class FighterStats : ScriptableObject
    {
        [Header("Имя")]
        public string displayName = "Боец";

        [Header("Здоровье и выносливость")]
        [Min(1f)] public float maxHealth = 100f;
        [Min(1f)] public float maxStamina = 100f;
        [Tooltip("Сколько выносливости восстанавливается за секунду.")]
        [Min(0f)] public float staminaRegenPerSecond = 25f;
        [Tooltip("Пауза перед восстановлением после траты, в кадрах симуляции (60 = 1 секунда).")]
        [Min(0)] public int staminaRegenDelayFrames = 36;

        [Header("Передвижение, м/с")]
        [Min(0f)] public float walkForwardSpeed = 2.2f;
        [Tooltip("Шаг назад обычно медленнее шага вперёд.")]
        [Min(0f)] public float walkBackwardSpeed = 1.6f;

        [Header("Визуал")]
        [Tooltip("Скорость разворота модели к сопернику, градусов в секунду. Логика поворачивается сразу, модель — плавно.")]
        [Min(1f)] public float visualTurnSpeed = 900f;
    }
}
