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

        /// <summary>Куда пришёлся контакт (этап 10В) — по нему выбирается реакция.</summary>
        public HitZone Zone { get; private set; } = HitZone.Body;

        /// <summary>Вызывается перед ChangeState вместе с StunState.Setup.</summary>
        public void SetImpact(AttackHeight height, AttackWeight weight, HitZone zone)
        {
            HitHeight = height;
            HitWeight = weight;
            Zone = zone;
        }
    }
}
