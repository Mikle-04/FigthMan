using System.IO;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PutMastera.EditorTools
{
    /// <summary>
    /// Арена «Сад при додзё» (этап 10Е, вариант В владельца): светлый песок, клёны, белые стены, тёмные балки,
    /// день, мягкие тени листвы. Три плана: передний (низкие кусты по краям кадра), бойцы (плоскость z = 0),
    /// задник (постройка, сад, дальняя зелень, дымка). Пол, плоскость боя и границы арены — те же, что в тестовой.
    /// Всё своё: формы из примитивов, клёны/фонарь/камни/ограда — ArtSource/Blender/build_dojo_assets.py,
    /// текстуры песка и тени листвы — генерируются здесь.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class DojoGarden
    {
        private const string Root = "Assets/_Project/Art/Environment/Dojo";
        private const string PropsPath = Root + "/DojoProps.fbx";

        public static void Create(float arenaHalfWidth)
        {
            EnsureFolder(Root + "/Materials");
            EnsureFolder(Root + "/Textures");
            var env = new GameObject("Environment (Сад при додзё)").transform;

            var sand = Mat("Sand", new Color(0.88f, 0.84f, 0.74f), SandTexture(), new Vector2(18f, 10f));
            var plaster = Mat("Plaster", new Color(0.93f, 0.91f, 0.87f));
            var darkWood = Mat("DarkWood", new Color(0.21f, 0.15f, 0.11f));
            var deckWood = Mat("DeckWood", new Color(0.45f, 0.32f, 0.21f));
            var paper = Mat("ShojiPaper", new Color(0.97f, 0.95f, 0.89f));
            var roof = Mat("RoofTile", new Color(0.27f, 0.28f, 0.31f));
            var farGreen = Mat("FarGreen", new Color(0.36f, 0.47f, 0.36f));

            // Пол — те же размеры по X, что у тестовой арены, и дальше назад под постройку.
            Box(env, "Sand", sand, new Vector3(0f, -0.1f, -2f), new Vector3(arenaHalfWidth * 2f + 22f, 0.2f, 22f), collider: true);

            // Постройка додзё за садом: веранда, белая стена с тёмными стойками и балками, сёдзи, навес крыши.
            const float wallZ = 7.2f;
            const float halfLength = 14f;
            Box(env, "Engawa", deckWood, new Vector3(0f, 0.42f, 6.1f), new Vector3(halfLength * 2f, 0.1f, 1.5f));
            Box(env, "Wall", plaster, new Vector3(0f, 1.95f, wallZ), new Vector3(halfLength * 2f, 3.0f, 0.25f));
            for (var x = -halfLength; x <= halfLength + 0.01f; x += 2.8f)
            {
                Box(env, "Post", darkWood, new Vector3(x, 1.7f, wallZ - 0.2f), new Vector3(0.2f, 3.4f, 0.22f));
                Box(env, "DeckPost", darkWood, new Vector3(x, 0.2f, 5.45f), new Vector3(0.14f, 0.4f, 0.14f));
                if (x + 2.8f > halfLength + 0.01f)
                    continue;
                // Сёдзи: бумага и решётка между стойками.
                var cx = x + 1.4f;
                Box(env, "Shoji", paper, new Vector3(cx, 1.45f, wallZ - 0.14f), new Vector3(2.5f, 1.9f, 0.02f));
                for (var i = 1; i <= 3; i++)
                    Box(env, "ShojiBar", darkWood, new Vector3(cx - 1.25f + i * 0.625f, 1.45f, wallZ - 0.16f), new Vector3(0.035f, 1.9f, 0.03f));
                for (var j = 1; j <= 2; j++)
                    Box(env, "ShojiBar", darkWood, new Vector3(cx, 0.5f + j * 0.633f, wallZ - 0.16f), new Vector3(2.5f, 0.035f, 0.03f));
            }

            Box(env, "Beam", darkWood, new Vector3(0f, 2.55f, wallZ - 0.2f), new Vector3(halfLength * 2f, 0.22f, 0.26f));
            Box(env, "TopBeam", darkWood, new Vector3(0f, 3.4f, wallZ - 0.2f), new Vector3(halfLength * 2f, 0.24f, 0.3f));
            var eave = Box(env, "RoofEave", roof, new Vector3(0f, 3.85f, 6.3f), new Vector3(halfLength * 2f + 1f, 0.16f, 3.4f));
            eave.transform.rotation = Quaternion.Euler(-17f, 0f, 0f);
            Box(env, "RoofFascia", darkWood, new Vector3(0f, 3.38f, 4.7f), new Vector3(halfLength * 2f + 1f, 0.14f, 0.14f));
            Box(env, "RoofRidge", roof, new Vector3(0f, 4.55f, 8.6f), new Vector3(halfLength * 2f + 1f, 1.3f, 2.4f));

            // Сад: клёны, фонарь, камни, дорожка из плоских камней — за плоскостью боя.
            Prop(env, "Maple_A", new Vector3(-6.4f, 0f, 4.0f), 1.45f, 20f);
            Prop(env, "Maple_B", new Vector3(7.2f, 0f, 3.8f), 1.6f, -35f);
            Prop(env, "Maple_A", new Vector3(12.5f, 0f, 3.2f), 1.1f, 140f);
            Prop(env, "Maple_B", new Vector3(-13f, 0f, 3.6f), 1.2f, 75f);
            Prop(env, "Lantern", new Vector3(-3.1f, 0f, 4.4f), 1.1f, 15f);
            Prop(env, "Rock_C", new Vector3(3.3f, 0f, 4.7f), 1.3f, 30f);
            Prop(env, "Rock_A", new Vector3(4.2f, 0f, 4.1f), 1f, 80f);
            Prop(env, "Rock_B", new Vector3(-3.9f, 0f, 4.0f), 1f, 10f);
            for (var i = 0; i < 4; i++)
            {
                var stone = Prop(env, "Rock_B", new Vector3(0.6f + i * 0.75f, 0f, 2.6f + i * 0.55f), 1.25f, i * 47f);
                if (stone != null)
                    stone.transform.localScale = new Vector3(1.4f, 1.1f, 0.22f); // ось Z меша — высота (до поворота корня)
            }

            // Края арены (±arenaHalfWidth): бамбуковая ограда поперёк — видно, что дальше хода нет.
            foreach (var side in new[] { -1f, 1f })
            {
                for (var k = 0; k < 2; k++)
                    Prop(env, "BambooFence", new Vector3(side * (arenaHalfWidth + 0.9f), 0f, 0.4f + k * 2.4f), 1f, 90f);
            }

            // Передний план: низкие кусты и камень по краям кадра, не выше колена — бойцов не заслоняют.
            Prop(env, "Bush_A", new Vector3(-7.6f, 0f, -3.2f), 1.2f, 0f);
            Prop(env, "Bush_B", new Vector3(8.1f, 0f, -3.5f), 1.1f, 60f);
            Prop(env, "Rock_A", new Vector3(-5.2f, 0f, -3.9f), 0.7f, 120f);

            // Задник над крышей: дальняя зелень (крупные облачка кустов), уходит в дымку.
            var rng = new System.Random(5);
            for (var i = 0; i < 9; i++)
            {
                var far = Prop(env, rng.NextDouble() < 0.5 ? "Bush_A" : "Bush_B",
                    new Vector3(-20f + i * 5f + (float)rng.NextDouble() * 2f, 3.4f + (float)rng.NextDouble() * 1.2f, 12f + (float)rng.NextDouble() * 3f),
                    4.5f + (float)rng.NextDouble() * 2f, (float)rng.NextDouble() * 360f);
                foreach (var r in far != null ? far.GetComponentsInChildren<Renderer>() : new Renderer[0])
                {
                    r.sharedMaterial = farGreen;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        /// <summary>Свет двора: дневное солнце с тенями листвы (cookie), светлый отражённый от песка свет, дымка, небо.</summary>
        public static void ApplyLighting(Light sun, Camera camera)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.7f, 0.82f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.6f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.46f, 0.41f, 0.34f); // светлый песок подсвечивает снизу
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.78f, 0.83f, 0.87f);
            RenderSettings.fogStartDistance = 18f;
            RenderSettings.fogEndDistance = 60f;

            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(48f, 25f, 0f);
                sun.color = new Color(1f, 0.96f, 0.88f);
                sun.intensity = 1.25f;
                sun.cookie = LeafCookie();
                var data = sun.GetUniversalAdditionalLightData();
                data.lightCookieSize = new Vector2(5f, 5f);
                EnableLightCookies();
            }

            if (camera != null)
            {
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.74f, 0.82f, 0.9f);
            }
        }

        private static void EnableLightCookies()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset", new[] { "Assets/Settings" }))
            {
                var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid));
                var so = new SerializedObject(asset);
                var prop = so.FindProperty("m_SupportsLightCookies");
                if (prop != null && !prop.boolValue)
                {
                    prop.boolValue = true;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        // ---------------------------------------------------------------- построение

        private static GameObject Box(Transform parent, string name, Material material, Vector3 position, Vector3 size, bool collider = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider)
                Object.DestroyImmediate(go.GetComponent<Collider>());
            go.isStatic = true;
            return go;
        }

        /// <summary>Объект из DojoProps.fbx (по имени меша), материалы — тун-материалы двора по имени материала Blender.</summary>
        private static GameObject Prop(Transform parent, string mesh, Vector3 position, float scale, float yaw)
        {
            var source = AssetDatabase.LoadAllAssetsAtPath(PropsPath).OfType<GameObject>().FirstOrDefault(g => g.name == mesh);
            if (source == null)
            {
                Debug.LogWarning($"Сад при додзё: нет {mesh} в {PropsPath} — соберите ArtSource/Blender/build_dojo_assets.py.");
                return null;
            }

            var go = Object.Instantiate(source, parent);
            go.name = mesh;
            go.transform.localPosition = position;
            // Корень из FBX уже повёрнут (Blender Z-вверх → Unity Y-вверх): поворот по Y — поверх него.
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * source.transform.localRotation;
            go.transform.localScale = source.transform.localScale * scale;
            foreach (var renderer in go.GetComponentsInChildren<Renderer>())
            {
                renderer.sharedMaterials = renderer.sharedMaterials
                    .Select(m => m == null ? null : Mat(m.name, m.color)).ToArray();
            }

            foreach (var c in go.GetComponentsInChildren<Collider>())
                Object.DestroyImmediate(c);
            go.isStatic = true;
            return go;
        }

        /// <summary>Тун-материал двора (создаётся один раз; правки в ассете не перезаписываются).</summary>
        private static Material Mat(string name, Color color, Texture2D texture = null, Vector2 tiling = default)
        {
            var path = $"{Root}/Materials/M_Dojo_{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
                return existing;
            var mat = new Material(Shader.Find(VisualStyle.ToonShader));
            mat.SetColor("_BaseColor", color);
            if (texture != null)
            {
                mat.SetTexture("_BaseMap", texture);
                mat.SetTextureScale("_BaseMap", tiling == default ? Vector2.one : tiling);
            }
            mat.SetColor("_ShadowTint", new Color(0.66f, 0.66f, 0.76f));
            mat.SetColor("_MidTint", new Color(0.88f, 0.87f, 0.9f));
            mat.SetFloat("_SpecStrength", 0.03f);
            mat.SetFloat("_RimStrength", 0.04f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        // ---------------------------------------------------------------- процедурные текстуры

        /// <summary>Песок с граблями: бесшовные полосы вдоль линии боя + зерно (зерно генератора фиксировано).</summary>
        private static Texture2D SandTexture()
        {
            const int size = 512;
            var path = $"{Root}/Textures/T_Dojo_Sand.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null)
                return existing;

            var rng = new System.Random(1);
            var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var ripple = Mathf.Sin(y / (float)size * Mathf.PI * 2f * 22f + Mathf.Sin(x / (float)size * Mathf.PI * 2f) * 0.6f);
                    var grain = (float)rng.NextDouble() - 0.5f;
                    var v = 1f + ripple * 0.045f + grain * 0.06f;
                    pixels[y * size + x] = new Color(v, v * 0.995f, v * 0.985f);
                }
            }

            return SavePng(tex, pixels, path, TextureWrapMode.Repeat);
        }

        /// <summary>Тени листвы для солнца: светлое поле с мягкими тёмными пятнами, бесшовное (пятна переносятся через край).</summary>
        private static Texture2D LeafCookie()
        {
            const int size = 256;
            var path = $"{Root}/Textures/T_Dojo_LeafCookie.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null)
                return existing;

            var rng = new System.Random(3);
            var shade = new float[size * size];
            for (var b = 0; b < 46; b++)
            {
                var cx = (float)rng.NextDouble() * size;
                var cy = (float)rng.NextDouble() * size;
                var r = 8f + (float)rng.NextDouble() * 20f;
                for (var y = 0; y < size; y++)
                {
                    for (var x = 0; x < size; x++)
                    {
                        var dx = Mathf.Abs(x - cx);
                        dx = Mathf.Min(dx, size - dx);
                        var dy = Mathf.Abs(y - cy);
                        dy = Mathf.Min(dy, size - dy);
                        var d = Mathf.Sqrt(dx * dx + dy * dy) / r;
                        if (d < 1f)
                            shade[y * size + x] = Mathf.Max(shade[y * size + x], Mathf.SmoothStep(1f, 0f, d));
                    }
                }
            }

            var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            var pixels = shade.Select(s => Color.white * (1f - 0.25f * s)).ToArray();
            return SavePng(tex, pixels, path, TextureWrapMode.Repeat);
        }

        private static Texture2D SavePng(Texture2D tex, Color[] pixels, string path, TextureWrapMode wrap)
        {
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = wrap;
            importer.sRGBTexture = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
