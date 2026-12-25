using UnityEngine;

namespace PutMastera.Controls
{
    /// <summary>Ничего не нажимает. Временный «манекен», пока нет ИИ (этап 5).</summary>
    public sealed class NeutralInputSource : MonoBehaviour, IFighterInputSource
    {
        public FighterInputFrame Sample() => FighterInputFrame.Neutral;
    }
}
