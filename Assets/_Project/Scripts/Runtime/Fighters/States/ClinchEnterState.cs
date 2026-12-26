using PutMastera.Combat;
using PutMastera.Data;

namespace PutMastera.Fighters.States
{
    /// <summary>
    /// Попытка клинча (RB + LB, этап 10Г): замах захвата — его можно перебить ударом. В конце замаха:
    /// соперник рядом, впереди и его можно схватить — открывается PairSession (клинч); иначе — читаемый промах
    /// (рука уходит в пустоту, боец открыт), без телепорта и без случайного удара.
    /// </summary>
    public sealed class ClinchEnterState : FighterState
    {
        public ClinchEnterState(Fighter fighter) : base(fighter) { }

        public override FighterStateId Id => FighterStateId.ClinchEnter;

        public override bool AllowsAutoFacing => false;

        public bool Whiffed { get; private set; }

        private ContextGraph Graph => Fighter.Style != null ? Fighter.Style.contextGraph : null;

        public override void Enter()
        {
            Whiffed = false;
            Fighter.Motor.VelocityX = 0f;
        }

        public override void Tick()
        {
            var graph = Graph;
            if (graph == null)
            {
                Machine.ChangeState(FighterStateId.Idle);
                return;
            }

            if (!Whiffed && FramesInState == graph.enterStartupFrames)
            {
                var opponent = Fighter.Opponent;
                if (CanClinch(Fighter, opponent, graph))
                {
                    Fighter.NotifyClinch(true);
                    PairSession.Begin(graph, Fighter, opponent, ContextNode.ClinchControl);
                    return;
                }

                Whiffed = true;
                Fighter.NotifyClinch(false);
            }

            if (FramesInState >= graph.enterStartupFrames + graph.enterWhiffFrames)
                Machine.ChangeState(FighterStateId.Idle);
        }

        /// <summary>Те же правила, что у захвата: впереди, на дистанции, на земле, не неуязвим, не лежит, не в паре.</summary>
        public static bool CanClinch(Fighter attacker, Fighter defender, ContextGraph graph)
        {
            if (attacker == null || defender == null || graph == null || defender.Session != null)
                return false;
            var dx = defender.Motor.Position.x - attacker.Motor.Position.x;
            var inFront = System.Math.Abs(dx) < 0.01f || System.Math.Sign(dx) == attacker.Motor.Facing;
            return inFront && System.Math.Abs(dx) <= graph.enterRange
                   && ThrowRules.IsThrowable(defender.Motor.IsGrounded, defender.IsInvulnerable, defender.IsDefeated,
                       defender.StateMachine.Current.IsThrowable);
        }
    }
}
