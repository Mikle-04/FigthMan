using System.Text;
using PutMastera.Data;
using UnityEditor;
using UnityEngine;

namespace PutMastera.EditorTools
{
    /// <summary>
    /// Реалистичный темп приёмов (плавность, вариант B). Критерий: ни одна фаза клипа не играется заметно быстрее
    /// живой записи — замах не быстрее ×1,5, возврат не быстрее ×1,8 (длительности фаз меряет ClipMotionAnalysis).
    /// Раньше удары ногами, локоть, колено и апперкот шли в 2,5–3,6 раза быстрее мокапа.
    ///
    /// Баланс сохранён:
    ///  — преимущество после попадания и блока прежнее: оглушение и блок-стан выросли на столько же, на сколько
    ///    удлинились активные кадры и возврат;
    ///  — в серии и в контратаке приём пропускает добавленный замах (chainSkipFrames = прибавка): предыдущий удар уже
    ///    зарядил корпус, поэтому связки попадают в те же кадры, что и раньше;
    ///  — окна отмены сдвинуты вместе с первым активным кадром.
    /// С места приёмы стали медленнее и читаемее (удар ногой 270–300 мс до контакта), как у живого бойца.
    /// Таблица применяется один раз: приём с прежними кадрами переводится на новые, уже переведённый не трогается.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // статическое — неизменяемая таблица
    public static class MoveRetiming
    {
        private const string MovesFolder = "Assets/_Project/Data/Moves";

        private readonly struct Row
        {
            public readonly string Move;
            public readonly int OldStartup, OldActive, OldRecovery, Startup, Active, Recovery;

            public Row(string move, int oldStartup, int oldActive, int oldRecovery, int startup, int active, int recovery)
            {
                Move = move;
                OldStartup = oldStartup;
                OldActive = oldActive;
                OldRecovery = oldRecovery;
                Startup = startup;
                Active = active;
                Recovery = recovery;
            }
        }

        // Приём: было замах/активные/возврат → стало. Потолок прибавки замаха — 8 кадров (три клипа-«тихохода»
        // помечены: им нужны дубли быстрее или свои клипы).
        private static readonly Row[] Table =
        {
            new Row("MV_Hero_Jab", 5, 3, 10, 5, 3, 14),
            new Row("MV_Hero_CrouchPunch", 6, 3, 12, 6, 3, 14),
            new Row("MV_Hero_Hook", 8, 3, 16, 9, 3, 16),
            new Row("MV_Hero_RightHook", 9, 3, 17, 9, 3, 20),
            new Row("MV_Hero_Uppercut", 7, 3, 20, 13, 3, 20),
            new Row("MV_Hero_Elbow", 6, 3, 16, 13, 4, 16),
            new Row("MV_Hero_LeftElbow", 6, 3, 16, 13, 4, 17),
            new Row("MV_Hero_Knee", 7, 3, 18, 12, 3, 18),
            new Row("MV_Hero_FrontKick", 9, 4, 16, 16, 5, 16),
            new Row("MV_Hero_LeadKick", 10, 4, 17, 18, 5, 22),      // клип медленный: остаётся ×1,9
            new Row("MV_Hero_LowKick", 8, 4, 18, 16, 4, 18),        // клип медленный: остаётся ×1,8
            new Row("MV_Hero_LowKickLeft", 8, 4, 18, 16, 4, 22),    // клип медленный: остаётся ×1,9
            new Row("MV_Hero_HighKick", 11, 4, 18, 18, 5, 18),
            new Row("MV_Hero_RightRoundhouse", 15, 4, 23, 16, 4, 24),
            new Row("MV_Hero_Sweep", 12, 4, 24, 17, 4, 24),
            // Посох: свои клипы сделаны под прежние кадры (200–270 мс до контакта — быстрее, чем живой человек работает
            // двухметровым шестом); замах длиннее на четверть–треть, клип просто играется чуть медленнее.
            new Row("MV_Staff_Thrust", 12, 4, 20, 15, 4, 20),
            new Row("MV_Staff_Swing", 16, 6, 26, 21, 6, 26),
            new Row("MV_Staff_Sweep", 14, 5, 24, 19, 5, 24),
        };

