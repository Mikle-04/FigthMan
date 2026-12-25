using PutMastera.Fighters;
using UnityEngine;

namespace PutMastera.Cameras
{
    /// <summary>
    /// Камера боя 2.5D: следует за центром между бойцами, отъезжает по дистанции между ними,
    /// немного поднимается за прыжками и не показывает пустоту за краями арены.
    /// Тряска — через Shake(). Кинематографичные ракурсы (Cinemachine) — на этапе контратак.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class FightCamera : MonoBehaviour
    {
        [SerializeField] private Fighter[] targets;

        [Header("Кадр")]
        [Tooltip("Запас по краям кадра от каждого бойца, м.")]
        [SerializeField] private float horizontalPadding = 1.8f;
        [SerializeField] private float minDistance = 6f;
        [SerializeField] private float maxDistance = 11f;
        [Tooltip("Высота камеры, когда бойцы на земле, м.")]
        [SerializeField] private float baseHeight = 1.8f;
        [Tooltip("Какая доля высоты прыжка передаётся камере (0 — не следить за прыжком).")]
        [Range(0f, 1f)] [SerializeField] private float jumpFollow = 0.35f;
        [Tooltip("Наклон камеры вниз, градусы.")]
        [SerializeField] private float pitch = 5f;

        [Header("Арена")]
        [SerializeField] private float arenaHalfWidth = 9f;
        [Tooltip("Сколько метров за краем арены ещё можно показать.")]
        [SerializeField] private float edgeMargin = 1.2f;

        [Header("Наезд на спецприёмах (ограниченный)")]
        [Tooltip("Насколько максимум приблизиться, доля дистанции.")]
        [Range(0f, 0.5f)] [SerializeField] private float maxFocusZoom = 0.25f;
        [Tooltip("Ближе этой дистанции наезд не подводит — бой должен оставаться читаемым.")]
        [SerializeField] private float minFocusDistance = 4.5f;

        [Header("Плавность, сек")]
        [SerializeField] private float followSmoothTime = 0.15f;
        [SerializeField] private float zoomSmoothTime = 0.35f;

        private Camera cam;
        private float centerX, centerXVelocity;
        private float height, heightVelocity;
        private float distance, distanceVelocity;

        private float focusStrength;
        private float focusTimeLeft;

        private float shakeAmplitude;
        private float shakeDuration;
        private float shakeTimeLeft;

        private void Awake()
        {
            cam = GetComponent<Camera>();
        }

        private void Start()
        {
            if (!TryComputeTarget(out var targetX, out var targetHeight, out var targetDistance))
                return;

            centerX = targetX;
            height = targetHeight;
            distance = targetDistance;
            ApplyTransform(Vector3.zero);
        }

        /// <summary>Лёгкая тряска при сильных попаданиях. amplitude — метры, duration — секунды.</summary>
        public void Shake(float amplitude, float duration)
        {
            if (amplitude < shakeAmplitude * (shakeTimeLeft / Mathf.Max(shakeDuration, 0.0001f)))
                return; // текущая тряска сильнее

            shakeAmplitude = amplitude;
            shakeDuration = Mathf.Max(duration, 0.01f);
            shakeTimeLeft = shakeDuration;
        }

        /// <summary>
        /// Наезд на спецприёме: strength 0..1 от максимального (maxFocusZoom), держится seconds секунд
        /// реального времени (работает и при замедлении). Более сильный наезд перекрывает слабый.
        /// </summary>
        public void Focus(float strength, float seconds)
        {
            strength = Mathf.Clamp01(strength);
            if (focusTimeLeft > 0f && strength < focusStrength)
            {
                focusTimeLeft = Mathf.Max(focusTimeLeft, seconds);
                return;
            }

            focusStrength = strength;
            focusTimeLeft = Mathf.Max(focusTimeLeft, seconds);
        }

        private void LateUpdate()
        {
            if (!TryComputeTarget(out var targetX, out var targetHeight, out var targetDistance))
                return;

            if (focusTimeLeft > 0f)
            {
                focusTimeLeft -= Time.unscaledDeltaTime;
                var focused = Mathf.Max(Mathf.Min(minFocusDistance, targetDistance), targetDistance * (1f - maxFocusZoom * focusStrength));
                targetDistance = focused;
            }

            distance = Mathf.SmoothDamp(distance, targetDistance, ref distanceVelocity, zoomSmoothTime);
            centerX = Mathf.SmoothDamp(centerX, targetX, ref centerXVelocity, followSmoothTime);
            height = Mathf.SmoothDamp(height, targetHeight, ref heightVelocity, followSmoothTime);

            ApplyTransform(ShakeOffset());
        }

        private bool TryComputeTarget(out float targetX, out float targetHeight, out float targetDistance)
        {
            targetX = targetHeight = targetDistance = 0f;
            if (targets == null || targets.Length == 0)
                return false;

            float minX = float.MaxValue, maxX = float.MinValue, maxY = 0f;
            var count = 0;
            foreach (var fighter in targets)
            {
                if (fighter == null || fighter.Motor == null)
                    continue;
                var p = fighter.Motor.VisualPosition;
                minX = Mathf.Min(minX, p.x);
                maxX = Mathf.Max(maxX, p.x);
                maxY = Mathf.Max(maxY, p.y);
                count++;
            }

            if (count == 0)
                return false;

            var fov = cam.fieldOfView;
            var aspect = cam.aspect;
            targetDistance = FightCameraFraming.RequiredDistance(maxX - minX, horizontalPadding, fov, aspect, minDistance, maxDistance);
            // Края считаем по целевой дистанции, а не по текущей, чтобы камера не «упиралась» во время зума.
            targetX = FightCameraFraming.ClampCenterX((minX + maxX) * 0.5f, targetDistance, fov, aspect, arenaHalfWidth, edgeMargin);
            targetHeight = baseHeight + maxY * jumpFollow;
            return true;
        }

        private void ApplyTransform(Vector3 offset)
        {
            transform.SetPositionAndRotation(
                new Vector3(centerX, height, -distance) + offset,
                Quaternion.Euler(pitch, 0f, 0f));
        }

        private Vector3 ShakeOffset()
        {
            if (shakeTimeLeft <= 0f)
                return Vector3.zero;

            shakeTimeLeft -= Time.deltaTime;
            var strength = shakeAmplitude * Mathf.Clamp01(shakeTimeLeft / shakeDuration);
            var t = Time.time * 25f;
            return new Vector3(
                (Mathf.PerlinNoise(t, 0.3f) - 0.5f) * 2f * strength,
                (Mathf.PerlinNoise(0.7f, t) - 0.5f) * 2f * strength,
                0f);
        }
    }
}
