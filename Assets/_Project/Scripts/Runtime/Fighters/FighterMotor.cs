using PutMastera.Data;
using UnityEngine;

namespace PutMastera.Fighters
{
    /// <summary>
    /// Движение бойца вдоль линии боя (ось X, Z всегда 0).
    /// Корневой Transform — позиция симуляции (60 Гц).
    /// Дочерний visualRoot каждый кадр отрисовки интерполируется между двумя последними кадрами симуляции
    /// и плавно поворачивается к сопернику, поэтому на любом мониторе нет рывков и мгновенных разворотов.
    /// </summary>
    public sealed class FighterMotor : MonoBehaviour
    {
        [SerializeField] private Transform visualRoot;
        [Tooltip("Половина ширины арены: боец не уходит дальше ±этого значения по X.")]
        [SerializeField] private float arenaHalfWidth = 9f;

        private Vector3 simPosition;
        private Vector3 previousSimPosition;
        private float visualTurnSpeed = 900f;

        /// <summary>+1 — смотрит вправо, -1 — влево.</summary>
        public int Facing { get; private set; } = 1;

        /// <summary>Скорость по X в м/с. Задаётся состояниями каждый кадр симуляции.</summary>
        public float VelocityX { get; set; }

        public Vector3 Position => simPosition;

        public void Configure(FighterStats stats)
        {
            visualTurnSpeed = stats.visualTurnSpeed;
        }

        private void Awake()
        {
            simPosition = transform.position;
            simPosition.z = 0f;
            previousSimPosition = simPosition;
            transform.position = simPosition;
        }

        /// <summary>Мгновенно ставит визуал в позицию и поворот симуляции. Только при старте или респауне.</summary>
        public void SnapVisual()
        {
            if (visualRoot == null)
                return;
            visualRoot.position = simPosition;
            visualRoot.rotation = FacingRotation();
        }

        public void SetFacing(int direction)
        {
            if (direction != 0)
                Facing = direction > 0 ? 1 : -1;
        }

        /// <summary>Шаг симуляции. Вызывается только из Fighter.SimulationTick.</summary>
        public void SimulateStep(float deltaTime)
        {
            previousSimPosition = simPosition;
            simPosition.x = Mathf.Clamp(simPosition.x + VelocityX * deltaTime, -arenaHalfWidth, arenaHalfWidth);
            simPosition.z = 0f;
            transform.position = simPosition;
        }

        private void Update()
        {
            if (visualRoot == null)
                return;

            var alpha = Time.fixedDeltaTime > 0f
                ? Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime)
                : 1f;
            visualRoot.position = Vector3.Lerp(previousSimPosition, simPosition, alpha);
            visualRoot.rotation = Quaternion.RotateTowards(visualRoot.rotation, FacingRotation(), visualTurnSpeed * Time.deltaTime);
        }

        private Quaternion FacingRotation() => Quaternion.Euler(0f, Facing > 0 ? 90f : -90f, 0f);
    }
}
