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

        /// <summary>
        /// Приём «только в серии» (chainOnly) из связок текущего: та же кнопка и стойка;
        /// точное направление важнее нейтрального. Нет такого — null (тогда ищут среди приёмов стиля).
        /// </summary>
        public static MoveData FindChainOnly(MoveData current, FighterButtons button, MoveStance stance, MoveDirection direction)
        {
            if (current == null || current.cancelInto == null)
                return null;

            MoveData neutral = null;
            foreach (var move in current.cancelInto)
            {
                if (move == null || !move.chainOnly || move.button != button || move.stance != stance)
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
