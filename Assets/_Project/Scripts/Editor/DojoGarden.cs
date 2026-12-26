using System.Collections.Generic;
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
    /// Формы — свои: примитивы и ArtSource/Blender/build_dojo_assets.py (клёны, фонарь, камни, ограда).
    /// Фактуры — CC0 с Poly Haven (Textures/PolyHaven, список в GAME_DESIGN.md 12.9) в мировой проекции;
    /// листва и тени листвы — генерируются здесь.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class DojoGarden
    {
        private const string Root = "Assets/_Project/Art/Environment/Dojo";
        private const string PropsPath = Root + "/DojoProps.fbx";
        private const string PolyHavenFolder = Root + "/Textures/PolyHaven";

        private static readonly Dictionary<string, Material> Built = new();

        public static void Create(float arenaHalfWidth)
        {
            EnsureFolder(Root + "/Materials");
            EnsureFolder(Root + "/Textures");
            var env = new GameObject("Environment (Сад при додзё)").transform;
            Built.Clear();

            var sand = Surface("Sand");
            var plaster = Surface("Plaster");
            var darkWood = Surface("DarkWood");
            var deckWood = Surface("DeckWood");
            var paper = Surface("ShojiPaper");
            var roof = Surface("RoofTile");
            var farGreen = Surface("FarGreen");

            // Пол — те же размеры по X, что у тестовой арены, и дальше назад под постройку.
            Box(env, "Sand", sand, new Vector3(0f, -0.1f, -2f), new Vector3(arenaHalfWidth * 2f + 22f, 0.2f, 22f), collider: true);

            // Постройка додзё за садом: веранда, белая стена с тёмными стойками и балками, сёдзи, навес крыши.
            const float wallZ = 7.2f;
            const float halfLength = 14f;
            Box(env, "Engawa", deckWood, new Vector3(0f, 0.42f, 6.1f), new Vector3(halfLength * 2f, 0.1f, 1.5f));
            // Каменный фундамент под верандой — вместо тёмной пустоты между опорами.
            Box(env, "Foundation", Surface("Foundation"), new Vector3(0f, 0.185f, 6.55f), new Vector3(halfLength * 2f, 0.37f, 1.4f));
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

            // Задник над крышей: дальняя линия деревьев из карточек листвы, уходит в дымку, тень не бросает.
            var treeLine = Prop(env, "TreeLine", new Vector3(0f, 4.6f, 13f), 1.3f, 0f);
            foreach (var r in treeLine != null ? treeLine.GetComponentsInChildren<Renderer>() : new Renderer[0])
            {
                r.sharedMaterials = r.sharedMaterials.Select(_ => farGreen).ToArray();
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// <summary>Свет двора: дневное солнце с тенями листвы (cookie), светлый отражённый от песка свет, дымка, небо.</summary>
        public static void ApplyLighting(Light sun, Camera camera)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            // Стиль по референсам владельца: тёплое солнце, холодный сине-фиолетовый свет неба в тенях.
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.63f, 0.88f);
            RenderSettings.ambientEquatorColor = new Color(0.72f, 0.64f, 0.7f);
            RenderSettings.ambientGroundColor = new Color(0.56f, 0.47f, 0.4f); // светлый песок подсвечивает снизу
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.8f, 0.85f, 0.93f);
            RenderSettings.fogStartDistance = 18f;
            RenderSettings.fogEndDistance = 60f;

            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(48f, 25f, 0f);
                sun.color = new Color(1f, 0.88f, 0.72f);
                sun.intensity = 1.5f;
                sun.cookie = LeafCookie();
                var data = sun.GetUniversalAdditionalLightData();
                data.lightCookieSize = new Vector2(5f, 5f);
                EnableLightCookies();
            }

            if (camera != null)
            {
                camera.clearFlags = CameraClearFlags.Skybox;
                RenderSettings.skybox = SkyMaterial();
            }
        }

        private static Material SkyMaterial()
        {
            var path = $"{Root}/Materials/M_Dojo_Sky.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("PutMastera/GradientSky"));
                AssetDatabase.CreateAsset(mat, path);
            }

            mat.SetColor("_ZenithColor", new Color(0.3f, 0.52f, 0.9f));
            mat.SetColor("_HorizonColor", new Color(0.88f, 0.9f, 0.95f));
            mat.SetFloat("_Exponent", 0.55f);
            EditorUtility.SetDirty(mat);
            return mat;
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
                    .Select(m => m == null ? null : Surface(m.name, m.color)).ToArray();
            }

            foreach (var c in go.GetComponentsInChildren<Collider>())
                Object.DestroyImmediate(c);
            go.isStatic = true;
            return go;
        }

        /// <summary>
        /// Материал поверхности двора по имени (имена материалов Blender из DojoProps.fbx — те же):
        /// фактура Poly Haven или своя листва, мировая проекция, оттенок поверх фактуры.
        /// </summary>
        private static Material Surface(string name, Color fallback = default)
        {
            if (Built.TryGetValue(name, out var cached))
                return cached;

            var m = name switch
            {
                "Sand" => Rake(Mat(name, new Color(1.08f, 1.07f, 1.05f), PolyHaven("stadium_limestone_gravel_floor", "2k"), 0.5f, 0.8f)),
                "Plaster" => Mat(name, new Color(1.02f, 1.0f, 0.97f), PolyHaven("white_stucco"), 0.5f, 0.7f),
                "DarkWood" => Mat(name, new Color(0.62f, 0.55f, 0.5f), PolyHaven("dark_wooden_planks"), 0.5f, 1f),
                "DeckWood" => Mat(name, new Color(0.85f, 0.74f, 0.62f), PolyHaven("hinoki_planks"), 0.53f, 1f),
                "RoofTile" => Mat(name, new Color(0.85f, 0.88f, 0.94f), PolyHaven("grey_roof_tiles_02"), 0.67f, 1.2f),
                "Bark" => Mat(name, new Color(0.9f, 0.82f, 0.78f), PolyHaven("trident_maple_bark"), 0.56f, 1.2f),
                "Stone" => Mat(name, new Color(0.95f, 0.94f, 0.9f), PolyHaven("rock_boulder_dry"), 0.56f, 1.2f),
                // Фонарь — тёсаный камень: та же фактура мельче и серее (без «мраморных» разводов).
                "CarvedStone" => Mat(name, new Color(0.8f, 0.82f, 0.84f), PolyHaven("rock_boulder_dry"), 1.6f, 0.8f),
                "Foundation" => Mat(name, new Color(0.95f, 0.95f, 0.95f), PolyHaven("japanese_stone_wall"), 0.53f, 1.2f),
                "Bamboo" => Mat(name, new Color(0.95f, 0.9f, 0.68f), PolyHaven("bamboo_veneer"), 1f, 0.8f),
                "MapleLeaves" => Foliage(name, Color.white, LeafCards("Maple", MaplePalette, 31)),
                "BushLeaves" => Foliage(name, Color.white, LeafCards("Bush", BushPalette, 47)),
                "FarGreen" => Foliage(name, new Color(0.78f, 0.86f, 0.9f), LeafCards("Bush", BushPalette, 47)),
                "ShojiPaper" => Mat(name, new Color(0.99f, 0.97f, 0.92f), (WashiTexture(), null), 0.8f, 0f),
                _ => Mat(name, fallback == default ? Color.gray : fallback, (null, null), 1f, 0f),
            };
            Built[name] = m;
            return m;
        }

        private static readonly Color[] MaplePalette =
        {
            new(0.72f, 0.1f, 0.07f), new(0.84f, 0.18f, 0.08f), new(0.92f, 0.32f, 0.1f),
            new(0.96f, 0.5f, 0.14f), new(0.98f, 0.68f, 0.22f),
        };

        private static readonly Color[] BushPalette =
        {
            new(0.17f, 0.32f, 0.16f), new(0.24f, 0.42f, 0.2f), new(0.33f, 0.52f, 0.24f), new(0.45f, 0.6f, 0.3f),
        };

        /// <summary>Листва карточками: прозрачность по листьям, обе стороны, нормали кроны из модели, тень от листьев.</summary>
        private static Material Foliage(string name, Color tint, Texture2D cards)
        {
            var mat = Mat(name, tint, (null, null), 1f, 0f);
            mat.SetTexture("_BaseMap", cards);
            mat.SetTextureScale("_BaseMap", Vector2.one);
            mat.SetFloat("_Cutoff", 0.5f);
            mat.SetFloat("_Cull", 0f);
            SetKeyword(mat, "_ALPHATEST_ON", "_AlphaClip", true);
            SetKeyword(mat, "_FOLIAGE", "_Foliage", true);
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            mat.SetColor("_ShadowTint", new Color(0.46f, 0.42f, 0.72f));
            mat.SetColor("_MidTint", new Color(0.86f, 0.78f, 0.9f));
            mat.SetFloat("_StepSoftness", 0.22f); // крона — мягкий переход
            mat.SetFloat("_RimStrength", 0.25f);  // просвет по краю кроны
            return mat;
        }

        /// <summary>Тун-материал двора: создаётся или обновляется при каждой сборке (настройки задаёт генератор).</summary>
        private static Material Mat(string name, Color color, (Texture2D albedo, Texture2D normal) maps, float perMeter, float bump)
        {
            var path = $"{Root}/Materials/M_Dojo_{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find(VisualStyle.ToonShader));
                AssetDatabase.CreateAsset(mat, path);
            }

            mat.SetColor("_BaseColor", color);
            mat.SetTexture("_BaseMap", maps.albedo);
            mat.SetTexture("_BumpMap", maps.normal);
            mat.SetFloat("_BumpScale", bump);
            mat.SetFloat("_TriplanarScale", perMeter);
            SetKeyword(mat, "_TRIPLANAR", "_Triplanar", maps.albedo != null);
            SetKeyword(mat, "_NORMALMAP", null, maps.normal != null && bump > 0f);
            mat.SetColor("_ShadowTint", new Color(0.5f, 0.5f, 0.78f));
            mat.SetColor("_MidTint", new Color(0.84f, 0.8f, 0.92f));
            mat.SetFloat("_SpecStrength", 0.03f);
            mat.SetFloat("_RimStrength", 0.04f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Граблёные бороздки по песку — вдоль линии боя, шаг ~6 см (своя карта нормалей, слой «Рельеф сверху»).</summary>
        private static Material Rake(Material mat)
        {
            mat.SetTexture("_DetailBumpMap", RakeNormal());
            mat.SetFloat("_DetailBumpScale", 1.4f);
            mat.SetFloat("_DetailScale", 2f);
            SetKeyword(mat, "_DETAIL", "_Detail", true);
            return mat;
        }

        private static void SetKeyword(Material mat, string keyword, string toggle, bool on)
        {
            if (toggle != null)
                mat.SetFloat(toggle, on ? 1f : 0f);
            if (on)
                mat.EnableKeyword(keyword);
            else
                mat.DisableKeyword(keyword);
        }

        /// <summary>Фактура Poly Haven (цвет + нормали OpenGL, jpg); импорт настраивается при первом обращении.</summary>
        private static (Texture2D, Texture2D) PolyHaven(string id, string resolution = "1k")
        {
            var albedo = $"{PolyHavenFolder}/{id}_diff_{resolution}.jpg";
            var normal = $"{PolyHavenFolder}/{id}_nor_gl_{resolution}.jpg";
            if (!File.Exists(albedo))
            {
                Debug.LogWarning($"Сад при додзё: нет фактуры {albedo} (Poly Haven, CC0: polyhaven.com/a/{id}).");
                return (null, null);
            }

            Configure(albedo, false);
            Configure(normal, true);
            return (AssetDatabase.LoadAssetAtPath<Texture2D>(albedo), AssetDatabase.LoadAssetAtPath<Texture2D>(normal));
        }

        private static void Configure(string path, bool normalMap)
        {
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
                return;
            var type = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType == type && importer.wrapMode == TextureWrapMode.Repeat)
                return;
            importer.textureType = type;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.sRGBTexture = !normalMap;
            importer.SaveAndReimport();
        }

        // ---------------------------------------------------------------- процедурные текстуры

        /// <summary>
        /// Карточка листвы: пучок пятипалых листьев с прозрачностью между ними (бесшовность не нужна — карточка целиком).
        /// Цвет листа — из палитры, к центру пучка темнее (самозатенение), светлая жилка.
        /// </summary>
        private static Texture2D LeafCards(string name, Color[] palette, int seed)
        {
            const int size = 512;
            var path = $"{Root}/Textures/T_Dojo_{name}Cards.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null)
                return existing;

            var rng = new System.Random(seed);
            var pixels = new Color[size * size]; // прозрачный фон
            const float c = size / 2f;
            for (var leaf = 0; leaf < 70; leaf++)
            {
                var a = (float)rng.NextDouble() * Mathf.PI * 2f;
                var r = Mathf.Sqrt((float)rng.NextDouble()) * size * 0.36f;
                float cx = c + Mathf.Cos(a) * r, cy = c + Mathf.Sin(a) * r;
                var radius = size * (0.05f + (float)rng.NextDouble() * 0.035f);
                var turn = (float)rng.NextDouble() * Mathf.PI * 2f;
                var colour = palette[rng.Next(palette.Length)];
                var depth = 0.72f + 0.28f * (r / (size * 0.36f)); // ближе к центру пучка — темнее
                var e = Mathf.CeilToInt(radius);
                for (var dy = -e; dy <= e; dy++)
                {
                    for (var dx = -e; dx <= e; dx++)
                    {
                        int x = (int)cx + dx, y = (int)cy + dy;
                        if (x < 0 || y < 0 || x >= size || y >= size)
                            continue;
                        var d = Mathf.Sqrt(dx * dx + dy * dy) / radius;
                        var angle = Mathf.Atan2(dy, dx) + turn;
                        // Пять острых долей клёна.
                        var edge = 0.45f + 0.55f * Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * 2.5f)), 2f);
                        if (d > edge)
                            continue;
                        var vein = Mathf.Abs(Mathf.Sin(angle * 2.5f)) < 0.07f && d < edge * 0.85f ? 1.12f : 1f;
                        var shade = depth * (0.9f + 0.1f * (1f - d / edge)) * vein;
                        pixels[y * size + x] = new Color(colour.r * shade, colour.g * shade, colour.b * shade, 1f);
                    }
                }
            }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.mipMapsPreserveCoverage = true; // листья не «тают» вдали
            importer.alphaTestReferenceValue = 0.5f;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Бороздки грабель: 8 желобков на тайл (тайл 0,5 м), лёгкая волна вдоль — бесшовно.</summary>
        private static Texture2D RakeNormal()
        {
            const int size = 256;
            var path = $"{Root}/Textures/T_Dojo_Rake_N.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null)
                return existing;

            float Height(float u, float v)
            {
                var wave = Mathf.Sin(u * Mathf.PI * 2f) * 0.08f + Mathf.Sin(u * Mathf.PI * 4f + 1.3f) * 0.03f;
                var s = Mathf.Sin((v + wave) * Mathf.PI * 2f * 8f);
                return Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 0.7f); // гребни чуть площе синуса
            }

            var pixels = new Color[size * size];
            const float e = 1f / size;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    float u = x * e, v = y * e;
                    var hx = Height(u + e, v) - Height(u - e, v);
                    var hy = Height(u, v + e) - Height(u, v - e);
                    var n = new Vector3(-hx * 1.2f, -hy * 1.2f, 1f).normalized;
                    pixels[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f);
                }
            }

            return SavePng(new Texture2D(size, size, TextureFormat.RGB24, false), pixels, path, TextureWrapMode.Repeat, true);
        }

        /// <summary>Бумага васи для сёдзи: мягкая облачность и длинные светлые/тёмные волокна, бесшовно.</summary>
        private static Texture2D WashiTexture()
        {
            const int size = 512;
            var path = $"{Root}/Textures/T_Dojo_Washi.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null)
                return existing;

            var rng = new System.Random(21);
            var tone = new float[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    float u = x / (float)size * Mathf.PI * 2f, v = y / (float)size * Mathf.PI * 2f;
                    tone[y * size + x] = 0.93f + 0.025f * Mathf.Sin(u * 3f + Mathf.Sin(v * 2f)) * Mathf.Sin(v * 4f + 0.7f)
                                               + 0.015f * Mathf.Sin(u * 9f + v * 5f);
                }
            }

            for (var f = 0; f < 700; f++)
            {
                float x = (float)rng.NextDouble() * size, y = (float)rng.NextDouble() * size;
                var angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                var length = 20 + rng.Next(70);
                var shade = rng.NextDouble() < 0.7 ? 0.05f : -0.06f;
                for (var t = 0; t < length; t++)
                {
                    angle += ((float)rng.NextDouble() - 0.5f) * 0.25f; // волокно чуть вьётся
                    x += Mathf.Cos(angle);
                    y += Mathf.Sin(angle);
                    var i = ((int)y % size + size) % size * size + ((int)x % size + size) % size;
                    tone[i] = Mathf.Clamp01(tone[i] + shade);
                }
            }

            return SavePng(new Texture2D(size, size, TextureFormat.RGB24, false),
                tone.Select(v => new Color(v, v, v)).ToArray(), path, TextureWrapMode.Repeat, false);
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
            return SavePng(tex, pixels, path, TextureWrapMode.Repeat, false);
        }

        private static Texture2D SavePng(Texture2D tex, Color[] pixels, string path, TextureWrapMode wrap, bool normalMap)
        {
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = wrap;
            importer.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !normalMap;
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
