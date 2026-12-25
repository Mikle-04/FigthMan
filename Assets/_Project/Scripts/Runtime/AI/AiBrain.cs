using System;
using System.Collections.Generic;
using PutMastera.Combat;
using PutMastera.Data;

namespace PutMastera.AI
{
    /// <summary>
    /// Принятие решений ИИ. Обычный C#-класс: на вход — что ИИ видит (себя сейчас, соперника с задержкой),
    /// на выход — действие. Порядок приоритетов:
    /// защита → наказание → ошибка → бросок → блок заранее → атака (со сменой уровня против блока) → дистанция.
    /// </summary>
    public sealed class AiBrain
    {
        /// <summary>Запас к дальности чужой атаки, при котором ИИ считает её угрозой, м.</summary>
        private const float ThreatMargin = 0.25f;

        /// <summary>На сколько дальше захвата ИИ ещё готов подойти к блокирующему, чтобы бросить, м.</summary>
        private const float ThrowApproachMargin = 0.9f;

        private readonly AiProfile profile;
        private readonly Random random;
        private readonly List<MoveData> candidates = new List<MoveData>();
        private readonly List<MoveData> mixups = new List<MoveData>();
        private int parryWindowStart = 2;
        private int parryWindowEnd = 9;

        public AiBrain(AiProfile profile, int seed)
        {
            this.profile = profile;
            random = seed != 0 ? new Random(seed) : new Random();
        }

        /// <summary>Случайное число 0..1 (общий генератор — для разброса интервалов).</summary>
        public float Roll() => (float)random.NextDouble();

        public int RollInt(int maxInclusive) => random.Next(maxInclusive + 1);

        /// <param name="parryWindowStart">С какого кадра своё парирование ловит удар (FighterStats).</param>
        /// <param name="parryWindowEnd">До какого кадра (не включая).</param>
        /// <param name="throwRange">Досягаемость своего захвата, м (0 — бросков нет).</param>
        public AiDecision Decide(in FighterSnapshot self, in FighterSnapshot opponent, MoveData[] moves, float dodgeStaminaCost,
            int parryWindowStart = 2, int parryWindowEnd = 9, float throwRange = 0f)
        {
            this.parryWindowStart = parryWindowStart;
            this.parryWindowEnd = parryWindowEnd;

            if (self.IsDefeated || opponent.IsDefeated)
                return new AiDecision(AiAction.Idle, "бой окончен");
            if (!self.CanAct)
                return new AiDecision(AiAction.Idle, "занят");

            var distance = Math.Abs(opponent.X - self.X);
            var mistake = Roll() < profile.mistakeChance;
            CollectMovesInRange(moves, distance, opponent.HurtboxHalfWidth, self.Stamina);

            // 1. Защита: видна атака, которая может достать.
            if (opponent.IsAttackThreat && distance <= MoveReach.Max(opponent.Move, self.HurtboxHalfWidth) + ThreatMargin
                && !mistake && Roll() < profile.defenseChance)
                return Defend(self, opponent, dodgeStaminaCost);

            // 2. Наказание: соперник открылся.
            if (opponent.IsVulnerable && candidates.Count > 0 && Roll() < profile.punishChance)
                return new AiDecision(AiAction.Attack, "наказывает", Pick(candidates));

            // 3. Ошибка: неуместное действие.
            if (mistake)
                return Mistake(moves);

            // 4. Бросок: соперник рядом и его можно схватить. Против блока — в первую очередь (бросок бьёт блок).
            if (throwRange > 0f && opponent.IsThrowable)
            {
                if (distance <= throwRange)
                {
                    var chance = opponent.IsBlocking ? profile.throwChance : profile.randomThrowChance;
                    if (Roll() < chance)
                        return new AiDecision(AiAction.Throw, opponent.IsBlocking ? "бросает сквозь блок" : "бросает");
                }
                else if (opponent.IsBlocking && distance <= throwRange + ThrowApproachMargin && Roll() < profile.throwChance)
                {
                    // Соперник отсиживается в блоке чуть дальше захвата — подойти и бросить.
                    return new AiDecision(AiAction.WalkForward, "сближается для броска");
                }
            }

            // 5. Блок заранее: соперник рядом и свободен — может ударить в любой момент.
            if (opponent.CanAct && !opponent.IsBlocking && distance <= profile.threatRangeGuess && Roll() < profile.guardChance)
                return new AiDecision(AiAction.Block, "держит блок");

            // 6. Атака тем, что достаёт; против блока — в другой уровень.
            if (candidates.Count > 0 && Roll() < profile.aggression)
                return ChooseAttack(opponent);

            // 7. Дистанция.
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

        private AiDecision Defend(in FighterSnapshot self, in FighterSnapshot opponent, float dodgeStaminaCost)
        {
            var move = opponent.Move;
            var low = move.height == AttackHeight.Low;
            var roll = Roll();

            if (roll < profile.parryShare)
            {
                // Парировать надо в момент удара, а не в момент замаха: окно короткое.
                // Видимый кадр замаха + своя задержка реакции = сколько кадров удару осталось до опасной фазы.
                var framesUntilActive = move.startupFrames - (opponent.MoveFrame + profile.reactionFrames);
                var target = (parryWindowStart + parryWindowEnd - 1) / 2;
                if (framesUntilActive >= parryWindowStart)
                {
                    var delay = Math.Max(0, framesUntilActive - target);
                    return new AiDecision(low ? AiAction.ParryLow : AiAction.Parry,
                        delay > 0 ? $"ловит момент для парирования ({delay} кадр.)" : "парирует", delayFrames: delay);
                }
                // Не успевает поймать удар парированием — защищается блоком.
                return new AiDecision(low ? AiAction.BlockLow : AiAction.Block, "поздно парировать — блок");
            }

            if (roll < profile.parryShare + profile.blockShare)
                return new AiDecision(low ? AiAction.BlockLow : AiAction.Block, low ? "блокирует низ" : "блокирует");

            return self.Stamina >= dodgeStaminaCost
                ? new AiDecision(AiAction.DodgeBack, "уходит от атаки")
                : new AiDecision(AiAction.WalkBack, "отходит от атаки (мало выносливости)");
        }

        private AiDecision ChooseAttack(in FighterSnapshot opponent)
        {
            if (opponent.IsBlocking && Roll() < profile.mixupChance)
            {
                // Стоит в блоке — ловим низом; сидит в блоке — бьём не низом.
                var wantLow = !DefenseResolver.Covers(opponent.Guard, AttackHeight.Low);
                mixups.Clear();
                foreach (var move in candidates)
                {
                    if ((move.height == AttackHeight.Low) == wantLow)
                        mixups.Add(move);
                }

                if (mixups.Count > 0)
                    return new AiDecision(AiAction.Attack, wantLow ? "ловит блок низом" : "ловит низкий блок", Pick(mixups));
            }

            return new AiDecision(AiAction.Attack, "атакует", Pick(candidates));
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
