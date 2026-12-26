using System;
using PutMastera.Combat;
using PutMastera.Controls;
using UnityEngine;

namespace PutMastera.Data
{
    /// <summary>Контекст, в котором действует привязка кнопок (клинч, партер и контратака — этапы 10Г–10Д).</summary>
    public enum InputContextKind
    {
        Normal = 0,
        Clinch = 1,
        Ground = 2,
        Counter = 3,
    }

    /// <summary>Модификатор привязки: явное поле данных, а не «первый подходящий приём».</summary>
    public enum BindingModifier
    {
        None = 0,
        RB = 1,
        LB = 2,
    }

    /// <summary>
    /// Раскладка геймпада (этап 10Б): что делает A/B/X/Y в каждом контексте, с модификатором, в стойке и с направлением.
    /// Владелец меняет приёмы без кода — правкой ассета. Пустой слот — «не назначено» (без скрытых дублей).
    /// </summary>
    [CreateAssetMenu(fileName = "Bindings", menuName = "Путь мастера/Move Binding Profile")]
    public sealed class MoveBindingProfile : ScriptableObject
    {
        [Serializable]
        public struct Binding
        {
            public InputContextKind context;
            [Tooltip("Кнопка: SlotA / SlotB / SlotX / SlotY.")]
            public FighterButtons slot;
            public BindingModifier modifier;
            public MoveStance stance;
            [Tooltip("Neutral — подходит при любом направлении, если нет точной привязки.")]
            public MoveDirection direction;
            public MoveData move;
            [Tooltip("Привязка предложена и ждёт подтверждения владельца (показывается в документации и отладке).")]
            public bool proposal;
        }

        [Tooltip("Сколько кадров между нажатиями RB и LB ещё считается одновременным аккордом (клинч).")]
        [Range(1, 10)] public int chordWindowFrames = 4;

        public Binding[] bindings;

        /// <summary>Модификатор нажатия: ровно один из RB/LB. Оба вместе — это аккорд, не модификатор.</summary>
        public static BindingModifier ModifierOf(FighterButtons held)
        {
            var rb = (held & FighterButtons.ModRB) != 0;
            var lb = (held & FighterButtons.ModLB) != 0;
            return rb && !lb ? BindingModifier.RB : lb && !rb ? BindingModifier.LB : BindingModifier.None;
        }

        /// <summary>Приём для нажатия: точное направление, иначе нейтральная привязка. null — слот не назначен.</summary>
        public MoveData Find(InputContextKind context, FighterButtons slot, BindingModifier modifier, MoveStance stance, MoveDirection direction)
        {
            if (bindings == null)
                return null;

            MoveData neutral = null;
            foreach (var b in bindings)
            {
                if (b.move == null || b.context != context || b.slot != slot || b.modifier != modifier || b.stance != stance)
                    continue;
                if (b.direction == direction)
                    return b.move;
                if (b.direction == MoveDirection.Neutral && neutral == null)
                    neutral = b.move;
            }

            return neutral;
        }

        /// <summary>Обратный поиск (для ИИ): какой кнопкой и с чем выполнить приём. false — приём не привязан.</summary>
        public bool TryFindBinding(MoveData move, InputContextKind context, out Binding binding)
        {
            if (bindings != null && move != null)
            {
                foreach (var b in bindings)
                {
                    if (b.move == move && b.context == context)
                    {
                        binding = b;
                        return true;
                    }
                }
            }

            binding = default;
            return false;
        }
    }
}
