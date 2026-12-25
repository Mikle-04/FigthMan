using PutMastera.Data;
using PutMastera.Fighters;
using PutMastera.Fighters.States;
using UnityEngine;

namespace PutMastera.Debugging
{
    /// <summary>
    /// Временный визуал для капсулы вместо анимаций (удаляется на этапе 9):
    /// сжатие в приседе/присадке/уклонении, отклон назад в оглушении, падение при поражении,
    /// белая вспышка при попадании. Висит на объекте Visual (опора — в ногах).
    /// </summary>
    public sealed class PlaceholderPoseView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] private Fighter fighter;
        [Tooltip("Узел всей фигуры с опорой в ногах — его наклоняем (вместе с поясом, «носом», оружием).")]
        [SerializeField] private Transform torso;
        [Tooltip("Капсула тела — её подсвечиваем при попадании.")]
        [SerializeField] private Renderer bodyRenderer;

        [Header("Позы")]
        [SerializeField] private float crouchHeight = 0.6f;
        [SerializeField] private float squatHeight = 0.82f;
        [SerializeField] private float hitLeanDegrees = 14f;
        [SerializeField] private float blendSpeed = 14f;

        [Header("Вспышка при попадании")]
        [SerializeField] private float flashSeconds = 0.12f;

        private Vector3 torsoStandPosition;
        private Color bodyColor = Color.white;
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
            if (fighter != null)
                fighter.HitReceived += OnHitReceived;
        }

        private void OnDisable()
        {
            if (fighter != null)
                fighter.HitReceived -= OnHitReceived;
        }

        private void OnHitReceived(MoveData move, bool defeated)
        {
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

            UpdateFlash();
        }

        private float TargetHeight(FighterState state)
        {
            switch (state)
            {
                case CrouchState _:
                    return crouchHeight;
                case AttackState attack when attack.IsLowProfile:
                    return crouchHeight;
                case HitstunState hitstun when hitstun.IsLowProfile:
                    return crouchHeight;
                case JumpState jump when jump.CurrentPhase != JumpState.Phase.Air:
                    return squatHeight;
                case DodgeState _:
                    return squatHeight;
                default:
                    return 1f;
            }
        }

        /// <summary>Наклон назад (градусы) и подъём опоры (м).</summary>
        private (float lean, float lift) TargetTorsoPose(FighterState state)
        {
            switch (state)
            {
                case HitstunState _:
                    return (hitLeanDegrees, 0f);
                case DefeatedState _:
                    // Лёг на спину: фигура повёрнута вокруг ног почти горизонтально и приподнята на радиус капсулы.
                    return (88f, 0.3f);
                default:
                    return (0f, 0f);
            }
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
            propertyBlock.SetColor(BaseColorId, Color.Lerp(bodyColor, Color.white, k));
            bodyRenderer.SetPropertyBlock(propertyBlock);
        }
    }
}
