using UnityEngine;

namespace PutMastera.Combat
{
    /// <summary>
    /// Прямоугольник в плоскости боя (X — вдоль арены, Y — высота). Хитбоксы и хёртбоксы.
    /// Своя геометрия вместо физики Unity: результат одинаковый каждый раз и не зависит от FPS.
    /// </summary>
    public readonly struct CombatBox
    {
        public readonly Vector2 Center;
        public readonly Vector2 HalfSize;

        public CombatBox(Vector2 center, Vector2 halfSize)
        {
            Center = center;
            HalfSize = halfSize;
        }

        /// <summary>Прямоугольник, стоящий на точке (x, bottom).</summary>
        public static CombatBox FromBottom(float x, float bottom, float halfWidth, float height) =>
            new CombatBox(new Vector2(x, bottom + height * 0.5f), new Vector2(halfWidth, height * 0.5f));

        public float Top => Center.y + HalfSize.y;
        public float Bottom => Center.y - HalfSize.y;

        public bool Overlaps(CombatBox other) =>
            Mathf.Abs(Center.x - other.Center.x) < HalfSize.x + other.HalfSize.x &&
            Mathf.Abs(Center.y - other.Center.y) < HalfSize.y + other.HalfSize.y;
    }
}
