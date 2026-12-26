using PutMastera.Data;
using UnityEditor;
using UnityEngine;

namespace PutMastera.EditorTools
{
    /// <summary>
    /// Реалистичные броски героя (боевая система): названия, траектории и разворот под свои клипы из build_mannequin.py.
    ///  — бросок вперёд — задняя подножка (о-сото-гари): соперник остаётся спереди, заваливается на спину; его не поднимают
    ///    (высоту и падение ведёт клип), только чуть подтягивают к себе на шаге и отпускают дальше;
    ///  — бросок назад — через бедро (о-гоши): бросающий разворачивается спиной (attackerTurns), соперник переваливает
    ///    через поясницу (подъём 0,35 м вместо 0,6) и ложится за ним.
    /// Значения заданы здесь и применяются при каждой сборке арены (правки в инспекторе перезапишутся).
    /// </summary>
    public static class ThrowTuning
    {
        private const string Folder = "Assets/_Project/Data/Throws";

        [MenuItem("Путь мастера/Реалистичные броски", priority = 31)]
        public static void ApplyMenu() => Debug.Log(Apply());

        public static string Apply()
        {
            var changed = 0;
            changed += Tune("TH_Hero_HipThrow", "Задняя подножка", t =>
            {
                t.attackerTurns = false;
                t.attackerForward = Curve((0f, 0f), (0.35f, 0.25f), (1f, 0.3f));
                t.defenderForward = Curve((0f, 0.7f), (0.35f, 0.62f), (0.7f, 0.8f), (1f, 1.05f));
                t.defenderHeight = Curve((0f, 0f), (1f, 0f));
            });
            changed += Tune("TH_Hero_BackThrow", "Бросок через бедро", t =>
            {
                t.attackerTurns = true;
                t.attackerTurnSpan = new Vector2(0.12f, 0.34f);
                // До подседа соперник стоит на полу вплотную, затем переваливает через поясницу и ложится за бросающим.
                t.defenderForward = Curve((0f, 0.7f), (0.4f, 0.4f), (0.6f, 0.1f), (0.75f, -0.45f), (1f, -1.05f));
                t.defenderHeight = Curve((0f, 0f), (0.42f, 0f), (0.62f, 0.32f), (0.78f, 0.12f), (1f, 0f));
            });
            // Бросок на прогиб пока играет клипы броска через бедро (своей пары нет) — разворот нужен и ему.
            changed += Tune("TH_Hero_Suplex", "Бросок на прогиб", t => t.attackerTurns = true);
            if (changed > 0)
                AssetDatabase.SaveAssets();
            return $"Реалистичные броски: настроено {changed}.";
        }

        private static int Tune(string asset, string displayName, System.Action<ThrowData> setup)
        {
            var data = AssetDatabase.LoadAssetAtPath<ThrowData>($"{Folder}/{asset}.asset");
            if (data == null)
            {
                foreach (var guid in AssetDatabase.FindAssets($"{asset} t:ThrowData"))
                    data = AssetDatabase.LoadAssetAtPath<ThrowData>(AssetDatabase.GUIDToAssetPath(guid));
            }

            if (data == null)
                return 0;
            data.displayName = displayName;
            setup(data);
            EditorUtility.SetDirty(data);
            return 1;
        }

        private static AnimationCurve Curve(params (float time, float value)[] keys)
        {
            var curve = new AnimationCurve();
            foreach (var (time, value) in keys)
                curve.AddKey(new Keyframe(time, value));
            for (var i = 0; i < curve.length; i++)
                curve.SmoothTangents(i, 0f);
            return curve;
        }
    }
}
