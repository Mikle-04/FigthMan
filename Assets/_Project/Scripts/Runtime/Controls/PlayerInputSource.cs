using UnityEngine;
using UnityEngine.InputSystem;

namespace PutMastera.Controls
{
    /// <summary>
    /// Ввод игрока через Input System.
    /// Нажатия копятся каждый кадр отрисовки (Update) и отдаются симуляции в Sample(),
    /// поэтому короткое нажатие между двумя кадрами симуляции не теряется.
    /// Клавиатура — прежняя схема (J/K + направление), геймпад Xbox — A/B/X/Y и модификаторы RB/LB (этап 10Б).
    /// Горизонталь стика — с гистерезисом: направление включается дальше, чем выключается, —
    /// дрожь стика у порога не даёт ложных «нажатий» направления (и ложных двойных тапов).
    /// </summary>
    public sealed class PlayerInputSource : MonoBehaviour, IFighterInputSource
    {
        [SerializeField] private InputActionAsset actions;
        [SerializeField] private string actionMapName = "Fighter";
        [Tooltip("Стик дальше этого — направление включилось.")]
        [SerializeField, Range(0.1f, 0.95f)] private float stickPressThreshold = 0.5f;
        [Tooltip("Стик ближе этого — направление отпущено (меньше порога включения).")]
        [SerializeField, Range(0.05f, 0.9f)] private float stickReleaseThreshold = 0.3f;

        private int stickDirection;

        private InputActionMap map;
        private InputAction move;
        private ButtonBinding[] buttons;
        private FighterButtons pendingPresses;

        private readonly struct ButtonBinding
        {
            public readonly FighterButtons Button;
            public readonly InputAction Action;

            public ButtonBinding(FighterButtons button, InputAction action)
            {
                Button = button;
                Action = action;
            }
        }

        private void Awake()
        {
            if (actions == null)
            {
                Debug.LogError($"{name}: не назначен InputActionAsset в PlayerInputSource.", this);
                enabled = false;
                return;
            }

            map = actions.FindActionMap(actionMapName, throwIfNotFound: true);
            move = map.FindAction("Move", throwIfNotFound: true);
            buttons = new[]
            {
                new ButtonBinding(FighterButtons.Up, map.FindAction("Up", true)),
                new ButtonBinding(FighterButtons.Down, map.FindAction("Down", true)),
                new ButtonBinding(FighterButtons.Punch, map.FindAction("Punch", true)),
                new ButtonBinding(FighterButtons.Kick, map.FindAction("Kick", true)),
                new ButtonBinding(FighterButtons.Parry, map.FindAction("Parry", true)),
                new ButtonBinding(FighterButtons.Block, map.FindAction("Block", true)),
                new ButtonBinding(FighterButtons.Dodge, map.FindAction("Dodge", true)),
                new ButtonBinding(FighterButtons.SlotA, map.FindAction("SlotA", true)),
                new ButtonBinding(FighterButtons.SlotB, map.FindAction("SlotB", true)),
                new ButtonBinding(FighterButtons.SlotX, map.FindAction("SlotX", true)),
                new ButtonBinding(FighterButtons.SlotY, map.FindAction("SlotY", true)),
                new ButtonBinding(FighterButtons.ModRB, map.FindAction("ModRB", true)),
                new ButtonBinding(FighterButtons.ModLB, map.FindAction("ModLB", true)),
            };
        }

        private void OnEnable() => map?.Enable();

        private void OnDisable() => map?.Disable();

        private void Update()
        {
            foreach (var binding in buttons)
            {
                if (binding.Action.WasPressedThisFrame())
                    pendingPresses |= binding.Button;
            }
        }

        public FighterInputFrame Sample()
        {
            if (map == null)
                return FighterInputFrame.Neutral;

            var held = FighterButtons.None;
            foreach (var binding in buttons)
            {
                if (binding.Action.IsPressed())
                    held |= binding.Button;
            }

            var frame = new FighterInputFrame(StickDirection(move.ReadValue<float>()), held, pendingPresses);
            pendingPresses = FighterButtons.None;
            return frame;
        }

        /// <summary>Горизонталь с гистерезисом: -1 / 0 / +1.</summary>
        private float StickDirection(float x)
        {
            var magnitude = Mathf.Abs(x);
            if (magnitude >= stickPressThreshold)
                stickDirection = x > 0f ? 1 : -1;
            else if (magnitude <= stickReleaseThreshold || (stickDirection != 0 && Mathf.Sign(x) != stickDirection))
                stickDirection = 0;
            return stickDirection;
        }
    }
}
