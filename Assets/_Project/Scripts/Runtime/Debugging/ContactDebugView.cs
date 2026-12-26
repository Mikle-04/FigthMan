using System.Collections.Generic;
using PutMastera.Animation;
using PutMastera.Combat;
using PutMastera.Core;
using PutMastera.Fighters;
using PutMastera.Fighters.States;
using UnityEngine;

namespace PutMastera.Debugging
{
    /// <summary>
    /// Отладка контакта (этап 10В, видна вместе с панелью F1): зоны тела (ноги / корпус / голова), хитбокс
    /// активного удара, последние контакты — приём, зона, точка, кадр приёма, исход, дистанция, номер исполнения
    /// и зазор визуального контакта: насколько кончик бьющей конечности из анимации не дошёл до зоны тела, куда засчитан удар.
    /// Только показывает — на исход боя не влияет. Ошибка меряется после анимации кадра (LateUpdate).
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class ContactDebugView : MonoBehaviour
    {
        [SerializeField] private FightSimulation simulation;
        [SerializeField] private FighterDebugOverlay overlay;
        [Tooltip("Писать каждый контакт в Console (для замеров).")]
        [SerializeField] private bool logContacts;
        [SerializeField] private int keep = 5;

        private sealed class Record
        {
            public HitInfo Hit;
            public float Distance;
            public float LimbError = -1f;
            public bool Measured;
            public CombatBox Zone;
        }

        private readonly List<Record> records = new List<Record>();
        private Texture2D pixel;
        private GUIStyle style;

        /// <summary>Последний зазор визуального контакта, м (0 — дошёл; -1 — ещё не было или конечность не задана).</summary>
        public float LastLimbError { get; private set; } = -1f;

        private void OnEnable()
        {
            if (simulation != null)
                simulation.HitLanded += OnHit;
        }

        private void OnDisable()
        {
            if (simulation != null)
                simulation.HitLanded -= OnHit;
        }

        private void OnHit(HitInfo hit)
        {
            records.Insert(0, new Record
            {
                Hit = hit,
                Distance = Mathf.Abs(hit.Attacker.Motor.Position.x - hit.Defender.Motor.Position.x),
                Zone = hit.Defender.HurtZones[hit.Zone],
            });
            if (records.Count > keep)
                records.RemoveAt(records.Count - 1);
        }

        private void LateUpdate()
        {
            foreach (var r in records)
            {
                if (r.Measured)
                    continue;
                r.Measured = true;
                if (StrikePoint.TryGetTip(r.Hit.Attacker, r.Hit.Move.strikingLimb, out var tip))
                {
                    r.LimbError = StrikePoint.Gap(tip, r.Zone);
                    LastLimbError = r.LimbError;
                }

                if (logContacts)
                    Debug.Log($"Контакт: {Describe(r)}");
            }
        }

        private static string Describe(Record r)
        {
            var h = r.Hit;
            var m = h.Move;
            var limb = r.LimbError < 0f ? "" : r.LimbError < 0.005f ? $", {m.strikingLimb} дошёл до зоны" : $", {m.strikingLimb} не дошёл {r.LimbError:0.00} м";
            return $"{m.displayName} → {ZoneName(h.Zone)} ({h.ContactPoint.x:0.00}; {h.ContactPoint.y:0.00}), " +
                   $"кадр приёма {h.MoveFrame} (активные {m.startupFrames}–{m.startupFrames + m.activeFrames - 1}), {h.Outcome}, " +
                   $"дистанция {r.Distance:0.00} м, кадр боя {h.SimulationFrame}, удар №{h.AttackInstance}{limb}";
        }

        private static string ZoneName(HitZone zone) => zone == HitZone.Head ? "голова" : zone == HitZone.Body ? "корпус" : "ноги";

        private void OnGUI()
        {
            if (simulation == null || overlay == null || !overlay.Visible)
                return;
            var cam = Camera.main;
            if (cam == null)
                return;

            if (pixel == null)
            {
                pixel = new Texture2D(1, 1);
                pixel.SetPixel(0, 0, Color.white);
                pixel.Apply();
            }

            foreach (var fighter in simulation.Fighters)
            {
                if (fighter == null || fighter.StateMachine == null)
                    continue;
                var zones = fighter.HurtZones;
                DrawBox(cam, zones.Legs, new Color(0.3f, 0.9f, 0.4f, 0.8f));
                DrawBox(cam, zones.Body, new Color(1f, 0.85f, 0.2f, 0.8f));
                DrawBox(cam, zones.Head, new Color(1f, 0.35f, 0.3f, 0.8f));
                if (fighter.StateMachine.Current is AttackState attack && attack.Move != null && attack.IsActive)
                    DrawBox(cam, attack.Hitbox, Color.white, 3f);
            }

            if (records.Count > 0)
            {
                var last = records[0];
                DrawCross(cam, last.Hit.ContactPoint, new Color(0.5f, 0.9f, 1f));
                style ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 13, richText = true, wordWrap = true };
                var lines = new System.Text.StringBuilder("<b>Контакты (новые сверху)</b>");
                foreach (var r in records)
                    lines.Append('\n').Append(Describe(r));
                GUI.Box(new Rect(Screen.width - 640, 10, 630, 28 + 34 * records.Count), lines.ToString(), style);
            }
        }

        private void DrawBox(Camera cam, CombatBox box, Color color, float thickness = 2f)
        {
            var a = cam.WorldToScreenPoint(new Vector3(box.Center.x - box.HalfSize.x, box.Center.y - box.HalfSize.y, 0f));
            var b = cam.WorldToScreenPoint(new Vector3(box.Center.x + box.HalfSize.x, box.Center.y + box.HalfSize.y, 0f));
            if (a.z < 0f || b.z < 0f)
                return;
            var rect = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Screen.height - Mathf.Max(a.y, b.y), Mathf.Max(a.x, b.x), Screen.height - Mathf.Min(a.y, b.y));
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.xMin, rect.yMin, rect.width, thickness), pixel);
            GUI.DrawTexture(new Rect(rect.xMin, rect.yMax - thickness, rect.width, thickness), pixel);
            GUI.DrawTexture(new Rect(rect.xMin, rect.yMin, thickness, rect.height), pixel);
            GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.yMin, thickness, rect.height), pixel);
            GUI.color = old;
        }

        private void DrawCross(Camera cam, Vector2 point, Color color)
        {
            var p = cam.WorldToScreenPoint(new Vector3(point.x, point.y, 0f));
            if (p.z < 0f)
                return;
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(p.x - 9, Screen.height - p.y - 1.5f, 18, 3), pixel);
            GUI.DrawTexture(new Rect(p.x - 1.5f, Screen.height - p.y - 9, 3, 18), pixel);
            GUI.color = old;
        }
    }
}
