using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using PutMastera.Effects;

namespace PutMastera.EditorTools
{
    /// <summary>
    /// Арена «Сад при додзё» (этап 10Е, вариант В владельца): светлый песок, клёны, белые стены, тёмные балки,
    /// день, мягкие тени листвы. Три плана: передний (низкие кусты по краям кадра), бойцы (плоскость z = 0),
    /// задник (постройка, сад, дальняя зелень, дымка). Пол, плоскость боя и границы арены — те же, что в тестовой.
    /// Формы — свои: примитивы и ArtSource/Blender/build_dojo_assets.py (клёны, фонарь, камни, ограда).
    /// Фактуры — CC0 с Poly Haven (Textures/PolyHaven, список в GAME_DESIGN.md 12.9) в мировой проекции;
    /// листва, трава, бумага и бороздки — генерируются здесь; трава, папоротник, мшистые камни — модели Poly Haven.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class DojoGarden
    {
        private const string Root = "Assets/_Project/Art/Environment/Dojo";
        private const string PropsPath = Root + "/DojoProps.fbx";
        private const string PolyHavenFolder = Root + "/Textures/PolyHaven";
        private const string HallPath = Root + "/DojoHall.fbx";
        private const string PolyHavenModels = "Assets/_Project/Art/Environment/PolyHaven";

        private static readonly Dictionary<string, Material> Built = new();

        public static void Create(float arenaHalfWidth)
        {
            EnsureFolder(Root + "/Materials");
            EnsureFolder(Root + "/Textures");
            var env = new GameObject("Environment (Сад при додзё)").transform;
            Built.Clear();
            var stone = Surface("Foundation");

            // Земля — газон; под бойцами — каменная кладка из крупных плит с бордюром, дорожка к ступеням зала.
            Box(env, "Lawn", Surface("Lawn"), new Vector3(0f, -0.1f, -1f), new Vector3(arenaHalfWidth * 2f + 26f, 0.2f, 34f), collider: true);
            const float pavingFront = -2.8f, pavingBack = 2.2f, pavingHalf = 13f;
            Box(env, "Paving", Surface("Paving"), new Vector3(0f, -0.07f, (pavingFront + pavingBack) / 2f),
                new Vector3(pavingHalf * 2f, 0.16f, pavingBack - pavingFront));
            Box(env, "Path", Surface("Paving"), new Vector3(0f, -0.07f, 3.05f), new Vector3(3.4f, 0.16f, 1.7f));
            foreach (var z in new[] { pavingFront, pavingBack })
                Box(env, "Curb", stone, new Vector3(0f, 0.0f, z), new Vector3(pavingHalf * 2f, 0.12f, 0.22f));

            // Зал додзё (свой, ArtSource/Blender/build_dojo_hall.py) и стена сада по бокам от него.
            // Фасад зала в Blender смотрит в −Y, после импорта — в +Z: разворот на 180°, чтобы ступени и сёдзи были к камере.
            var hall = Prop(env, "DojoHall", new Vector3(0f, 0f, 9.4f), 1f, 180f, HallPath);
            for (var i = 0; i < 4; i++)
            {
                foreach (var side in new[] { -1f, 1f })
                    Prop(env, "GardenWall", new Vector3(side * (7.75f + i * 4f), 0f, 8.6f), 1f, 0f, HallPath); // от боковой стены зала (±5,75)
            }

            // Клёны — по бокам от зала, кроны сжаты в глубину (с боевой камеры не видно), чтобы не входить в крышу и стену.
            var trees = new[]
            {
                Tree(env, "Maple_A", new Vector3(-11.5f, 0f, 4.2f), 1.1f, 20f),
                Tree(env, "Maple_B", new Vector3(13.2f, 0f, 3.9f), 1.15f, -35f),
                Tree(env, "Maple_B", new Vector3(-16f, 0f, 6f), 1.15f, 75f),
                Tree(env, "Maple_A", new Vector3(16.5f, 0f, 6.1f), 1.1f, 140f),
                // За стеной сада: красные кроны поверх черепичного гребня — цвет в глубине кадра.
                Tree(env, "Maple_B", new Vector3(-12.8f, 0f, 11f), 1.35f, 200f),
                Tree(env, "Maple_A", new Vector3(13.6f, 0f, 11.5f), 1.2f, 60f),
                Tree(env, "Maple_A", new Vector3(-19f, 0f, 10.5f), 1.2f, 300f),
                Tree(env, "Maple_B", new Vector3(19.5f, 0f, 10f), 1.25f, 10f),
            };

            // Сад: фонарь у дорожки, мшистые камни (Poly Haven) у цоколя и фонаря, папоротники по углам цоколя.
            // Пара фонарей по бокам дорожки к ступеням.
            Prop(env, "Lantern", new Vector3(-3.0f, 0f, 3.5f), 1.1f, 15f);
            Prop(env, "Lantern", new Vector3(3.0f, 0f, 3.5f), 1.1f, -15f);
            var r0 = 0;
            foreach (var (x, z, size, yaw) in new[] { (4.9f, 3.9f, 0.9f, 30f), (5.9f, 3.3f, 0.55f, 90f), (-5.6f, 3.4f, 0.7f, 160f), (-6.6f, 4.0f, 0.5f, 10f), (7.3f, 4.5f, 0.6f, 250f) })
                PolyHavenProp(env, "rock_moss_set_01", new Vector3(x, 0f, z), size, yaw, r0++);
            var f0 = 0;
            foreach (var (x, z, yaw) in new[] { (-6.9f, 4.6f, 10f), (6.9f, 4.6f, 200f), (-2.3f, 4.0f, 70f), (3.9f, 3.3f, 300f), (-9.4f, 7.6f, 0f), (9.5f, 7.7f, 120f), (-4.4f, 3.9f, 40f), (5.2f, 4.2f, 170f) })
                PolyHavenProp(env, "fern_02", new Vector3(x, 0f, z), 1.3f, yaw, f0++);

            // Трава: участки газона 2 × 2 м (свои карточки травинок) по всей земле, кроме кладки, дорожки и цоколя;
            // у краёв кладки и цоколя — пучки Poly Haven погуще.
            var rng = new System.Random(9);
            for (var x = -19f; x <= 19f; x += 1.8f)
            {
                for (var z = -9f; z <= 8.2f; z += 1.8f)
                {
                    var px = x + ((float)rng.NextDouble() - 0.5f) * 0.6f;
                    var pz = z + ((float)rng.NextDouble() - 0.5f) * 0.6f;
                    var onPaving = Mathf.Abs(px) < pavingHalf + 1.1f && pz > -4.2f && pz < pavingBack + 1.1f;
                    var onPath = Mathf.Abs(px) < 2.8f && pz < 4.5f;
                    var underHall = Mathf.Abs(px) < 7.8f && pz > 3.6f;
                    if (onPaving || onPath || underHall)
                        continue;
                    var patch = Prop(env, "GrassPatch", new Vector3(px, 0f, pz), 0.9f + (float)rng.NextDouble() * 0.3f, (float)rng.NextDouble() * 360f);
                    foreach (var r in patch != null ? patch.GetComponentsInChildren<Renderer>() : new Renderer[0])
                        r.shadowCastingMode = ShadowCastingMode.Off;
                }
            }

            for (var i = 0; i < 70; i++)
            {
                var edgeZ = pavingBack + 0.45f; // только у дальнего края кладки: перед бойцами ничего высокого
                var gx = ((float)rng.NextDouble() * 2f - 1f) * pavingHalf;
                if (edgeZ > 0f && Mathf.Abs(gx) < 2f)
                    continue; // дорожка к залу
                PolyHavenProp(env, "grass_medium_01", new Vector3(gx, 0f, edgeZ + ((float)rng.NextDouble() - 0.5f) * 0.4f),
                    1.2f + (float)rng.NextDouble() * 0.5f, (float)rng.NextDouble() * 360f, rng.Next(64), shadows: false);
            }

            // Опавшие листья: гуще под клёнами и у краёв кладки, реже к центру (бойцы читаются на чистом камне).
            for (var x = -18f; x <= 18f; x += 2f)
            {
                for (var z = -6f; z <= 8f; z += 2f)
                {
                    var nearTree = trees.Any(t => t != null && Mathf.Abs(t.transform.position.x - x) < 4f && Mathf.Abs(t.transform.position.z - z) < 4f);
                    var centre = Mathf.Abs(x) < 6f && z > pavingFront && z < pavingBack;
                    if ((float)rng.NextDouble() > (nearTree ? 0.95f : centre ? 0.12f : 0.45f) || (Mathf.Abs(x) < 7.8f && z > 3.6f))
                        continue;
                    var leaves = Prop(env, "FallenLeaves", new Vector3(x + ((float)rng.NextDouble() - 0.5f) * 1.2f, 0f, z + ((float)rng.NextDouble() - 0.5f) * 1.2f),
                        0.8f + (float)rng.NextDouble() * 0.5f, (float)rng.NextDouble() * 360f);
                    foreach (var r in leaves != null ? leaves.GetComponentsInChildren<Renderer>() : new Renderer[0])
                        r.shadowCastingMode = ShadowCastingMode.Off;
                }
            }

            // Края арены (±arenaHalfWidth): бамбуковая ограда поперёк кладки — видно, что дальше хода нет.
            foreach (var side in new[] { -1f, 1f })
                Prop(env, "BambooFence", new Vector3(side * (arenaHalfWidth + 0.9f), 0f, 0.2f), 1f, 90f);

            // Кусты — у стены сада по бокам от зала (перед бойцами ничего: передний план не перекрывает персонажей).
            Prop(env, "Bush_A", new Vector3(-9.5f, 0f, 7.6f), 1.2f, 0f);
            Prop(env, "Bush_B", new Vector3(9.8f, 0f, 7.5f), 1.1f, 60f);

            // Задник: ряд зелёных деревьев за стеной (за залом — дальше), уходит в дымку, тень не бросает.
            for (var i = 0; i < 12; i++)
            {
                var gx = -24f + i * 4.4f + ((float)rng.NextDouble() - 0.5f) * 1.6f;
                var gz = (Mathf.Abs(gx) < 10.5f ? 17.5f : 13.5f) + (float)rng.NextDouble() * 2.5f;
                // Фон за стеной камера близко не видит: сразу упрощённая модель (_LOD1) — на вид то же, треугольников втрое меньше.
                var green = Prop(env, (i % 2 == 0 ? "GreenTree_A" : "GreenTree_B") + "_LOD1", new Vector3(gx, 0f, gz),
                    1.1f + (float)rng.NextDouble() * 0.35f, (float)rng.NextDouble() * 360f);
                foreach (var r in green != null ? green.GetComponentsInChildren<Renderer>() : new Renderer[0])
                    r.shadowCastingMode = ShadowCastingMode.Off;
            }

            CheckClearance(hall, trees);
        }

        /// <summary>Клён с кроной, сжатой в глубину (ось Z сцены): с боевой камеры форма та же, а в постройки не входит.</summary>
        private static GameObject Tree(Transform parent, string mesh, Vector3 position, float scale, float yaw)
        {
            var tree = Prop(parent, mesh, position, scale, yaw);
            if (tree == null)
                return null;
            var holder = new GameObject(mesh + " (сжат в глубину)").transform;
            holder.SetParent(parent, false);
            holder.localPosition = position;
            holder.localScale = new Vector3(1f, 1f, 0.6f);
            tree.transform.SetParent(holder, true);
            holder.gameObject.isStatic = true;
            AddLod(holder.gameObject, tree, mesh, position, scale, yaw, 0.5f);
            return tree;
        }

        /// <summary>
        /// LOD дерева: вблизи — полная модель; когда дерево занимает меньше switchHeight высоты экрана — упрощённая
        /// (mesh_LOD1: тот же силуэт, меньше ветвей, листья крупнее); меньше 1,5 % — не рисуется.
        /// </summary>
        private static void AddLod(GameObject group, GameObject full, string mesh, Vector3 position, float scale, float yaw, float switchHeight)
        {
            var lod1 = Prop(group.transform.parent, mesh + "_LOD1", position, scale, yaw);
            if (lod1 == null)
                return;
            lod1.transform.SetParent(group.transform, true);
            foreach (var r in lod1.GetComponentsInChildren<Renderer>())
                r.shadowCastingMode = full.GetComponentInChildren<Renderer>().shadowCastingMode;
            var lods = group.AddComponent<LODGroup>();
            lods.SetLODs(new[]
            {
                new LOD(switchHeight, full.GetComponentsInChildren<Renderer>()),
                new LOD(0.015f, lod1.GetComponentsInChildren<Renderer>()),
            });
            lods.RecalculateBounds();
        }

        /// <summary>Проверка: кроны не должны входить в зал (крышу) — иначе предупреждение с именем дерева.</summary>
        private static void CheckClearance(GameObject hall, GameObject[] trees)
        {
            if (hall == null)
                return;
            var hallBounds = hall.GetComponentInChildren<Renderer>().bounds;
            foreach (var tree in trees.Where(t => t != null))
            {
                var b = tree.GetComponentInChildren<Renderer>().bounds;
                if (b.Intersects(hallBounds))
                    Debug.LogWarning($"Сад при додзё: крона {tree.name} у {tree.transform.position} задевает зал ({b.min}..{b.max} и {hallBounds.min}..{hallBounds.max}).");
            }
        }

        /// <summary>Свет двора: тёплое дневное солнце, холодный свет неба, светлая подсветка от земли, дымка, небо.</summary>
        public static void ApplyLighting(Light sun, Camera camera)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            // Стиль по референсам владельца: тёплое солнце, холодный сине-фиолетовый свет неба в тенях.
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.63f, 0.88f);
            RenderSettings.ambientEquatorColor = new Color(0.72f, 0.64f, 0.7f);
            RenderSettings.ambientGroundColor = new Color(0.56f, 0.47f, 0.4f); // светлый песок подсвечивает снизу
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.79f, 0.85f, 0.92f); // цвет горизонта неба — дымка сливается с ним
            RenderSettings.fogStartDistance = 22f;
            RenderSettings.fogEndDistance = 85f;

            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(36f, 28f, 0f); // ниже — длиннее тени, «вечерний» свет
                sun.color = new Color(1f, 0.87f, 0.7f);
                sun.intensity = 1.45f; // без пересвета белых стен и бумаги
                sun.shadowBias = 0.03f;   // тень доходит до ступней (контактная)
                sun.shadowNormalBias = 0.3f;
                sun.cookie = null; // тени листвы дают сами кроны из карточек
            }

            if (camera != null)
            {
                camera.clearFlags = CameraClearFlags.Skybox;
                RenderSettings.skybox = SkyMaterial();
                // Облака медленно плывут (поворот панорамы в игре, ассет неба не меняется).
                if (camera.GetComponent<PutMastera.Effects.SkyDrift>() == null)
                    camera.gameObject.AddComponent<PutMastera.Effects.SkyDrift>();
            }

            CreateAtmosphere();
        }

        private const string SkyHdri = "Assets/_Project/Art/Environment/Sky/kloofendal_48d_partly_cloudy_puresky_4k.hdr";

        /// <summary>
        /// Небо: панорама Poly Haven «kloofendal_48d_partly_cloudy_puresky» (CC0) — синее небо с кучевыми облаками.
        /// Поворот −84° ставит солнце панорамы (u = 0,595, высота 47,7°) по азимуту нашего солнца — облака освещены
        /// с той же стороны, что и сцена. Нет файла — запасной градиент PutMastera/GradientSky.
        /// </summary>
        private static Material SkyMaterial()
        {
            var path = $"{Root}/Materials/M_Dojo_Sky.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var hdri = File.Exists(SkyHdri) ? SkyTexture() : null;
            var shader = Shader.Find(hdri != null ? "Skybox/Panoramic" : "PutMastera/GradientSky");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }

            mat.shader = shader;
            if (hdri != null)
            {
                mat.SetTexture("_MainTex", hdri);
                mat.SetFloat("_Mapping", 1f);   // широта-долгота
                mat.SetFloat("_ImageType", 0f); // 360°
                mat.SetFloat("_Rotation", -84f);
                mat.SetFloat("_Exposure", 0.85f);
                mat.SetColor("_Tint", new Color(0.5f, 0.5f, 0.52f)); // множитель 2× в шейдере — это ~1
            }
            else
            {
                mat.SetColor("_ZenithColor", new Color(0.3f, 0.52f, 0.9f));
                mat.SetColor("_HorizonColor", new Color(0.88f, 0.9f, 0.95f));
                mat.SetFloat("_Exponent", 0.55f);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Импорт панорамы: без мип-карт (нет шва на стыке), HDR-сжатие BC6H (16 МБ в видеопамяти вместо 64).</summary>
        private static Texture2D SkyTexture()
        {
            if (AssetImporter.GetAtPath(SkyHdri) is TextureImporter importer &&
                (importer.mipmapEnabled || importer.isReadable || importer.textureCompression != TextureImporterCompression.CompressedHQ))
            {
                importer.isReadable = false;
                importer.mipmapEnabled = false;
                importer.wrapModeU = TextureWrapMode.Repeat;
                importer.wrapModeV = TextureWrapMode.Clamp;
                importer.maxTextureSize = 4096;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(SkyHdri);
        }

        // ---------------------------------------------------------------- атмосфера (этап 10)

        private const string AudioFolder = "Assets/_Project/Audio/Ambient";

        /// <summary>
        /// Атмосфера двора: свет под крышей, падающие листья, пылинки, пыль из-под ног, звуки — и общий пульт ArenaAtmosphere.
        /// Всё визуальное, на симуляцию не влияет; настраивается на объекте «Атмосфера» в инспекторе.
        /// </summary>
        private static void CreateAtmosphere()
        {
            var root = new GameObject("Атмосфера").transform;
            var atmosphere = root.gameObject.AddComponent<ArenaAtmosphere>();

            // Отражённый от плит тёплый свет под свесом и в глубине зала (непрямое освещение; без теней — дёшево).
            foreach (var x in new[] { -4.5f, 0f, 4.5f })
                FillLight(root, $"Свет под свесом {x:0}", new Vector3(x, 3.0f, 5.6f), 4.5f, 0.7f);
            FillLight(root, "Свет в зале", new Vector3(0f, 2.6f, 9.2f), 6f, 0.5f);

            var leafMaterial = Surface("FallingLeaf");
            var falling = FallingLeaves(root, leafMaterial);
            var motes = DustMotes(root);
            var dust = root.gameObject.AddComponent<GroundDust>();
            var dustSystem = DustPuff(root);
            var kicked = KickedLeaves(root, leafMaterial);
            SetReference(dust, "dust", dustSystem);
            SetReference(dust, "leaves", kicked);

            var sound = root.gameObject.AddComponent<AmbientSoundscape>();
            SetReference(sound, "wind", Clip("Wind_Loop"));
            SetReference(sound, "rustle", Clip("Rustle_Loop"));
            var so = new SerializedObject(sound);
            var birds = so.FindProperty("birds");
            var clips = Enumerable.Range(1, 6).Select(i => Clip($"Bird_{i:00}")).Where(c => c != null).ToArray();
            birds.arraySize = clips.Length;
            for (var i = 0; i < clips.Length; i++)
                birds.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            SetReference(atmosphere, "fallingLeaves", falling);
            SetReference(atmosphere, "dustMotes", motes);
            SetReference(atmosphere, "groundDust", dust);
            SetReference(atmosphere, "sound", sound);
            SetReference(atmosphere, "postVolume", Object.FindAnyObjectByType<Volume>());
        }

        private static void FillLight(Transform parent, string name, Vector3 position, float range, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = range;
            light.intensity = intensity;
            light.color = new Color(1f, 0.86f, 0.7f);
            light.shadows = LightShadows.None;
        }

        private static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioFolder}/{name}.wav");

        /// <summary>Листья падают из крон, кувыркаются, их сносит ветром; коснувшись земли, ложатся и тают.</summary>
        private static ParticleSystem FallingLeaves(Transform parent, Material material)
        {
            var ps = NewSystem(parent, "Падающие листья", new Vector3(0f, 4.6f, 4.5f));
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 13f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.16f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.025f;
            main.maxParticles = 140;
            var emission = ps.emission;
            emission.rateOverTime = 5f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(32f, 2f, 9f);
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0.25f, 0.5f); // ветер
            velocity.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.05f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.45f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.2f;
            var spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = new ParticleSystem.MinMaxCurve(-2.5f, 2.5f);
            spin.y = new ParticleSystem.MinMaxCurve(-2f, 2f);
            spin.z = new ParticleSystem.MinMaxCurve(-2.5f, 2.5f);
            LeafSheet(ps);
            GroundCollision(ps, parent);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.85f, 1f), new Keyframe(1f, 0f)));
            LeafRenderer(ps, material);
            return ps;
        }

        /// <summary>Пылинки в солнечном воздухе: мелкие, медленные, полупрозрачные.</summary>
        private static ParticleSystem DustMotes(Transform parent)
        {
            var ps = NewSystem(parent, "Пылинки", new Vector3(0f, 2.2f, 1.5f));
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(10f, 14f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.04f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.014f, 0.032f);
            main.startColor = new Color(1f, 0.95f, 0.84f, 0.55f);
            main.maxParticles = 160;
            var emission = ps.emission;
            emission.rateOverTime = 11f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(24f, 3.6f, 9f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.08f;
            noise.frequency = 0.2f;
            FadeInOut(ps, 1f);
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = ParticleMaterial("FX_DustMote", additive: true);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        /// <summary>Облачко пыли из-под ног (по событиям GroundDust): растёт, поднимается и тает.</summary>
        private static ParticleSystem DustPuff(Transform parent)
        {
            var ps = NewSystem(parent, "Пыль из-под ног", Vector3.zero);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
            main.startColor = new Color(0.8f, 0.74f, 0.64f, 0.5f);
            main.gravityModifier = -0.02f;
            main.maxParticles = 220;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;
            var drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 3f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 2.2f)));
            FadeInOut(ps, 0.6f);
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = ParticleMaterial("FX_Dust", additive: false);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        /// <summary>Листья, взлетающие из-под ног при рывке и падении: подлетают, кувыркаются и снова ложатся.</summary>
        private static ParticleSystem KickedLeaves(Transform parent, Material material)
        {
            var ps = NewSystem(parent, "Листья из-под ног", Vector3.zero);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.14f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.35f;
            main.maxParticles = 60;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;
            var spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = new ParticleSystem.MinMaxCurve(-6f, 6f);
            spin.y = new ParticleSystem.MinMaxCurve(-4f, 4f);
            spin.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            LeafSheet(ps);
            GroundCollision(ps, parent);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f)));
            LeafRenderer(ps, material);
            return ps;
        }

        private static ParticleSystem NewSystem(Transform parent, string name, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = true;
            main.loop = true;
            return ps;
        }

        /// <summary>Атлас одиночных листьев 4 × 4 — у каждого листа свой случайный кадр.</summary>
        private static void LeafSheet(ParticleSystem ps)
        {
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = 4;
            sheet.numTilesY = 4;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 15.99f);
        }

        /// <summary>Касание земли: лист останавливается и лежит (затем тает по размеру).</summary>
        private static void GroundCollision(ParticleSystem ps, Transform parent)
        {
            var plane = parent.Find("Плоскость земли");
            if (plane == null)
            {
                plane = new GameObject("Плоскость земли").transform;
                plane.SetParent(parent, false);
                plane.localPosition = new Vector3(0f, 0.035f, 0f);
            }

            var collision = ps.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.Planes;
            collision.SetPlane(0, plane);
            collision.dampen = 1f;
            collision.bounce = 0f;
            collision.lifetimeLoss = 0f;
        }

        private static void LeafRenderer(ParticleSystem ps, Material material)
        {
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            renderer.alignment = ParticleSystemRenderSpace.World;
            renderer.sharedMaterial = material;
            renderer.enableGPUInstancing = true;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void FadeInOut(ParticleSystem ps, float alpha)
        {
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(alpha, 0.2f), new GradientAlphaKey(alpha, 0.7f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
        }

        /// <summary>Прозрачный материал частиц URP (мягкая точка): пыль — обычное смешивание, пылинки — светящиеся.</summary>
        private static Material ParticleMaterial(string name, bool additive)
        {
            var path = $"{Root}/Materials/M_{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(mat, path);
            }

            mat.SetTexture("_BaseMap", SoftDot());
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", additive ? 2f : 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.SetFloat("_ZWrite", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D SoftDot()
        {
            const int size = 64;
            var path = $"{Root}/Textures/T_FX_SoftDot.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null)
                return existing;
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var d = new Vector2(x - size / 2f + 0.5f, y - size / 2f + 0.5f).magnitude / (size / 2f);
                    var a = Mathf.Pow(Mathf.Clamp01(1f - d), 2f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Маска крупных вариаций: бесшовный многооктавный шум (пятна цвета, износ), 256 × 256.</summary>
        private static Texture2D MacroMask()
        {
            const int size = 256;
            var path = $"{Root}/Textures/T_Dojo_Macro.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null)
                return existing;

            var rng = new System.Random(17);
            float[,] Grid(int cells)
            {
                var g = new float[cells, cells];
                for (var y = 0; y < cells; y++)
                    for (var x = 0; x < cells; x++)
                        g[x, y] = (float)rng.NextDouble();
                return g;
            }

            float Sample(float[,] g, int cells, float u, float v)
            {
                float fx = u * cells, fy = v * cells;
                int x0 = (int)fx, y0 = (int)fy;
                float tx = Mathf.SmoothStep(0f, 1f, fx - x0), ty = Mathf.SmoothStep(0f, 1f, fy - y0);
                int x1 = (x0 + 1) % cells, y1 = (y0 + 1) % cells;
                x0 %= cells;
                y0 %= cells;
                return Mathf.Lerp(Mathf.Lerp(g[x0, y0], g[x1, y0], tx), Mathf.Lerp(g[x0, y1], g[x1, y1], tx), ty);
            }

            var octaves = new[] { (4, 0.5f), (8, 0.25f), (16, 0.15f), (32, 0.1f) }.Select(o => (o.Item1, o.Item2, Grid(o.Item1))).ToArray();
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size, n = 0f;
                    foreach (var (cells, weight, grid) in octaves)
                        n += Sample(grid, cells, u, v) * weight;
                    pixels[y * size + x] = new Color(n, n, n);
                }
            }

            return SavePng(new Texture2D(size, size, TextureFormat.RGB24, true), pixels, path, TextureWrapMode.Repeat, false);
        }

        /// <summary>Крупные вариации цвета и износ (+ отражение неба по краям).</summary>
        private static Material Vary(Material mat, float strength, float envReflection = 0f, float perMeter = 0.08f)
        {
            mat.SetTexture("_MacroMap", MacroMask());
            mat.SetFloat("_MacroScale", perMeter);
            mat.SetFloat("_MacroStrength", strength);
            mat.SetFloat("_EnvReflection", envReflection);
            SetKeyword(mat, "_MACRO", "_Macro", strength > 0f);
            return mat;
        }

        /// <summary>Ветер: дерево — размах по высоте над основанием, трава — по развёртке.</summary>
        private static Material Wind(Material mat, float strength, float height, float flutter, bool grass = false)
        {
            mat.SetFloat("_WindStrength", strength);
            mat.SetFloat("_WindHeight", height);
            mat.SetFloat("_WindFlutter", flutter);
            mat.SetFloat("_WindMode", grass ? 1f : 0f);
            mat.SetFloat("_WindSpeed", 1.2f);
            SetKeyword(mat, "_WIND", "_Wind", true);
            return mat;
        }

        private static void SetReference(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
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
        private static GameObject Prop(Transform parent, string mesh, Vector3 position, float scale, float yaw, string path = PropsPath)
        {
            var source = AssetDatabase.LoadAllAssetsAtPath(path).OfType<GameObject>().FirstOrDefault(g => g.name == mesh);
            if (source == null)
            {
                Debug.LogWarning($"Сад при додзё: нет {mesh} в {path} — соберите ArtSource/Blender/build_dojo_assets.py / build_dojo_hall.py.");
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
        /// Модель Poly Haven (CC0, ArtSource/Tools/polyhaven_fetch.py): трава и папоротник — листва с прозрачностью,
        /// камни — непрозрачные; фактура по развёртке модели, тени — свои.
        /// </summary>
        private static GameObject PolyHavenProp(Transform parent, string id, Vector3 position, float scale, float yaw, int part = -1, bool shadows = true)
        {
            var path = $"{PolyHavenModels}/{id}/{id}.fbx";
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (source == null)
            {
                Debug.LogWarning($"Сад при додзё: нет модели {path} — запустите ArtSource/Tools/polyhaven_fetch.py.");
                return null;
            }

            // В наборе Poly Haven несколько вариантов в ряд: берём один (по номеру), опора — низ по центру.
            var parts = source.GetComponentsInChildren<MeshFilter>();
            var filter = parts[(part < 0 ? 0 : part) % parts.Length];
            var go = new GameObject($"{id}_{filter.name}");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            var material = PolyHavenMaterial(id);
            renderer.sharedMaterials = Enumerable.Repeat(material, filter.sharedMesh.subMeshCount).ToArray();
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * filter.transform.rotation;
            go.transform.localScale = filter.transform.lossyScale * scale;
            go.transform.localPosition = position;
            var b = renderer.bounds;
            go.transform.localPosition += position - new Vector3(b.center.x, b.min.y, b.center.z);
            go.isStatic = true;
            return go;
        }

        public static int PolyHavenParts(string id) =>
            AssetDatabase.LoadAssetAtPath<GameObject>($"{PolyHavenModels}/{id}/{id}.fbx")?.GetComponentsInChildren<MeshFilter>().Length ?? 1;

        private static Material PolyHavenMaterial(string id)
        {
            if (Built.TryGetValue(id, out var cached))
                return cached;
            var folder = $"{PolyHavenModels}/{id}";
            var rgba = $"{folder}/{id}_rgba.png";
            var diff = $"{folder}/{id}_diff.jpg";
            var normal = $"{folder}/{id}_nor_gl.jpg";
            var foliage = File.Exists(rgba);
            var albedoPath = foliage ? rgba : diff;
            Configure(albedoPath, false);
            if (File.Exists(normal))
                Configure(normal, true);
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
            var normalMap = AssetDatabase.LoadAssetAtPath<Texture2D>(normal);

            var mat = foliage ? Foliage(id, new Color(1.05f, 1.1f, 0.95f), albedo) : Mat(id, Color.white, (null, null), 1f, 0f);
            mat.SetTexture("_BaseMap", albedo);
            mat.SetTexture("_BumpMap", normalMap);
            SetKeyword(mat, "_NORMALMAP", null, normalMap != null && !foliage);
            if (foliage)
                Wind(mat, 0.05f, 0.5f, 0.008f);
            mat.enableInstancing = true;
            Built[id] = mat;
            return mat;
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
                "Lawn" => Vary(Mat(name, new Color(0.66f, 0.8f, 0.52f), PolyHaven("leafy_grass", "2k"), 0.5f, 1f), 0.45f),
                "Paving" => Vary(Mat(name, new Color(1.02f, 1.02f, 1.04f), PolyHaven("large_grey_tiles", "2k"), 0.33f, 1.2f), 0.6f, 0.05f, 0.11f),
                "RoofKawara" => Vary(Glazed(Mat(name, new Color(0.42f, 0.49f, 0.5f), (null, null), 1f, 0f)), 0.3f, 0.22f, 0.12f),
                "Interior" => Mat(name, new Color(0.13f, 0.1f, 0.08f), (null, null), 1f, 0f),
                "Sand" => Rake(Mat(name, new Color(1.08f, 1.07f, 1.05f), PolyHaven("stadium_limestone_gravel_floor", "2k"), 0.5f, 0.8f)),
                "Plaster" => Vary(Mat(name, new Color(0.97f, 0.95f, 0.92f), PolyHaven("white_stucco"), 0.5f, 0.7f), 0.15f),
                "DarkWood" => Vary(Mat(name, new Color(0.62f, 0.55f, 0.5f), PolyHaven("dark_wooden_planks"), 0.5f, 1f), 0.25f, 0.04f),
                "DeckWood" => Vary(Mat(name, new Color(0.85f, 0.74f, 0.62f), PolyHaven("hinoki_planks"), 0.53f, 1f), 0.3f, 0.05f),
                "RoofTile" => Mat(name, new Color(0.85f, 0.88f, 0.94f), PolyHaven("grey_roof_tiles_02"), 0.67f, 1.2f),
                "Bark" => Wind(Vary(Mat(name, new Color(0.9f, 0.82f, 0.78f), PolyHaven("trident_maple_bark"), 0.56f, 1.2f), 0.2f), 0.1f, 4.5f, 0f),
                "Stone" => Vary(Mat(name, new Color(0.95f, 0.94f, 0.9f), PolyHaven("rock_boulder_dry"), 0.56f, 1.2f), 0.3f),
                // Фонарь — тёсаный камень: та же фактура мельче и серее (без «мраморных» разводов).
                "CarvedStone" => Vary(Mat(name, new Color(0.8f, 0.82f, 0.84f), PolyHaven("rock_boulder_dry"), 1.6f, 0.8f), 0.3f),
                "Foundation" => Vary(Mat(name, new Color(0.95f, 0.95f, 0.95f), PolyHaven("japanese_stone_wall"), 0.53f, 1.2f), 0.3f),
                "Bamboo" => Vary(Mat(name, new Color(0.95f, 0.9f, 0.68f), PolyHaven("bamboo_veneer"), 1f, 0.8f), 0.2f),
                "MapleLeaves" => Volume(VertexAO(Foliage(name, new Color(1.15f, 1.1f, 1.06f), LeafCards("Maple", MaplePalette, 31)))),
                "BushLeaves" => Wind(Volume(VertexAO(Foliage(name, new Color(1.12f, 1.12f, 1.1f), LeafCards("Bush", BushPalette, 47)))), 0.05f, 0.8f, 0.01f),
                "GrassBlades" => Wind(Foliage(name, new Color(0.72f, 0.8f, 0.66f), GrassBlades()), 0.07f, 1f, 0.008f, grass: true),
                "FallenLeaf" => Foliage(name, new Color(0.92f, 0.9f, 0.88f), LeafAtlas()),
                // Отдельные листья клёна (атлас одиночных листьев): объём кроны — из нормалей и цвета вершин модели.
                "MapleLeaf" => Wind(Volume(VertexAO(Foliage(name, new Color(1.02f, 0.98f, 0.95f), LeafAtlas()))), 0.1f, 4.5f, 0.02f),
                "GreenLeaf" => Wind(Volume(VertexAO(Foliage(name, new Color(0.86f, 0.96f, 0.86f), LeafAtlas("Green", BushPalette, 6)))), 0.16f, 7f, 0.02f),
                // Падающие и взлетающие листья (частицы): атлас целиком — кадр выбирает система частиц.
                "FallingLeaf" => Foliage(name, new Color(1f, 0.96f, 0.92f), LeafAtlas()),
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
            SetKeyword(mat, "_ALPHA_TO_MASK", "_AlphaToMaskOn", true);
            mat.SetFloat("_AlphaToMask", 1f);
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
            mat.enableInstancing = true;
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

        /// <summary>Затенение кроны из цвета вершин (пишет build_dojo_assets.py): объём вместо плоских карточек.</summary>
        private static Material VertexAO(Material mat)
        {
            SetKeyword(mat, "_VERTEX_AO", "_VertexAO", true);
            return mat;
        }

        /// <summary>Объём кроны: чёткий переход свет/тень у каждой шапки, глубокая тёплая тень, ободок на силуэте.</summary>
        private static Material Volume(Material mat)
        {
            mat.SetFloat("_Step1", -0.05f);
            mat.SetFloat("_Step2", 0.35f);
            mat.SetFloat("_StepSoftness", 0.12f);
            mat.SetColor("_ShadowTint", new Color(0.42f, 0.3f, 0.55f));
            mat.SetColor("_MidTint", new Color(0.8f, 0.68f, 0.78f));
            mat.SetFloat("_RimStrength", 0.3f);
            mat.SetFloat("_RimPower", 2.5f);
            return mat;
        }

        /// <summary>Глазурованная черепица: заметный мягкий блик на гребнях желобков.</summary>
        private static Material Glazed(Material mat)
        {
            mat.SetFloat("_SpecStrength", 0.1f);  // глазурь — мягко, без пластика
            mat.SetFloat("_Smoothness", 0.45f);
            mat.SetFloat("_RimStrength", 0.05f);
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
            if (importer.textureType == type && importer.wrapMode == TextureWrapMode.Repeat && importer.anisoLevel >= 8)
                return;
            importer.textureType = type;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.anisoLevel = 8;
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
                        var shade = depth * LeafRelief(dx / radius, dy / radius, angle, d / edge);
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

        /// <summary>
        /// Объём листа в цвете: лист чуть выпуклый (свет сверху-слева — светлая половина, снизу-справа — тень),
        /// сгиб по жилкам (каждая доля — «домиком»), тонкий тёмный край — листья отделяются друг от друга.
        /// lx, ly — координаты в радиусах листа, angle — угол с учётом поворота листа, edgeT — 0 в центре, 1 на краю.
        /// </summary>
        private static float LeafRelief(float lx, float ly, float angle, float edgeT)
        {
            var dome = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Min(1f, lx * lx + ly * ly)));
            var normal = new Vector3(lx * 0.9f, ly * 0.9f, dome + 0.3f).normalized;
            var light = Mathf.Clamp01(Vector3.Dot(normal, new Vector3(-0.45f, -0.55f, 0.7f).normalized));
            var fold = Mathf.Abs(Mathf.Sin(angle * 2.5f));            // 0 на жилке, 1 между жилками
            var crease = 0.86f + 0.14f * Mathf.SmoothStep(0f, 1f, fold) * Mathf.Sign(Mathf.Sin(angle * 5f) + 0.0001f) * 0.5f + 0.07f;
            var vein = fold < 0.05f && edgeT < 0.9f ? 1.14f : 1f;
            var rim = edgeT > 0.88f ? 0.62f : 1f;                    // тёмный контур
            return (0.62f + 0.48f * light) * crease * vein * rim;
        }

        /// <summary>Атлас опавших листьев 4 × 4: в каждой ячейке один пятипалый лист с черешком, цвет — из палитры клёна.</summary>
        private static Texture2D LeafAtlas(string name = "Leaf", Color[] palette = null, int seed = 4)
        {
            const int size = 512, cell = size / 4;
            palette ??= MaplePalette;
            var path = name == "Leaf" ? $"{Root}/Textures/T_Dojo_LeafAtlas.png" : $"{Root}/Textures/T_Dojo_{name}LeafAtlas.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null)
                return existing;

            var rng = new System.Random(seed);
            var pixels = new Color[size * size];
            for (var k = 0; k < 16; k++)
            {
                float cx = (k % 4 + 0.5f) * cell, cy = (k / 4 + 0.5f) * cell;
                var radius = cell * 0.36f;
                var turn = (float)rng.NextDouble() * Mathf.PI * 2f;
                var colour = palette[rng.Next(palette.Length)];
                var dry = 0.8f + (float)rng.NextDouble() * 0.2f;
                for (var y = (int)(cy - cell / 2); y < (int)(cy + cell / 2); y++)
                {
                    for (var x = (int)(cx - cell / 2); x < (int)(cx + cell / 2); x++)
                    {
                        float dx = x - cx, dy = y - cy;
                        var d = Mathf.Sqrt(dx * dx + dy * dy) / radius;
                        var angle = Mathf.Atan2(dy, dx) + turn;
                        var edge = 0.45f + 0.55f * Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * 2.5f)), 2f);
                        // Черешок — тонкая линия наружу.
                        var stemDir = new Vector2(Mathf.Cos(-turn + Mathf.PI), Mathf.Sin(-turn + Mathf.PI));
                        var along = dx * stemDir.x + dy * stemDir.y;
                        var across = Mathf.Abs(-dx * stemDir.y + dy * stemDir.x);
                        var stem = along > 0f && along < radius * 1.25f && across < 1.6f;
                        if (d > edge && !stem)
                            continue;
                        var shade = dry * LeafRelief(dx / radius, dy / radius, angle, Mathf.Min(d / edge, 1f));
                        pixels[y * size + x] = stem
                            ? new Color(colour.r * 0.55f, colour.g * 0.45f, colour.b * 0.4f, 1f)
                            : new Color(colour.r * shade, colour.g * shade, colour.b * shade, 1f);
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
            importer.mipMapsPreserveCoverage = true;
            importer.alphaTestReferenceValue = 0.5f;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Травинки для участков газона: два варианта пучка (левая и правая половины), к основанию темнее.</summary>
        private static Texture2D GrassBlades()
        {
            const int w = 512, h = 256;
            var path = $"{Root}/Textures/T_Dojo_GrassBlades.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null)
                return existing;

            var rng = new System.Random(8);
            var pixels = new Color[w * h];
            for (var variant = 0; variant < 2; variant++)
            {
                for (var blade = 0; blade < 46; blade++)
                {
                    var x0 = variant * w / 2 + 20 + (float)rng.NextDouble() * (w / 2 - 40);
                    var height = h * (0.45f + (float)rng.NextDouble() * 0.53f);
                    var lean = ((float)rng.NextDouble() - 0.5f) * 70f;
                    var width = 3f + (float)rng.NextDouble() * 3.5f;
                    var tone = new Color(0.32f + (float)rng.NextDouble() * 0.16f, 0.52f + (float)rng.NextDouble() * 0.18f, 0.16f + (float)rng.NextDouble() * 0.1f);
                    for (var y = 0; y < height; y++)
                    {
                        var t = y / height;
                        var cx = x0 + lean * t * t;           // травинка изгибается к концу
                        var half = width * (1f - t) + 0.4f;    // и сужается
                        var shade = 0.55f + 0.45f * t;         // к основанию темнее
                        for (var x = (int)(cx - half); x <= (int)(cx + half); x++)
                        {
                            if (x < 0 || x >= w)
                                continue;
                            pixels[y * w + x] = new Color(tone.r * shade, tone.g * shade, tone.b * shade, 1f);
                        }
                    }
                }
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.mipMapsPreserveCoverage = true;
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
