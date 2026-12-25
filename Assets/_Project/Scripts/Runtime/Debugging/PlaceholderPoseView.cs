using PutMastera.Combat;
using PutMastera.Data;
using PutMastera.Fighters;
using PutMastera.Fighters.States;
using UnityEngine;

namespace PutMastera.Debugging
{
    /// <summary>
    /// Временный визуал для капсулы вместо анимаций (удаляется на этапе 9):
    /// сжатие в приседе/присадке/уклонении, наклоны при оглушении/потере равновесия/пробитии, падение,
    /// «руки» перед грудью в блоке (золотые в окне парирования), цветные вспышки:
    /// попадание — белая, блок — голубая, парирование — золотая, пробитие блока — красная.
    /// Висит на объекте Visual (опора — в ногах).
    /// </summary>
    public sealed class PlaceholderPoseView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] private Fighter fighter;
        [Tooltip("Узел всей фигуры с опорой в ногах — его наклоняем (вместе с поясом, «носом», оружием).")]
        [SerializeField] private Transform torso;
        [Tooltip("Капсула тела — её подсвечиваем.")]
        [SerializeField] private Renderer bodyRenderer;

        [Header("Защита")]
        [Tooltip("Брусок «руки» перед грудью: виден в блоке и парировании.")]
        [SerializeField] private Renderer guard;
        [SerializeField] private Material blockMaterial;
        [SerializeField] private Material parryMaterial;

        [Header("Позы")]
        [SerializeField] private float crouchHeight = 0.6f;
        [SerializeField] private float squatHeight = 0.82f;
        [SerializeField] private float hitLeanDegrees = 14f;
        [SerializeField] private float blockLeanDegrees = 4f;
        [SerializeField] private float staggerLeanDegrees = 24f;
        [SerializeField] private float blendSpeed = 14f;

        [Header("Вспышки")]
        [SerializeField] private float flashSeconds = 0.14f;
        [SerializeField] private Color hitFlash = Color.white;
        [SerializeField] private Color blockFlash = new Color(0.45f, 0.8f, 1f);
        [SerializeField] private Color parryFlash = new Color(1f, 0.85f, 0.3f);
        [SerializeField] private Color guardBreakFlash = new Color(1f, 0.25f, 0.2f);

        private Vector3 torsoStandPosition;
        private Color bodyColor = Color.white;
        private Color flashColor;
        private MaterialPropertyBlock propertyBlock;
        private float flashLeft;

        private void Awake()
        {
            if (torso != null)
                torsoStandPosition = torso.localPosition;
            if (bodyRenderer != null && bodyRenderer.sharedMaterial != null)
                bodyColor = bodyRenderer.sharedMaterial.color;
            propertyBlock = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            if (fighter == null)
                return;
            fighter.HitReceived += OnHitReceived;
            fighter.Defended += OnDefended;
            fighter.WasParried += OnWasParried;
        }

        private void OnDisable()
        {
            if (fighter == null)
                return;
            fighter.HitReceived -= OnHitReceived;
            fighter.Defended -= OnDefended;
            fighter.WasParried -= OnWasParried;
        }

        private void OnHitReceived(MoveData move, bool defeated) => Flash(hitFlash);

        private void OnWasParried() => Flash(parryFlash);

        private void OnDefended(DefenseOutcome outcome)
        {
            switch (outcome)
            {
                case DefenseOutcome.Blocked:
                    Flash(blockFlash);
                    break;
                case DefenseOutcome.Parried:
                    Flash(parryFlash);
                    break;
                case DefenseOutcome.GuardBreak:
                    Flash(guardBreakFlash);
                    break;
            }
        }

        private void Flash(Color color)
        {
            flashColor = color;
            flashLeft = flashSeconds;
        }

        private void Update()
        {
            if (fighter == null || fighter.StateMachine == null)
                return;

            var state = fighter.StateMachine.Current;
            var blend = 1f - Mathf.Exp(-blendSpeed * Time.deltaTime);

            var scale = transform.localScale;
            scale.y = Mathf.Lerp(scale.y, TargetHeight(state), blend);
            transform.localScale = scale;

            if (torso != null)
            {
                // Локальная ось Z визуала смотрит на соперника: поворот вокруг X с минусом — отклон назад.
                var (lean, lift) = TargetTorsoPose(state);
                torso.localRotation = Quaternion.Slerp(torso.localRotation, Quaternion.Euler(-lean, 0f, 0f), blend);
                var position = torso.localPosition;
                position.y = Mathf.Lerp(position.y, torsoStandPosition.y + lift, blend);
                torso.localPosition = position;
            }

            UpdateGuard(state);
            UpdateFlash();
        }

        private float TargetHeight(FighterState state)
        {
            if (state is JumpState jump && jump.CurrentPhase != JumpState.Phase.Air)
                return squatHeight;
            if (state is DodgeState || state is GuardBrokenState)
                return squatHeight;
            return state.IsLowProfile ? crouchHeight : 1f;
        }

        /// <summary>Наклон назад (градусы) и подъём опоры (м).</summary>
        private (float lean, float lift) TargetTorsoPose(FighterState state)
        {
            switch (state)
            {
                case HitstunState _:
                    return (hitLeanDegrees, 0f);
                case BlockState _:
                case BlockstunState _:
                    return (blockLeanDegrees, 0f);
                case ParriedState _:
                case GuardBrokenState _:
                    return (staggerLeanDegrees, 0f);
                case DefeatedState _:
                    // Лёг на спину: фигура повёрнута вокруг ног почти горизонтально и приподнята на радиус капсулы.
                    return (88f, 0.3f);
                default:
                    return (0f, 0f);
            }
        }

        private void UpdateGuard(FighterState state)
        {
            if (guard == null)
                return;

            var parrying = state is ParryState;
            var visible = parrying || state is BlockState || state is BlockstunState;
            if (guard.gameObject.activeSelf != visible)
                guard.gameObject.SetActive(visible);
            if (!visible)
                return;

            // Золотые «руки» — только пока окно парирования открыто.
            var material = parrying && DefenseResolver.IsParry(state.Guard) ? parryMaterial : blockMaterial;
            if (material != null && guard.sharedMaterial != material)
                guard.sharedMaterial = material;
        }

        private void UpdateFlash()
        {
            if (bodyRenderer == null)
                return;

            if (flashLeft <= 0f)
            {
                bodyRenderer.SetPropertyBlock(null);
                return;
            }

            flashLeft -= Time.deltaTime;
            var k = Mathf.Clamp01(flashLeft / flashSeconds);
            propertyBlock.SetColor(BaseColorId, Color.Lerp(bodyColor, flashColor, k));
            bodyRenderer.SetPropertyBlock(propertyBlock);
        }
    }
}
