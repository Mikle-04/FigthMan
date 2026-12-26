using System.Collections.Generic;
using System.Linq;
using PutMastera.AI;
using PutMastera.Animation;
using PutMastera.Cameras;
using PutMastera.Combat;
using PutMastera.Controls;
using PutMastera.Core;
using PutMastera.Data;
using PutMastera.Debugging;
using PutMastera.Effects;
using PutMastera.Fighters;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace PutMastera.EditorTools
{
    /// <summary>
    /// Собирает тестовую арену из примитивов: Путь мастера → Создать тестовую арену.
    /// Повторный запуск пересоздаёт сцену; ассеты материалов и характеристик не перезаписываются,
    /// чтобы не терять ваши правки в Inspector.
    /// Для запуска из командной строки: -executeMethod PutMastera.EditorTools.TestArenaBuilder.Build
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // статическое — неизменяемые таблицы
    public static class TestArenaBuilder
    {
        private const string Root = "Assets/_Project";
        private const string ScenePath = Root + "/Scenes/TestArena.unity";
        private const string GardenScenePath = Root + "/Scenes/DojoGarden.unity";
        private const string MaterialsFolder = Root + "/Art/Materials";
        private const string FighterDataFolder = Root + "/Data/Fighters";
        private const string MovesFolder = Root + "/Data/Moves";
        private const string StylesFolder = Root + "/Data/Styles";
        private const string AiFolder = Root + "/Data/AI";
        private const string AnimationSetsFolder = Root + "/Data/Animation";
        private const string ThrowsFolder = Root + "/Data/Throws";
        private const string VisualFolder = Root + "/Data/Visual";
        private const string CharactersFolder = Root + "/Art/Characters";
        private const string ControlsPath = Root + "/Input/FighterControls.inputactions";

        private const float ArenaHalfWidth = 9f;

        [MenuItem("Путь мастера/Создать тестовую арену", priority = 0)]
        public static void Build() => BuildScene(false);

        /// <summary>Та же сцена боя, окружение — «Сад при додзё» (этап 10Е). Плоскость боя и границы те же.</summary>
        [MenuItem("Путь мастера/Создать арену «Сад при додзё»", priority = 1)]
        public static void BuildGarden() => BuildScene(true);

        private static void BuildScene(bool garden)
        {
            var scenePath = garden ? GardenScenePath : ScenePath;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            // Сцена создаётся ДО загрузки ассетов: NewScene(Single) выгружает неиспользуемые ассеты,
            // и загруженные раньше ScriptableObject превращаются в пустые ссылки.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var controls = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ControlsPath);
            if (controls == null)
            {
                Debug.LogError($"Не найден {ControlsPath}. Арена не создана.");
                return;
            }

            EnsureFolder(Root + "/Scenes");
            EnsureFolder(MaterialsFolder);
            EnsureFolder(FighterDataFolder);
            EnsureFolder(MovesFolder);
            EnsureFolder(StylesFolder);
            EnsureFolder(AiFolder);
            EnsureFolder(AnimationSetsFolder);
            EnsureFolder(ThrowsFolder);
            EnsureFolder(VisualFolder);

            var floorMat = GetOrCreateMaterial("M_ArenaFloor", new Color(0.52f, 0.44f, 0.34f));
            var wallMat = GetOrCreateMaterial("M_ArenaWall", new Color(0.30f, 0.27f, 0.25f));
            var pillarMat = GetOrCreateMaterial("M_ArenaPillar", new Color(0.45f, 0.16f, 0.12f));
            var heroMat = GetOrCreateMaterial("M_Hero", new Color(0.92f, 0.90f, 0.84f));
            var enemyMat = GetOrCreateMaterial("M_StaffFighter", new Color(0.20f, 0.24f, 0.35f));
            var accentMat = GetOrCreateMaterial("M_Accent", new Color(0.08f, 0.08f, 0.08f));
            var staffMat = GetOrCreateMaterial("M_Staff", new Color(0.55f, 0.38f, 0.20f));
            var limbActiveMat = GetOrCreateMaterial("M_LimbActive", new Color(0.85f, 0.12f, 0.10f));
            var guardMat = GetOrCreateMaterial("M_Guard", new Color(0.35f, 0.6f, 0.85f));
            var parryMat = GetOrCreateMaterial("M_Parry", new Color(1f, 0.8f, 0.2f));

            var heroStyle = GetOrCreateHeroStyle();
            var staffStyle = GetOrCreateStaffStyle();
            var staffAiEasy = GetOrCreateAiProfile("AI_Staff_Easy", p =>
            {
                p.reactionFrames = 24; p.decisionIntervalFrames = 12; p.decisionJitterFrames = 6;
                p.aggression = 0.35f; p.punishChance = 0.35f; p.defenseChance = 0.2f; p.mistakeChance = 0.25f;
                p.blockShare = 0.6f; p.parryShare = 0f; p.guardChance = 0.05f; p.mixupChance = 0.3f;
            });
            var staffAi = GetOrCreateAiProfile("AI_Staff_Normal", p => { });
            // ИИ героя для автобоя (F8): ближняя дистанция — у рук и ног досягаемость меньше, чем у посоха.
            var heroAi = GetOrCreateAiProfile("AI_Hero_Normal", p =>
            {
                p.preferredRange = 1.0f; p.rangeTolerance = 0.25f;
                p.dashFromDistance = 2.4f; p.dashChance = 0.45f;
                p.aggression = 0.6f; p.punishChance = 0.7f; p.defenseChance = 0.5f; p.mistakeChance = 0.1f;
                p.threatRangeGuess = 2.3f;
            });
            var staffAiHard = GetOrCreateAiProfile("AI_Staff_Hard", p =>
            {
                p.reactionFrames = 11; p.decisionIntervalFrames = 5; p.decisionJitterFrames = 3;
                p.aggression = 0.65f; p.punishChance = 0.85f; p.defenseChance = 0.7f; p.mistakeChance = 0.05f;
                p.blockShare = 0.55f; p.parryShare = 0.25f; p.guardChance = 0.3f; p.mixupChance = 0.9f;
            });

            var heroStats = GetOrCreateStats("FS_Hero", "Мастер", s => { });
            var staffStats = GetOrCreateStats("FS_StaffFighter", "Боец с посохом", s =>
            {
                s.maxHealth = 90f;
                s.walkForwardSpeed = 1.8f;
                s.walkBackwardSpeed = 1.4f;
            });

            // Манекен (этап 7А): если не собран или не настроен — бойцы остаются капсулами.
            var mannequinModel = AssetDatabase.LoadAssetAtPath<GameObject>(MannequinSetup.ModelPath);
            FighterAnimationSet heroAnimations = null, staffAnimations = null;
            if (mannequinModel != null)
                (heroAnimations, staffAnimations) = GetOrCreateAnimationSets(heroStyle);
            else
                Debug.LogWarning($"Манекен {MannequinSetup.ModelPath} не найден — бойцы будут капсулами.");

            // Визуальные профили (этап 10А): человек — основной вид, манекен — диагностический (F9).
            FighterVisualProfile mannequinHero = null, mannequinStaff = null;
            if (mannequinModel != null)
            {
                mannequinHero = GetOrCreateVisualProfile("VP_Mannequin_Hero", mannequinModel, MannequinSetup.MannequinBodyMesh,
                    hasStaff: false, debugGuardBar: true, (MannequinSetup.MannequinBodyMesh, heroMat));
                mannequinStaff = GetOrCreateVisualProfile("VP_Mannequin_Staff", mannequinModel, MannequinSetup.MannequinBodyMesh,
                    hasStaff: true, debugGuardBar: true, (MannequinSetup.MannequinBodyMesh, enemyMat), (StaffGrip.StaffMeshName, staffMat));
            }
            var humanHero = HumanProfile("VP_Hero", MannequinSetup.HeroModelPath, "Hero", new Color(0.16f, 0.16f, 0.17f), null);
            var humanStaff = HumanProfile("VP_StaffFighter", MannequinSetup.EnemyModelPath, "Enemy", new Color(0.12f, 0.15f, 0.24f), staffMat);

            var heroLook = new FighterLook
            {
                Body = heroMat, Accent = accentMat, LimbActive = limbActiveMat, Guard = guardMat, Parry = parryMat,
                Primary = humanHero != null ? humanHero : mannequinHero, Alternate = humanHero != null ? mannequinHero : null,
                Animations = heroAnimations,
            };
            var staffLook = new FighterLook
            {
                Body = enemyMat, Accent = accentMat, Staff = staffMat, LimbActive = limbActiveMat, Guard = guardMat, Parry = parryMat,
                Primary = humanStaff != null ? humanStaff : mannequinStaff, Alternate = humanStaff != null ? mannequinStaff : null,
                Animations = staffAnimations,
            };

            if (garden)
                DojoGarden.Create(ArenaHalfWidth);
            else
                CreateEnvironment(floorMat, wallMat, pillarMat);
            var fightCamera = CreateLightAndCamera();

            var hero = CreateFighter("Hero", -2f, heroStats, heroStyle, heroLook, null);
            hero.gameObject.AddComponent<PlayerInputSource>();
            SetReference(hero.GetComponent<PlayerInputSource>(), "actions", controls);

            // Соперник с посохом под управлением ИИ (сложность — ассет AiProfile, F6 — выключить ИИ).
            var enemy = CreateFighter("StaffFighter", 2f, staffStats, staffStyle, staffLook, hero);
            var ai = enemy.gameObject.AddComponent<AiInputSource>();
            SetReference(ai, "profile", staffAi);
            SetReference(hero, "opponent", enemy);

            var systems = new GameObject("FightSystems");
            var simulation = systems.AddComponent<FightSimulation>();
            SetReferenceArray(simulation, "fighters", hero, enemy);
            var overlay = systems.AddComponent<FighterDebugOverlay>();
            SetReference(overlay, "simulation", simulation);
            SetReference(overlay, "fightCamera", fightCamera);
            SetReferenceArray(overlay, "difficulties", staffAiEasy, staffAi, staffAiHard);
            SetReference(overlay, "autoplayProfile", heroAi);
            // Контекстная панель A/B/X/Y (клинч, партер; этап 10Г) — для героя.
            SetReference(systems.AddComponent<PutMastera.UI.ContextPanelView>(), "fighter", hero);
            var contactView = systems.AddComponent<ContactDebugView>(); // отладка контакта (10В), видна с панелью F1
            SetReference(contactView, "simulation", simulation);
            SetReference(contactView, "overlay", overlay);
            var hitFeedback = systems.AddComponent<HitFeedback>();
            SetReference(hitFeedback, "simulation", simulation);
            SetReference(hitFeedback, "fightCamera", fightCamera);

            foreach (var driver in Object.FindObjectsByType<FighterAnimationDriver>(FindObjectsInactive.Include))
                SetReference(driver, "simulation", simulation);
            foreach (var living in Object.FindObjectsByType<LivingStance>(FindObjectsInactive.Include))
                SetReference(living, "simulation", simulation);

            // Реалистичный темп (вариант B): приёмы созданы с базовыми кадрами и маршрутами — перевод по таблице MoveRetiming.
            MoveRetiming.Apply();
            ThrowTuning.Apply();

            // Визуальный стиль (этап 10Е): мягкий тун, свет, атмосфера неба, постобработка, тени.
            VisualStyle.ApplyMaterials();
            VisualStyle.ApplyShadows();
            VisualStyle.ApplySceneLighting(Object.FindAnyObjectByType<Light>(), fightCamera.GetComponent<Camera>());
            if (garden)
                DojoGarden.ApplyLighting(Object.FindAnyObjectByType<Light>(), fightCamera.GetComponent<Camera>());

            SetReferenceArray(fightCamera, "targets", hero, enemy);
            SetFloat(fightCamera, "arenaHalfWidth", ArenaHalfWidth);
            if (garden)
            {
                // Чуть ниже и почти горизонтально — кинематографичнее; оба бойца в кадре (кадрирование то же).
                SetFloat(fightCamera, "baseHeight", 1.4f);
                SetFloat(fightCamera, "pitch", 2.5f);
            }

            EditorSceneManager.SaveScene(scene, scenePath);
            AddSceneToBuildSettings(scenePath, first: !garden);
            AssetDatabase.SaveAssets();

            Debug.Log($"{(garden ? "Арена «Сад при додзё»" : "Тестовая арена")} создана: {scenePath}. Нажмите Play.");
        }

        private static void CreateEnvironment(Material floorMat, Material wallMat, Material pillarMat)
        {
            var env = new GameObject("Environment");

            // Пол тянется до камеры и за неё (камера отъезжает до z = -11), стена выше кадра на максимальном отъезде.
            var floor = CreatePrimitive(PrimitiveType.Cube, "Floor", env.transform, floorMat, keepCollider: true);
            floor.transform.localPosition = new Vector3(0f, -0.1f, -4f);
            floor.transform.localScale = new Vector3(ArenaHalfWidth * 2f + 14f, 0.2f, 18f);

            var wall = CreatePrimitive(PrimitiveType.Cube, "BackWall", env.transform, wallMat, keepCollider: false);
            wall.transform.localPosition = new Vector3(0f, 4f, 4.5f);
            wall.transform.localScale = new Vector3(ArenaHalfWidth * 2f + 14f, 8f, 0.4f);

            // Столбы показывают границы арены (±ArenaHalfWidth) — дальше бойцы не пройдут.
            foreach (var side in new[] { -1f, 1f })
            {
                var pillar = CreatePrimitive(PrimitiveType.Cube, side < 0 ? "BoundaryLeft" : "BoundaryRight", env.transform, pillarMat, keepCollider: false);
                pillar.transform.localPosition = new Vector3(side * (ArenaHalfWidth + 0.6f), 1.5f, 0.8f);
                pillar.transform.localScale = new Vector3(0.4f, 3f, 0.4f);
            }
        }

        private static FightCamera CreateLightAndCamera()
        {
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.95f, 0.86f);
            light.intensity = 1.3f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(45f, -35f, 0f);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.36f, 0.38f, 0.42f);

            // Камера сбоку; позицию каждый кадр задаёт FightCamera.
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 40f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.70f, 0.78f);
            camGo.AddComponent<AudioListener>();
            camGo.transform.SetPositionAndRotation(new Vector3(0f, 1.8f, -9f), Quaternion.Euler(5f, 0f, 0f));
            return camGo.AddComponent<FightCamera>();
        }

        /// <summary>Внешний вид бойца: материалы капсульного режима, модели (человек, манекен) и анимации.</summary>
        private sealed class FighterLook
        {
            public Material Body, Accent, Staff, LimbActive, Guard, Parry;
            public FighterVisualProfile Primary, Alternate;
            public FighterAnimationSet Animations;
        }

        private static Fighter CreateFighter(string name, float x, FighterStats stats, MartialArtStyle style,
            FighterLook look, Fighter opponent)
        {
            var root = new GameObject(name);
            root.transform.position = new Vector3(x, 0f, 0f);

            // Visual: опора в ногах, его двигает FighterMotor (интерполяция). Внутри — капсулы и манекен.
            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);

            // Torso: капсульная фигура, опора в ногах — её сжимает и наклоняет PlaceholderPoseView.
            var torso = new GameObject("Torso");
            torso.transform.SetParent(visual.transform, false);

            var body = CreatePrimitive(PrimitiveType.Capsule, "Body", torso.transform, look.Body, keepCollider: false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            body.transform.localScale = new Vector3(0.6f, 0.9f, 0.6f);

            // «Нос» показывает, куда смотрит боец.
            var nose = CreatePrimitive(PrimitiveType.Cube, "FacingMarker", torso.transform, look.Accent, keepCollider: false);
            nose.transform.localPosition = new Vector3(0f, 1.5f, 0.3f);
            nose.transform.localScale = new Vector3(0.18f, 0.1f, 0.15f);

            var belt = CreatePrimitive(PrimitiveType.Cylinder, "Belt", torso.transform, look.Accent, keepCollider: false);
            belt.transform.localPosition = new Vector3(0f, 0.95f, 0f);
            belt.transform.localScale = new Vector3(0.62f, 0.04f, 0.62f);

            if (look.Staff != null)
            {
                var staff = CreatePrimitive(PrimitiveType.Cylinder, "Staff", torso.transform, look.Staff, keepCollider: false);
                staff.transform.localPosition = new Vector3(0.38f, 1.0f, 0.15f);
                staff.transform.localRotation = Quaternion.Euler(18f, 0f, 0f);
                staff.transform.localScale = new Vector3(0.05f, 0.95f, 0.05f);
            }

            // «Руки» перед грудью: видны в блоке и парировании (PlaceholderPoseView). В торсе — чтобы наклонялись с телом.
            var guardBar = CreatePrimitive(PrimitiveType.Cube, "Guard", torso.transform, look.Guard, keepCollider: false);
            guardBar.transform.localPosition = new Vector3(0f, 1.25f, 0.36f);
            guardBar.transform.localScale = new Vector3(0.5f, 0.35f, 0.08f);
            guardBar.SetActive(false);

            // Временная «конечность» для ударов в капсульном режиме: её выдвигает PlaceholderAttackView.
            var limb = CreatePrimitive(PrimitiveType.Cube, "Limb", visual.transform, look.Accent, keepCollider: false);
            limb.SetActive(false);

            var fighter = root.AddComponent<Fighter>();
            var motor = root.GetComponent<FighterMotor>();
            SetReference(motor, "visualRoot", visual.transform);
            SetFloat(motor, "arenaHalfWidth", ArenaHalfWidth);
            SetReference(fighter, "stats", stats);
            if (style != null)
                SetReference(fighter, "style", style);
            if (opponent != null)
                SetReference(fighter, "opponent", opponent);

            // Модели (этап 7А / 10А): Humanoid на общем скелете под тем же Visual — человек и манекен (F9).
            var primary = CreateModel(visual.transform, fighter, look.Primary, look.Animations, out var primaryBody, out var primaryGuard);
            var alternate = CreateModel(visual.transform, fighter, look.Alternate, look.Animations, out var alternateBody, out var alternateGuard);
            if (alternate != null)
                alternate.SetActive(false);

            var visualSwitch = visual.AddComponent<FighterVisualSwitch>();
            SetReference(visualSwitch, "capsuleRoot", torso);
            if (primary != null)
                SetReference(visualSwitch, "mannequin", primary);
            if (alternate != null)
                SetReference(visualSwitch, "alternate", alternate);

            var pose = visual.AddComponent<PlaceholderPoseView>();
            SetReference(pose, "fighter", fighter);
            SetReference(pose, "torso", torso.transform);
            SetReferenceArray(pose, "flashRenderers", new Object[] { body.GetComponent<Renderer>(), primaryBody, alternateBody }
                .Where(r => r != null).ToArray());
            SetReferenceArray(pose, "guards", new Object[] { guardBar.GetComponent<Renderer>(), primaryGuard, alternateGuard }
                .Where(r => r != null).ToArray());
            SetReference(pose, "blockMaterial", look.Guard);
            SetReference(pose, "parryMaterial", look.Parry);

            var attackView = visual.AddComponent<PlaceholderAttackView>();
            SetReference(attackView, "fighter", fighter);
            SetReference(attackView, "limb", limb.transform);
            SetReference(attackView, "limbRenderer", limb.GetComponent<Renderer>());
            SetReference(attackView, "idleMaterial", look.Accent);
            SetReference(attackView, "activeMaterial", look.LimbActive);
            SetReference(attackView, "visualSwitch", visualSwitch);

            return fighter;
        }

        /// <summary>
        /// Экземпляр модели под Visual по визуальному профилю: Animator (Humanoid) + FighterAnimationDriver,
        /// материалы по мешам, посох (Staff_Mesh) только у бойца с посохом, отладочный щиток блока — только у манекена.
        /// Без коллайдеров и Rigidbody; Root Motion выключен — позицию ведёт симуляция.
        /// </summary>
        private static GameObject CreateModel(Transform visual, Fighter fighter, FighterVisualProfile profile, FighterAnimationSet animations,
            out Renderer bodyRenderer, out Renderer guard)
        {
            bodyRenderer = null;
            guard = null;
            if (profile == null || profile.model == null || animations == null)
                return null;

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(profile.model, visual);
            instance.name = profile.name.StartsWith("VP_Mannequin") ? "Mannequin" : "Human";
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;

            var animator = instance.GetComponent<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
            {
                Debug.LogError($"{profile.model.name}: нет Humanoid Avatar. Запустите «Путь мастера → Настроить манекен / героя (Humanoid)».");
                Object.DestroyImmediate(instance);
                return null;
            }

            animator.applyRootMotion = false;
            animator.runtimeAnimatorController = null;

            foreach (var renderer in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                renderer.updateWhenOffscreen = true;
                var material = profile.MaterialFor(renderer.name);
                if (material != null)
                    renderer.sharedMaterial = material;
                if (renderer.name == profile.bodyMesh)
                    bodyRenderer = renderer;
            }

            var chest = profile.debugGuardBar ? FindDeep(instance.transform, "DEF-spine.003") : null;
            if (chest != null)
            {
                var guardMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/M_Guard.mat");
                var bar = CreatePrimitive(PrimitiveType.Cube, "Guard", chest, guardMaterial, keepCollider: false);
                bar.transform.SetPositionAndRotation(chest.position + visual.forward * 0.22f + Vector3.up * 0.05f, visual.rotation);
                bar.transform.localScale = Vector3.one;
                SetWorldScale(bar.transform, new Vector3(0.45f, 0.3f, 0.06f));
                bar.SetActive(false);
                guard = bar.GetComponent<Renderer>();
            }

            // Посох — меш модели на правой кисти (ArtSource/Blender); у бойца без посоха скрыт.
            var staffMesh = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == StaffGrip.StaffMeshName);
            if (staffMesh != null)
                staffMesh.gameObject.SetActive(profile.hasStaff);

            var driver = instance.AddComponent<FighterAnimationDriver>();
            SetReference(driver, "fighter", fighter);
            SetReference(driver, "animationSet", animations);
            // Живая стойка — сразу после позы (до взгляда, хвата и стоп).
            SetReference(instance.AddComponent<LivingStance>(), "fighter", fighter);
            // После анимации: взгляд на соперника, хват, затем стопы на пол (этап 9А).
            SetReference(instance.AddComponent<LookAtOpponent>(), "fighter", fighter);
            if (profile.hasStaff && staffMesh != null)
                SetReference(instance.AddComponent<StaffGrip>(), "fighter", fighter);
            else
                SetReference(instance.AddComponent<ThrowGrip>(), "fighter", fighter); // руки держат соперника в броске
            SetReference(instance.AddComponent<FootGrounding>(), "fighter", fighter);
            return instance;
        }

        /// <summary>Профиль человека из build_hero_human.py: раздельные материалы кожи, глаз, волос, бровей, ресниц, одежды.</summary>
        private static FighterVisualProfile HumanProfile(string profileName, string modelPath, string prefix, Color clothes, Material staff)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null)
                return null;
            var avatar = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isHuman)
            {
                Debug.LogWarning($"{modelPath}: нет Humanoid Avatar — запустите «Путь мастера → Настроить героя (Humanoid)». Пока манекен.");
                return null;
            }

            var folder = System.IO.Path.GetDirectoryName(modelPath).Replace('\\', '/');
            var materials = folder + "/Materials";
            EnsureFolder(materials);
            Material Lit(string part, Color color, float smoothness, float cutoff = -1f, bool doubleSided = false) =>
                GetOrCreateLitMaterial($"{materials}/M_{prefix}_{part}.mat", $"{folder}/Textures/T_{prefix}_{part}.png",
                    color, smoothness, cutoff, doubleSided);

            var entries = new List<(string, Material)>
            {
                ($"{prefix}_Body", Lit("Body", Color.white, 0.35f)),
                ($"{prefix}_Eyes", Lit("Eyes", Color.white, 0.8f, cutoff: 0.5f)),       // роговица — прозрачные пиксели
                ($"{prefix}_Hair", Lit("Hair", new Color(0.55f, 0.52f, 0.5f), 0.3f, cutoff: 0.35f, doubleSided: true)),
                ($"{prefix}_Eyebrows", Lit("Eyebrows", Color.white, 0.2f, cutoff: 0.3f, doubleSided: true)),
                ($"{prefix}_Eyelashes", Lit("Eyelashes", Color.white, 0.2f, cutoff: 0.3f, doubleSided: true)),
                ($"{prefix}_Clothes", Lit("Clothes", clothes, 0.1f)), // одежда не утверждена: нейтральный цвет, без текстуры
            };
            if (staff != null)
                entries.Add((StaffGrip.StaffMeshName, staff));
            return GetOrCreateVisualProfile(profileName, model, $"{prefix}_Body", staff != null, debugGuardBar: false, entries.ToArray());
        }

        private static FighterVisualProfile GetOrCreateVisualProfile(string name, GameObject model, string bodyMesh, bool hasStaff, bool debugGuardBar,
            params (string renderer, Material material)[] materials)
        {
            var path = $"{VisualFolder}/{name}.asset";
            var profile = AssetDatabase.LoadAssetAtPath<FighterVisualProfile>(path);
            if (profile != null)
                return profile; // уже настроен — не трогаем (материалы можно менять в инспекторе)

            profile = ScriptableObject.CreateInstance<FighterVisualProfile>();
            profile.model = model;
            profile.bodyMesh = bodyMesh;
            profile.hasStaff = hasStaff;
            profile.debugGuardBar = debugGuardBar;
            profile.materials = materials.Select(m => new FighterVisualProfile.RendererMaterial { renderer = m.renderer, material = m.material }).ToArray();
            AssetDatabase.CreateAsset(profile, path);
            return profile;
        }

        /// <summary>URP Lit: базовая текстура (если есть), alpha clip для волос/ресниц/глаз, двусторонность для прядей.</summary>
        private static Material GetOrCreateLitMaterial(string path, string texturePath, Color color, float smoothness, float cutoff, bool doubleSided)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
                return existing;

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var mat = new Material(shader);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (texture != null)
                mat.SetTexture("_BaseMap", texture);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            if (cutoff >= 0f)
            {
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", cutoff);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            }
            if (doubleSided)
                mat.SetFloat("_Cull", 0f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                    return t;
            }

            return null;
        }

        private static void SetWorldScale(Transform t, Vector3 worldScale)
        {
            var parentScale = t.parent != null ? t.parent.lossyScale : Vector3.one;
            t.localScale = new Vector3(worldScale.x / parentScale.x, worldScale.y / parentScale.y, worldScale.z / parentScale.z);
        }

        /// <summary>
        /// Наборы анимаций (этап 7А): пока три тестовых клипа манекена. Клипы Mixamo добавляются в эти ассеты.
        /// Метки попадания — кадры из ArtSource/Blender/build_mannequin.py: джеб 5–8 из 18, фронт-кик 9–13 из 29.
        /// </summary>
        private static (FighterAnimationSet hero, FighterAnimationSet staff) GetOrCreateAnimationSets(
            MartialArtStyle heroStyle)
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(MannequinSetup.ModelPath)
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__"))
                .ToDictionary(c => c.name);
            if (!clips.ContainsKey("Idle"))
                return (null, null);

            var jab = new FighterAnimationSet.MoveAnimation { clip = clips.GetValueOrDefault("Jab"), impactStart = 5f / 18f, impactEnd = 8f / 18f };
            var kick = new FighterAnimationSet.MoveAnimation { clip = clips.GetValueOrDefault("FrontKick"), impactStart = 9f / 29f, impactEnd = 13f / 29f };

            FighterAnimationSet Create(string assetName, FighterAnimationSet.MoveAnimation[] moves)
            {
                var path = $"{AnimationSetsFolder}/{assetName}.asset";
                var existing = AssetDatabase.LoadAssetAtPath<FighterAnimationSet>(path);
                if (existing != null)
                    return existing;

                var set = ScriptableObject.CreateInstance<FighterAnimationSet>();
                set.idle = clips["Idle"];
                set.genericPunch = jab;
                set.genericKick = kick;
                set.moves = moves;
                AssetDatabase.CreateAsset(set, path);
                return set;
            }

            var heroJab = heroStyle.moves.FirstOrDefault(m => m != null && m.name == "MV_Hero_Jab");
            var heroKick = heroStyle.moves.FirstOrDefault(m => m != null && m.name == "MV_Hero_FrontKick");
            var heroJabAnim = jab;
            heroJabAnim.move = heroJab;
            var heroKickAnim = kick;
            heroKickAnim.move = heroKick;

            return (Create("AS_Hero", new[] { heroJabAnim, heroKickAnim }),
                Create("AS_Staff", new FighterAnimationSet.MoveAnimation[0]));
        }

        /// <summary>Базовые удары героя (этап 4). Существующие ассеты не перезаписываются.</summary>
        private static MartialArtStyle GetOrCreateHeroStyle()
        {
            var jab = GetOrCreateMove("MV_Hero_Jab", "Джеб", m =>
            {
                m.button = FighterButtons.Punch;
                m.stance = MoveStance.Standing;
                m.height = AttackHeight.High;
                m.weight = AttackWeight.Light;
                m.startupFrames = 5; m.activeFrames = 3; m.recoveryFrames = 10;
                m.hitboxOffset = new Vector2(0.75f, 1.45f); m.hitboxSize = new Vector2(0.4f, 0.25f);
                m.forwardMovement = 0.05f;
                m.damage = 5f; m.staminaCost = 4f;
                m.hitstunFrames = 15; m.blockstunFrames = 9; m.hitstopFrames = 4; m.hitPushback = 0.25f;
            });
            var frontKick = GetOrCreateMove("MV_Hero_FrontKick", "Фронт-кик", m =>
            {
                m.button = FighterButtons.Kick;
                m.stance = MoveStance.Standing;
                m.height = AttackHeight.Mid;
                m.weight = AttackWeight.Medium;
                m.startupFrames = 9; m.activeFrames = 4; m.recoveryFrames = 16;
                m.hitboxOffset = new Vector2(1.0f, 1.0f); m.hitboxSize = new Vector2(0.6f, 0.3f);
                m.forwardMovement = 0.15f;
                m.damage = 9f; m.staminaCost = 8f;
                m.hitstunFrames = 20; m.blockstunFrames = 12; m.hitstopFrames = 6; m.hitPushback = 0.5f;
            });
            var crouchPunch = GetOrCreateMove("MV_Hero_CrouchPunch", "Удар из приседа", m =>
            {
                m.button = FighterButtons.Punch;
                m.stance = MoveStance.Crouching;
                m.height = AttackHeight.Mid;
                m.weight = AttackWeight.Light;
                m.startupFrames = 6; m.activeFrames = 3; m.recoveryFrames = 12;
                m.hitboxOffset = new Vector2(0.7f, 0.75f); m.hitboxSize = new Vector2(0.4f, 0.25f);
                m.forwardMovement = 0.03f;
                m.damage = 5f; m.staminaCost = 4f;
                m.hitstunFrames = 15; m.blockstunFrames = 9; m.hitstopFrames = 4; m.hitPushback = 0.25f;
            });
            var lowKick = GetOrCreateMove("MV_Hero_LowKick", "Лоу-кик", m =>
            {
                m.button = FighterButtons.Kick;
                m.stance = MoveStance.Crouching;
                m.height = AttackHeight.Low;
                m.weight = AttackWeight.Medium;
                m.startupFrames = 8; m.activeFrames = 4; m.recoveryFrames = 18;
                m.hitboxOffset = new Vector2(0.95f, 0.2f); m.hitboxSize = new Vector2(0.7f, 0.25f);
                m.forwardMovement = 0.1f;
                m.damage = 7f; m.staminaCost = 7f;
                m.hitstunFrames = 18; m.blockstunFrames = 11; m.hitstopFrames = 5; m.hitPushback = 0.4f;
            });
            // Вперёд + J: кросс задней (правой) рукой — медленнее джеба, сильнее, дальше.
            var cross = GetOrCreateMove("MV_Hero_Cross", "Кросс", m =>
            {
                m.button = FighterButtons.Punch;
                m.stance = MoveStance.Standing;
                m.direction = MoveDirection.Forward;
                m.height = AttackHeight.High;
                m.weight = AttackWeight.Medium;
                m.startupFrames = 8; m.activeFrames = 3; m.recoveryFrames = 14;
                m.hitboxOffset = new Vector2(0.85f, 1.45f); m.hitboxSize = new Vector2(0.45f, 0.25f);
                m.forwardMovement = 0.12f;
                m.damage = 8f; m.staminaCost = 7f;
                m.hitstunFrames = 18; m.blockstunFrames = 12; m.hitstopFrames = 6; m.hitPushback = 0.4f;
            });
            // Вперёд + K: удар передней (левой) ногой — средний по высоте, чуть быстрее фронт-кика.
            var leadKick = GetOrCreateMove("MV_Hero_LeadKick", "Удар левой ногой", m =>
            {
                m.button = FighterButtons.Kick;
                m.stance = MoveStance.Standing;
                m.direction = MoveDirection.Forward;
                m.height = AttackHeight.Mid;
                m.weight = AttackWeight.Medium;
                m.startupFrames = 10; m.activeFrames = 4; m.recoveryFrames = 17;
                m.hitboxOffset = new Vector2(1.05f, 1.1f); m.hitboxSize = new Vector2(0.55f, 0.35f);
                m.forwardMovement = 0.1f;
                m.damage = 9f; m.staminaCost = 8f;
                m.hitstunFrames = 20; m.blockstunFrames = 12; m.hitstopFrames = 6; m.hitPushback = 0.5f;
            });

            // Серии (этап 7Б). Окна посчитаны так, чтобы следующий удар успевал до конца оглушения:
            // джеб попадает на кадре 5 и оглушает на 15, кросс из окна 6 попадает на ~кадре 15.
            SetRoutes(jab, 6, 12, jab, cross, frontKick, leadKick, lowKick, crouchPunch);
            SetRoutes(cross, 9, 16, frontKick, leadKick, lowKick);
            SetRoutes(crouchPunch, 7, 13, crouchPunch, lowKick, jab, cross);
            // Кики и лоу-кик завершают серию.

            // Арсенал (этап 9Б). С места: назад + J — левый хук, назад + K — круговой левой в голову.
            var hook = GetOrCreateMove("MV_Hero_Hook", "Левый хук", m =>
            {
                m.button = FighterButtons.Punch;
                m.stance = MoveStance.Standing;
                m.direction = MoveDirection.Back;
                m.height = AttackHeight.High;
                m.weight = AttackWeight.Medium;
                m.startupFrames = 8; m.activeFrames = 3; m.recoveryFrames = 16;
                m.hitboxOffset = new Vector2(0.7f, 1.45f); m.hitboxSize = new Vector2(0.45f, 0.3f);
                m.forwardMovement = 0.1f;
                m.damage = 9f; m.staminaCost = 8f;
                m.hitstunFrames = 20; m.blockstunFrames = 13; m.hitstopFrames = 6; m.hitPushback = 0.25f;
            });
            var roundhouse = GetOrCreateMove("MV_Hero_Roundhouse", "Круговой левой", m =>
            {
                m.button = FighterButtons.Kick;
                m.stance = MoveStance.Standing;
                m.direction = MoveDirection.Back;
                m.height = AttackHeight.High;
                m.weight = AttackWeight.Heavy;
                m.startupFrames = 14; m.activeFrames = 4; m.recoveryFrames = 22;
                m.hitboxOffset = new Vector2(1.05f, 1.5f); m.hitboxSize = new Vector2(0.6f, 0.35f);
                m.forwardMovement = 0.15f;
                m.damage = 13f; m.staminaCost = 12f;
                m.hitstunFrames = 24; m.blockstunFrames = 16; m.hitstopFrames = 9; m.hitPushback = 0.8f;
            });
            // Только в серии (ближний бой): локоть после кросса, апперкот и колено после хука, апперкот из приседа.
            var elbow = GetOrCreateMove("MV_Hero_Elbow", "Локоть", m =>
            {
                m.chainOnly = true;
                m.button = FighterButtons.Punch;
                m.stance = MoveStance.Standing;
                m.height = AttackHeight.High;
                m.weight = AttackWeight.Medium;
                m.startupFrames = 6; m.activeFrames = 3; m.recoveryFrames = 16;
                m.hitboxOffset = new Vector2(0.7f, 1.35f); m.hitboxSize = new Vector2(0.45f, 0.3f);
                m.forwardMovement = 0.35f; // шаг вплотную: после отброса предыдущего удара
                m.damage = 9f; m.staminaCost = 7f;
                m.hitstunFrames = 20; m.blockstunFrames = 12; m.hitstopFrames = 7; m.hitPushback = 0.35f;
            });
            var uppercut = GetOrCreateMove("MV_Hero_Uppercut", "Апперкот", m =>
            {
                m.chainOnly = true;
                m.button = FighterButtons.Punch;
                m.stance = MoveStance.Standing;
                m.height = AttackHeight.High;
                m.weight = AttackWeight.Heavy;
                m.startupFrames = 7; m.activeFrames = 3; m.recoveryFrames = 20;
                m.hitboxOffset = new Vector2(0.7f, 1.4f); m.hitboxSize = new Vector2(0.45f, 0.35f);
                m.forwardMovement = 0.35f;
                m.damage = 11f; m.staminaCost = 9f;
                m.hitstunFrames = 24; m.blockstunFrames = 14; m.hitstopFrames = 8; m.hitPushback = 0.6f;
            });
            var knee = GetOrCreateMove("MV_Hero_Knee", "Колено", m =>
            {
                m.chainOnly = true;
                m.button = FighterButtons.Kick;
                m.stance = MoveStance.Standing;
                m.height = AttackHeight.Mid;
                m.weight = AttackWeight.Heavy;
                m.startupFrames = 7; m.activeFrames = 3; m.recoveryFrames = 18;
                m.hitboxOffset = new Vector2(0.7f, 1.05f); m.hitboxSize = new Vector2(0.45f, 0.35f);
                m.forwardMovement = 0.35f;
                m.damage = 11f; m.staminaCost = 9f;
                m.hitstunFrames = 22; m.blockstunFrames = 14; m.hitstopFrames = 8; m.hitPushback = 0.5f;
            });
            // Хук попадает на 8 и оглушает на 20: апперкот/колено из окна 9–16 успевают.
            SetRoutes(hook, 9, 16, uppercut, knee, lowKick);
            AddRoutes(jab, hook, roundhouse);
            AddRoutes(cross, hook, elbow);
            AddRoutes(crouchPunch, uppercut);

            // Раскладка геймпада (этап 10Б): у каждой кнопки — своя конечность. Недостающие стороны — зеркала клипов.
            var rightHook = GetOrCreateMove("MV_Hero_RightHook", "Правый хук", m =>
            {
                m.button = FighterButtons.Punch;
                m.stance = MoveStance.Standing;
                m.direction = MoveDirection.Back;
                m.height = AttackHeight.High;
                m.weight = AttackWeight.Medium;
                m.startupFrames = 9; m.activeFrames = 3; m.recoveryFrames = 17;
                m.hitboxOffset = new Vector2(0.72f, 1.45f); m.hitboxSize = new Vector2(0.45f, 0.3f);
                m.forwardMovement = 0.12f;
                m.damage = 10f; m.staminaCost = 9f;
                m.hitstunFrames = 21; m.blockstunFrames = 13; m.hitstopFrames = 7; m.hitPushback = 0.3f;
            });
            var leftElbow = GetOrCreateMove("MV_Hero_LeftElbow", "Левый локоть", m =>
            {
                m.button = FighterButtons.Punch;
                m.stance = MoveStance.Standing;
                m.height = AttackHeight.High;
                m.weight = AttackWeight.Medium;
                m.startupFrames = 6; m.activeFrames = 3; m.recoveryFrames = 16;
                m.hitboxOffset = new Vector2(0.65f, 1.35f); m.hitboxSize = new Vector2(0.4f, 0.3f);
                m.forwardMovement = 0.25f;
                m.damage = 8f; m.staminaCost = 7f;
                m.hitstunFrames = 19; m.blockstunFrames = 12; m.hitstopFrames = 7; m.hitPushback = 0.3f;
            });
            var rightRoundhouse = GetOrCreateMove("MV_Hero_RightRoundhouse", "Круговой правой", m =>
            {
                m.button = FighterButtons.Kick;
                m.stance = MoveStance.Standing;
                m.direction = MoveDirection.Back;
                m.height = AttackHeight.High;
                m.weight = AttackWeight.Heavy;
                m.startupFrames = 15; m.activeFrames = 4; m.recoveryFrames = 23;
                m.hitboxOffset = new Vector2(1.05f, 1.5f); m.hitboxSize = new Vector2(0.6f, 0.35f);
                m.forwardMovement = 0.15f;
                m.damage = 14f; m.staminaCost = 13f;
                m.hitstunFrames = 25; m.blockstunFrames = 17; m.hitstopFrames = 9; m.hitPushback = 0.85f;
            });
            var lowKickLeft = GetOrCreateMove("MV_Hero_LowKickLeft", "Лоу-кик левой", m =>
            {
                m.button = FighterButtons.Kick;
                m.stance = MoveStance.Crouching;
                m.height = AttackHeight.Low;
                m.weight = AttackWeight.Medium;
                m.startupFrames = 8; m.activeFrames = 4; m.recoveryFrames = 18;
                m.hitboxOffset = new Vector2(0.95f, 0.2f); m.hitboxSize = new Vector2(0.7f, 0.25f);
                m.damage = 7f; m.staminaCost = 7f;
                m.hitstunFrames = 18; m.blockstunFrames = 12; m.hitstopFrames = 5; m.hitPushback = 0.35f;
            });
            var crouchCross = GetOrCreateMove("MV_Hero_CrouchCross", "Правой в корпус из приседа", m =>
            {
                m.button = FighterButtons.Punch;
                m.stance = MoveStance.Crouching;
                m.height = AttackHeight.Mid;
                m.weight = AttackWeight.Medium;
                m.startupFrames = 7; m.activeFrames = 3; m.recoveryFrames = 14;
                m.hitboxOffset = new Vector2(0.8f, 0.8f); m.hitboxSize = new Vector2(0.45f, 0.25f);
                m.damage = 6f; m.staminaCost = 5f;
                m.hitstunFrames = 16; m.blockstunFrames = 10; m.hitstopFrames = 5; m.hitPushback = 0.3f;
            });
            // Пробел в анимациях: нет клипа правого фронт-кика ровно в голову — пока Mma Kick (1) (стопа ~1,16 м).
            var highKick = GetOrCreateMove("MV_Hero_HighKick", "Правый кик в голову", m =>
            {
                m.button = FighterButtons.Kick;
                m.stance = MoveStance.Standing;
                m.height = AttackHeight.High;
                m.weight = AttackWeight.Medium;
                m.startupFrames = 11; m.activeFrames = 4; m.recoveryFrames = 18;
                m.hitboxOffset = new Vector2(1.05f, 1.35f); m.hitboxSize = new Vector2(0.55f, 0.35f);
                m.forwardMovement = 0.1f;
                m.damage = 10f; m.staminaCost = 9f;
                m.hitstunFrames = 21; m.blockstunFrames = 13; m.hitstopFrames = 7; m.hitPushback = 0.55f;
            });
            // Хук → правый хук (двойка хуками); правый хук → апперкот / колено / левый хук.
            SetRoutes(rightHook, 10, 17, uppercut, knee, hook, lowKick);
            AddRoutes(hook, rightHook);
            AddRoutes(jab, rightHook, highKick, lowKickLeft, crouchCross, leftElbow);
            AddRoutes(cross, rightHook, highKick, lowKickLeft);
            AddRoutes(crouchPunch, crouchCross, lowKickLeft);
            AddRoutes(crouchCross, crouchPunch, lowKick, lowKickLeft, uppercut);
            if (crouchCross.cancelWindowStart < 0)
            {
                crouchCross.cancelWindowStart = 8;
                crouchCross.cancelWindowEnd = 14;
                EditorUtility.SetDirty(crouchCross);
            }

            // S + назад + K: подсечка — низкая, сбивает с ног (этап 8).
            var sweep = GetOrCreateMove("MV_Hero_Sweep", "Подсечка", m =>
            {
                m.button = FighterButtons.Kick;
                m.stance = MoveStance.Crouching;
                m.direction = MoveDirection.Back;
                m.height = AttackHeight.Low;
                m.weight = AttackWeight.Medium;
                m.knocksDown = true;
                m.startupFrames = 12; m.activeFrames = 4; m.recoveryFrames = 24;
                m.hitboxOffset = new Vector2(1.0f, 0.15f); m.hitboxSize = new Vector2(0.8f, 0.25f);
                m.forwardMovement = 0.05f;
                m.damage = 8f; m.staminaCost = 9f;
                m.hitstunFrames = 18; m.blockstunFrames = 12; m.hitstopFrames = 6; m.hitPushback = 0.5f;
            });

            // Броски (этап 8): J + K вперёд/нейтраль, назад + J + K за спину, J + K после парирования — перенаправление.
            var hipThrow = GetOrCreateThrow("TH_Hero_HipThrow", "Бросок через бедро", t =>
            {
                t.throwFrames = 36; t.releaseFrame = 28; t.damage = 14f; t.knockdownFrames = 46;
                // Сначала притянуть на бедро (0,35 м), затем перекинуть — падает впереди.
                t.defenderForward = Curve((0f, 0.7f), (0.3f, 0.35f), (0.7f, 0.55f), (1f, 1.2f));
                t.defenderHeight = Curve((0f, 0f), (0.4f, 0.55f), (0.75f, 0.3f), (1f, 0.05f));
            });
            var backThrow = GetOrCreateThrow("TH_Hero_BackThrow", "Бросок за спину", t =>
            {
                t.throwsBehind = true;
                t.throwFrames = 40; t.releaseFrame = 32; t.damage = 15f; t.knockdownFrames = 48;
                t.defenderForward = Curve((0f, 0.7f), (0.5f, 0.1f), (1f, -1.2f));
                t.defenderHeight = Curve((0f, 0f), (0.5f, 0.6f), (0.85f, 0.3f), (1f, 0.05f));
            });
            // Бросок на прогиб из контроля со спины (этап 10Г): защитник летит через бросающего назад — и сразу партер.
            var suplex = GetOrCreateThrow("TH_Hero_Suplex", "Бросок на прогиб", t =>
            {
                t.throwsBehind = true;
                t.leadsToGround = true;
                t.grabStartupFrames = 1; t.techWindowFrames = 0;
                t.throwFrames = 40; t.releaseFrame = 32; t.damage = 12f; t.knockdownFrames = 40;
                t.defenderForward = Curve((0f, 0.45f), (0.5f, 0.0f), (1f, -0.9f));
                t.defenderHeight = Curve((0f, 0f), (0.5f, 0.65f), (0.85f, 0.3f), (1f, 0.05f));
            });
            var redirect = GetOrCreateThrow("TH_Hero_Redirect", "Перенаправление", t =>
            {
                t.throwsBehind = true;
                t.grabStartupFrames = 2; t.techWindowFrames = 0; t.staminaCost = 6f;
                t.throwFrames = 30; t.releaseFrame = 22; t.damage = 16f; t.knockdownFrames = 54;
                t.defenderForward = Curve((0f, 0.8f), (0.6f, 0.0f), (1f, -1.3f));
                t.defenderHeight = Curve((0f, 0f), (0.45f, 0.8f), (1f, 0.05f));
            });

            // Приёмы «только в серии» (локоть, апперкот, колено) в стиль не кладутся — с места их не начать.
            // Приёмы, привязанные только к геймпаду (и chainOnly), тоже в стиле — ИИ выбирает их и шлёт ту же
            // команду геймпада; на клавиатуре их не достать по J/K: «первый подходящий» — прежние приёмы выше по списку.
            var all = new[] { jab, cross, frontKick, leadKick, crouchPunch, lowKick, sweep, hook, roundhouse,
                rightHook, leftElbow, rightRoundhouse, lowKickLeft, crouchCross, highKick, elbow, uppercut, knee };
            var path = $"{StylesFolder}/ST_Hero_Basics.asset";
            var style = AssetDatabase.LoadAssetAtPath<MartialArtStyle>(path);
            if (style != null)
            {
                // Стиль уже есть: дописываем новые приёмы, не трогая настроенные.
                var missing = all.Where(m => style.moves == null || !style.moves.Contains(m)).ToArray();
                if (missing.Length > 0)
                {
                    style.moves = (style.moves ?? new MoveData[0]).Concat(missing).ToArray();
                    EditorUtility.SetDirty(style);
                }
            }
            else
            {
                style = ScriptableObject.CreateInstance<MartialArtStyle>();
                style.displayName = "Основы";
                style.description = "Базовые удары мастера: джеб, кросс, кики, удар из приседа, лоу-кик, подсечка, броски.";
                style.moves = all;
                AssetDatabase.CreateAsset(style, path);
            }

            AssignThrows(style, hipThrow, backThrow, redirect);
            AssignLimbs(style.moves);
            ApplyMeasuredHitboxes(style.moves);
            if (style.gamepadBindings == null)
            {
                style.gamepadBindings = GetOrCreateHeroBindings(jab, cross, leadKick, highKick, crouchPunch, crouchCross, lowKickLeft, lowKick,
                    sweep, hook, rightHook, leftElbow, elbow, roundhouse, rightRoundhouse, uppercut, knee);
                EditorUtility.SetDirty(style);
            }
            // Парные клипы бросков (этап 8Б) — из манекена, ArtSource/Blender/build_mannequin.py.
            AssignThrowClips(hipThrow, "HipThrow", "HipThrown");
            AssignThrowClips(backThrow, "BackThrow", "BackThrown");
            // Перенаправление — своя пара айкидо (раньше временно была пара броска за спину).
            if (redirect.attackerClip != null && redirect.attackerClip.name == "BackThrow")
                redirect.attackerClip = redirect.defenderClip = null;
            AssignThrowClips(redirect, "Redirect", "Redirected");
            AssignThrowClips(suplex, "BackThrow", "BackThrown"); // пока пара броска за спину; своя — срез 2 этапа 10Г
            if (style.contextGraph == null)
            {
                style.contextGraph = GetOrCreateHeroContext(hipThrow, suplex);
                EditorUtility.SetDirty(style);
            }
            AddCounterContent(style.contextGraph, HeroCounters(redirect));
            return style;
        }

        /// <summary>Броски стиля: пустые слоты заполняем, заданные не трогаем.</summary>
        private static void AssignThrows(MartialArtStyle style, ThrowData forward, ThrowData back, ThrowData counter)
        {
            var changed = false;
            if (style.forwardThrow == null && forward != null) { style.forwardThrow = forward; changed = true; }
            if (style.backThrow == null && back != null) { style.backThrow = back; changed = true; }
            if (style.counterThrow == null && counter != null) { style.counterThrow = counter; changed = true; }
            if (changed)
                EditorUtility.SetDirty(style);
        }

        /// <summary>Пустые слоты парных клипов броска заполняем клипами манекена.</summary>
        private static void AssignThrowClips(ThrowData data, string attackerClip, string defenderClip)
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(MannequinSetup.ModelPath).OfType<AnimationClip>().ToList();
            var changed = false;
            if (data.attackerClip == null)
            {
                data.attackerClip = clips.FirstOrDefault(c => c.name == attackerClip);
                changed |= data.attackerClip != null;
            }
            if (data.defenderClip == null)
            {
                data.defenderClip = clips.FirstOrDefault(c => c.name == defenderClip);
                changed |= data.defenderClip != null;
            }
            if (changed)
                EditorUtility.SetDirty(data);
        }

        private static ThrowData GetOrCreateThrow(string assetName, string displayName, System.Action<ThrowData> setup)
        {
            var path = $"{ThrowsFolder}/{assetName}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<ThrowData>(path);
            if (existing != null)
                return existing;

            var data = ScriptableObject.CreateInstance<ThrowData>();
            data.displayName = displayName;
            setup(data);
            AssetDatabase.CreateAsset(data, path);
            return data;
        }

        private static AnimationCurve Curve(params (float time, float value)[] keys)
        {
            var curve = new AnimationCurve(keys.Select(k => new Keyframe(k.time, k.value)).ToArray());
            for (var i = 0; i < curve.length; i++)
                curve.SmoothTangents(i, 0f);
            return curve;
        }

        /// <summary>
        /// Удары посохом (этап 5). Длинная дистанция, медленный замах, долгое восстановление.
        /// Слабость — ближний бой: выпад вплотную пролетает за спину (хитбокс начинается далеко от тела).
        /// </summary>
        private static MartialArtStyle GetOrCreateStaffStyle()
        {
            var thrust = GetOrCreateMove("MV_Staff_Thrust", "Выпад посохом", m =>
            {
                m.button = FighterButtons.Punch;
                m.stance = MoveStance.Standing;
                m.height = AttackHeight.High;
                m.weight = AttackWeight.Medium;
                m.startupFrames = 12; m.activeFrames = 4; m.recoveryFrames = 20;
                m.hitboxOffset = new Vector2(1.5f, 1.35f); m.hitboxSize = new Vector2(0.8f, 0.2f);
                m.forwardMovement = 0.1f;
                m.damage = 8f; m.staminaCost = 7f;
                m.hitstunFrames = 18; m.blockstunFrames = 12; m.hitstopFrames = 5; m.hitPushback = 0.4f;
            });
            var swing = GetOrCreateMove("MV_Staff_Swing", "Размах посохом", m =>
            {
                m.button = FighterButtons.Kick;
                m.stance = MoveStance.Standing;
                m.height = AttackHeight.Mid;
                m.weight = AttackWeight.Heavy;
                m.startupFrames = 16; m.activeFrames = 6; m.recoveryFrames = 26;
                m.hitboxOffset = new Vector2(1.35f, 1.1f); m.hitboxSize = new Vector2(1.0f, 0.5f);
                m.forwardMovement = 0.15f;
                m.damage = 12f; m.staminaCost = 12f;
                m.hitstunFrames = 24; m.blockstunFrames = 16; m.hitstopFrames = 8; m.hitPushback = 0.7f;
            });
            var sweep = GetOrCreateMove("MV_Staff_Sweep", "Подсечка посохом", m =>
            {
                m.knocksDown = true;
                m.button = FighterButtons.Kick;
                m.stance = MoveStance.Crouching;
                m.height = AttackHeight.Low;
                m.weight = AttackWeight.Medium;
                m.startupFrames = 14; m.activeFrames = 5; m.recoveryFrames = 24;
                m.hitboxOffset = new Vector2(1.3f, 0.2f); m.hitboxSize = new Vector2(1.0f, 0.25f);
                m.forwardMovement = 0.1f;
                m.damage = 9f; m.staminaCost = 9f;
                m.hitstunFrames = 20; m.blockstunFrames = 12; m.hitstopFrames = 6; m.hitPushback = 0.5f;
            });
            // Серия посоха: выпад (попал на 12, оглушение 18) → размах или подсечка из окна 13–20.
            SetRoutes(thrust, 13, 20, swing, sweep);

            // Толчок посохом: короткий бросок вперёд — ответ бойца с посохом тому, кто сидит в блоке вплотную.
            var shove = GetOrCreateThrow("TH_Staff_Shove", "Толчок посохом", t =>
            {
                t.range = 1.0f;
                t.throwFrames = 30; t.releaseFrame = 22; t.damage = 10f; t.knockdownFrames = 40;
                t.defenderForward = AnimationCurve.EaseInOut(0f, 0.75f, 1f, 1.6f);
                t.defenderHeight = Curve((0f, 0f), (0.5f, 0.4f), (1f, 0f));
            });

            var path = $"{StylesFolder}/ST_Staff_Basics.asset";
            var style = AssetDatabase.LoadAssetAtPath<MartialArtStyle>(path);
            if (style == null)
            {
                style = ScriptableObject.CreateInstance<MartialArtStyle>();
                style.displayName = "Посох";
                style.description = "Длинная дистанция, тяжёлые медленные удары. Слаб вплотную.";
                style.moves = new[] { thrust, swing, sweep };
                AssetDatabase.CreateAsset(style, path);
            }

            AssignThrows(style, shove, null, null);
            AssignLimbs(style.moves);
            if (style.contextGraph == null)
            {
                style.contextGraph = GetOrCreateStaffContext(); // взаимные контратаки (этап 10Д)
                EditorUtility.SetDirty(style);
            }
            return style;
        }

        private static AiProfile GetOrCreateAiProfile(string assetName, System.Action<AiProfile> setup)
        {
            var path = $"{AiFolder}/{assetName}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<AiProfile>(path);
            if (existing != null)
                return existing;

            var profile = ScriptableObject.CreateInstance<AiProfile>();
            setup(profile);
            AssetDatabase.CreateAsset(profile, path);
            return profile;
        }

        /// <summary>Маршрут серии: окно отмены и в какие приёмы можно перейти. Уже заданный маршрут не трогаем.</summary>
        private static void SetRoutes(MoveData move, int windowStart, int windowEnd, params MoveData[] targets)
        {
            if (move.cancelInto != null && move.cancelInto.Length > 0)
                return;
            move.cancelWindowStart = windowStart;
            move.cancelWindowEnd = windowEnd;
            move.cancelInto = targets;
            EditorUtility.SetDirty(move);
        }

        /// <summary>
        /// Взаимные контратаки (этап 10Д): узел «окно ответа» и контратаки по типу угрозы — вертикальный срез из ТЗ:
        /// быстрая серия (вин-чун) и перенаправление/бросок, перехват инициативы у обеих сторон. Дописывается к готовому графу,
        /// если узла ещё нет; правки в ассете не перезаписываются.
        /// </summary>
        private static void AddCounterContent(ContextGraph graph, ContextSkill[] skills)
        {
            if (graph.TryGetNode(ContextNode.CounterOffer, out _))
                return;
            graph.nodes = (graph.nodes ?? new ContextNodeInfo[0]).Concat(new[]
            {
                new ContextNodeInfo { node = ContextNode.CounterOffer, displayName = "окно ответа", distance = 0.8f, maxFrames = 50 },
            }).ToArray();
            graph.skills = (graph.skills ?? new ContextSkill[0]).Concat(skills).ToArray();
            EditorUtility.SetDirty(graph);
        }

        private static ContextSkill Counter(string name, ContextRole role, FighterButtons slot, int duration, ContextResult result, float stamina,
            ThreatKind kind, ThreatKind threat = ThreatKind.Any, int[] hits = null, float damage = 0f, int windowStart = 6, int windowEnd = 16,
            ThrowData throwData = null, int repeats = 1, bool proposal = false) =>
            new ContextSkill
            {
                displayName = name, node = ContextNode.CounterOffer, role = role, slot = slot, durationFrames = duration, result = result,
                staminaCost = stamina, kind = kind, threat = threat, hitFrames = hits, damagePerHit = damage,
                defenseWindowStart = windowStart, defenseWindowFrames = windowEnd, throwData = throwData, ownerClipRepeats = repeats,
                interrupts = role == ContextRole.Defender, proposal = proposal,
            };

        private static ContextSkill[] HeroCounters(ThrowData redirect) => new[]
        {
            // Окно ответа — отвечающий (парировал). Окна перехвата размечены так, чтобы Normal успевал по реакции (16 кадров).
            Counter("Серия вин-чун", ContextRole.Controller, FighterButtons.SlotA, 44, ContextResult.EndPush, 10f, ThreatKind.Hand,
                hits: new[] { 12, 22, 32 }, damage: 5f, windowStart: 10, windowEnd: 30, repeats: 3),
            Counter("Перенаправление", ContextRole.Controller, FighterButtons.SlotX, 8, ContextResult.HandOffThrow, 8f, ThreatKind.Hand,
                windowStart: 2, windowEnd: 8, throwData: redirect),
            Counter("Жёсткий ответ на кик", ContextRole.Controller, FighterButtons.SlotB, 28, ContextResult.EndKnockdown, 10f, ThreatKind.Leg,
                ThreatKind.Leg, new[] { 14 }, 12f, 6, 16, proposal: true),
            Counter("Подсечка", ContextRole.Controller, FighterButtons.SlotY, 30, ContextResult.EndKnockdown, 9f, ThreatKind.Leg,
                hits: new[] { 14 }, damage: 8f, windowStart: 6, windowEnd: 14, proposal: true),
            // Тот, на кого идёт контратака: перехват инициативы в окне.
            Counter("Перехват инициативы", ContextRole.Defender, FighterButtons.SlotX, 10, ContextResult.ReverseRoles, 8f, ThreatKind.Hand),
        };

        private static ContextGraph GetOrCreateStaffContext()
        {
            const string folder = Root + "/Data/Context";
            EnsureFolder(folder);
            var path = folder + "/CG_Staff.asset";
            var existing = AssetDatabase.LoadAssetAtPath<ContextGraph>(path);
            if (existing != null)
                return existing;
            var graph = ScriptableObject.CreateInstance<ContextGraph>();
            graph.nodes = new ContextNodeInfo[0];
            graph.skills = new ContextSkill[0];
            AddCounterContent(graph, new[]
            {
                // Боец с посохом: свои ответы — оружием (клинча в его стиле нет).
                Counter("Тычок торцом", ContextRole.Controller, FighterButtons.SlotA, 30, ContextResult.EndPush, 8f, ThreatKind.Weapon,
                    hits: new[] { 12 }, damage: 7f, windowStart: 6, windowEnd: 22),
                Counter("Подсечка посохом", ContextRole.Controller, FighterButtons.SlotX, 32, ContextResult.EndKnockdown, 9f, ThreatKind.Weapon,
                    hits: new[] { 16 }, damage: 8f, windowStart: 6, windowEnd: 18),
                Counter("Перехват посохом", ContextRole.Defender, FighterButtons.SlotX, 10, ContextResult.ReverseRoles, 8f, ThreatKind.Weapon),
            });
            AssetDatabase.CreateAsset(graph, path);
            return graph;
        }

        /// <summary>
        /// Клинч и партер героя (этап 10Г). Кнопки по таблице владельца: клинч Y — колени, X — заход за спину → бросок
        /// на прогиб → партер; A/B — настраиваемые (предложение: бросок, локоть). Партер — предлагаемая раскладка
        /// (A удары, B болевой, X смена позиции, Y удушающий). Создаётся один раз; правки в ассете не перезаписываются.
        /// </summary>
        private static ContextGraph GetOrCreateHeroContext(ThrowData hipThrow, ThrowData suplex)
        {
            const string folder = Root + "/Data/Context";
            EnsureFolder(folder);
            var path = folder + "/CG_Hero.asset";
            var existing = AssetDatabase.LoadAssetAtPath<ContextGraph>(path);
            if (existing != null)
                return existing;

            const FighterButtons A = FighterButtons.SlotA, B = FighterButtons.SlotB, X = FighterButtons.SlotX, Y = FighterButtons.SlotY;
            ContextSkill S(string name, ContextNode node, ContextRole role, FighterButtons slot, int duration, ContextResult result,
                float stamina, int[] hits = null, float damage = 0f, bool offensive = false, bool interrupts = false, int window = 10,
                ContextNode next = ContextNode.None, ThrowData throwData = null, bool once = false, int guard = 0,
                int repeats = 1, bool upper = false, bool proposal = false) =>
                new ContextSkill
                {
                    displayName = name, node = node, role = role, slot = slot, durationFrames = duration, result = result,
                    staminaCost = stamina, hitFrames = hits, damagePerHit = damage, offensive = offensive, interrupts = interrupts,
                    defenseWindowFrames = window, nextNode = next, throwData = throwData, oncePerSession = once, guardFrames = guard,
                    ownerClipRepeats = repeats, ownerUpperBodyOnly = upper, proposal = proposal,
                };

            const ContextRole C = ContextRole.Controller, D = ContextRole.Defender;
            const ContextNode Clinch = ContextNode.ClinchControl, Back = ContextNode.BackControl, Side = ContextNode.GroundSide, Mount = ContextNode.GroundMount;
            var graph = ScriptableObject.CreateInstance<ContextGraph>();
            graph.nodes = new[]
            {
                new ContextNodeInfo { node = Clinch, displayName = "клинч", distance = 0.55f, maxFrames = 240 },
                new ContextNodeInfo { node = Back, displayName = "контроль со спины", distance = 0.45f, maxFrames = 180 },
                new ContextNodeInfo { node = Side, displayName = "партер: сбоку", distance = 0.4f, ground = true, maxFrames = 300 },
                new ContextNodeInfo { node = Mount, displayName = "партер: верхом", distance = 0.15f, ground = true, maxFrames = 300 },
            };
            graph.skills = new[]
            {
                // Клинч — контролирующий.
                S("Серия коленями", Clinch, C, Y, 48, ContextResult.EndPush, 12f, new[] { 14, 28, 42 }, 5f, offensive: true, window: 12, repeats: 3),
                S("Заход за спину", Clinch, C, X, 26, ContextResult.Transition, 6f, window: 12, next: Back),
                S("Бросок через бедро", Clinch, C, A, 6, ContextResult.HandOffThrow, 8f, offensive: true, window: 6, throwData: hipThrow, proposal: true),
                S("Удар локтем", Clinch, C, B, 22, ContextResult.Continue, 7f, new[] { 10 }, 7f, offensive: true, window: 8, proposal: true),
                // Клинч — защитник.
                S("Вырваться", Clinch, D, A, 14, ContextResult.EndPush, 10f, interrupts: true),
                S("Перехват контроля", Clinch, D, X, 20, ContextResult.ReverseRoles, 15f, interrupts: true, once: true),
                S("Закрыться", Clinch, D, B, 10, ContextResult.Continue, 4f, guard: 45),
                // Контроль со спины.
                S("Бросок на прогиб", Back, C, X, 6, ContextResult.HandOffThrow, 10f, offensive: true, window: 6, throwData: suplex),
                S("Отпустить с толчком", Back, C, A, 12, ContextResult.EndPush, 2f),
                S("Колено сзади", Back, C, Y, 26, ContextResult.Continue, 7f, new[] { 12 }, 6f, offensive: true, window: 10),
                S("Вырваться", Back, D, A, 16, ContextResult.EndPush, 14f, interrupts: true),
                S("Развернуться", Back, D, X, 22, ContextResult.Transition, 10f, interrupts: true, next: Clinch),
                // Партер — сверху сбоку (раскладка — предложение).
                S("Серия ударов", Side, C, A, 42, ContextResult.Continue, 10f, new[] { 12, 24, 36 }, 4f, offensive: true, window: 12, repeats: 3, upper: true, proposal: true),
                S("Болевой на руку", Side, C, B, 72, ContextResult.EndGround, 14f, new[] { 40, 64 }, 8f, offensive: true, window: 36, proposal: true),
                S("Смена позиции", Side, C, X, 22, ContextResult.Transition, 6f, window: 10, next: Mount, proposal: true),
                // Партер — верхом.
                S("Серия ударов", Mount, C, A, 42, ContextResult.Continue, 11f, new[] { 12, 24, 36 }, 5f, offensive: true, window: 12, repeats: 3, upper: true, proposal: true),
                S("Удушающий", Mount, C, Y, 96, ContextResult.EndGround, 16f, new[] { 84 }, 20f, offensive: true, window: 50, proposal: true),
                S("Смена позиции", Mount, C, X, 22, ContextResult.Transition, 6f, window: 10, next: Side, proposal: true),
                // Партер — снизу.
                S("Встать", Side, D, A, 30, ContextResult.EndStandUp, 12f, interrupts: true, proposal: true),
                S("Перевернуть", Side, D, X, 26, ContextResult.ReverseRoles, 18f, interrupts: true, once: true, proposal: true),
                S("Закрыться", Side, D, B, 10, ContextResult.Continue, 4f, guard: 45, proposal: true),
                S("Встать", Mount, D, A, 36, ContextResult.EndStandUp, 16f, interrupts: true, proposal: true),
                S("Закрыться", Mount, D, B, 10, ContextResult.Continue, 4f, guard: 45, proposal: true),
            };
            AssetDatabase.CreateAsset(graph, path);
            return graph;
        }

        /// <summary>
        /// Раскладка Xbox героя по таблице владельца (Controls_Matrix.csv). proposal — предложено, ждёт подтверждения.
        /// Создаётся один раз; правки в ассете Data/Bindings/BP_Hero_Gamepad не перезаписываются.
        /// </summary>
        private static MoveBindingProfile GetOrCreateHeroBindings(MoveData jab, MoveData cross, MoveData leadKick, MoveData highKick,
            MoveData crouchPunch, MoveData crouchCross, MoveData lowKickLeft, MoveData lowKick, MoveData sweep,
            MoveData hook, MoveData rightHook, MoveData leftElbow, MoveData rightElbow,
            MoveData roundhouse, MoveData rightRoundhouse, MoveData uppercut, MoveData knee)
        {
            const string folder = Root + "/Data/Bindings";
            EnsureFolder(folder);
            var path = folder + "/BP_Hero_Gamepad.asset";
            var existing = AssetDatabase.LoadAssetAtPath<MoveBindingProfile>(path);
            if (existing != null)
                return existing;

            MoveBindingProfile.Binding B(FighterButtons slot, MoveData move, BindingModifier mod = BindingModifier.None,
                MoveStance stance = MoveStance.Standing, MoveDirection direction = MoveDirection.Neutral, bool proposal = false) =>
                new MoveBindingProfile.Binding { context = InputContextKind.Normal, slot = slot, modifier = mod, stance = stance,
                    direction = direction, move = move, proposal = proposal };

            const FighterButtons A = FighterButtons.SlotA, Bb = FighterButtons.SlotB, X = FighterButtons.SlotX, Y = FighterButtons.SlotY;
            var profile = ScriptableObject.CreateInstance<MoveBindingProfile>();
            profile.bindings = new[]
            {
                // Обычный: A левый джеб, B правый прямой, X левый фронт-кик в корпус, Y правый кик в голову.
                B(A, jab), B(Bb, cross), B(X, leadKick), B(Y, highKick),
                // Вниз: A/B — левой/правой в корпус, X/Y — левый/правый нижний удар ногой; вниз-назад + Y — подсечка.
                B(A, crouchPunch, stance: MoveStance.Crouching), B(Bb, crouchCross, stance: MoveStance.Crouching),
                B(X, lowKickLeft, stance: MoveStance.Crouching), B(Y, lowKick, stance: MoveStance.Crouching),
                B(Y, sweep, stance: MoveStance.Crouching, direction: MoveDirection.Back, proposal: true),
                // RB: A левый хук, B правый хук (утверждено по категории); X/Y — локти (предложение).
                B(A, hook, BindingModifier.RB), B(Bb, rightHook, BindingModifier.RB),
                B(X, leftElbow, BindingModifier.RB, proposal: true), B(Y, rightElbow, BindingModifier.RB, proposal: true),
                // LB: X/Y — левый/правый боковой удар ногой; A/B — доп. приёмы (предложение: апперкот, колено).
                B(X, roundhouse, BindingModifier.LB), B(Y, rightRoundhouse, BindingModifier.LB),
                B(A, uppercut, BindingModifier.LB, proposal: true), B(Bb, knee, BindingModifier.LB, proposal: true),
            };
            AssetDatabase.CreateAsset(profile, path);
            return profile;
        }

        /// <summary>
        /// Хитбоксы по замеру анимации (этап 10В): бьющая кость в активных кадрах (pm_measure — README, «Попадания»).
        /// Правый край — кончик конечности (+8 см кулак, +12 см стопа) + 4 см; ширина 0,28 (руки, локти, колено) / 0,32 (ноги);
        /// высота — путь конечности в активных кадрах ± 8 см. Применяется один раз (hitboxFromAnimation), правки не перезаписываются.
        /// </summary>
        private static readonly Dictionary<string, (float x, float y, float w, float h)> MeasuredHitboxes =
            new Dictionary<string, (float x, float y, float w, float h)>
        {
            ["MV_Hero_Jab"] = (0.63f, 1.415f, 0.28f, 0.21f), ["MV_Hero_Cross"] = (0.58f, 1.445f, 0.28f, 0.23f),
            ["MV_Hero_FrontKick"] = (0.96f, 1.105f, 0.32f, 0.39f), ["MV_Hero_LeadKick"] = (1.04f, 1.17f, 0.32f, 0.32f),
            ["MV_Hero_HighKick"] = (1.04f, 1.165f, 0.32f, 0.33f), ["MV_Hero_CrouchPunch"] = (0.64f, 0.92f, 0.28f, 0.2f),
            ["MV_Hero_CrouchCross"] = (0.40f, 0.96f, 0.28f, 0.26f), ["MV_Hero_LowKick"] = (0.77f, 0.39f, 0.32f, 0.2f),
            ["MV_Hero_LowKickLeft"] = (0.77f, 0.39f, 0.32f, 0.2f), ["MV_Hero_Sweep"] = (1.2f, 0.5f, 0.32f, 0.4f),
            ["MV_Hero_Hook"] = (0.43f, 1.515f, 0.28f, 0.2f), ["MV_Hero_RightHook"] = (0.43f, 1.515f, 0.28f, 0.2f),
            ["MV_Hero_LeftElbow"] = (0.41f, 1.305f, 0.28f, 0.31f), ["MV_Hero_Elbow"] = (0.41f, 1.30f, 0.28f, 0.32f),
            ["MV_Hero_Roundhouse"] = (0.98f, 1.525f, 0.32f, 0.2f), ["MV_Hero_RightRoundhouse"] = (0.98f, 1.525f, 0.32f, 0.2f),
            ["MV_Hero_Uppercut"] = (0.44f, 1.205f, 0.28f, 0.43f), ["MV_Hero_Knee"] = (0.54f, 1.24f, 0.28f, 0.2f),
        };

        private static void ApplyMeasuredHitboxes(IEnumerable<MoveData> moves)
        {
            foreach (var move in moves)
            {
                if (move == null || move.hitboxFromAnimation || !MeasuredHitboxes.TryGetValue(move.name, out var box))
                    continue;
                move.hitboxOffset = new Vector2(box.x, box.y);
                move.hitboxSize = new Vector2(box.w, box.h);
                move.hitboxFromAnimation = true;
                EditorUtility.SetDirty(move);
            }
        }

        /// <summary>Чем бьёт каждый приём (этап 10В) — по этой кости меряется визуальный контакт. Пустые поля заполняются, заданные не трогаются.</summary>
        private static readonly Dictionary<string, StrikingLimb> Limbs = new Dictionary<string, StrikingLimb>
        {
            ["MV_Hero_Jab"] = StrikingLimb.LeftHand, ["MV_Hero_Cross"] = StrikingLimb.RightHand,
            ["MV_Hero_FrontKick"] = StrikingLimb.RightFoot, ["MV_Hero_LeadKick"] = StrikingLimb.LeftFoot,
            ["MV_Hero_HighKick"] = StrikingLimb.RightFoot, ["MV_Hero_CrouchPunch"] = StrikingLimb.LeftHand,
            ["MV_Hero_CrouchCross"] = StrikingLimb.RightHand, ["MV_Hero_LowKick"] = StrikingLimb.RightFoot,
            ["MV_Hero_LowKickLeft"] = StrikingLimb.LeftFoot, ["MV_Hero_Sweep"] = StrikingLimb.RightFoot,
            ["MV_Hero_Hook"] = StrikingLimb.LeftHand, ["MV_Hero_RightHook"] = StrikingLimb.RightHand,
            ["MV_Hero_LeftElbow"] = StrikingLimb.LeftElbow, ["MV_Hero_Elbow"] = StrikingLimb.RightElbow,
            ["MV_Hero_Roundhouse"] = StrikingLimb.LeftFoot, ["MV_Hero_RightRoundhouse"] = StrikingLimb.RightFoot,
            ["MV_Hero_Uppercut"] = StrikingLimb.LeftHand, ["MV_Hero_Knee"] = StrikingLimb.RightKnee,
            ["MV_Staff_Thrust"] = StrikingLimb.Weapon, ["MV_Staff_Swing"] = StrikingLimb.Weapon, ["MV_Staff_Sweep"] = StrikingLimb.Weapon,
        };

        private static void AssignLimbs(IEnumerable<MoveData> moves)
        {
            foreach (var move in moves)
            {
                if (move != null && move.strikingLimb == StrikingLimb.None && Limbs.TryGetValue(move.name, out var limb))
                {
                    move.strikingLimb = limb;
                    EditorUtility.SetDirty(move);
                }
            }
        }

        /// <summary>Дописать связки к уже настроенным (не трогая окно и существующие).</summary>
        private static void AddRoutes(MoveData move, params MoveData[] targets)
        {
            var current = move.cancelInto ?? new MoveData[0];
            var missing = targets.Where(t => t != null && !current.Contains(t)).ToArray();
            if (missing.Length == 0)
                return;
            move.cancelInto = current.Concat(missing).ToArray();
            EditorUtility.SetDirty(move);
        }

        private static MoveData GetOrCreateMove(string assetName, string displayName, System.Action<MoveData> setup)
        {
            var path = $"{MovesFolder}/{assetName}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<MoveData>(path);
            if (existing != null)
                return existing;

            var move = ScriptableObject.CreateInstance<MoveData>();
            move.displayName = displayName;
            setup(move);
            AssetDatabase.CreateAsset(move, path);
            return move;
        }

        private static GameObject CreatePrimitive(PrimitiveType type, string name, Transform parent, Material mat, bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!keepCollider)
                Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static Material GetOrCreateMaterial(string name, Color color)
        {
            var path = $"{MaterialsFolder}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
                return existing;

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogWarning("Шейдер URP Lit не найден — проект создан не из шаблона Universal 3D? Использую Standard.");
                shader = Shader.Find("Standard");
            }

            var mat = new Material(shader) { color = color };
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static FighterStats GetOrCreateStats(string assetName, string displayName, System.Action<FighterStats> setup)
        {
            var path = $"{FighterDataFolder}/{assetName}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<FighterStats>(path);
            if (existing != null)
                return existing;

            var stats = ScriptableObject.CreateInstance<FighterStats>();
            stats.displayName = displayName;
            setup(stats);
            AssetDatabase.CreateAsset(stats, path);
            return stats;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            var parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }

        private static void AddSceneToBuildSettings(string path, bool first)
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == path))
                return;
            scenes.Insert(first ? 0 : scenes.Count, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void SetReference(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (prop.objectReferenceValue == null)
                Debug.LogError($"Не удалось назначить {target.GetType().Name}.{field} — ссылка пустая.", target);
        }

        private static void SetFloat(Object target, string field, float value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetReferenceArray(Object target, string field, params Object[] values)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            prop.arraySize = values.Length;
            for (var i = 0; i < values.Length; i++)
                prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
