using PutMastera.Combat;
using PutMastera.Controls;

namespace PutMastera.Data
{
    /// <summary>Какой приём стиля выполнить по кнопке, стойке и направлению.</summary>
    public static class MoveSelector
    {
        public static MoveData Find(MartialArtStyle style, FighterButtons button, MoveStance stance) =>
            Find(style, button, stance, MoveDirection.Neutral);

        /// <summary>Сначала точное совпадение направления; если такого приёма нет — приём без направления.</summary>
        public static MoveData Find(MartialArtStyle style, FighterButtons button, MoveStance stance, MoveDirection direction)
        {
            if (style == null || style.moves == null)
                return null;

            MoveData neutral = null;
            foreach (var move in style.moves)
            {
                if (move == null || move.button != button || move.stance != stance)
                    continue;
                if (move.direction == direction)
                    return move;
                if (move.direction == MoveDirection.Neutral && neutral == null)
                    neutral = move;
            }

            return neutral;
        }

        /// <summary>Направление из ввода: +1 к сопернику — Forward, -1 — Back.</summary>
        public static MoveDirection DirectionFromInput(int relativeMoveDirection) =>
            relativeMoveDirection > 0 ? MoveDirection.Forward
            : relativeMoveDirection < 0 ? MoveDirection.Back
            : MoveDirection.Neutral;
    }
}
