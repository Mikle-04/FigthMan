using PutMastera.Data;

namespace PutMastera.AI
{
    public enum AiAction
    {
        Idle,
        WalkForward,
        WalkBack,
        Attack,
        DodgeBack,
        Dash,
        /// <summary>Держать блок стоя (от высоких и средних).</summary>
        Block,
        /// <summary>Держать блок в приседе (от средних и низких).</summary>
        BlockLow,
        Parry,
        ParryLow,
    }

    /// <summary>Решение ИИ: что сделать и почему (причина — для отладочной панели).</summary>
    public readonly struct AiDecision
    {
        public readonly AiAction Action;
        public readonly MoveData Move;
        public readonly string Reason;

        public AiDecision(AiAction action, string reason, MoveData move = null)
        {
            Action = action;
            Reason = reason;
            Move = move;
        }

        public override string ToString() =>
            Move != null ? $"{Action} ({Move.displayName}) — {Reason}" : $"{Action} — {Reason}";
    }
}
