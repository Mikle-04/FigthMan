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

        public T Get<T>() where T : FighterState
        {
            foreach (var state in states.Values)
            {
                if (state is T typed)
                    return typed;
            }

            return null;
        }

        public void ChangeState(FighterStateId id)
        {
            if (!states.TryGetValue(id, out var next))
                throw new InvalidOperationException($"Состояние {id} не зарегистрировано.");

            var previous = Current;
            previous?.Exit();
            Current = next;
            // -1: первый Tick нового состояния увидит кадр 0.
            Current.FramesInState = -1;
            Current.Enter();

            if (previous != null)
                StateChanged?.Invoke(previous.Id, id);
        }

        /// <summary>
        /// Номер кадра увеличивается ДО Tick, поэтому и в Tick, и в проверках после него
        /// (попадания, неуязвимость) FramesInState — номер текущего кадра.
        /// </summary>
        public void Tick()
        {
            Current.FramesInState++;
            Current.Tick();
        }
    }
}
