using System;
using System.Collections.Generic;

namespace PutMastera.Fighters.States
{
    public sealed class FighterStateMachine
    {
        private readonly Dictionary<FighterStateId, FighterState> states = new Dictionary<FighterStateId, FighterState>();

        public FighterState Current { get; private set; }

        /// <summary>(было, стало). Для анимаций, звука, отладки.</summary>
        public event Action<FighterStateId, FighterStateId> StateChanged;

        public void Register(FighterState state)
        {
            states[state.Id] = state;
        }

        public void ChangeState(FighterStateId id)
        {
            if (!states.TryGetValue(id, out var next))
                throw new InvalidOperationException($"Состояние {id} не зарегистрировано.");

            var previous = Current;
            previous?.Exit();
            Current = next;
            Current.FramesInState = 0;
            Current.Enter();

            if (previous != null)
                StateChanged?.Invoke(previous.Id, id);
        }

        public void Tick()
        {
            var state = Current;
            state.Tick();
            // Если Tick сменил состояние, новое начинает счёт с нуля.
            if (Current == state)
                state.FramesInState++;
        }
    }
}
