using PutMastera.Fighters;
using UnityEngine;

namespace PutMastera.Core
{
    /// <summary>
    /// Единственный источник времени боя: 60 кадров симуляции в секунду.
    /// Тикает бойцов строго по порядку массива. Здесь же позже появятся hitstop
    /// (пропуск тиков) и разрешение столкновений между бойцами.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class FightSimulation : MonoBehaviour
    {
        public const int FramesPerSecond = 60;

        [SerializeField] private Fighter[] fighters;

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
        }
    }
}
