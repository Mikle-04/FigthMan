using PutMastera.Data;
using UnityEngine;

namespace PutMastera.Combat
{
    /// <summary>
    /// На какой дистанции между центрами бойцов приём попадает.
    /// Учитывает ширину хитбокса, хёртбокс цели и шаг вперёд во время приёма.
    /// </summary>
    public static class MoveReach
    {
        public static float Max(MoveData move, float targetHurtboxHalfWidth) =>
            move.hitboxOffset.x + move.hitboxSize.x * 0.5f + move.forwardMovement + targetHurtboxHalfWidth;

        /// <summary>Ближе этого хитбокс пролетает за спину цели (у посоха — «мёртвая зона» вплотную).</summary>
        public static float Min(MoveData move, float targetHurtboxHalfWidth) =>
            Mathf.Max(0f, move.hitboxOffset.x - move.hitboxSize.x * 0.5f - targetHurtboxHalfWidth);

        public static bool InRange(MoveData move, float distance, float targetHurtboxHalfWidth) =>
            distance >= Min(move, targetHurtboxHalfWidth) && distance <= Max(move, targetHurtboxHalfWidth);
    }
}
