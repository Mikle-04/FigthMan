using PutMastera.Combat;

namespace PutMastera.Fighters.States
{
    /// <summary>
    /// Базовый класс состояния. Состояние само решает, куда переходить, через Machine.ChangeState.
    /// Новое состояние = новый класс + регистрация в Fighter.Awake.
    /// </summary>
    public abstract class FighterState
    {
        protected readonly Fighter Fighter;

        protected FighterState(Fighter fighter)
        {
            Fighter = fighter;
        }

        public abstract FighterStateId Id { get; }

        /// <summary>Разрешён ли автоповорот к сопернику. Во время удара или броска — нет.</summary>
        public virtual bool AllowsAutoFacing => true;

        /// <summary>Неуязвимость (кадры уклонения). Будет учитываться попаданиями с этапа 4.</summary>
        public virtual bool IsInvulnerable => false;

        /// <summary>Номер текущего кадра в этом состоянии: 0 в первом Tick. До первого Tick — -1.</summary>
        public int FramesInState { get; internal set; }

        /// <summary>Низкая стойка (присед): тело ниже, высокие удары проходят сверху.</summary>
        public virtual bool IsLowProfile => false;

        /// <summary>Чем боец защищается в этом кадре (блок, парирование).</summary>
        public virtual GuardType Guard => GuardType.None;

        /// <summary>
        /// Можно ли схватить бойца. Нельзя в оглушении, блок-стане, лёжа, при подъёме и во время чужого броска —
        /// иначе броски и удары складывались бы в бесконечные цепочки.
        /// </summary>
        public virtual bool IsThrowable => true;

        protected FighterStateMachine Machine => Fighter.StateMachine;

        public virtual void Enter() { }

        /// <summary>Один кадр симуляции.</summary>
        public abstract void Tick();

        public virtual void Exit() { }
    }
}
