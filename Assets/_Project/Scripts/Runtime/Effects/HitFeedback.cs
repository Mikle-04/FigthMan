using PutMastera.Cameras;
using PutMastera.Combat;
using PutMastera.Core;
using UnityEngine;

namespace PutMastera.Effects
{
    /// <summary>
    /// Отклик на контакт ударов, общий для всех бойцов: тряска камеры по весу удара и исходу.
    /// Сюда же позже добавятся частицы, звук и вибрация геймпада (этапы 10–11).
    /// </summary>
    public sealed class HitFeedback : MonoBehaviour
    {
        [SerializeField] private FightSimulation simulation;
        [SerializeField] private FightCamera fightCamera;

        [Header("Тряска камеры: амплитуда (м) / длительность (с)")]
        [SerializeField] private Vector2 mediumShake = new Vector2(0.05f, 0.15f);
        [SerializeField] private Vector2 heavyShake = new Vector2(0.12f, 0.25f);
        [SerializeField] private Vector2 finishingShake = new Vector2(0.2f, 0.4f);
        [SerializeField] private Vector2 parryShake = new Vector2(0.08f, 0.2f);
        [SerializeField] private Vector2 guardBreakShake = new Vector2(0.15f, 0.3f);

        private void OnEnable()
        {
            if (simulation != null)
                simulation.HitLanded += OnHit;
        }

        private void OnDisable()
        {
            if (simulation != null)
                simulation.HitLanded -= OnHit;
        }

        private void OnHit(HitInfo hit)
        {
            if (fightCamera == null)
                return;

            var shake = ShakeFor(hit);
            if (shake.x > 0f)
                fightCamera.Shake(shake.x, shake.y);
        }

        private Vector2 ShakeFor(HitInfo hit)
        {
            switch (hit.Outcome)
            {
                case DefenseOutcome.Parried:
                    return parryShake;
                case DefenseOutcome.GuardBreak:
                    return guardBreakShake;
                case DefenseOutcome.Blocked:
                    return Vector2.zero;
            }

            if (hit.Defeated)
                return finishingShake;
            if (hit.Move.weight >= AttackWeight.Heavy)
                return heavyShake;
            return hit.Move.weight == AttackWeight.Medium ? mediumShake : Vector2.zero;
        }
    }
}
