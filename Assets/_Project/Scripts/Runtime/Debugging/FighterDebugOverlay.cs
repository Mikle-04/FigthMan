using PutMastera.Cameras;
using PutMastera.Core;
using PutMastera.Fighters.States;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace PutMastera.Debugging
{
    /// <summary>
    /// Отладочная панель: состояние, ресурсы и ввод каждого бойца.
    /// F1 — показать/скрыть, F2 — проверочная тряска камеры, F5 — начать бой заново.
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
            if (keyboard.f5Key.wasPressedThisFrame)
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        private static string StateDetails(FighterState state)
        {
            switch (state)
            {
                case AttackState attack when attack.Move != null:
                    var move = attack.Move;
                    var frame = attack.FramesInState;
                    var phase = move.IsStartup(frame) ? "замах" : move.IsActive(frame) ? "<color=#FF5050>активно</color>" : "восстановление";
                    var hit = attack.HasHit ? ", попал" : "";
                    return $" — {move.displayName}: {phase} {frame + 1}/{move.TotalFrames}{hit}";
                case HitstunState hitstun:
                    return $" — осталось {hitstun.RemainingFrames} кадр.";
                default:
                    return "";
            }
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
            if (simulation.IsInHitstop)
                header += "   <b>HITSTOP</b>";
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
                    $"Состояние: {state.Id}{StateDetails(state)}{invulnerable}\n" +
                    $"Здоровье: {res.Health:0}/{res.MaxHealth:0}   Выносливость: {res.Stamina:0}/{res.MaxStamina:0}\n" +
                    $"Смотрит: {(fighter.Motor.Facing > 0 ? "вправо" : "влево")}   X: {pos.x:0.00}   Y: {pos.y:0.00}\n" +
                    $"Ввод: {fighter.CurrentInput}";
                GUI.Box(new Rect(10, y, 520, 112), text, style);
                y += 118f;
            }

            GUI.Box(new Rect(10, y, 520, lineBox), "F1 — панель   F2 — тряска камеры   F5 — заново", style);
        }
    }
}
