using PutMastera.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PutMastera.Debugging
{
    /// <summary>Отладочная панель: состояние, ресурсы и ввод каждого бойца. F1 — показать/скрыть.</summary>
    public sealed class FighterDebugOverlay : MonoBehaviour
    {
        [SerializeField] private FightSimulation simulation;
        [SerializeField] private bool visible = true;

        private GUIStyle style;

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f1Key.wasPressedThisFrame)
                visible = !visible;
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

            var y = 10f;
            GUI.Box(new Rect(10, y, 360, 26), $"Кадр симуляции: {simulation.Frame}   FPS: {1f / Time.smoothDeltaTime:0}", style);
            y += 32f;

            foreach (var fighter in simulation.Fighters)
            {
                if (fighter == null || fighter.StateMachine == null)
                    continue;

                var state = fighter.StateMachine.Current;
                var res = fighter.Resources;
                var text =
                    $"<b>{fighter.Stats.displayName}</b>\n" +
                    $"Состояние: {state.Id} ({state.FramesInState} кадр.)\n" +
                    $"Здоровье: {res.Health:0}/{res.MaxHealth:0}   Выносливость: {res.Stamina:0}/{res.MaxStamina:0}\n" +
                    $"Смотрит: {(fighter.Motor.Facing > 0 ? "вправо" : "влево")}   X: {fighter.Motor.Position.x:0.00}\n" +
                    $"Ввод: {fighter.CurrentInput}";
                GUI.Box(new Rect(10, y, 520, 104), text, style);
                y += 110f;
            }
        }
    }
}
