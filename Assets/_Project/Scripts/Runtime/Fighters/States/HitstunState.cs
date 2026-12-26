using PutMastera.Combat;

namespace PutMastera.Fighters.States
{
    /// <summary>Оглушение после пропущенного удара. Помнит, куда и чем попали — для выбора реакции в анимации.</summary>
    public sealed class HitstunState : StunState
    {
        public HitstunState(Fighter fighter) : base(fighter) { }

        public override FighterStateId Id => FighterStateId.Hitstun;

        public AttackHeight HitHeight { get; private set; } = AttackHeight.Mid;

        public AttackWeight HitWeight { get; private set; } = AttackWeight.Light;

        /// <summary>Вызывается перед ChangeState вместе с StunState.Setup.</summary>
        public void SetImpact(AttackHeight height, AttackWeight weight)
        {
            HitHeight = height;
            HitWeight = weight;
        }
    }
}
