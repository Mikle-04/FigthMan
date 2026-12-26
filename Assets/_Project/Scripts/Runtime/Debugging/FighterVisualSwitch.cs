using UnityEngine;

namespace PutMastera.Debugging
{
    /// <summary>
    /// Что рисовать (F9 по кругу): основная модель (человек) → запасная (манекен) → отладочные капсулы.
    /// Логика боя одна и та же; модели только показывают. Если моделей нет (не собраны в Blender) — капсулы.
    /// Висит на объекте Visual.
    /// </summary>
    public sealed class FighterVisualSwitch : MonoBehaviour
    {
        public enum Mode
        {
            Primary,
            Alternate,
            Capsules,
        }

        [SerializeField] private GameObject capsuleRoot;
        [Tooltip("Основная модель — человек (или манекен, если человека нет).")]
        [SerializeField] private GameObject mannequin;
        [Tooltip("Запасная модель для диагностики — манекен. Пусто — без этого режима.")]
        [SerializeField] private GameObject alternate;
        [SerializeField] private Mode mode;

        public Mode Current => mannequin == null && alternate == null ? Mode.Capsules : mode;

        public bool ShowingCapsules => Current == Mode.Capsules;

        /// <summary>Совместимость со старым F9 (вкл/выкл капсулы).</summary>
        public bool PreferCapsules
        {
            get => mode == Mode.Capsules;
            set => SetMode(value ? Mode.Capsules : Mode.Primary);
        }

        /// <summary>Следующий режим: человек → манекен → капсулы → человек (пропуская отсутствующие).</summary>
        public void Cycle()
        {
            var next = mode;
            for (var i = 0; i < 3; i++)
            {
                next = (Mode)(((int)next + 1) % 3);
                if (Available(next))
                    break;
            }

            SetMode(next);
        }

        public void SetMode(Mode value)
        {
            mode = Available(value) ? value : Mode.Capsules;
            Apply();
        }

        private bool Available(Mode value) =>
            value == Mode.Capsules || (value == Mode.Primary ? mannequin != null : alternate != null);

        private void Start()
        {
            if (!Available(mode))
                mode = mannequin != null ? Mode.Primary : Mode.Capsules;
            Apply();
        }

        private void Apply()
        {
            var current = Current;
            if (capsuleRoot != null)
                capsuleRoot.SetActive(current == Mode.Capsules);
            if (mannequin != null)
                mannequin.SetActive(current == Mode.Primary);
            if (alternate != null)
                alternate.SetActive(current == Mode.Alternate);
        }
    }
}