        /// <summary>
        /// Передвижения в человеческом темпе (меняется только прежнее значение):
        ///  — шаг: 2,2 / 1,6 м/с → 1,6 / 1,25 м/с (клип шага идёт 1,0 м/с — раньше ноги частили в 2,2 раза быстрее записи);
        ///  — рывок: 1,6 м за 12 + 6 кадров (8 м/с) → 1,3 м за 18 + 8 кадров (4,3 м/с — выпад, а не скольжение);
        ///  — у бойца с посохом шаг 1,8 / 1,4 → 1,5 / 1,2 м/с;
        ///  — уклон: 16 + 8 → 18 + 10 кадров (окно неуязвимости прежнее);
        ///  — подъём: герой (кип) 28 → 40 кадров, боец с посохом 42 → 72 кадра; неуязвимость при подъёме растёт так же.
        /// </summary>
        private static int ApplyStats(StringBuilder report)
        {
            var changed = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:FighterStats", new[] { "Assets/_Project/Data" }))
            {
                var stats = AssetDatabase.LoadAssetAtPath<FighterStats>(AssetDatabase.GUIDToAssetPath(guid));
                var before = JsonUtility.ToJson(stats);
                if (Mathf.Approximately(stats.walkForwardSpeed, 2.2f))
                    stats.walkForwardSpeed = 1.6f;
                if (Mathf.Approximately(stats.walkBackwardSpeed, 1.6f))
                    stats.walkBackwardSpeed = 1.25f;
                if (Mathf.Approximately(stats.walkForwardSpeed, 1.8f))
                    stats.walkForwardSpeed = 1.5f;
                if (Mathf.Approximately(stats.walkBackwardSpeed, 1.4f))
                    stats.walkBackwardSpeed = 1.2f;
                if (stats.dodgeFrames == 16 && stats.dodgeRecoveryFrames == 8)
                {
                    stats.dodgeFrames = 18;
                    stats.dodgeRecoveryFrames = 10;
                }
                if (Mathf.Approximately(stats.dashDistance, 1.6f) && stats.dashFrames == 12 && stats.dashRecoveryFrames == 6)
                {
                    stats.dashDistance = 1.3f;
                    stats.dashFrames = 18;
                    stats.dashRecoveryFrames = 8;
                }

                var newGetUp = stats.getUpFrames == 28 ? 40 : stats.getUpFrames == 42 ? 72 : stats.getUpFrames;
                if (newGetUp != stats.getUpFrames)
                {
                    stats.getUpInvulnerableFrames += newGetUp - stats.getUpFrames;
                    stats.getUpFrames = newGetUp;
                }

                if (JsonUtility.ToJson(stats) == before)
                    continue;
                EditorUtility.SetDirty(stats);
                changed++;
                report.AppendLine($"  {stats.name}: шаг {stats.walkForwardSpeed}/{stats.walkBackwardSpeed} м/с, рывок {stats.dashDistance} м за " +
                                  $"{stats.dashFrames}+{stats.dashRecoveryFrames}, подъём {stats.getUpFrames} (неуязвим {stats.getUpInvulnerableFrames})");
            }

            return changed;
        }

        [MenuItem("Путь мастера/Реалистичный темп приёмов (вариант B)", priority = 30)]
        public static void ApplyMenu() => Debug.Log(Apply());

        /// <summary>Перевести приёмы на реалистичный темп. Возвращает отчёт; повторный вызов ничего не меняет.</summary>
        public static string Apply()
        {
            var report = new StringBuilder("Реалистичный темп приёмов:\n");
            var changed = 0;
            foreach (var row in Table)
            {
                var move = AssetDatabase.LoadAssetAtPath<MoveData>($"{MovesFolder}/{row.Move}.asset");
                if (move == null)
                    continue;
                if (move.startupFrames == row.Startup && move.activeFrames == row.Active && move.recoveryFrames == row.Recovery)
                    continue; // уже переведён
                if (move.startupFrames != row.OldStartup || move.activeFrames != row.OldActive || move.recoveryFrames != row.OldRecovery)
                {
                    report.AppendLine($"  {row.Move}: кадры {move.startupFrames}/{move.activeFrames}/{move.recoveryFrames} изменены вручную — не трогаю.");
                    continue;
                }

                int dS = row.Startup - row.OldStartup, dA = row.Active - row.OldActive, dR = row.Recovery - row.OldRecovery;
                move.startupFrames = row.Startup;
                move.activeFrames = row.Active;
                move.recoveryFrames = row.Recovery;
                move.chainSkipFrames = dS;
                move.hitstunFrames += dA + dR;
                move.blockstunFrames += dA + dR;
                if (move.cancelWindowStart >= 0)
                {
                    move.cancelWindowStart += dS;
                    move.cancelWindowEnd += dS + dA;
                }

                EditorUtility.SetDirty(move);
                changed++;
                report.AppendLine($"  {row.Move}: {row.OldStartup}/{row.OldActive}/{row.OldRecovery} → {row.Startup}/{row.Active}/{row.Recovery}, " +
                                  $"в серии замах {row.Startup - dS}, оглушение {move.hitstunFrames}, блок-стан {move.blockstunFrames}");
            }

            changed += ApplyStats(report);
            if (changed > 0)
                AssetDatabase.SaveAssets();
            report.Append(changed > 0 ? $"Изменено ассетов: {changed}." : "Всё уже на реалистичном темпе.");
            return report.ToString();
        }
    }
}
