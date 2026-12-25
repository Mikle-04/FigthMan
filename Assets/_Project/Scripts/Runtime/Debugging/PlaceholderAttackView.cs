using PutMastera.Fighters;
using PutMastera.Fighters.States;
using UnityEngine;

namespace PutMastera.Debugging
{
    /// <summary>
    /// Временная «конечность» вместо анимации удара (удаляется на этапе 9).
    /// Брусок выдвигается от тела к хитбоксу на замахе, держится в активные кадры (красный — может попасть)
    /// и убирается на восстановлении. Заодно наглядно показывает дальность и высоту удара.
    /// Висит на объекте Visual; limb — его дочерний брусок.
    /// </summary>
    public sealed class PlaceholderAttackView : MonoBehaviour
    {
        [SerializeField] private Fighter fighter;
        [SerializeField] private Transform limb;
        [SerializeField] private Renderer limbRenderer;
        [SerializeField] private Material idleMaterial;
        [SerializeField] private Material activeMaterial;
        [SerializeField] private float thickness = 0.14f;
        [Tooltip("Если показан манекен — брусок не нужен, удар видно по анимации.")]
        [SerializeField] private FighterVisualSwitch visualSwitch;

        private void Update()
        {
            if (fighter == null || fighter.StateMachine == null || limb == null)
                return;

            if (visualSwitch != null && !visualSwitch.ShowingCapsules)
            {
                if (limb.gameObject.activeSelf)
                    limb.gameObject.SetActive(false);
                return;
            }

            if (!(fighter.StateMachine.Current is AttackState attack) || attack.Move == null)
            {
                limb.gameObject.SetActive(false);
                return;
            }

            var move = attack.Move;
            var frame = Mathf.Max(0, attack.FramesInState);
            var extension = Extension(move, frame);

            limb.gameObject.SetActive(extension > 0.01f);
            if (!limb.gameObject.activeSelf)
                return;

            // Visual сжимается по Y в приседе — компенсируем, чтобы брусок был на реальной высоте удара.
            var heightScale = Mathf.Max(0.01f, transform.localScale.y);
            var reach = (move.hitboxOffset.x + move.hitboxSize.x * 0.5f) * extension;
            limb.localPosition = new Vector3(0f, move.hitboxOffset.y / heightScale, reach * 0.5f);
            limb.localScale = new Vector3(thickness, thickness / heightScale, reach);
            limb.localRotation = Quaternion.identity;

            if (limbRenderer != null)
                limbRenderer.sharedMaterial = move.IsActive(frame) && !attack.HasHit ? activeMaterial : idleMaterial;
        }

        /// <summary>0..1: насколько выдвинута конечность в этом кадре приёма.</summary>
        private static float Extension(Data.MoveData move, int frame)
        {
            if (move.IsStartup(frame))
                return (frame + 1f) / move.startupFrames;
            if (move.IsActive(frame))
                return 1f;
            var recoveryFrame = frame - move.startupFrames - move.activeFrames;
            return move.recoveryFrames > 0 ? 1f - (recoveryFrame + 1f) / move.recoveryFrames : 0f;
        }
    }
}
