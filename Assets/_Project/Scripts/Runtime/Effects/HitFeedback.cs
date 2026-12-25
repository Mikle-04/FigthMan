using PutMastera.Cameras;
using PutMastera.Combat;
using PutMastera.Core;
using UnityEngine;

namespace PutMastera.Effects
{
    /// <summary>
    /// Отклик на попадания, общий для всех бойцов: тряска камеры по весу удара.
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

            var shake = hit.Defeated ? finishingShake
                : hit.Move.weight >= AttackWeight.Heavy ? heavyShake
                : hit.Move.weight == AttackWeight.Medium ? mediumShake
                : Vector2.zero;

            if (shake.x > 0f)
                fightCamera.Shake(shake.x, shake.y);
        }
    }
}
