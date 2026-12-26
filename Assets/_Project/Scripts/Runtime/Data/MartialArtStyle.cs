using UnityEngine;

namespace PutMastera.Data
{
    /// <summary>Боевой стиль: набор приёмов. Используется начиная с этапа 7.</summary>
    [CreateAssetMenu(fileName = "Style", menuName = "Путь мастера/Martial Art Style")]
    public sealed class MartialArtStyle : ScriptableObject
    {
        public string displayName = "Стиль";
        [TextArea(2, 6)] public string description;
        public MoveData[] moves;
        [Tooltip("Раскладка геймпада Xbox (A/B/X/Y + RB/LB). Пусто — только клавиатурная схема (J/K + направление).")]
        public MoveBindingProfile gamepadBindings;
        [Tooltip("Клинч и партер (этап 10Г): узлы и навыки A/B/X/Y. Пусто — стиль не входит в клинч.")]
        public ContextGraph contextGraph;

        [Header("Броски (J + K)")]
        [Tooltip("Нейтраль или вперёд + J + K.")]
        public ThrowData forwardThrow;
        [Tooltip("Назад + J + K.")]
        public ThrowData backThrow;
        [Tooltip("J + K в окне контратаки после парирования (айкидо: перенаправление).")]
        public ThrowData counterThrow;
    }
}
