using PutMastera.Fighters;
using PutMastera.Fighters.States;
using UnityEngine;

namespace PutMastera.Debugging
{
    /// <summary>
    /// Временный визуал для капсулы: сжимается по высоте в приседе.
    /// Удаляется на этапе 9, когда появится Animator с настоящими анимациями.
    /// Висит на объекте Visual (опора — в ногах).
    /// </summary>
    public sealed class PlaceholderPoseView : MonoBehaviour
    {
        [SerializeField] private Fighter fighter;
        [SerializeField] private float crouchHeight = 0.6f;
        [SerializeField] private float blendSpeed = 12f;

        private void Update()
        {
            if (fighter == null || fighter.StateMachine == null)
                return;

            var targetY = fighter.StateMachine.Current.Id == FighterStateId.Crouch ? crouchHeight : 1f;
            var scale = transform.localScale;
            scale.y = Mathf.Lerp(scale.y, targetY, 1f - Mathf.Exp(-blendSpeed * Time.deltaTime));
            transform.localScale = scale;
        }
    }
}
