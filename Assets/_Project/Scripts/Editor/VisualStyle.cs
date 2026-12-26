using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PutMastera.EditorTools
{
    /// <summary>
    /// Общий визуальный стиль (этап 10Е): мягкий тун на всех материалах бойцов и арены, свет, атмосфера неба,
    /// постобработка, тени. Один шейдер (PutMastera/SoftToon), разные настройки по типу материала.
    /// Вызывается генераторами арен; отдельно — Путь мастера → Применить визуальный стиль.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class VisualStyle
    {
        public const string ToonShader = "PutMastera/SoftToon";
        public const string PostProfilePath = "Assets/_Project/Data/Visual/PP_Style.asset";

        [MenuItem("Путь мастера/Применить визуальный стиль", priority = 40)]
        public static void ApplyMenu()
        {
            ApplyMaterials();
            ApplyShadows();
            AssetDatabase.SaveAssets();
            Debug.Log("Визуальный стиль применён к материалам и теням. Свет и постобработка — при создании арены.");
        }

        /// <summary>Материалы окружения (Art/Environment) настраивает генератор арены — здесь их не трогаем.</summary>
        private const string EnvironmentFolder = "Assets/_Project/Art/Environment";

        /// <summary>Все материалы бойцов и арены — на мягкий тун (имена свойств как у URP Lit: текстуры и цвета сохраняются).</summary>
        public static int ApplyMaterials()
        {
            var shader = Shader.Find(ToonShader);
            if (shader == null)
            {
                Debug.LogError($"Не найден шейдер {ToonShader}.");
                return 0;
            }

            var count = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Project/Art" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.StartsWith(EnvironmentFolder))
                    continue;
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null || IsDebugMaterial(mat.name) || !(mat.HasProperty("_BaseColor") || mat.HasProperty("_Color")))
                    continue;

                if (mat.shader != shader)
                {
                    var texture = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
                    var color = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : mat.color;
                    var alphaClip = mat.HasProperty("_AlphaClip") && mat.GetFloat("_AlphaClip") > 0.5f;
                    var cutoff = mat.HasProperty("_Cutoff") ? mat.GetFloat("_Cutoff") : 0.5f;
                    var cull = mat.HasProperty("_Cull") ? mat.GetFloat("_Cull") : 2f;
                    mat.shader = shader;
                    mat.SetTexture("_BaseMap", texture);
                    mat.SetColor("_BaseColor", color);
                    mat.SetFloat("_AlphaClip", alphaClip ? 1f : 0f);
                    mat.SetFloat("_Cutoff", cutoff);
                    mat.SetFloat("_Cull", cull);
                    if (alphaClip)
                        mat.EnableKeyword("_ALPHATEST_ON");
                    else
                        mat.DisableKeyword("_ALPHATEST_ON");
                    mat.renderQueue = alphaClip ? (int)RenderQueue.AlphaTest : -1;
                }

                Tune(mat);
                EditorUtility.SetDirty(mat);
                count++;
            }

            return count;
        }

        /// <summary>Отладочные материалы (подсветка удара, блок, парирование) остаются как есть.</summary>
        private static bool IsDebugMaterial(string name) =>
            name == "M_LimbActive" || name == "M_Guard" || name == "M_Parry";

        /// <summary>Настройки по типу: кожа — тёплая тень и мягкий ободок, волосы — блик, ткань — матовая, глаза — блеск.</summary>
        private static void Tune(Material m)
        {
            var n = m.name;
            void Set(Color shadow, Color mid, float spec, float smooth, float rim)
            {
                m.SetColor("_ShadowTint", shadow);
                m.SetColor("_MidTint", mid);
                m.SetFloat("_SpecStrength", spec);
                m.SetFloat("_Smoothness", smooth);
                m.SetFloat("_RimStrength", rim);
            }

            if (n.EndsWith("_Body"))
                Set(new Color(0.78f, 0.58f, 0.56f), new Color(0.95f, 0.84f, 0.8f), 0.05f, 0.35f, 0.12f); // кожа — без пластикового блеска
            else if (n.EndsWith("_Hair") || n.EndsWith("_Eyebrows") || n.EndsWith("_Eyelashes"))
                Set(new Color(0.55f, 0.52f, 0.6f), new Color(0.8f, 0.78f, 0.82f), 0.25f, 0.6f, 0.12f);
            else if (n.EndsWith("_Eyes"))
                Set(new Color(0.75f, 0.72f, 0.75f), new Color(0.92f, 0.9f, 0.9f), 0.6f, 0.9f, 0.05f);
            else if (n.EndsWith("_Clothes"))
                Set(new Color(0.55f, 0.55f, 0.65f), new Color(0.82f, 0.8f, 0.85f), 0f, 0.1f, 0.05f); // ткань — без блеска
            else
                Set(new Color(0.62f, 0.6f, 0.68f), new Color(0.86f, 0.84f, 0.86f), 0.06f, 0.25f, 0.08f); // арена, посох, манекен
        }

        /// <summary>
        /// Пресеты качества (этап 10Е, срез 3): уровни QualitySettings «Низкое» (Mobile_RPAsset) и «Высокое» (PC_RPAsset).
        /// Высокое: MSAA 4× (края листвы — alpha-to-coverage), тени 20 м / 2 каскада / 4096, мягкие тени «высоко», SSAO.
        /// Низкое: без MSAA, тени 15 м / 1 каскад / 2048, мягкие «низко», без SSAO (в его рендерере нет эффекта).
        /// Частицы и размытие на «Низком» уменьшает ArenaAtmosphere; F11 в игре — переключение.
        /// </summary>
        public static void ApplyShadows()
        {
            ApplyAmbientOcclusion();
            foreach (var asset in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset", new[] { "Assets/Settings" })
                         .Select(g => AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(g))))
            {
                if (asset == null)
                    continue;
                var low = asset.name.StartsWith("Mobile");
                asset.shadowDistance = low ? 15f : 20f;
                asset.shadowCascadeCount = low ? 1 : 2;
                asset.msaaSampleCount = low ? 1 : 4;
                var so = new SerializedObject(asset);
                so.FindProperty("m_MainLightShadowmapResolution").intValue = low ? 2048 : 4096;
                so.FindProperty("m_SoftShadowsSupported").boolValue = true;
                so.FindProperty("m_SoftShadowQuality").intValue = low ? 1 : 3;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
            }

            // Имена уровней — по-русски: «Низкое» (0) и «Высокое» (1).
            var quality = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            var levels = quality.FindProperty("m_QualitySettings");
            for (var i = 0; i < levels.arraySize; i++)
            {
                var level = levels.GetArrayElementAtIndex(i);
                level.FindPropertyRelative("name").stringValue = i == 0 ? "Низкое" : "Высокое";
                if (i == 0)
                    level.FindPropertyRelative("excludedTargetPlatforms").ClearArray(); // «Низкое» доступно и на ПК (F11)
            }

            quality.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Мягкое затенение (SSAO) в рендерерах URP: сильнее и шире, чем по умолчанию, — объём в углах и под предметами.</summary>
        public static void ApplyAmbientOcclusion()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:UniversalRendererData", new[] { "Assets/Settings" }))
            {
                var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(AssetDatabase.GUIDToAssetPath(guid));
                foreach (var feature in data.rendererFeatures.Where(f => f != null && f.GetType().Name == "ScreenSpaceAmbientOcclusion"))
                {
                    var so = new SerializedObject(feature);
                    so.FindProperty("m_Settings.Intensity").floatValue = 1.2f;   // мягкое затенение + контакт у ступней
                    so.FindProperty("m_Settings.Radius").floatValue = 0.35f;
                    so.FindProperty("m_Settings.DirectLightingStrength").floatValue = 0.3f;
                    so.FindProperty("m_Settings.BlurQuality").intValue = 0;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        /// <summary>Атмосфера сцены: трёхцветный свет неба, ключевой свет со стороны камеры, глобальная постобработка.</summary>
        public static void ApplySceneLighting(Light key, Camera camera)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.58f, 0.64f, 0.74f);
            RenderSettings.ambientEquatorColor = new Color(0.52f, 0.5f, 0.47f);
            RenderSettings.ambientGroundColor = new Color(0.34f, 0.31f, 0.28f);

            if (key != null)
            {
                // Со стороны камеры (камера в −Z), сверху-слева: лица освещены, тень падает назад-вправо.
                key.transform.rotation = Quaternion.Euler(40f, 30f, 0f);
                key.color = new Color(1f, 0.94f, 0.84f);
                key.intensity = 1.15f;
                key.shadows = LightShadows.Soft;
                key.shadowStrength = 0.85f;
            }

            if (camera != null)
            {
                var data = camera.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.None; // сглаживание — MSAA 4× из настроек URP
                camera.allowMSAA = true;
                camera.allowHDR = true;
            }

            var volumeGo = new GameObject("Post Processing");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = GetOrCreatePostProfile();
        }

        private static VolumeProfile GetOrCreatePostProfile()
        {
            // Значения задаёт генератор при каждой сборке (стиль — по референсам владельца: тёплые света,
            // холодные сине-фиолетовые тени, насыщенный цвет, мягкое свечение).
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, PostProfilePath);
            }

            Component<Tonemapping>(profile).mode.Override(TonemappingMode.Neutral);
            var bloom = Component<Bloom>(profile);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.28f);
            bloom.scatter.Override(0.65f);
            var color = Component<ColorAdjustments>(profile);
            color.contrast.Override(10f);
            color.saturation.Override(4f);
            var split = Component<SplitToning>(profile);
            split.shadows.Override(new Color(0.45f, 0.5f, 0.6f));
            split.highlights.Override(new Color(1f, 0.92f, 0.82f));
            split.balance.Override(0f);
            // Лёгкое размытие дальнего плана (лес за стеной): глубина кадра, бойцы и зал — резкие.
            var dof = Component<DepthOfField>(profile);
            dof.mode.Override(DepthOfFieldMode.Gaussian);
            dof.gaussianStart.Override(30f); // только задник; бойцы, кладка и зал всегда резкие
            dof.gaussianEnd.Override(80f);
            dof.gaussianMaxRadius.Override(0.6f);
            dof.highQualitySampling.Override(true);
            var vignette = Component<Vignette>(profile);
            vignette.intensity.Override(0.1f);
            vignette.smoothness.Override(0.5f);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static T Component<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet<T>(out var existing))
                return existing;
            var component = profile.Add<T>(true);
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }
    }
}
