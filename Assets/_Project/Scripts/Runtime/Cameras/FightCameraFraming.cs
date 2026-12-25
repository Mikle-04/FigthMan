using UnityEngine;

namespace PutMastera.Cameras
{
    /// <summary>Математика кадрирования боя. Камера смотрит вдоль +Z на плоскость боя Z = 0.</summary>
    public static class FightCameraFraming
    {
        /// <summary>tan половины горизонтального угла обзора.</summary>
        public static float HalfHorizontalFovTan(float verticalFovDegrees, float aspect) =>
            Mathf.Tan(verticalFovDegrees * 0.5f * Mathf.Deg2Rad) * aspect;

        /// <summary>
        /// Дистанция до плоскости боя, при которой оба бойца помещаются по горизонтали
        /// с запасом padding с каждой стороны. Ограничена [minDistance, maxDistance].
        /// </summary>
        public static float RequiredDistance(float separation, float padding, float verticalFovDegrees, float aspect,
            float minDistance, float maxDistance)
        {
            var halfWidth = separation * 0.5f + padding;
            var distance = halfWidth / HalfHorizontalFovTan(verticalFovDegrees, aspect);
            return Mathf.Clamp(distance, minDistance, maxDistance);
        }

        /// <summary>
        /// Не даёт камере показать пустоту за краями арены: центр кадра ограничивается так,
        /// чтобы видимая область не выходила за ±(arenaHalfWidth + edgeMargin).
        /// Если арена уже кадра, центр — 0.
        /// </summary>
        public static float ClampCenterX(float centerX, float distance, float verticalFovDegrees, float aspect,
            float arenaHalfWidth, float edgeMargin)
        {
            var visibleHalfWidth = distance * HalfHorizontalFovTan(verticalFovDegrees, aspect);
            var limit = arenaHalfWidth + edgeMargin - visibleHalfWidth;
            return limit <= 0f ? 0f : Mathf.Clamp(centerX, -limit, limit);
        }
    }
}
