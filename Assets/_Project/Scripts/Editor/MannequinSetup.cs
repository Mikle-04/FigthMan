using System.Collections.Generic;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace PutMastera.EditorTools
{
    /// <summary>
    /// Настройка моделей из Blender (Rigify) как Unity Humanoid: Путь мастера → Настроить манекен / героя (Humanoid).
    /// Имена DEF-костей Rigify Unity сам не узнаёт, поэтому карта костей задаётся явно; скелет у манекена и
    /// человека-героя один (ArtSource/Blender), поэтому клипы манекена играют и на герое.
    /// Клипы: всё движение корпуса «запекается» в позу — перемещением управляет FighterMotor.
    /// Для командной строки: -executeMethod PutMastera.EditorTools.MannequinSetup.Run (RunHero)
    /// </summary>
    [NoAutoStaticsCleanup] // статические поля — неизменяемые таблицы, сбрасывать их между перезагрузками не нужно
    public static class MannequinSetup
    {
        public const string ModelPath = "Assets/_Project/Art/Models/Mannequin.fbx";
        public const string HeroModelPath = "Assets/_Project/Art/Characters/Hero/Hero_Human.fbx";
        public const string MannequinBodyMesh = "Mannequin_Mesh";
        public const string HeroBodyMesh = "Hero_Body";
        public const string EnemyModelPath = "Assets/_Project/Art/Characters/StaffFighter/Enemy_StaffFighter.fbx";
        public const string EnemyBodyMesh = "Enemy_Body";

        /// <summary>Единый стандарт скелета: Unity Humanoid → DEF-кость Rigify. Общий для всех человекоподобных бойцов.</summary>
        public static readonly Dictionary<string, string> HumanToBone = BuildMap();

        private static Dictionary<string, string> BuildMap()
        {
            var map = new Dictionary<string, string>
            {
                ["Hips"] = "DEF-spine",
                ["Spine"] = "DEF-spine.001",
                ["Chest"] = "DEF-spine.002",
                ["UpperChest"] = "DEF-spine.003",
                ["Neck"] = "DEF-spine.004",
                ["Head"] = "DEF-spine.006",
            };

            foreach (var (side, s) in new[] { ("Left", "L"), ("Right", "R") })
            {
                map[$"{side}Shoulder"] = $"DEF-shoulder.{s}";
                map[$"{side}UpperArm"] = $"DEF-upper_arm.{s}";
                map[$"{side}LowerArm"] = $"DEF-forearm.{s}";
                map[$"{side}Hand"] = $"DEF-hand.{s}";
                map[$"{side}UpperLeg"] = $"DEF-thigh.{s}";
                map[$"{side}LowerLeg"] = $"DEF-shin.{s}";
                map[$"{side}Foot"] = $"DEF-foot.{s}";
                map[$"{side}Toes"] = $"DEF-toe.{s}";

                foreach (var (finger, rigify) in new[]
                         { ("Thumb", "thumb"), ("Index", "f_index"), ("Middle", "f_middle"), ("Ring", "f_ring"), ("Little", "f_pinky") })
                {
                    map[$"{side} {finger} Proximal"] = $"DEF-{rigify}.01.{s}";
                    map[$"{side} {finger} Intermediate"] = $"DEF-{rigify}.02.{s}";
                    map[$"{side} {finger} Distal"] = $"DEF-{rigify}.03.{s}";
                }
            }

            return map;
        }

        private static readonly HashSet<string> LoopingClips = new HashSet<string> { "Idle", "StaffIdle" };

        [MenuItem("Путь мастера/Настроить манекен (Humanoid)", priority = 10)]
        public static void Run() => Configure(ModelPath, MannequinBodyMesh, withClips: true, "ArtSource/Blender/build_mannequin.py");

        /// <summary>
        /// Люди (этап 10А): герой и прототип противника — тот же скелет, без своих клипов (играют клипы манекена через Humanoid).
        /// </summary>
        [MenuItem("Путь мастера/Настроить героя (Humanoid)", priority = 11)]
        public static void RunHero()
        {
            Configure(HeroModelPath, HeroBodyMesh, withClips: false, "ArtSource/Blender/build_hero_human.py");
            if (AssetImporter.GetAtPath(EnemyModelPath) != null)
                Configure(EnemyModelPath, EnemyBodyMesh, withClips: false, "HERO_VARIANT=enemy ArtSource/Blender/build_hero_human.py");
        }

        public static void Configure(string modelPath, string bodyMesh, bool withClips, string source)
        {
            var importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError($"Не найден {modelPath}. Сначала соберите модель в Blender ({source}).");
                return;
            }

            // 1. Иерархию читаем из уже импортированной модели (первый импорт — Generic).
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            var transforms = model.GetComponentsInChildren<Transform>(true);
            var names = new HashSet<string>(transforms.Select(t => t.name));

            var duplicates = transforms.GroupBy(t => t.name).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            if (duplicates.Count > 0)
            {
                Debug.LogError($"Манекен: повторяющиеся имена в иерархии ({string.Join(", ", duplicates)}) — Humanoid их не примет.");
                return;
            }

            var missing = HumanToBone.Values.Where(b => !names.Contains(b)).ToList();
            if (missing.Count > 0)
            {
                Debug.LogError($"Манекен: в модели нет костей {string.Join(", ", missing)}.");
                return;
            }

            // 2. Humanoid с явной картой костей и позой покоя (Т-поза) как эталоном.
            var description = importer.humanDescription;
            description.human = HumanToBone
                .Select(pair => new HumanBone { humanName = pair.Key, boneName = pair.Value, limit = new HumanLimit { useDefaultValues = true } })
                .ToArray();
            description.skeleton = RestPoseSkeleton(model, transforms, bodyMesh);
            description.hasTranslationDoF = false;

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.humanDescription = description;
            importer.importAnimation = withClips;
            importer.SaveAndReimport();
            if (!withClips)
            {
                Report(modelPath);
                return;
            }

            // 3. Клипы: понятные имена, Idle зациклен, движение корпуса — в позу (без Root Motion).
            var clips = importer.defaultClipAnimations;
            foreach (var clip in clips)
            {
                var shortName = clip.takeName.Contains("|") ? clip.takeName.Substring(clip.takeName.LastIndexOf('|') + 1) : clip.takeName;
                clip.name = shortName;
                clip.loopTime = LoopingClips.Contains(shortName);
                clip.lockRootRotation = true;
                clip.lockRootHeightY = true;
                clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = true;
                clip.keepOriginalPositionY = true;
                clip.keepOriginalPositionXZ = true;
            }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();

            Report(modelPath);
        }

        /// <summary>
        /// Эталонная поза Humanoid = поза покоя скелета (Т-поза из Blender).
        /// Положения узлов в FBX могут оказаться позой из анимации, поэтому покой берём из bindpose меша:
        /// мировая матрица кости в покое = (матрица меша) × bindpose⁻¹. Кости без весов (pelvis, root)
        /// получают покой через родителя с их собственным локальным смещением.
        /// </summary>
        private static SkeletonBone[] RestPoseSkeleton(GameObject model, Transform[] transforms, string bodyMesh)
        {
            var root = model.transform;
            var rest = new Dictionary<Transform, Matrix4x4>();

            // Тело (у посоха, волос и одежды свои меши — у части из них не все кости).
            var skin = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(s => s.name == bodyMesh);
            if (skin != null)
            {
                var meshToRoot = root.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                var bindposes = skin.sharedMesh.bindposes;
                for (var i = 0; i < skin.bones.Length && i < bindposes.Length; i++)
                {
                    if (skin.bones[i] != null)
                        rest[skin.bones[i]] = meshToRoot * bindposes[i].inverse;
                }
            }

            var result = new List<SkeletonBone>(transforms.Length);
            foreach (var t in transforms) // родители раньше детей
            {
                Matrix4x4 local;
                if (t == root)
                {
                    local = Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale);
                    rest[t] = Matrix4x4.identity;
                }
                else
                {
                    var parentRest = rest.TryGetValue(t.parent, out var p) ? p : Matrix4x4.identity;
                    if (!rest.TryGetValue(t, out var world))
                    {
                        world = parentRest * Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale);
                        rest[t] = world;
                    }
                    local = parentRest.inverse * world;
                }

                result.Add(new SkeletonBone
                {
                    name = t.name,
                    position = local.GetColumn(3),
                    rotation = local.rotation,
                    scale = local.lossyScale,
                });
            }

            if (rest.TryGetValue(transforms.First(t => t.name == "DEF-hand.L"), out var hand))
                Debug.Log($"Манекен: левая кисть в эталонной позе на {(Vector3)hand.GetColumn(3)} (Т-поза: |x| ≈ 0,75 м).");

            return result.ToArray();
        }

        /// <summary>Проверка Avatar и клипов, результат — в Console.</summary>
        public static bool Report() => Report(ModelPath);

        public static bool Report(string modelPath)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath(modelPath);
            var avatar = assets.OfType<Avatar>().FirstOrDefault();
            var clips = assets.OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToList();

            if (avatar == null)
            {
                Debug.LogError($"{modelPath}: Avatar не создан.");
                return false;
            }

            var ok = avatar.isValid && avatar.isHuman;
            var clipInfo = string.Join(", ", clips.Select(c => $"{c.name} {c.length * 60f:0} кадр.{(c.isLooping ? " (петля)" : "")}"));
            var message = $"{System.IO.Path.GetFileNameWithoutExtension(modelPath)}: Avatar valid={avatar.isValid}, humanoid={avatar.isHuman}, костей в карте {HumanToBone.Count}. Клипы: {clipInfo}";
            if (ok)
                Debug.Log(message);
            else
                Debug.LogError(message);
            return ok;
        }
    }
}
