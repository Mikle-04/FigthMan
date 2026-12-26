using UnityEngine;

namespace PutMastera.Effects
{
    /// <summary>
    /// Медленно плывущие облака: поворачивает панораму неба (Skybox/Panoramic, свойство _Rotation) вокруг вертикали.
    /// Работает на копии материала — ассет неба не меняется; при выходе из игры возвращает исходное небо.
    /// Время реальное: замедление контратаки и стоп-кадры ударов облака не останавливают.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // статическое — неизменяемый идентификатор свойства
    public sealed class SkyDrift : MonoBehaviour
    {
        private static readonly int RotationId = Shader.PropertyToID("_Rotation");

        [Tooltip("Скорость, градусов в секунду (0,3 — полный оборот примерно за 20 минут).")]
        [SerializeField] private float degreesPerSecond = 0.3f;

        private Material original;
        private Material drifting;
        private float rotation;

        private void OnEnable()
        {
            original = RenderSettings.skybox;
            if (original == null || !original.HasProperty(RotationId))
            {
                enabled = false;
                return;
            }

            drifting = new Material(original) { name = original.name + " (облака плывут)" };
            rotation = original.GetFloat(RotationId);
            RenderSettings.skybox = drifting;
        }

        private void Update()
        {
            rotation = Mathf.Repeat(rotation + degreesPerSecond * Time.unscaledDeltaTime, 360f);
            drifting.SetFloat(RotationId, rotation);
        }

        private void OnDisable()
        {
            if (drifting == null)
                return;
            RenderSettings.skybox = original;
            Destroy(drifting);
            drifting = null;
        }
    }
}
