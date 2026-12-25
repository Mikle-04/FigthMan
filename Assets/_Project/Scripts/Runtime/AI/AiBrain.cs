using System;
using System.Collections.Generic;
using PutMastera.Combat;
using PutMastera.Data;

namespace PutMastera.AI
{
    /// <summary>
    /// Принятие решений ИИ. Обычный C#-класс: на вход — что ИИ видит (себя сейчас, соперника с задержкой),
    /// на выход — действие. Порядок приоритетов: защита → наказание → ошибка → атака → дистанция.
    /// </summary>
    public sealed class AiBrain
    {
        /// <summary>Запас к дальности чужой атаки, при котором ИИ считает её угрозой, м.</summary>
        private const float ThreatMargin = 0.25f;

        private readonly AiProfile profile;
        private readonly Random random;
        private readonly List<MoveData> candidates = new List<MoveData>();

        public AiBrain(AiProfile profile, int seed)
        {
            this.profile = profile;
            random = seed != 0 ? new Random(seed) : new Random();
        }

        /// <summary>Случайное число 0..1 (общий генератор — для разброса интервалов).</summary>
        public float Roll() => (float)random.NextDouble();

        public int RollInt(int maxInclusive) => random.Next(maxInclusive + 1);

        public AiDecision Decide(in FighterSnapshot self, in FighterSnapshot opponent, MoveData[] moves, float dodgeStaminaCost)
        {
            if (self.IsDefeated || opponent.IsDefeated)
                return new AiDecision(AiAction.Idle, "бой окончен");
            if (!self.CanAct)
                return new AiDecision(AiAction.Idle, "занят");

            var distance = Math.Abs(opponent.X - self.X);
            var mistake = Roll() < profile.mistakeChance;
            CollectMovesInRange(moves, distance, opponent.HurtboxHalfWidth, self.Stamina);

            // 1. Защита: видна атака, которая может достать.
            if (opponent.IsAttackThreat && distance <= MoveReach.Max(opponent.Move, self.HurtboxHalfWidth) + ThreatMargin)
            {
                if (!mistake && Roll() < profile.defenseChance)
                {
                    return self.Stamina >= dodgeStaminaCost
                        ? new AiDecision(AiAction.DodgeBack, "уходит от атаки")
                        : new AiDecision(AiAction.WalkBack, "отходит от атаки (мало выносливости)");
                }
            }

            // 2. Наказание: соперник открылся в восстановлении.
            if (opponent.IsInRecovery && candidates.Count > 0 && Roll() < profile.punishChance)
                return new AiDecision(AiAction.Attack, "наказывает за промах", Pick(candidates));

            // 3. Ошибка: неуместное действие.
            if (mistake)
                return Mistake(moves);

            // 4. Атака тем, что достаёт.
            if (candidates.Count > 0 && Roll() < profile.aggression)
                return new AiDecision(AiAction.Attack, "атакует", Pick(candidates));

            // 5. Дистанция.
            if (distance > profile.preferredRange + profile.rangeTolerance)
            {
                return distance > profile.dashFromDistance && Roll() < profile.dashChance
                    ? new AiDecision(AiAction.Dash, "сокращает дистанцию рывком")
                    : new AiDecision(AiAction.WalkForward, "подходит");
            }

            if (distance < profile.preferredRange - profile.rangeTolerance)
                return new AiDecision(AiAction.WalkBack, "держит дистанцию");

            return new AiDecision(AiAction.Idle, "выжидает");
        }

        private void CollectMovesInRange(MoveData[] moves, float distance, float targetHalfWidth, float stamina)
        {
            candidates.Clear();
            if (moves == null)
                return;

            foreach (var move in moves)
            {
                if (move == null || move.stance == MoveStance.Airborne)
                    continue;
                if (stamina - move.staminaCost < profile.staminaReserve)
                    continue;
                if (MoveReach.InRange(move, distance, targetHalfWidth))
                    candidates.Add(move);
            }
        }

        private AiDecision Mistake(MoveData[] moves)
        {
            switch (random.Next(3))
            {
                case 0 when moves != null && moves.Length > 0:
                    return new AiDecision(AiAction.Attack, "ошибка: бьёт наугад", moves[random.Next(moves.Length)]);
                case 1:
                    return new AiDecision(AiAction.WalkForward, "ошибка: лезет вперёд");
                default:
                    return new AiDecision(AiAction.Idle, "ошибка: зазевался");
            }
        }

        private MoveData Pick(List<MoveData> list) => list[random.Next(list.Count)];
    }
}
