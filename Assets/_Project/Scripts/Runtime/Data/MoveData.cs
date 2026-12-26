using PutMastera.Combat;
using PutMastera.Controls;
using UnityEngine;

namespace PutMastera.Data
{
    /// <summary>
    /// Один приём. Все тайминги — в кадрах симуляции (60 в секунду).
    /// Кадры отсчитываются от начала приёма: [0, startup) — замах, затем active, затем recovery.
    /// </summary>
    [CreateAssetMenu(fileName = "Move", menuName = "Путь мастера/Move Data")]
    public sealed class MoveData : ScriptableObject
    {
        [Header("Описание")]
        public string displayName = "Приём";
        [Tooltip("Кнопка, которой выполняется приём.")]
        public FighterButtons button = FighterButtons.Punch;
        [Tooltip("Стоя или из приседа (S + кнопка).")]
        public MoveStance stance = MoveStance.Standing;
        [Tooltip("Направление вместе с кнопкой: вперёд + J — другая рука и т.п. (относительно соперника).")]
        public MoveDirection direction = MoveDirection.Neutral;
        [Tooltip("Справочно: какой блок его остановит (этап 6). Попадание определяется геометрией хитбокса.")]
        public AttackHeight height = AttackHeight.Mid;
        public AttackWeight weight = AttackWeight.Light;
        [Tooltip("Чем бьёт (левая/правая рука, локоть, колено, нога, оружие): по этой кости меряется визуальный контакт.")]
        public StrikingLimb strikingLimb;

        [Header("Кадры")]
        [Min(1)] public int startupFrames = 6;
        [Min(1)] public int activeFrames = 3;
        [Min(0)] public int recoveryFrames = 12;
        [Tooltip("Сколько кадров замаха пропускается, когда приём продолжает серию или идёт контратакой: " +
                 "предыдущий удар уже зарядил корпус, полный замах не нужен. С места приём идёт целиком.")]
        [Min(0)] public int chainSkipFrames;

        [Header("Хитбокс (зона удара), м")]
        [Tooltip("Центр зоны: X — вперёд от центра бойца, Y — высота от пола.")]
        public Vector2 hitboxOffset = new Vector2(0.75f, 1.4f);
        [Tooltip("Ширина и высота зоны.")]
        public Vector2 hitboxSize = new Vector2(0.4f, 0.25f);
        [Tooltip("Хитбокс выверен по анимации (этап 10В: замер бьющей кости в активных кадрах). Генератор арены его больше не трогает.")]
        public bool hitboxFromAnimation;

        [Header("Движение")]
        [Tooltip("Шаг вперёд за замах и активную фазу (перенос веса), м.")]
        [Min(0f)] public float forwardMovement = 0.05f;

        [Header("Попадание")]
        [Min(0f)] public float damage = 6f;
        [Min(0f)] public float staminaCost = 6f;
        [Min(0)] public int hitstunFrames = 16;
        [Min(0)] public int blockstunFrames = 10;
        [Tooltip("Заморозка обоих бойцов при попадании — ощущение веса удара.")]
        [Min(0)] public int hitstopFrames = 4;
        [Tooltip("На сколько отлетает противник при попадании, м.")]
        [Min(0f)] public float hitPushback = 0.3f;
        [Tooltip("Попадание сбивает с ног (подсечка): соперник падает и встаёт, вместо обычного оглушения.")]
        public bool knocksDown;

        [Header("Серии: отмена в следующий приём (кадры от начала приёма)")]
        [Tooltip("С какого кадра этот приём можно прервать следующим. -1 — нельзя (приём завершает серию).")]
        public int cancelWindowStart = -1;
        public int cancelWindowEnd = -1;
        [Tooltip("В какие приёмы можно перейти в окне отмены.")]
        public MoveData[] cancelInto;
        [Tooltip("Можно отменять и при промахе. Обычно — только если удар попал или ушёл в блок.")]
        public bool cancelOnWhiff;
        [Tooltip("Только продолжение серии: с места не выходит (в приёмы стиля не кладётся), а в окне отмены " +
                 "приёма, у которого он в cancelInto, перекрывает обычный приём на той же кнопке.")]
        public bool chainOnly;

        public int TotalFrames => startupFrames + activeFrames + recoveryFrames;

        /// <summary>Замах в серии / контратаке: без пропускаемой подготовки (не меньше одного кадра).</summary>
        public int ChainedStartupFrames => Mathf.Max(1, startupFrames - chainSkipFrames);

        public bool IsStartup(int frame) => frame >= 0 && frame < startupFrames;

        public bool IsActive(int frame) => frame >= startupFrames && frame < startupFrames + activeFrames;

        public bool IsRecovery(int frame) => frame >= startupFrames + activeFrames && frame < TotalFrames;

        public bool IsInCancelWindow(int frame) =>
            cancelWindowStart >= 0 && frame >= cancelWindowStart && frame <= cancelWindowEnd;

        public bool CanCancelInto(MoveData next)
        {
            if (next == null || cancelInto == null)
                return false;
            foreach (var move in cancelInto)
            {
                if (move == next)
                    return true;
            }

            return false;
        }

        /// <summary>Хитбокс в мировых координатах плоскости боя для бойца в позиции position, смотрящего в facing.</summary>
        public CombatBox HitboxAt(Vector3 position, int facing) =>
            new CombatBox(
                new Vector2(position.x + facing * hitboxOffset.x, position.y + hitboxOffset.y),
                hitboxSize * 0.5f);

        private void OnValidate()
        {
            if (cancelWindowStart >= 0 && cancelWindowEnd < cancelWindowStart)
                cancelWindowEnd = cancelWindowStart;
            chainSkipFrames = Mathf.Clamp(chainSkipFrames, 0, Mathf.Max(0, startupFrames - 1));
        }
    }
}
