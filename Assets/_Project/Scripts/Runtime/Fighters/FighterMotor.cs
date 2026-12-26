using PutMastera.Data;
using UnityEngine;

namespace PutMastera.Fighters
{
    /// <summary>
    /// Движение бойца в плоскости боя: X — вдоль арены, Y — высота (прыжки), Z всегда 0.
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
        private float gravity = 20f;

        /// <summary>+1 — смотрит вправо, -1 — влево.</summary>
        public int Facing { get; private set; } = 1;

        private float visualYawOffset, previousVisualYawOffset;

        /// <summary>
        /// Доворот модели вокруг вертикали поверх направления взгляда, градусы (разворот спиной в броске через бедро).
        /// Только визуал: симуляция его не видит. Задаётся каждый кадр симуляции; 0 — обычное поведение.
        /// </summary>
        public float VisualYawOffset
        {
            get => visualYawOffset;
            set
            {
                previousVisualYawOffset = visualYawOffset;
                visualYawOffset = value;
            }
        }

        /// <summary>Снять доворот: если модель уже развернулась больше чем наполовину — боец теперь смотрит в ту сторону.</summary>
        public void ReleaseVisualYaw()
        {
            if (Mathf.Abs(visualYawOffset) > 90f)
            {
                Facing = -Facing;
                if (visualRoot != null)
                    visualRoot.rotation = FacingRotation(); // тот же поворот, без рывка
            }

            visualYawOffset = previousVisualYawOffset = 0f;
        }

        /// <summary>Скорость по X в м/с. Задаётся состояниями каждый кадр симуляции.</summary>
        public float VelocityX { get; set; }

        /// <summary>Скорость по Y в м/с. Положительная — вверх. Гравитация применяется мотором.</summary>
        public float VelocityY { get; set; }

        public Vector3 Position => simPosition;

        public bool IsGrounded => simPosition.y <= 0f;

        /// <summary>true в кадре симуляции, в котором боец коснулся земли.</summary>
        public bool JustLanded { get; private set; }

        /// <summary>Где боец нарисован сейчас (с интерполяцией). Для камеры и эффектов.</summary>
        public Vector3 VisualPosition => visualRoot != null ? visualRoot.position : transform.position;

        public void Configure(FighterStats stats)
        {
            visualTurnSpeed = stats.visualTurnSpeed;
            gravity = JumpPhysics.Gravity(stats.jumpHeight, stats.jumpAirFrames);
        }

        private void Awake()
        {
            simPosition = transform.position;
            simPosition.y = Mathf.Max(0f, simPosition.y);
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

        /// <summary>
        /// Позицию задаёт внешний источник (бросок): скорость и гравитация не применяются,
        /// SimulateStep ничего не двигает — двигает только SetPosition.
        /// </summary>
        public bool Kinematic { get; set; }

        /// <summary>Поставить бойца в точку (бросок). Раз за кадр симуляции; визуал интерполируется от прошлой точки.</summary>
        public void SetPosition(float x, float y)
        {
            previousSimPosition = simPosition;
            simPosition = new Vector3(ClampToArena(x), Mathf.Max(0f, y), 0f);
            VelocityX = 0f;
            VelocityY = 0f;
            transform.position = simPosition;
        }

        /// <summary>Шаг симуляции. Вызывается только из Fighter.SimulationTick.</summary>
        public void SimulateStep(float deltaTime)
        {
            JustLanded = false;
            if (Kinematic)
                return;

            previousSimPosition = simPosition;
            simPosition.x = ClampToArena(simPosition.x + VelocityX * deltaTime);

            if (!IsGrounded || VelocityY > 0f)
            {
                // Точная формула для постоянной гравитации: дуга совпадает с jumpHeight / jumpAirFrames.
                simPosition.y += VelocityY * deltaTime - 0.5f * gravity * deltaTime * deltaTime;
                VelocityY -= gravity * deltaTime;
                if (simPosition.y <= 0f)
                {
                    simPosition.y = 0f;
                    VelocityY = 0f;
                    JustLanded = true;
                }
            }

            simPosition.z = 0f;
            transform.position = simPosition;
        }

        /// <summary>
        /// Кадр симуляции без движения (hitstop): визуал перестаёт интерполироваться и замирает на месте.
        /// </summary>
        public void HoldStill()
        {
            previousSimPosition = simPosition;
            previousVisualYawOffset = visualYawOffset;
        }

        /// <summary>
        /// Сдвигает бойца по X (расталкивание тел, ограничение дистанции).
        /// Возвращает реально выполненный сдвиг: у края арены он может быть меньше запрошенного.
        /// </summary>
        public float ApplyPush(float deltaX)
        {
            var before = simPosition.x;
            simPosition.x = ClampToArena(before + deltaX);
            transform.position = simPosition;
            return simPosition.x - before;
        }

        private float ClampToArena(float x) => Mathf.Clamp(x, -arenaHalfWidth, arenaHalfWidth);

        private void Update()
        {
            if (visualRoot == null)
                return;

            var alpha = Time.fixedDeltaTime > 0f
                ? Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime)
                : 1f;
            visualRoot.position = Vector3.Lerp(previousSimPosition, simPosition, alpha);
            if (visualYawOffset != 0f || previousVisualYawOffset != 0f)
            {
                // Доворот ведёт состояние по кадрам боя — интерполируем так же, как позицию.
                var yaw = Mathf.Lerp(previousVisualYawOffset, visualYawOffset, alpha);
                visualRoot.rotation = FacingRotation() * Quaternion.Euler(0f, yaw, 0f);
                return;
            }

            visualRoot.rotation = Quaternion.RotateTowards(visualRoot.rotation, FacingRotation(), visualTurnSpeed * Time.deltaTime);
        }

        private Quaternion FacingRotation() => Quaternion.Euler(0f, Facing > 0 ? 90f : -90f, 0f);
    }
}
