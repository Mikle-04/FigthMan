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
    public static class TestArenaBuilder
    {
        private const string Root = "Assets/_Project";
        private const string ScenePath = Root + "/Scenes/TestArena.unity";
        private const string MaterialsFolder = Root + "/Art/Materials";
        private const string FighterDataFolder = Root + "/Data/Fighters";
        private const string MovesFolder = Root + "/Data/Moves";
        private const string StylesFolder = Root + "/Data/Styles";
        private const string AiFolder = Root + "/Data/AI";
        private const string AnimationSetsFolder = Root + "/Data/Animation";
        private const string ThrowsFolder = Root + "/Data/Throws";
        private const string ControlsPath = Root + "/Input/FighterControls.inputactions";

        private const float ArenaHalfWidth = 9f;

        [MenuItem("Путь мастера/Создать тестовую арену", priority = 0)]
        public static void Build()
        {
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

            var heroLook = new FighterLook
            {
                Body = heroMat, Accent = accentMat, LimbActive = limbActiveMat, Guard = guardMat, Parry = parryMat,
                MannequinModel = mannequinModel, Animations = heroAnimations,
            };
            var staffLook = new FighterLook
            {
                Body = enemyMat, Accent = accentMat, Staff = staffMat, LimbActive = limbActiveMat, Guard = guardMat, Parry = parryMat,
                MannequinModel = mannequinModel, Animations = staffAnimations,
            };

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
            var hitFeedback = systems.AddComponent<HitFeedback>();
            SetReference(hitFeedback, "simulation", simulation);
            SetReference(hitFeedback, "fightCamera", fightCamera);

            foreach (var driver in Object.FindObjectsByType<FighterAnimationDriver>(FindObjectsInactive.Include))
                SetReference(driver, "simulation", simulation);

            SetReferenceArray(fightCamera, "targets", hero, enemy);
            SetFloat(fightCamera, "arenaHalfWidth", ArenaHalfWidth);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();

            Debug.Log($"Тестовая арена создана: {ScenePath}. Нажмите Play.");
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

        /// <summary>Внешний вид бойца: материалы капсульного режима, манекен и его анимации.</summary>
        private sealed class FighterLook
        {
            public Material Body, Accent, Staff, LimbActive, Guard, Parry;
            public GameObject MannequinModel;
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

            // Манекен (этап 7А): Humanoid-модель из Blender под тем же Visual.
            var mannequin = CreateMannequin(visual.transform, fighter, look, out var mannequinRenderer, out var mannequinGuard);

            var visualSwitch = visual.AddComponent<FighterVisualSwitch>();
            SetReference(visualSwitch, "capsuleRoot", torso);
            if (mannequin != null)
                SetReference(visualSwitch, "mannequin", mannequin);

            var pose = visual.AddComponent<PlaceholderPoseView>();
            SetReference(pose, "fighter", fighter);
            SetReference(pose, "torso", torso.transform);
            SetReferenceArray(pose, "flashRenderers", mannequinRenderer != null
                ? new Object[] { body.GetComponent<Renderer>(), mannequinRenderer }
                : new Object[] { body.GetComponent<Renderer>() });
            SetReferenceArray(pose, "guards", mannequinGuard != null
                ? new Object[] { guardBar.GetComponent<Renderer>(), mannequinGuard }
                : new Object[] { guardBar.GetComponent<Renderer>() });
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
        /// Экземпляр манекена под Visual: Animator (Humanoid) + FighterAnimationDriver, цвет бойца,
        /// «руки» для блока на груди и посох в правой руке (если у бойца есть посох).
        /// Модель в сцене стоит в позе из FBX (боевая стойка) — по ней и расставляем оружие.
        /// </summary>
        private static GameObject CreateMannequin(Transform visual, Fighter fighter, FighterLook look,
            out Renderer meshRenderer, out Renderer guard)
        {
            meshRenderer = null;
            guard = null;
            if (look.MannequinModel == null || look.Animations == null)
                return null;

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(look.MannequinModel, visual);
            instance.name = "Mannequin";
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;

            var animator = instance.GetComponent<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
            {
                Debug.LogError("Манекен: нет Humanoid Avatar. Запустите «Путь мастера → Настроить манекен (Humanoid)».");
                Object.DestroyImmediate(instance);
                return null;
            }

            animator.applyRootMotion = false;
            animator.runtimeAnimatorController = null;

            var skin = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == "Mannequin_Mesh");
            if (skin != null)
            {
                skin.sharedMaterial = look.Body;
                skin.updateWhenOffscreen = true;
                meshRenderer = skin;
            }

            var chest = FindDeep(instance.transform, "DEF-spine.003");
            if (chest != null)
            {
                var bar = CreatePrimitive(PrimitiveType.Cube, "Guard", chest, look.Guard, keepCollider: false);
                bar.transform.SetPositionAndRotation(chest.position + visual.forward * 0.22f + Vector3.up * 0.05f, visual.rotation);
                bar.transform.localScale = Vector3.one;
                SetWorldScale(bar.transform, new Vector3(0.45f, 0.3f, 0.06f));
                bar.SetActive(false);
                guard = bar.GetComponent<Renderer>();
            }

            // Посох — меш модели на правой кисти (ArtSource/Blender/build_mannequin.py); у бойца без посоха скрыт.
            var staffMesh = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == StaffGrip.StaffMeshName);
            if (staffMesh != null)
            {
                staffMesh.gameObject.SetActive(look.Staff != null);
                staffMesh.sharedMaterial = look.Staff;
                staffMesh.updateWhenOffscreen = true;
            }

            var driver = instance.AddComponent<FighterAnimationDriver>();
            SetReference(driver, "fighter", fighter);
            SetReference(driver, "animationSet", look.Animations);
            // После анимации: взгляд на соперника, затем стопы на пол (этап 9А).
            SetReference(instance.AddComponent<LookAtOpponent>(), "fighter", fighter);
            if (look.Staff != null && staffMesh != null)
                SetReference(instance.AddComponent<StaffGrip>(), "fighter", fighter);
            else
                SetReference(instance.AddComponent<ThrowGrip>(), "fighter", fighter); // руки держат соперника в броске
            SetReference(instance.AddComponent<FootGrounding>(), "fighter", fighter);
            return instance;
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
            var redirect = GetOrCreateThrow("TH_Hero_Redirect", "Перенаправление", t =>
            {
                t.throwsBehind = true;
                t.grabStartupFrames = 2; t.techWindowFrames = 0; t.staminaCost = 6f;
                t.throwFrames = 30; t.releaseFrame = 22; t.damage = 16f; t.knockdownFrames = 54;
                t.defenderForward = Curve((0f, 0.8f), (0.6f, 0.0f), (1f, -1.3f));
                t.defenderHeight = Curve((0f, 0f), (0.45f, 0.8f), (1f, 0.05f));
            });

            // Приёмы «только в серии» (локоть, апперкот, колено) в стиль не кладутся — с места их не начать.
            var all = new[] { jab, cross, frontKick, leadKick, crouchPunch, lowKick, sweep, hook, roundhouse };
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
            // Парные клипы бросков (этап 8Б) — из манекена, ArtSource/Blender/build_mannequin.py.
            AssignThrowClips(hipThrow, "HipThrow", "HipThrown");
            AssignThrowClips(backThrow, "BackThrow", "BackThrown");
            // Перенаправление — своя пара айкидо (раньше временно была пара броска за спину).
            if (redirect.attackerClip != null && redirect.attackerClip.name == "BackThrow")
                redirect.attackerClip = redirect.defenderClip = null;
            AssignThrowClips(redirect, "Redirect", "Redirected");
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

        private static void AddSceneToBuildSettings(string path)
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == path))
                return;
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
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
