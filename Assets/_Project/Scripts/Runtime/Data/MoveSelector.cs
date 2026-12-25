using PutMastera.Combat;
using PutMastera.Controls;

namespace PutMastera.Data
{
    /// <summary>Какой приём стиля выполнить по кнопке и стойке.</summary>
    public static class MoveSelector
    {
        public static MoveData Find(MartialArtStyle style, FighterButtons button, MoveStance stance)
        {
            if (style == null || style.moves == null)
                return null;

            foreach (var move in style.moves)
            {
                if (move != null && move.button == button && move.stance == stance)
                    return move;
            }

            return null;
        }
    }
}
