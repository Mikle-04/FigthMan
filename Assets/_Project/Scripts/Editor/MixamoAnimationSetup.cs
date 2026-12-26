using System.Collections.Generic;
using System.Linq;
using PutMastera.Animation;
using PutMastera.Data;
using UnityEditor;
using UnityEngine;

namespace PutMastera.EditorTools
{
    /// <summary>
    /// Заполняет наборы анимаций героя и бойца с посохом клипами Mixamo: Путь мастера → Подключить анимации Mixamo.
    /// Выбор клипов и метки попадания (доля клипа, где рука/нога вынесена ≥ 90 % от максимума) —
    /// замер на манекене. Чтобы взять другой вариант — поменяйте имя клипа в таблице и запустите снова.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // статические таблицы только для чтения
    public static class MixamoAnimationSetup
    {
        private const string SetsFolder = "Assets/_Project/Data/Animation";
        private const string MovesFolder = "Assets/_Project/Data/Moves";

        // Удары: (имя клипа, начало попадания, конец попадания).
        private static readonly (string clip, float start, float end) Jab = ("Lead Jab", 0.24f, 0.31f);
        private static readonly (string clip, float start, float end) FrontKick = ("Standing Melee Kick", 0.43f, 0.56f);
        private static readonly (string clip, float start, float end) LowKick = ("Mma Kick (3)", 0.37f, 0.46f);
        private static readonly (string clip, float start, float end) GenericKick = ("Mma Kick (1)", 0.28f, 0.40f);
        // Зеркальные подклипы (MixamoImport.SubClips) — метки те же, что у исходников.
        // Настоящий кросс правой (Punching), вместо зеркального джеба.
        private static readonly (string clip, float start, float end) Cross = ("Punching", 0.44f, 0.58f);
        private static readonly (string clip, float start, float end) LeadKick = ("Lead Kick (mirror)", 0.28f, 0.40f);
        private static readonly (string clip, float start, float end) StaffSwing = ("Mma Kick", 0.42f, 0.48f);
        private static readonly (string clip, float start, float end) StaffSweep = ("Leg Sweep", 0.47f, 0.49f);

