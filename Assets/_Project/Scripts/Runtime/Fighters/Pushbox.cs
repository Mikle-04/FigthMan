using UnityEngine;

namespace PutMastera.Fighters
{
    /// <summary>
    /// Расталкивание тел двух бойцов вдоль X. Чистая математика — применяет её FightSimulation.
    /// </summary>
    public static class Pushbox
    {
        /// <summary>
        /// Сколько сдвинуть A и B, чтобы их тела перестали пересекаться. Перекрытие делится пополам.
        /// fallbackSideOfB — с какой стороны от A считать B, если они стоят ровно в одной точке (+1 справа).
        /// </summary>
        public static (float deltaA, float deltaB) Resolve(float xA, float xB, float halfA, float halfB, int fallbackSideOfB)
        {
            var minDistance = halfA + halfB;
            var dx = xB - xA;
            var distance = Mathf.Abs(dx);
            if (distance >= minDistance)
                return (0f, 0f);

            var side = distance > 0.0001f ? Mathf.Sign(dx) : (fallbackSideOfB >= 0 ? 1f : -1f);
            var half = (minDistance - distance) * 0.5f;
            return (-side * half, side * half);
        }

        /// <summary>Сколько сдвинуть A и B навстречу друг другу, чтобы расстояние не превышало maxDistance.</summary>
        public static (float deltaA, float deltaB) LimitSeparation(float xA, float xB, float maxDistance)
        {
            var dx = xB - xA;
            var distance = Mathf.Abs(dx);
            if (distance <= maxDistance)
                return (0f, 0f);

            var side = Mathf.Sign(dx);
            var half = (distance - maxDistance) * 0.5f;
            return (side * half, -side * half);
        }
    }
}
