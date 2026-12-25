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
    }
}
