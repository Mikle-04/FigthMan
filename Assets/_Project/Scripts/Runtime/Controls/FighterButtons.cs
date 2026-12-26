using System;

namespace PutMastera.Controls
{
    /// <summary>
    /// Логические кнопки бойца. Не привязаны к клавишам: раскладку задаёт FighterControls.inputactions.
    /// Старые значения (Up…Dodge) не меняются — на них ссылаются ассеты MoveData и ИИ.
    /// Punch/Kick — схема клавиатуры (J/K + направление), SlotA…SlotY и модификаторы RB/LB — схема геймпада Xbox (этап 10Б).
    /// </summary>
    [Flags]
    public enum FighterButtons
    {
        None = 0,
        Up = 1 << 0,
        Down = 1 << 1,
        Punch = 1 << 2,
        Kick = 1 << 3,
        Parry = 1 << 4,
        Block = 1 << 5,
        Dodge = 1 << 6,

        /// <summary>Геймпад A (нижняя): по умолчанию левый джеб.</summary>
        SlotA = 1 << 7,
        /// <summary>Геймпад B (правая): правый прямой.</summary>
        SlotB = 1 << 8,
        /// <summary>Геймпад X (левая): левый фронт-кик в корпус.</summary>
        SlotX = 1 << 9,
        /// <summary>Геймпад Y (верхняя): правый фронт-кик в голову.</summary>
        SlotY = 1 << 10,
        /// <summary>Модификатор RB (держать): боковые удары руками.</summary>
        ModRB = 1 << 11,
        /// <summary>Модификатор LB (держать): боковые удары ногами.</summary>
        ModLB = 1 << 12,
    }

    public static class FighterButtonGroups
    {
        public const FighterButtons Slots = FighterButtons.SlotA | FighterButtons.SlotB | FighterButtons.SlotX | FighterButtons.SlotY;
        public const FighterButtons Modifiers = FighterButtons.ModRB | FighterButtons.ModLB;

        /// <summary>Нажатия, запускающие удар: клавиатура (J/K) и геймпад (A/B/X/Y).</summary>
        public const FighterButtons Attacks = FighterButtons.Punch | FighterButtons.Kick | Slots;

        /// <summary>«Рука» и «нога» для пары захвата / вырывания: J + K на клавиатуре, рука + нога (A/B + X/Y) на геймпаде.</summary>
        public const FighterButtons HandPresses = FighterButtons.Punch | FighterButtons.SlotA | FighterButtons.SlotB;
        public const FighterButtons LegPresses = FighterButtons.Kick | FighterButtons.SlotX | FighterButtons.SlotY;

        public static bool IsSlot(FighterButtons button) => (button & Slots) != 0;
    }
}
