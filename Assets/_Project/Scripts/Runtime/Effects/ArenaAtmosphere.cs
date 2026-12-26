using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PutMastera.Effects
{
    /// <summary>
    /// Настройки атмосферы арены в одном месте (этап 10): ветер (покачивание ветвей, листвы, травы — шейдер SoftToon),
    /// падающие листья, пылинки в воздухе, пыль и листья из-под ног, звуки двора, размытие дальнего плана.
    /// Всё только визуальное и отключаемое; на боевую симуляцию не влияет.
    /// Качество «Низкое»: без пылинок и размытия, листьев в 3 раза меньше; F11 в игре — переключить «Низкое» ↔ «Высокое».
    /// </summary>
    [ExecuteAlways]
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // статическое — неизменяемый идентификатор свойства
    public sealed class ArenaAtmosphere : MonoBehaviour
    {
        private static readonly int WindGlobalId = Shader.PropertyToID("_PM_WindGlobal");

        [Header("Ветер")]
        [SerializeField] private bool wind = true;
        [Range(0f, 2f)] [SerializeField] private float windStrength = 1f;

        [Header("Частицы")]
        [SerializeField] private ParticleSystem fallingLeaves;
        [SerializeField] private bool leavesFalling = true;
        [Tooltip("Листьев в секунду.")]
        [Range(0f, 20f)] [SerializeField] private float leavesPerSecond = 5f;
        [SerializeField] private ParticleSystem dustMotes;
        [SerializeField] private bool motes = true;
        [SerializeField] private GroundDust groundDust;
        [SerializeField] private bool dustUnderFeet = true;

        [Header("Звук")]
        [SerializeField] private AmbientSoundscape sound;
        [Range(0f, 1f)] [SerializeField] private float soundVolume = 0.6f;

        [Header("Постобработка")]
        [SerializeField] private Volume postVolume;
        [Tooltip("Лёгкое размытие дальнего плана (бойцы и зал всегда резкие).")]
        [SerializeField] private bool depthOfField = true;

        private int appliedQuality = -1;
        private float toastUntil;

        private const string LowLevel = "Низкое";
        private const string HighLevel = "Высокое";

        // По имени, не по номеру: набор уровней зависит от платформы.
        private static bool LowQuality => QualitySettings.names[QualitySettings.GetQualityLevel()] == LowLevel;

        private void OnEnable() => Apply();

        private void Update()
        {
            if (!Application.isPlaying)
                return;
            if (Keyboard.current != null && Keyboard.current.f11Key.wasPressedThisFrame)
            {
                var target = System.Array.IndexOf(QualitySettings.names, LowQuality ? HighLevel : LowLevel);
                if (target >= 0)
                    QualitySettings.SetQualityLevel(target, true);
                toastUntil = Time.unscaledTime + 2f;
            }

            if (appliedQuality != QualitySettings.GetQualityLevel())
                Apply();
        }

        private void OnGUI()
        {
            if (!Application.isPlaying || Time.unscaledTime > toastUntil)
                return;
            var style = new GUIStyle(GUI.skin.box) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
            GUI.Box(new Rect(Screen.width / 2f - 170, 40, 340, 44), $"Качество: {QualitySettings.names[QualitySettings.GetQualityLevel()]}", style);
        }

        private void OnValidate() => Apply();

        private void OnDisable() => Shader.SetGlobalFloat(WindGlobalId, 0f);

        private void Apply()
        {
            Shader.SetGlobalFloat(WindGlobalId, wind ? windStrength : 0f);
            if (!Application.isPlaying)
                return; // частицы, звук и профиль постобработки трогаем только в игре — ассеты сцены не меняются

            appliedQuality = QualitySettings.GetQualityLevel();
            var low = LowQuality;
            if (fallingLeaves != null)
            {
                var emission = fallingLeaves.emission;
                emission.rateOverTime = leavesFalling ? leavesPerSecond * (low ? 0.33f : 1f) : 0f;
            }

            if (dustMotes != null)
                dustMotes.gameObject.SetActive(motes && !low);
            if (groundDust != null)
                groundDust.enabled = dustUnderFeet;
            if (sound != null)
                sound.Volume = soundVolume;
            if (postVolume != null && postVolume.profile.TryGet<DepthOfField>(out var dof))
                dof.active = depthOfField && !low;
        }
    }
}
