using System;

namespace PutMastera.Controls
{
    /// <summary>Логические кнопки бойца. Не привязаны к клавишам: раскладку задаёт FighterControls.inputactions.</summary>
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
    }
}
