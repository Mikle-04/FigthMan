using PutMastera.Combat;
using PutMastera.Data;
using PutMastera.Fighters;
using PutMastera.Fighters.States;

namespace PutMastera.AI
{
    /// <summary>
    /// То, что видно глазами в одном кадре: где боец, что он делает, на каком кадре приёма, как защищается.
    /// ИИ видит соперника только через снимки — ввод игрока ему недоступен.
    /// </summary>
    public readonly struct FighterSnapshot
    {
        public readonly int Frame;
        public readonly float X;
        public readonly int Facing;
        public readonly bool IsGrounded;
        public readonly FighterStateId State;
        /// <summary>Текущий приём, если боец атакует.</summary>
        public readonly MoveData Move;
        public readonly int MoveFrame;
        public readonly float Stamina;
        public readonly bool IsDefeated;
        public readonly float HurtboxHalfWidth;
        public readonly GuardType Guard;

        public FighterSnapshot(int frame, float x, int facing, bool isGrounded, FighterStateId state, MoveData move,
            int moveFrame, float stamina, bool isDefeated, float hurtboxHalfWidth, GuardType guard = GuardType.None)
        {
            Frame = frame;
            X = x;
            Facing = facing;
            IsGrounded = isGrounded;
            State = state;
            Move = move;
            MoveFrame = moveFrame;
            Stamina = stamina;
            IsDefeated = isDefeated;
            HurtboxHalfWidth = hurtboxHalfWidth;
            Guard = guard;
        }

        public static FighterSnapshot Capture(Fighter fighter, int frame)
        {
            var state = fighter.StateMachine.Current;
            var attack = state as AttackState;
            return new FighterSnapshot(
                frame,
                fighter.Motor.Position.x,
                fighter.Motor.Facing,
                fighter.Motor.IsGrounded,
                state.Id,
                attack?.Move,
                attack != null ? state.FramesInState : -1,
                fighter.Resources.Stamina,
                fighter.IsDefeated,
                fighter.Stats.hurtboxHalfWidth,
                state.Guard);
        }

        /// <summary>Может ли боец сейчас начать действие (стоит на земле в свободной стойке или в блоке).</summary>
        public bool CanAct =>
            !IsDefeated && IsGrounded &&
            (State == FighterStateId.Idle || State == FighterStateId.Walk || State == FighterStateId.Crouch ||
             State == FighterStateId.Block);

        /// <summary>Приём ещё опасен: замах или активные кадры.</summary>
        public bool IsAttackThreat => Move != null && MoveFrame < Move.startupFrames + Move.activeFrames;

        /// <summary>Приём в восстановлении — окно, чтобы наказать.</summary>
        public bool IsInRecovery => Move != null && Move.IsRecovery(MoveFrame);

        /// <summary>
        /// Открыт для наказания: восстановление после удара, потеря равновесия, пробитый блок,
        /// промах парирования (окно уже закрыто).
        /// </summary>
        public bool IsVulnerable =>
            IsInRecovery ||
            State == FighterStateId.Parried ||
            State == FighterStateId.GuardBroken ||
            (State == FighterStateId.Parry && Guard == GuardType.None);

        public bool IsBlocking => DefenseResolver.IsBlock(Guard);

        /// <summary>Можно схватить: на земле и в свободной стойке или блоке (не в оглушении, не лёжа, не в броске).</summary>
        public bool IsThrowable =>
            !IsDefeated && IsGrounded &&
            (State == FighterStateId.Idle || State == FighterStateId.Walk || State == FighterStateId.Crouch ||
             State == FighterStateId.Block || State == FighterStateId.Attack || State == FighterStateId.Grab);
    }
}
