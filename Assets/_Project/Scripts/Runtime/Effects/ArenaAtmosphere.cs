using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PutMastera.Effects
{
    /// <summary>
    /// Настройки атмосферы арены в одном месте (этап 10): ветер (покачивание ветвей, листвы, травы — шейдер SoftToon),
    /// падающие листья, пылинки в воздухе, пыль и листья из-под ног, звуки двора, размытие дальнего плана.
    /// Всё только визуальное и отключаемое; на боевую симуляцию не влияет.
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

        private void OnEnable() => Apply();

        private void OnValidate() => Apply();

        private void OnDisable() => Shader.SetGlobalFloat(WindGlobalId, 0f);

        private void Apply()
        {
            Shader.SetGlobalFloat(WindGlobalId, wind ? windStrength : 0f);
            if (!Application.isPlaying)
                return; // частицы, звук и профиль постобработки трогаем только в игре — ассеты сцены не меняются

            if (fallingLeaves != null)
            {
                var emission = fallingLeaves.emission;
                emission.rateOverTime = leavesFalling ? leavesPerSecond : 0f;
            }

            if (dustMotes != null)
                dustMotes.gameObject.SetActive(motes);
            if (groundDust != null)
                groundDust.enabled = dustUnderFeet;
            if (sound != null)
                sound.Volume = soundVolume;
            if (postVolume != null && postVolume.profile.TryGet<DepthOfField>(out var dof))
                dof.active = depthOfField;
        }
    }
}
