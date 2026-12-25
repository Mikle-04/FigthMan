using UnityEngine;

namespace PutMastera.AI
{
    /// <summary>Характер и сложность ИИ. Один ассет на уровень сложности или тип противника.</summary>
    [CreateAssetMenu(fileName = "AiProfile", menuName = "Путь мастера/AI Profile")]
    public sealed class AiProfile : ScriptableObject
    {
        [Header("Восприятие")]
        [Tooltip("Задержка реакции, кадры (60 = 1 с). Видит соперника таким, каким он был столько кадров назад.")]
        [Range(0, 45)] public int reactionFrames = 16;
        [Tooltip("Как часто ИИ принимает новое решение, кадры.")]
        [Range(1, 30)] public int decisionIntervalFrames = 8;
        [Tooltip("Случайный разброс интервала решений, кадры.")]
        [Range(0, 15)] public int decisionJitterFrames = 4;

        [Header("Дистанция")]
        [Tooltip("Любимая дистанция между центрами бойцов, м.")]
        [Min(0.5f)] public float preferredRange = 1.8f;
        [Tooltip("Допуск вокруг любимой дистанции, м.")]
        [Min(0.05f)] public float rangeTolerance = 0.35f;
        [Tooltip("Дальше этого может сделать рывок, м.")]
        [Min(1f)] public float dashFromDistance = 3.5f;
        [Range(0f, 1f)] public float dashChance = 0.25f;

        [Header("Характер, вероятность 0..1 на решение")]
        [Tooltip("Атаковать, когда приём достаёт.")]
        [Range(0f, 1f)] public float aggression = 0.5f;
        [Tooltip("Наказать соперника в восстановлении после приёма.")]
        [Range(0f, 1f)] public float punishChance = 0.6f;
        [Tooltip("Уйти от замеченной атаки.")]
        [Range(0f, 1f)] public float defenseChance = 0.45f;
        [Tooltip("Ошибиться: сделать случайное или неуместное действие.")]
        [Range(0f, 1f)] public float mistakeChance = 0.12f;

        [Header("Ресурсы")]
        [Tooltip("Сколько выносливости держать в запасе (не атаковать, если после удара останется меньше).")]
        [Min(0f)] public float staminaReserve = 12f;

        [Header("Случайность")]
        [Tooltip("Зерно случайности. 0 — каждый бой разный.")]
        public int seed;
    }
}
