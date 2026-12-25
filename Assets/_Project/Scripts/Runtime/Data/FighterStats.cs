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

        [Header("Прыжок")]
        [Tooltip("Высота прыжка, м.")]
        [Min(0.1f)] public float jumpHeight = 1.3f;
        [Tooltip("Время в воздухе, кадры симуляции.")]
        [Min(10)] public int jumpAirFrames = 42;
        [Min(0f)] public float jumpForwardSpeed = 3.2f;
        [Min(0f)] public float jumpBackwardSpeed = 2.6f;
        [Tooltip("Присадка перед отрывом, кадры. В это время ещё можно выбрать направление прыжка.")]
        [Min(1)] public int preJumpFrames = 4;
        [Tooltip("Пауза после приземления, кадры.")]
        [Min(0)] public int landingFrames = 5;

        [Header("Рывок (двойное нажатие вперёд)")]
        [Min(0f)] public float dashDistance = 1.6f;
        [Min(1)] public int dashFrames = 12;
        [Min(0)] public int dashRecoveryFrames = 6;
        [Min(0f)] public float dashStaminaCost = 6f;
        [Tooltip("Максимум кадров между двумя нажатиями.")]
        [Min(2)] public int doubleTapWindowFrames = 14;

        [Header("Уклонение (Space)")]
        [Min(0f)] public float dodgeDistance = 1.4f;
        [Min(1)] public int dodgeFrames = 16;
        [Tooltip("С какого кадра уклонения боец неуязвим.")]
        [Min(0)] public int dodgeInvulnerableStart = 2;
        [Tooltip("До какого кадра (не включая) боец неуязвим.")]
        [Min(0)] public int dodgeInvulnerableEnd = 12;
        [Min(0)] public int dodgeRecoveryFrames = 8;
        [Min(0f)] public float dodgeStaminaCost = 15f;

        [Header("Тело")]
        [Tooltip("Половина ширины тела для расталкивания бойцов, м.")]
        [Min(0.05f)] public float pushboxHalfWidth = 0.35f;
        [Tooltip("Половина ширины зоны, по которой можно попасть (hurtbox), м.")]
        [Min(0.05f)] public float hurtboxHalfWidth = 0.3f;
        [Tooltip("Рост стоя, м.")]
        [Min(0.5f)] public float standingHeight = 1.8f;
        [Tooltip("Рост в приседе, м. Высокие удары выше этого проходят сверху.")]
        [Min(0.3f)] public float crouchingHeight = 1.15f;

        [Header("Визуал")]
        [Tooltip("Скорость разворота модели к сопернику, градусов в секунду. Логика поворачивается сразу, модель — плавно.")]
        [Min(1f)] public float visualTurnSpeed = 900f;
    }
}
