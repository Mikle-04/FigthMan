using PutMastera.Fighters;
using UnityEngine;

namespace PutMastera.Core
{
    /// <summary>
    /// Единственный источник времени боя: 60 кадров симуляции в секунду.
    /// Тикает бойцов строго по порядку массива, затем разрешает столкновения тел.
    /// Здесь же позже появится hitstop (пропуск тиков).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class FightSimulation : MonoBehaviour
    {
        public const int FramesPerSecond = 60;

        [SerializeField] private Fighter[] fighters;
        [Tooltip("Максимальная дистанция между бойцами, м: оба должны помещаться в кадр.")]
        [SerializeField] private float maxSeparation = 10f;
        [Tooltip("Если один боец выше другого больше чем на это значение, тела не расталкиваются (перепрыгивание).")]
        [SerializeField] private float pushboxHeight = 1.5f;

        /// <summary>Номер текущего кадра симуляции с начала боя.</summary>
        public int Frame { get; private set; }

        public Fighter[] Fighters => fighters;

        private void Awake()
        {
            Time.fixedDeltaTime = 1f / FramesPerSecond;
        }

        private void FixedUpdate()
        {
            Frame++;
            var deltaTime = Time.fixedDeltaTime;
            foreach (var fighter in fighters)
            {
                if (fighter != null)
                    fighter.SimulationTick(Frame, deltaTime);
            }

            if (fighters.Length >= 2 && fighters[0] != null && fighters[1] != null)
                ResolveBodies(fighters[0], fighters[1]);
        }

        private void ResolveBodies(Fighter a, Fighter b)
        {
            var posA = a.Motor.Position;
            var posB = b.Motor.Position;

            if (Mathf.Abs(posA.y - posB.y) < pushboxHeight)
            {
                var (pushA, pushB) = Pushbox.Resolve(posA.x, posB.x, a.PushboxHalfWidth, b.PushboxHalfWidth, a.Motor.Facing);
                ApplyPair(a, b, pushA, pushB);
            }

            var (pullA, pullB) = Pushbox.LimitSeparation(a.Motor.Position.x, b.Motor.Position.x, maxSeparation);
            ApplyPair(a, b, pullA, pullB);
        }

        /// <summary>Сдвигает обоих; то, что один не смог пройти из-за края арены, достаётся второму.</summary>
        private static void ApplyPair(Fighter a, Fighter b, float deltaA, float deltaB)
        {
            if (deltaA == 0f && deltaB == 0f)
                return;

            var missedA = deltaA - a.Motor.ApplyPush(deltaA);
            var missedB = deltaB - b.Motor.ApplyPush(deltaB);
            if (missedA != 0f)
                b.Motor.ApplyPush(-missedA);
            if (missedB != 0f)
                a.Motor.ApplyPush(-missedB);
        }
    }
}
