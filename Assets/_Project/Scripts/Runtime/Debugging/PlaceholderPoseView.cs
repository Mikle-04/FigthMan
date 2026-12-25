using PutMastera.Fighters;
using PutMastera.Fighters.States;
using UnityEngine;

namespace PutMastera.Debugging
{
    /// <summary>
    /// Временный визуал для капсулы: сжимается по высоте в приседе, присадке перед прыжком,
    /// приземлении и уклонении. Удаляется на этапе 9, когда появится Animator с настоящими анимациями.
    /// Висит на объекте Visual (опора — в ногах).
    /// </summary>
    public sealed class PlaceholderPoseView : MonoBehaviour
    {
        [SerializeField] private Fighter fighter;
        [SerializeField] private float crouchHeight = 0.6f;
        [SerializeField] private float squatHeight = 0.82f;
        [SerializeField] private float blendSpeed = 14f;

        private void Update()
        {
            if (fighter == null || fighter.StateMachine == null)
                return;

            var scale = transform.localScale;
            scale.y = Mathf.Lerp(scale.y, TargetHeight(fighter.StateMachine.Current), 1f - Mathf.Exp(-blendSpeed * Time.deltaTime));
            transform.localScale = scale;
        }

        private float TargetHeight(FighterState state)
        {
            switch (state)
            {
                case CrouchState _:
                    return crouchHeight;
                case JumpState jump when jump.CurrentPhase != JumpState.Phase.Air:
                    return squatHeight;
                case DodgeState _:
                    return squatHeight;
                default:
                    return 1f;
            }
        }
    }
}
