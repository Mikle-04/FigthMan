using System.IO;
using UnityEditor;

namespace PutMastera.EditorTools
{
    /// <summary>
    /// Автонастройка клипов из Assets/_Project/Art/Animations/Mixamo:
    /// Humanoid (скелет mixamorig Unity распознаёт сам), имя клипа = часть имени файла после «@»,
    /// стойки и шаги — петлёй. Поворот и высота корпуса запекаются в позу; горизонтальное смещение — нет:
    /// бойца двигает FighterMotor, и анимация не должна уводить модель от её хёртбокса.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // статическая таблица только для чтения
    public sealed class MixamoImport : AssetPostprocessor
    {
        public const string Folder = "Assets/_Project/Art/Animations/Mixamo/";

        private static bool IsMixamo(string path) =>
            path.Replace('\\', '/').StartsWith(Folder) && path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase);

        /// <summary>«X Bot@Fight Idle (1).fbx» → «Fight Idle (1)».</summary>
        public static string ClipName(string path)
        {
            var file = Path.GetFileNameWithoutExtension(path);
            var at = file.IndexOf('@');
            return at >= 0 ? file.Substring(at + 1) : file;
        }

        /// <summary>
        /// Подклипы: клипы Mixamo длинные (заход + действие + возврат), а нам иногда нужен только кусок.
        /// (исходный клип, имя подклипа, начало и конец в долях длины, петля, зеркально). Границы подобраны замером
        /// на манекене: Body Block — кисти ближе всего к голове при 0,39; Left Block — отвод при 0,55.
        /// Зеркальные — временная замена ударов другой рукой/ногой (все удары Mixamo — правой ногой, джеб — левой рукой).
        /// </summary>
        public static readonly (string source, string name, float start, float end, bool loop, bool mirror)[] SubClips =
        {
            ("Body Block", "Guard", 0.36f, 0.42f, true, false),
            ("Body Block", "Guard Hit", 0.30f, 0.55f, false, false),
            ("Left Block", "Parry", 0.40f, 0.85f, false, false),
            ("Lead Jab", "Cross (mirror)", 0f, 1f, false, true),
            ("Mma Kick (1)", "Lead Kick (mirror)", 0f, 1f, false, true),
            // Этап 8: границы по высоте головы на манекене (лёжа ≈ 0–0,2 м, стоя ≈ 1,4 м).
            ("Getting Up", "Get Up", 0.30f, 0.72f, false, false),
            ("Kip Up", "Kip", 0.40f, 0.88f, false, false),
            ("Sweep Fall", "Swept", 0.42f, 1f, false, false),
            ("Sweep Fall", "Thrown Fall", 0.40f, 0.62f, false, false),
            ("Knocked Out", "Lying", 0.62f, 0.72f, true, false),
            ("Stumble Backwards", "Stagger Back", 0.05f, 0.30f, false, false), // шаткий отход назад, без падения
            ("Boxing (1)", "Uppercut", 0.12f, 0.55f, false, false),             // из связки — только левый апперкот
            ("Illegal Elbow Punch", "Elbow", 0.10f, 0.60f, false, false),
            ("Illegal Knee", "Knee", 0.10f, 0.60f, false, false),
            // Другая сторона для раскладки геймпада (этап 10Б): зеркала клипов.
            ("Hook", "Hook (mirror)", 0f, 1f, false, true),                        // правый хук
            ("Illegal Elbow Punch", "Elbow (mirror)", 0.10f, 0.60f, false, true),  // левый локоть
            ("Martelo 2", "Martelo (mirror)", 0f, 1f, false, true),                // круговой правой
            ("Mma Kick (3)", "Low Kick (mirror)", 0f, 1f, false, true),            // лоу-кик левой
        };

        private static bool IsLooping(string clipName)
        {
            var n = clipName.ToLowerInvariant();
            return n.Contains("idle") || n.Contains("step") || n.Contains("walk") || n.Contains("crouch pose");
        }

        private void OnPreprocessModel()
        {
            if (!IsMixamo(assetPath))
                return;

            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = true;
            importer.importCameras = false;
            importer.importLights = false;
        }

        private void OnPreprocessAnimation()
        {
            if (!IsMixamo(assetPath))
                return;

            var importer = (ModelImporter)assetImporter;
            var name = ClipName(assetPath);
            var defaults = importer.defaultClipAnimations;
            if (defaults.Length == 0)
                return;

            var main = defaults[0];
            Configure(main, name, IsLooping(name));
            var clips = new System.Collections.Generic.List<ModelImporterClipAnimation> { main };

            foreach (var (source, subName, start, end, loop, mirror) in SubClips)
            {
                if (source != name)
                    continue;
                var length = main.lastFrame - main.firstFrame;
                var sub = new ModelImporterClipAnimation
                {
                    takeName = main.takeName,
                    firstFrame = main.firstFrame + length * start,
                    lastFrame = main.firstFrame + length * end,
                };
                Configure(sub, subName, loop);
                sub.mirror = mirror;
                clips.Add(sub);
            }

            importer.clipAnimations = clips.ToArray();
        }

        private static void Configure(ModelImporterClipAnimation clip, string clipName, bool loop)
        {
            clip.name = clipName;
            clip.loopTime = loop;
            clip.lockRootRotation = true;
            clip.lockRootHeightY = true;
            clip.lockRootPositionXZ = false;
            clip.keepOriginalOrientation = true;
            clip.keepOriginalPositionY = true;
            clip.keepOriginalPositionXZ = true;
        }
    }
}
