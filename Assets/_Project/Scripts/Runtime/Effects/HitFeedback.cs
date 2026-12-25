using System.Collections;
using PutMastera.Cameras;
using PutMastera.Combat;
using PutMastera.Core;
using UnityEngine;

namespace PutMastera.Effects
{
    /// <summary>
    /// Отклик на контакт ударов, общий для всех бойцов: тряска камеры по весу и исходу,
    /// ограниченный наезд камеры и короткое замедление на парировании, контратаке и длинных сериях.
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

        [Header("Кинематографичность")]
        [Tooltip("Замедление времени на удачном парировании (1 — без замедления).")]
        [Range(0.1f, 1f)] [SerializeField] private float parrySlowMotion = 0.35f;
        [Tooltip("Сколько длится замедление, секунды реального времени.")]
        [SerializeField] private float parrySlowMotionSeconds = 0.25f;
        [Tooltip("С какого удара серии камера слегка наезжает.")]
        [SerializeField] private int focusFromComboHit = 3;

        private Coroutine slowMotion;

        private void OnEnable()
        {
            if (simulation == null)
                return;
            simulation.HitLanded += OnHit;
            simulation.ThrowLanded += OnThrow;
        }

        private void OnDisable()
        {
            if (simulation != null)
            {
                simulation.HitLanded -= OnHit;
                simulation.ThrowLanded -= OnThrow;
            }
            RestoreTime();
        }

        private void OnThrow(ThrowInfo info)
        {
            if (fightCamera == null)
                return;
            var shake = info.Defeated ? finishingShake : heavyShake;
            fightCamera.Shake(shake.x, shake.y);
            fightCamera.Focus(info.Counter ? 1f : 0.6f, 0.6f);
        }

        private void OnHit(HitInfo hit)
        {
            if (fightCamera != null)
            {
                var shake = ShakeFor(hit);
                if (shake.x > 0f)
                    fightCamera.Shake(shake.x, shake.y);

                if (hit.Outcome == DefenseOutcome.Parried)
                    fightCamera.Focus(1f, 0.8f);
                else if (hit.ParryCounter)
                    fightCamera.Focus(1f, 0.6f);
                else if (hit.ComboNumber >= focusFromComboHit || hit.Defeated)
                    fightCamera.Focus(0.5f, 0.5f);
            }

            if (hit.Outcome == DefenseOutcome.Parried && parrySlowMotion < 1f)
            {
                if (slowMotion != null)
                    StopCoroutine(slowMotion);
                slowMotion = StartCoroutine(SlowMotion(parrySlowMotion, parrySlowMotionSeconds));
            }
        }

        /// <summary>
        /// Замедление меняет темп всей игры (Time.timeScale): симуляция идёт теми же кадрами,
        /// просто реже — правила боя и честность не меняются.
        /// </summary>
        private IEnumerator SlowMotion(float scale, float seconds)
        {
            Time.timeScale = scale;
            yield return new WaitForSecondsRealtime(seconds);
            RestoreTime();
        }

        private void RestoreTime()
        {
            Time.timeScale = 1f;
            slowMotion = null;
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

            if (hit.Defeated || hit.ComboBroken)
                return finishingShake;
            if (hit.Move.weight >= AttackWeight.Heavy || hit.ParryCounter)
                return heavyShake;
            return hit.Move.weight == AttackWeight.Medium || hit.CounterHit ? mediumShake : Vector2.zero;
        }
    }
}
