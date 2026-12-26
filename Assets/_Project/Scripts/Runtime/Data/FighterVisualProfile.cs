using System;
using UnityEngine;

namespace PutMastera.Data
{
    /// <summary>
    /// Внешний вид бойца (этап 10А): какая Humanoid-модель на общем скелете и какие материалы на её мешах.
    /// У человека материалы раздельные (кожа, глаза, волосы, брови, ресницы, одежда), у манекена — один.
    /// Логику боя не задаёт: позицию и хитбоксы ведёт симуляция, модель только показывает.
    /// </summary>
    [CreateAssetMenu(fileName = "VisualProfile", menuName = "Путь мастера/Visual Profile")]
    public sealed class FighterVisualProfile : ScriptableObject
    {
        [Serializable]
        public struct RendererMaterial
        {
            [Tooltip("Имя меша в модели (SkinnedMeshRenderer), например Hero_Body.")]
            public string renderer;
            public Material material;
        }

        [Tooltip("Humanoid-модель на скелете Rigify проекта (Mannequin.fbx, Hero_Human.fbx…).")]
        public GameObject model;
        [Tooltip("Меш тела: на нём вспышка попадания.")]
        public string bodyMesh = "Mannequin_Mesh";
        public RendererMaterial[] materials;
        [Tooltip("У бойца посох: меш Staff_Mesh виден, левая рука держит его (StaffGrip).")]
        public bool hasStaff;
        [Tooltip("Отладочный «щиток» блока на груди — только для манекена, человека им не закрываем.")]
        public bool debugGuardBar;

        public Material MaterialFor(string rendererName)
        {
            if (materials == null)
                return null;
            foreach (var entry in materials)
            {
                if (entry.renderer == rendererName)
                    return entry.material;
            }

            return null;
        }
    }
}
