using UnityEngine;
using UnityEngine.InputSystem;

namespace PutMastera.Controls
{
    /// <summary>
    /// Ввод игрока через Input System.
    /// Нажатия копятся каждый кадр отрисовки (Update) и отдаются симуляции в Sample(),
    /// поэтому короткое нажатие между двумя кадрами симуляции не теряется.
    /// </summary>
    public sealed class PlayerInputSource : MonoBehaviour, IFighterInputSource
    {
        [SerializeField] private InputActionAsset actions;
        [SerializeField] private string actionMapName = "Fighter";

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

            var frame = new FighterInputFrame(move.ReadValue<float>(), held, pendingPresses);
            pendingPresses = FighterButtons.None;
            return frame;
        }
    }
}
