using PutMastera.Combat;
using PutMastera.Controls;
using PutMastera.Data;

namespace PutMastera.Fighters
{
    /// <summary>
    /// Какой приём выполнить по нажатию из буфера — одинаково для игрока и ИИ, с места и в серии.
    /// Стойка, модификатор и направление берутся из момента нажатия (BufferedPress), а не из текущего ввода.
    ///  — Геймпад (SlotA…SlotY): MoveBindingProfile стиля, явный модификатор RB/LB.
    ///  — Клавиатура (J/K): прежняя схема «кнопка + направление» (MoveSelector), в серии — приёмы chainOnly.
    /// </summary>
    public static class AttackInput
    {
        /// <param name="current">Текущий приём (в серии) или null (с места).</param>
        public static MoveData Resolve(Fighter fighter, in BufferedPress press, MoveData current,
            InputContextKind context = InputContextKind.Normal)
        {
            var stance = press.Crouching ? MoveStance.Crouching : MoveStance.Standing;
            var direction = MoveSelector.DirectionFromInput(press.RelativeDirection);
            var style = fighter.Style;

            if (FighterButtonGroups.IsSlot(press.Button))
            {
                var profile = style != null ? style.gamepadBindings : null;
                return profile != null
                    ? profile.Find(context, press.Button, MoveBindingProfile.ModifierOf(press.Held), stance, direction)
                    : null;
            }

            var chainOnly = current != null ? MoveSelector.FindChainOnly(current, press.Button, stance, direction) : null;
            return chainOnly ?? MoveSelector.Find(style, press.Button, stance, direction);
        }
    }
}
