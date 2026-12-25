using PutMastera.Combat;
using PutMastera.Controls;

namespace PutMastera.Fighters.States
{
    /// <summary>Скованность после удара в блок. Блок продолжает действовать; если Shift ещё зажат — обратно в блок.</summary>
    public sealed class BlockstunState : StunState
    {
        public BlockstunState(Fighter fighter) : base(fighter) { }

        public override FighterStateId Id => FighterStateId.Blockstun;

        public override GuardType Guard => IsLowProfile ? GuardType.CrouchingBlock : GuardType.StandingBlock;

        protected override FighterStateId NextState() =>
            Fighter.CurrentInput.IsHeld(FighterButtons.Block) ? FighterStateId.Block : base.NextState();
    }
}
