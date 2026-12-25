using System.Collections.Generic;
using PutMastera.Data;
using UnityEngine;

namespace PutMastera.Combat
{
    /// <summary>Особые условия попадания.</summary>
    public readonly struct HitContext
    {
        /// <summary>Защитник был в замахе своего удара — «контрудар».</summary>
        public readonly bool CounterHit;
        /// <summary>Удар — часть контратаки после удачного парирования.</summary>
        public readonly bool ParryCounter;

        public HitContext(bool counterHit, bool parryCounter)
        {
            CounterHit = counterHit;
            ParryCounter = parryCounter;
        }
    }

    /// <summary>Итог попадания с учётом серии и особых условий.</summary>
    public readonly struct ComboHit
    {
        /// <summary>Номер удара в серии: 1 — первый.</summary>
        public readonly int Number;
        public readonly float Damage;
        public readonly int HitstunFrames;
        public readonly float PushbackScale;
        /// <summary>Серия достигла предела и рвётся: оглушения нет, защитника отбрасывает.</summary>
        public readonly bool Broken;

        public ComboHit(int number, float damage, int hitstunFrames, float pushbackScale, bool broken)
        {
            Number = number;
            Damage = damage;
            HitstunFrames = hitstunFrames;
            PushbackScale = pushbackScale;
            Broken = broken;
        }
    }

    /// <summary>
    /// Серия ударов, которую сейчас получает боец. Продолжается, пока по нему попадают в оглушении;
    /// первый удар по свободному бойцу начинает новую серию.
    /// </summary>
    public sealed class ComboTracker
    {
        private readonly List<MoveData> moves = new List<MoveData>();

        public int HitCount => moves.Count;
        public float TotalDamage { get; private set; }

        public int RepeatsOf(MoveData move)
        {
            var repeats = 0;
            foreach (var m in moves)
            {
                if (m == move)
                    repeats++;
            }

            return repeats;
        }

        public void Register(MoveData move, float damage)
        {
            moves.Add(move);
            TotalDamage += damage;
        }

        public void Reset()
        {
            moves.Clear();
            TotalDamage = 0f;
        }
    }

    /// <summary>
    /// Защита от бесконечных комбо и бонусы контрударов. Все числа — здесь, чтобы баланс правился в одном месте.
    /// </summary>
    public static class ComboRules
    {
        /// <summary>С этого удара серия рвётся.</summary>
        public const int MaxHits = 8;
        public const float MinDamageScale = 0.4f;
        public const float RepeatPenalty = 0.8f;
        public const int HitstunDecayPerHit = 2;
        public const int MinHitstun = 6;

        public const float CounterHitDamage = 1.25f;
        public const int CounterHitBonusHitstun = 8;
        public const float ParryCounterDamage = 1.3f;
        public const int ParryCounterBonusHitstun = 12;
        public const float BreakPushbackScale = 3f;

        /// <summary>Урон удара номер hitIndex (0 — первый): первые два полные, дальше −15 % за удар, не ниже 40 %.</summary>
        public static float DamageScale(int hitIndex) =>
            hitIndex < 2 ? 1f : Mathf.Max(MinDamageScale, 1f - 0.15f * (hitIndex - 1));

        /// <summary>Повтор того же приёма в серии: ×0,8 за каждое прошлое использование.</summary>
        public static float RepeatScale(int repeats) => Mathf.Pow(RepeatPenalty, repeats);

        /// <summary>Оглушение: −2 кадра за каждый прошлый удар серии, не меньше 6; на пределе серии — 0.</summary>
        public static int HitstunFrames(int baseFrames, int hitIndex) =>
            hitIndex >= MaxHits - 1 ? 0 : Mathf.Max(MinHitstun, baseFrames - HitstunDecayPerHit * hitIndex);

        public static ComboHit Evaluate(MoveData move, ComboTracker combo, HitContext context)
        {
            var index = combo.HitCount;
            var broken = index >= MaxHits - 1;

            var damage = move.damage * DamageScale(index) * RepeatScale(combo.RepeatsOf(move));
            var hitstun = HitstunFrames(move.hitstunFrames, index);

            if (!broken)
            {
                if (context.CounterHit)
                {
                    damage *= CounterHitDamage;
                    hitstun += CounterHitBonusHitstun;
                }

                if (context.ParryCounter)
                {
                    damage *= ParryCounterDamage;
                    hitstun += ParryCounterBonusHitstun;
                }
            }

            return new ComboHit(index + 1, damage, hitstun, broken ? BreakPushbackScale : 1f, broken);
        }
    }
}
