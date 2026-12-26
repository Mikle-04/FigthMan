using PutMastera.Fighters;
using PutMastera.Fighters.States;
using UnityEngine;

namespace PutMastera.Effects
{
    /// <summary>
    /// Пыль и листья из-под ног: облачко при рывке, уклоне, приземлении и падении, взлёт лежащих листьев.
    /// Только визуал: слушает смену состояний бойцов (StateChanged) и позицию для отрисовки, в симуляцию ничего не пишет.
    /// </summary>
    public sealed class GroundDust : MonoBehaviour
    {
        [SerializeField] private ParticleSystem dust;
        [SerializeField] private ParticleSystem leaves;

        [Header("Сколько частиц в облачке")]
        [SerializeField] private int dashDust = 10;
        [SerializeField] private int landDust = 8;
        [SerializeField] private int fallDust = 26;
        [SerializeField] private int fallLeaves = 7;
        [SerializeField] private int dashLeaves = 2;

        private Fighter[] fighters = new Fighter[0];

        private void OnEnable()
        {
            fighters = FindObjectsByType<Fighter>();
            foreach (var f in fighters)
            {
                if (f.StateMachine != null)
                    f.StateMachine.StateChanged += (from, to) => OnStateChanged(f, from, to);
            }
        }

        private void OnDisable()
        {
            // Подписки живут вместе с бойцами: бойцы и эффекты создаются и уничтожаются вместе со сценой.
            fighters = new Fighter[0];
        }

        private void OnStateChanged(Fighter fighter, FighterStateId from, FighterStateId to)
        {
            if (!isActiveAndEnabled || fighter.Motor == null)
                return;
            var feet = fighter.Motor.VisualPosition;
            feet.y = 0.03f;

            switch (to)
            {
                case FighterStateId.Dash:
                case FighterStateId.Dodge:
                    Burst(dust, feet, dashDust, 0.9f, 0.35f);
                    Burst(leaves, feet, dashLeaves, 1.2f, 1.2f);
                    break;
                case FighterStateId.Knockdown:
                case FighterStateId.Defeated:
                    if (from != FighterStateId.Knockdown)
                    {
                        Burst(dust, feet, fallDust, 1.6f, 0.5f);
                        Burst(leaves, feet, fallLeaves, 1.6f, 2.2f);
                    }
                    break;
                default:
                    if (from == FighterStateId.Jump && fighter.Motor.IsGrounded)
                        Burst(dust, feet, landDust, 1.1f, 0.3f);
                    break;
            }
        }

        private static void Burst(ParticleSystem system, Vector3 position, int count, float spread, float up)
        {
            if (system == null || count <= 0)
                return;
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (var i = 0; i < count; i++)
            {
                var dir = Random.insideUnitCircle.normalized;
                p.position = position + new Vector3(dir.x * 0.15f, 0f, dir.y * 0.08f);
                p.velocity = new Vector3(dir.x * spread * Random.Range(0.4f, 1f), up * Random.Range(0.5f, 1f), dir.y * spread * 0.3f);
                system.Emit(p, 1);
            }
        }
    }
}
