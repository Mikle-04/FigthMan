using PutMastera.Controls;
using PutMastera.Data;
using PutMastera.Fighters;
using UnityEngine;

namespace PutMastera.UI
{
    /// <summary>
    /// Черновая контекстная панель (этап 10Г; финальная стилизация — этап 11): внизу четыре квадрата —
    /// физические A / B / X / Y (клавиатура J / K / L / Space). В каждом — название навыка, доступность и причина,
    /// метка «предл.» у неутверждённых. Над ними — узел, время удержания, ход своего / чужого приёма и окно защиты.
    /// Только читает PairSession (единственный источник правды); ничего не решает и не ставит бой на паузу.
    /// В обычном бою скрыта.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // статическое — неизменяемая таблица слотов
    public sealed class ContextPanelView : MonoBehaviour
    {
        [Tooltip("Чью панель показывать (игрок).")]
        [SerializeField] private Fighter fighter;

        private static readonly (FighterButtons slot, string pad, string key, Color color)[] Slots =
        {
            (FighterButtons.SlotA, "A", "J", new Color(0.35f, 0.75f, 0.35f)),
            (FighterButtons.SlotB, "B", "K", new Color(0.85f, 0.3f, 0.3f)),
            (FighterButtons.SlotX, "X", "L", new Color(0.3f, 0.55f, 0.95f)),
            (FighterButtons.SlotY, "Y", "Space", new Color(0.95f, 0.8f, 0.25f)),
        };

        private Texture2D pixel;
        private GUIStyle title, caption, small;

        private void OnGUI()
        {
            var session = fighter != null ? fighter.Session : null;
            if (session == null || session.Ended)
                return;

            if (pixel == null)
            {
                pixel = new Texture2D(1, 1);
                pixel.SetPixel(0, 0, Color.white);
                pixel.Apply();
            }

            title ??= new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter };
            caption ??= new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.UpperCenter, wordWrap = true, richText = true };
            small ??= new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.UpperCenter, wordWrap = true, richText = true };

            const float size = 132f;
            const float gap = 14f;
            var total = Slots.Length * size + (Slots.Length - 1) * gap;
            var x0 = (Screen.width - total) * 0.5f;
            var y0 = Screen.height - size - 24f;

            // Узел, роль, время узла, ход приёма.
            var role = session.RoleOf(fighter) == ContextRole.Controller ? "контроль" : "защита";
            var counter = session.Node == ContextNode.CounterOffer;
            var header = counter
                ? $"<b>{session.NodeInfo.displayName}</b> — {(session.RoleOf(fighter) == ContextRole.Controller ? "ваш ответ: выберите" : "ждите — перехват в окне")}   ·   перехватов {session.Reversals}/{session.Graph.maxReversals}"
                : $"<b>{session.NodeInfo.displayName}</b> — {role}   ·   действий {session.OffensiveCount}/{session.Graph.maxOffensiveActions}";
            Fill(new Rect(x0, y0 - 62f, total, 56f), new Color(0f, 0f, 0f, 0.55f));
            GUI.Label(new Rect(x0, y0 - 58f, total, 24f), header, caption);
            var timeLeft = session.NodeInfo.maxFrames > 0 ? session.FramesLeft / (float)session.NodeInfo.maxFrames : 0f;
            Fill(new Rect(x0 + 10f, y0 - 30f, (total - 20f) * timeLeft, 6f), new Color(0.9f, 0.9f, 0.9f, 0.8f));
            if (session.TryGetAction(fighter, out var action, out var actionFrame, out var isOwner))
            {
                var progress = Mathf.Clamp01(actionFrame / (float)action.durationFrames);
                var color = isOwner ? new Color(0.5f, 0.9f, 1f) : new Color(1f, 0.55f, 0.3f);
                Fill(new Rect(x0 + 10f, y0 - 20f, (total - 20f) * progress, 6f), color);
                var window = !isOwner && session.RoleOf(fighter) == ContextRole.Defender &&
                             actionFrame >= action.defenseWindowStart && actionFrame < action.defenseWindowFrames;
                var hint = counter ? "можно перехватить!" : "можно вырваться!";
                GUI.Label(new Rect(x0, y0 - 16f, total, 18f),
                    (isOwner ? "ваш приём: " : "соперник: ") + action.displayName + (window ? $"   <color=#7FDBFF>{hint}</color>" : ""), small);
            }

            for (var i = 0; i < Slots.Length; i++)
            {
                var (slot, pad, key, color) = Slots[i];
                var rect = new Rect(x0 + i * (size + gap), y0, size, size);
                var skill = session.Offer(fighter, slot, out var unavailable);
                var available = skill != null && unavailable == null;
                Fill(rect, available ? new Color(color.r * 0.35f, color.g * 0.35f, color.b * 0.35f, 0.85f) : new Color(0.12f, 0.12f, 0.12f, 0.75f));
                Fill(new Rect(rect.x, rect.y, rect.width, 4f), available ? color : new Color(0.4f, 0.4f, 0.4f));

                var old = GUI.color;
                GUI.color = available ? Color.white : new Color(1f, 1f, 1f, 0.45f);
                GUI.Label(new Rect(rect.x, rect.y + 6f, rect.width, 32f), pad, title);
                GUI.Label(new Rect(rect.x, rect.y + 38f, rect.width, 16f), key, small);
                var name = skill != null ? skill.displayName : "не назначено";
                if (skill != null && skill.proposal)
                    name += " <size=11>(предл.)</size>";
                GUI.Label(new Rect(rect.x + 6f, rect.y + 56f, rect.width - 12f, 44f), name, caption);
                GUI.color = old;
                if (!available && unavailable != null && skill != null)
                    GUI.Label(new Rect(rect.x + 4f, rect.y + 100f, rect.width - 8f, 30f), $"<color=#FFB0A0>{unavailable}</color>", small);
                else if (available)
                    GUI.Label(new Rect(rect.x + 4f, rect.y + 104f, rect.width - 8f, 24f), $"<color=#BBBBBB>{session.CostOf(skill):0} выносл.</color>", small);
            }
        }

        private void Fill(Rect rect, Color color)
        {
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, pixel);
            GUI.color = old;
        }
    }
}
