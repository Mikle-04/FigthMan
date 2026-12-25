using PutMastera.Cameras;
using PutMastera.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PutMastera.Debugging
{
    /// <summary>
    /// Отладочная панель: состояние, ресурсы и ввод каждого бойца.
    /// F1 — показать/скрыть, F2 — проверочная тряска камеры.
    /// </summary>
    public sealed class FighterDebugOverlay : MonoBehaviour
    {
        [SerializeField] private FightSimulation simulation;
        [SerializeField] private FightCamera fightCamera;
        [SerializeField] private bool visible = true;

        private GUIStyle style;

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            if (keyboard.f1Key.wasPressedThisFrame)
                visible = !visible;
            if (keyboard.f2Key.wasPressedThisFrame && fightCamera != null)
                fightCamera.Shake(0.15f, 0.35f);
        }

        private void OnGUI()
        {
            if (!visible || simulation == null)
                return;

            style ??= new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 14,
                richText = true,
                padding = new RectOffset(10, 10, 8, 8),
            };

            var fighters = simulation.Fighters;
            var header = $"Кадр симуляции: {simulation.Frame}   FPS: {1f / Time.smoothDeltaTime:0}";
            if (fighters.Length >= 2 && fighters[0] != null && fighters[1] != null && fighters[0].Motor != null && fighters[1].Motor != null)
                header += $"   Дистанция: {Mathf.Abs(fighters[0].Motor.Position.x - fighters[1].Motor.Position.x):0.00} м";

            const float lineBox = 34f;
            var y = 10f;
            GUI.Box(new Rect(10, y, 520, lineBox), header, style);
            y += lineBox + 6f;

            foreach (var fighter in fighters)
            {
                if (fighter == null || fighter.StateMachine == null)
                    continue;

                var state = fighter.StateMachine.Current;
                var res = fighter.Resources;
                var pos = fighter.Motor.Position;
                var invulnerable = fighter.IsInvulnerable ? "   <color=#7CFC00><b>НЕУЯЗВИМ</b></color>" : "";
                var text =
                    $"<b>{fighter.Stats.displayName}</b>\n" +
                    $"Состояние: {state.Id} ({state.FramesInState} кадр.){invulnerable}\n" +
                    $"Здоровье: {res.Health:0}/{res.MaxHealth:0}   Выносливость: {res.Stamina:0}/{res.MaxStamina:0}\n" +
                    $"Смотрит: {(fighter.Motor.Facing > 0 ? "вправо" : "влево")}   X: {pos.x:0.00}   Y: {pos.y:0.00}\n" +
                    $"Ввод: {fighter.CurrentInput}";
                GUI.Box(new Rect(10, y, 520, 112), text, style);
                y += 118f;
            }

            GUI.Box(new Rect(10, y, 520, lineBox), "F1 — панель   F2 — тряска камеры", style);
        }
    }
}