        [MenuItem("Путь мастера/Подключить анимации Mixamo", priority = 11)]
        public static void Run()
        {
            var clips = LoadClips();
            if (clips.Count == 0)
            {
                Debug.LogError($"В {MixamoImport.Folder} нет клипов Mixamo.");
                return;
            }

            var missing = new List<string>();
            AnimationClip C(string name)
            {
                if (clips.TryGetValue(name, out var clip))
                    return clip;
                missing.Add(name);
                return null;
            }

            FighterAnimationSet.MoveAnimation M(string moveAsset, (string clip, float start, float end) anim) =>
                new FighterAnimationSet.MoveAnimation
                {
                    move = moveAsset != null ? AssetDatabase.LoadAssetAtPath<MoveData>($"{MovesFolder}/{moveAsset}.asset") : null,
                    clip = C(anim.clip),
                    impactStart = anim.start,
                    impactEnd = anim.end,
                };

            void FillCommon(FighterAnimationSet set, string idle)
            {
                set.idle = C(idle);
                set.walkForward = C("Medium Step Forward");
                set.walkBackward = C("Step Backward");
                set.crouch = C("Male Crouch Pose");
                set.jump = C("Rifle Jump");
                set.dash = null; // запасной — шаг вперёд
                set.dodgeBack = C("Standing Dodge Backward");
                set.dodgeForward = null;
                set.block = C("Guard");
                set.crouchBlock = C("Male Crouch Pose");
                set.blockHit = C("Guard Hit");
                set.parry = C("Parry");
                set.hitHigh = C("Head Hit");
                set.hitLow = C("Stomach Hit");
                set.hitBody = C("Stomach Hit");
                set.hitHeavy = C("Stagger Back");
                set.stagger = C("Stunned");
                set.guardBroken = C("Stagger Back");
                set.defeated = C("Knocked Out");
                set.genericPunch = M(null, Jab);
                set.genericKick = M(null, GenericKick);

                // Этап 8, временно: настоящие парные клипы бросков — в Blender (8Б), подъём — «Getting Up» с Mixamo.
                set.grab = C("Guard");
                set.throwForward = C("Guard");
                set.throwBack = C("Guard");
                set.thrown = OptionalClip(clips, "Thrown Fall") ?? C("Head Hit");
                set.knockdown = OptionalClip(clips, "Lying") ?? C("Knocked Out");
                set.sweptDown = OptionalClip(clips, "Swept") ?? C("Knocked Out");
                set.getUp = OptionalClip(clips, "Get Up");
            }

            var hero = LoadOrCreateSet("AS_Hero");
            FillCommon(hero, "Fight Idle");
            hero.upperBodyStance = null;
            hero.getUp = OptionalClip(clips, "Kip") ?? hero.getUp; // мастер встаёт прыжком с лопаток
            hero.moves = new[]
            {
                M("MV_Hero_Jab", Jab),
                M("MV_Hero_Cross", Cross),
                M("MV_Hero_FrontKick", FrontKick),
                M("MV_Hero_LeadKick", LeadKick),
                M("MV_Hero_LowKick", LowKick),
                // «Leg Sweep» — удар стопой вперёд-вверх по голени (не по полу): метка — где стопа уже впереди и ниже (замер 10В).
                M("MV_Hero_Sweep", ("Leg Sweep", 0.455f, 0.49f)),
                // Арсенал (этап 9Б): метки попадания замерены на манекене (пик выноса / скорости ударной части).
                M("MV_Hero_Hook", ("Hook", 0.28f, 0.34f)),
                M("MV_Hero_Roundhouse", ("Martelo 2", 0.34f, 0.46f)),
                M("MV_Hero_Elbow", ("Elbow", 0.40f, 0.54f)),
                M("MV_Hero_Uppercut", ("Uppercut", 0.42f, 0.56f)),
                M("MV_Hero_Knee", ("Knee", 0.42f, 0.51f)),
                // Раскладка геймпада (этап 10Б): другая сторона — зеркала тех же клипов, метки те же.
                M("MV_Hero_RightHook", ("Hook (mirror)", 0.28f, 0.34f)),
                M("MV_Hero_LeftElbow", ("Elbow (mirror)", 0.40f, 0.54f)),
                M("MV_Hero_RightRoundhouse", ("Martelo (mirror)", 0.34f, 0.46f)),
                M("MV_Hero_LowKickLeft", ("Low Kick (mirror)", LowKick.start, LowKick.end)),
                Upper(M("MV_Hero_CrouchCross", Cross)),     // правой в корпус: руки — кросс, ноги — присед
                M("MV_Hero_HighKick", GenericKick),         // пробел: правый кик точно в голову (клипа нет)
                Upper(M("MV_Hero_CrouchPunch", Jab)), // удар из приседа: руки — джеб, ноги остаются в приседе
            };

            // Плавная анимация (вариант A): разметка каждого клипа по самому движению — где конечность трогается и где возвращается.
            var heroModel = AssetDatabase.LoadAssetAtPath<GameObject>(MannequinSetup.HeroModelPath);
            hero.moves = hero.moves.Select(m => ClipMotionAnalysis.Mark(m, heroModel)).ToArray();

            // Свои клипы (Blender, build_mannequin.py) сделаны сразу под кадры приёма: важнее Mixamo, без разметки и обрезки.
            var own = AssetDatabase.LoadAllAssetsAtPath(MannequinSetup.ModelPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__")).ToDictionary(c => c.name);
            void OwnMove(string moveAsset, string clipName, int startup, int active, int total)
            {
                if (!own.TryGetValue(clipName, out var clip))
                    return;
                for (var i = 0; i < hero.moves.Length; i++)
                {
                    if (hero.moves[i].move == null || hero.moves[i].move.name != moveAsset)
                        continue;
                    hero.moves[i].clip = clip;
                    hero.moves[i].impactStart = startup / (float)total;
                    hero.moves[i].impactEnd = (startup + active) / (float)total;
                    hero.moves[i].trimIn = hero.moves[i].launch = hero.moves[i].trimOut = 0f;
                }
            }

            OwnMove("MV_Hero_LeadKick", "LeadKick", 18, 5, 45); // быстрый удар передней ногой вместо клипа-«тихохода»
            void OwnMovement(FighterAnimationSet set)
            {
                if (own.TryGetValue("Lunge", out var lunge))
                    set.dash = lunge;
                if (own.TryGetValue("LungeBack", out var lungeBack))
                    set.dashBack = lungeBack;
                if (own.TryGetValue("DodgeBack", out var dodge))
                    set.dodgeBack = dodge;
                // После броска — лежит так же, как заканчивается клип брошенного (Mixamo «Lying» смещён от корня на 1,2 м).
                if (own.TryGetValue("LyingBack", out var lying))
                    set.knockdown = lying;
            }

            OwnMovement(hero);
            hero.livingStance = 0.45f; // Fight Idle сам покачивается — добавляем только дыхание и лёгкий перенос веса

            var staff = LoadOrCreateSet("AS_Staff");
            FillCommon(staff, "Bouncing Fight Idle");
            // Посох — клипы манекена из Blender (этап 9Б); метки попадания = кадры приёмов (замах / замах + активные) / длина.
            var model = AssetDatabase.LoadAllAssetsAtPath(MannequinSetup.ModelPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__")).ToDictionary(c => c.name);
            AnimationClip Model(string name) => model.TryGetValue(name, out var clip) ? clip : null;
            FighterAnimationSet.MoveAnimation Staff(string moveAsset, string clip, int startup, int active, int total, (string clip, float start, float end) fallback)
            {
                var entry = M(moveAsset, fallback);
                if (Model(clip) is { } own)
                {
                    entry.clip = own;
                    entry.impactStart = startup / (float)total;
                    entry.impactEnd = (startup + active) / (float)total;
                }
                return entry;
            }

            // Защита посохом (этап 9Б): блок (и в приседе — верхним слоем), удар в блок, парирование.
            staff.block = Model("StaffBlock") ?? staff.block;
            staff.blockHit = Model("StaffBlockHit") ?? staff.blockHit;
            staff.parry = Model("StaffParry") ?? staff.parry;

            if (Model("StaffIdle") is { } staffIdle)
            {
                staff.idle = staffIdle;
                staff.upperBodyStance = staffIdle; // хват посоха поверх шагов и приседа
            }
            OwnMovement(staff);
            staff.livingStance = 1f; // своя стойка с посохом почти статична
            staff.moves = new[]
            {
                Staff("MV_Staff_Thrust", "StaffThrust", 12, 4, 36, Jab),
                Staff("MV_Staff_Swing", "StaffSwing", 16, 6, 48, StaffSwing),
                Staff("MV_Staff_Sweep", "StaffSweep", 14, 5, 43, StaffSweep),
            };

            // Клинч и партер (этап 10Г): пока — подходящие клипы из имеющихся; парные — срез 2 этапа 10Г.
            var context = UnityEditor.AssetDatabase.LoadAssetAtPath<ContextGraph>("Assets/_Project/Data/Context/CG_Hero.asset");
            if (context != null)
                FillContextClips(context, name => OptionalClip(clips, name), Model);
            var staffContext = UnityEditor.AssetDatabase.LoadAssetAtPath<ContextGraph>("Assets/_Project/Data/Context/CG_Staff.asset");
            if (staffContext != null)
                FillContextClips(staffContext, name => OptionalClip(clips, name), Model);

            // Плавная анимация: пик отклонения в клипах реакций на удар (по модели героя — клипы общие).
            foreach (var set in new[] { hero, staff })
            {
                set.reactions = new[] { set.hitHigh, set.hitBody, set.hitLow, set.hitLegs, set.hitHeavy, set.blockHit }
                    .Where(c => c != null).Distinct()
                    .Select(c => new FighterAnimationSet.ReactionMark { clip = c, peak = ClipMotionAnalysis.ReactionPeak(heroModel, c) })
                    .Where(m => m.peak > 0f).ToArray();
            }

            // Плавная анимация: участок с самим движением в клипах уклона и подъёма.
            foreach (var set in new[] { hero, staff })
            {
                set.spans = new[] { set.dodgeBack, set.dodgeForward, set.getUp }
                    .Where(c => c != null && !own.ContainsValue(c)).Distinct() // свои клипы уже под кадры — не обрезаем
                    .Select(c => ClipMotionAnalysis.TryMeasureSpan(heroModel, c, out var a, out var b)
                        ? new FighterAnimationSet.ClipSpan { clip = c, start = a, end = b }
                        : default)
                    .Where(s => s.clip != null).ToArray();
            }

            EditorUtility.SetDirty(hero);
            EditorUtility.SetDirty(staff);
            AssetDatabase.SaveAssets();

            var notFound = missing.Distinct().ToList();
            if (notFound.Count > 0)
                Debug.LogWarning($"Анимации Mixamo: не найдены клипы {string.Join(", ", notFound)} — для них останутся запасные.");
            Debug.Log($"Анимации Mixamo подключены: AS_Hero, AS_Staff ({clips.Count} клипов в папке).");
        }

        private static FighterAnimationSet.MoveAnimation Upper(FighterAnimationSet.MoveAnimation entry)
        {
            entry.upperBodyOnly = true;
            return entry;
        }

        /// <summary>Пустые клипы графа контекстов — из имеющихся (по названию навыка); заданные не трогаем.</summary>
        private static void FillContextClips(ContextGraph graph, System.Func<string, AnimationClip> clip, System.Func<string, AnimationClip> model)
        {
            // Свои клипы манекена (Blender, этап 10Г срез 2) — важнее временных; ставятся поверх.
            var ownHolds = new Dictionary<ContextNode, (string controller, string defender)>
            {
                [ContextNode.ClinchControl] = ("ClinchHold", "ClinchHeld"),
                [ContextNode.BackControl] = ("BackHold", "BackHeld"),
                [ContextNode.GroundSide] = ("GroundSideTop", null),
                [ContextNode.GroundMount] = ("GroundMountTop", null),
            };
            for (var i = 0; i < graph.nodes.Length; i++)
            {
                if (!ownHolds.TryGetValue(graph.nodes[i].node, out var own))
                    continue;
                if (own.controller != null && model(own.controller) is { } c)
                    graph.nodes[i].controllerHold = c;
                if (own.defender != null && model(own.defender) is { } d)
                    graph.nodes[i].defenderHold = d;
            }

            var ownSkills = new Dictionary<string, (string owner, string target)>
            {
                ["Серия коленями"] = ("ClinchKnee", "ClinchKneed"), ["Серия ударов"] = ("GroundPunch", null),
                ["Болевой на руку"] = ("GroundArmlock", null), ["Удушающий"] = ("GroundChoke", null),
                ["Тычок торцом"] = ("StaffThrust", null), ["Подсечка посохом"] = ("StaffSweep", null), ["Перехват посохом"] = ("StaffParry", null),
            };
            foreach (var skill in graph.skills)
            {
                if (skill == null || !ownSkills.TryGetValue(skill.displayName, out var own))
                    continue;
                if (own.owner != null && model(own.owner) is { } o)
                    skill.ownerClip = o;
                if (own.target != null && model(own.target) is { } t)
                    skill.targetClip = t;
            }

            graph.enterClip ??= clip("Guard");
            var holds = new Dictionary<ContextNode, (string controller, string defender)>
            {
                [ContextNode.ClinchControl] = ("Guard", "Guard"),   // защитник стоит, закрывшись (не оседает)
                [ContextNode.BackControl] = ("Guard", "Guard"),
                [ContextNode.GroundSide] = ("Male Crouch Pose", "Lying"),
                [ContextNode.GroundMount] = ("Male Crouch Pose", "Lying"),
                [ContextNode.CounterOffer] = ("Guard", "Guard Hit"), // отвечающий наготове, парированный — отшатнулся
            };
            for (var i = 0; i < graph.nodes.Length; i++)
            {
                if (!holds.TryGetValue(graph.nodes[i].node, out var h))
                    continue;
                graph.nodes[i].controllerHold ??= clip(h.controller);
                graph.nodes[i].defenderHold ??= clip(h.defender);
            }

            var bySkill = new Dictionary<string, (string owner, string target)>
            {
                ["Серия коленями"] = ("Knee", "Stomach Hit"), ["Колено сзади"] = ("Knee", "Stomach Hit"),
                ["Удар локтем"] = ("Elbow", "Head Hit"), ["Заход за спину"] = ("Medium Step Forward", null),
                ["Вырваться"] = ("Guard Hit", "Guard Hit"), ["Перехват контроля"] = ("Medium Step Forward", null),
                ["Закрыться"] = ("Guard", null), ["Отпустить с толчком"] = ("Punching", "Guard Hit"),
                ["Развернуться"] = ("Step Backward", null), ["Серия ударов"] = ("Punching", "Writhing In Pain"),
                ["Болевой на руку"] = (null, "Writhing In Pain"), ["Удушающий"] = (null, "Writhing In Pain"),
                ["Смена позиции"] = (null, null), ["Встать"] = ("Kip", null), ["Перевернуть"] = ("Get Up", null),
                // Контратаки (этап 10Д).
                ["Серия вин-чун"] = ("Lead Jab", "Head Hit"), ["Жёсткий ответ на кик"] = ("Standing Melee Kick", "Stagger Back"),
                ["Подсечка"] = ("Leg Sweep", "Swept"), ["Перехват инициативы"] = ("Parry", "Stagger Back"),
                ["Тычок торцом"] = (null, "Stomach Hit"), ["Подсечка посохом"] = (null, "Swept"), ["Перехват посохом"] = (null, "Stagger Back"),
            };
            foreach (var skill in graph.skills)
            {
                if (skill == null || !bySkill.TryGetValue(skill.displayName, out var c))
                    continue;
                if (skill.ownerClip == null && c.owner != null)
                    skill.ownerClip = clip(c.owner);
                if (skill.targetClip == null && c.target != null)
                    skill.targetClip = clip(c.target);
            }

            EditorUtility.SetDirty(graph);
        }

        /// <summary>Клип, который может быть ещё не скачан — без предупреждения.</summary>
        private static AnimationClip OptionalClip(Dictionary<string, AnimationClip> clips, string name) =>
            clips.TryGetValue(name, out var clip) ? clip : null;

        private static Dictionary<string, AnimationClip> LoadClips()
        {
            var result = new Dictionary<string, AnimationClip>();
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { MixamoImport.Folder.TrimEnd('/') }))
            {
                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(guid)))
                {
                    if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                        result[clip.name] = clip;
                }
            }

            return result;
        }

        private static FighterAnimationSet LoadOrCreateSet(string name)
        {
            var path = $"{SetsFolder}/{name}.asset";
            var set = AssetDatabase.LoadAssetAtPath<FighterAnimationSet>(path);
            if (set != null)
                return set;

            set = ScriptableObject.CreateInstance<FighterAnimationSet>();
            AssetDatabase.CreateAsset(set, path);
            return set;
        }
    }
}
