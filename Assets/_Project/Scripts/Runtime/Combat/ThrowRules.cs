using PutMastera.Data;
using PutMastera.Fighters;
using UnityEngine;

namespace PutMastera.Combat
{
    /// <summary>Когда захват срабатывает.</summary>
    public static class ThrowRules
    {
        /// <summary>Соперник в досягаемости захвата и его можно схватить (на земле, свободен, уязвим, впереди).</summary>
        public static bool CanGrab(Fighter attacker, Fighter defender, ThrowData data)
        {
            if (attacker == null || defender == null || data == null)
                return false;

            var dx = defender.Motor.Position.x - attacker.Motor.Position.x;
            var inFront = Mathf.Abs(dx) < 0.01f || Mathf.Sign(dx) == attacker.Motor.Facing;
            return inFront
                   && InRange(Mathf.Abs(dx), data)
                   && IsThrowable(defender.Motor.IsGrounded, defender.IsInvulnerable, defender.IsDefeated,
                       defender.StateMachine.Current.IsThrowable);
        }

        public static bool InRange(float distance, ThrowData data) => distance <= data.range;

        public static bool IsThrowable(bool grounded, bool invulnerable, bool defeated, bool stateAllows) =>
            grounded && !invulnerable && !defeated && stateAllows;
    }
}
