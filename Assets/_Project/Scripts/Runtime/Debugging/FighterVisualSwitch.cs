using UnityEngine;

namespace PutMastera.Debugging
{
    /// <summary>
    /// Что рисовать: манекен с анимациями или отладочные капсулы (F9). Логика боя одна и та же.
    /// Если манекена нет (не собран в Blender), всегда капсулы. Висит на объекте Visual.
    /// </summary>
    public sealed class FighterVisualSwitch : MonoBehaviour
    {
        [SerializeField] private GameObject capsuleRoot;
        [SerializeField] private GameObject mannequin;
        [SerializeField] private bool preferCapsules;

        public bool ShowingCapsules => preferCapsules || mannequin == null;

        public bool PreferCapsules
        {
            get => preferCapsules;
            set
            {
                preferCapsules = value;
                Apply();
            }
        }

        private void Start() => Apply();

        private void Apply()
        {
            var capsules = ShowingCapsules;
            if (capsuleRoot != null)
                capsuleRoot.SetActive(capsules);
            if (mannequin != null)
                mannequin.SetActive(!capsules);
        }
    }
}
