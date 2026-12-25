using NUnit.Framework;
using PutMastera.AI;
using PutMastera.Combat;
using PutMastera.Controls;
using PutMastera.Data;
using PutMastera.Fighters.States;
using UnityEngine;

namespace PutMastera.Tests
{
    public class AiTests
    {
        private const float Half = 0.3f;
        private const float DodgeCost = 15f;

        private static MoveData Thrust()
        {
            var m = ScriptableObject.CreateInstance<MoveData>();
            m.displayName = "Выпад";
            m.button = FighterButtons.Punch;
            m.hitboxOffset = new Vector2(1.5f, 1.35f);
            m.hitboxSize = new Vector2(0.8f, 0.2f);
            m.forwardMovement = 0.1f;
            m.startupFrames = 12; m.activeFrames = 4; m.recoveryFrames = 20;
            m.staminaCost = 7f;
            return m;
        }

        private static MoveData Jab()
        {
            var m = ScriptableObject.CreateInstance<MoveData>();
            m.displayName = "Джеб";
            m.hitboxOffset = new Vector2(0.75f, 1.45f);
            m.hitboxSize = new Vector2(0.4f, 0.25f);
            m.forwardMovement = 0.05f;
            m.startupFrames = 5; m.activeFrames = 3; m.recoveryFrames = 10;
            return m;
        }

        /// <summary>Детерминированный профиль: всё «всегда» или «никогда», ошибок нет. По умолчанию защита — уклонение.</summary>
        private static AiProfile Profile(float aggression = 1f, float defense = 1f, float punish = 1f,
            float blockShare = 0f, float parryShare = 0f)
        {
            var p = ScriptableObject.CreateInstance<AiProfile>();
            p.aggression = aggression;
            p.defenseChance = defense;
            p.punishChance = punish;
            p.blockShare = blockShare;
            p.parryShare = parryShare;
            p.guardChance = 0f;
            p.mixupChance = 1f;
            p.mistakeChance = 0f;
            p.dashChance = 0f;
            p.preferredRange = 1.8f;
            p.rangeTolerance = 0.35f;
            p.staminaReserve = 0f;
            return p;
        }

        private static FighterSnapshot Snap(float x, FighterStateId state = FighterStateId.Idle, MoveData move = null,
            int moveFrame = -1, bool defeated = false) =>
            new FighterSnapshot(0, x, 1, true, state, move, moveFrame, 100f, defeated, Half);

        private static AiDecision Decide(AiProfile profile, FighterSnapshot self, FighterSnapshot opponent, params MoveData[] moves) =>
            new AiBrain(profile, seed: 1).Decide(self, opponent, moves, DodgeCost);

        [Test]
        public void PerceptionBuffer_ReturnsSnapshotFromThePast()
        {
            var buffer = new PerceptionBuffer();
            for (var frame = 1; frame <= 30; frame++)
                buffer.Push(new FighterSnapshot(frame, frame, 1, true, FighterStateId.Idle, null, -1, 100f, false, Half));

            Assert.AreEqual(30, buffer.GetDelayed(0).Frame);
            Assert.AreEqual(14, buffer.GetDelayed(16).Frame);
            Assert.AreEqual(1, buffer.GetDelayed(100).Frame, "истории мало — самый старый снимок");
        }

        [Test]
        public void MoveReach_StaffThrustHasDeadZoneUpClose()
        {
            var thrust = Thrust();
            Assert.IsFalse(MoveReach.InRange(thrust, 0.7f, Half), "вплотную выпад пролетает");
            Assert.IsTrue(MoveReach.InRange(thrust, 1.8f, Half));
            Assert.IsFalse(MoveReach.InRange(thrust, 2.5f, Half));
        }

        [Test]
        public void Far_WalksForward()
        {
            var d = Decide(Profile(), Snap(0f), Snap(4f), Thrust());
            Assert.AreEqual(AiAction.WalkForward, d.Action);
        }

        [Test]
        public void InRange_AttacksWithMoveThatReaches()
        {
            var thrust = Thrust();
            var d = Decide(Profile(), Snap(0f), Snap(1.8f), thrust);
            Assert.AreEqual(AiAction.Attack, d.Action);
            Assert.AreSame(thrust, d.Move);
        }

        [Test]
        public void SeesIncomingAttack_Dodges()
        {
            var d = Decide(Profile(aggression: 0f), Snap(0f), Snap(0.9f, FighterStateId.Attack, Jab(), moveFrame: 2), Thrust());
            Assert.AreEqual(AiAction.DodgeBack, d.Action);
        }

        [Test]
        public void OpponentInRecovery_IsPunished()
        {
            var thrust = Thrust();
            var d = Decide(Profile(aggression: 0f, defense: 0f), Snap(0f), Snap(1.8f, FighterStateId.Attack, Jab(), moveFrame: 12), thrust);
            Assert.AreEqual(AiAction.Attack, d.Action);
            Assert.AreSame(thrust, d.Move);
        }

        [Test]
        public void TooCloseForStaff_BacksOff()
        {
            var d = Decide(Profile(), Snap(0f), Snap(0.7f), Thrust());
            Assert.AreEqual(AiAction.WalkBack, d.Action, "вплотную выпад не достаёт — отходит на свою дистанцию");
        }

        [Test]
        public void Busy_OrFightOver_DoesNothing()
        {
            Assert.AreEqual(AiAction.Idle, Decide(Profile(), Snap(0f, FighterStateId.Hitstun), Snap(1.8f), Thrust()).Action);
            Assert.AreEqual(AiAction.Idle, Decide(Profile(), Snap(0f), Snap(1.8f, defeated: true), Thrust()).Action);
        }

        [Test]
        public void SeesIncomingAttack_Blocks_LowAttackBlockedLow()
        {
            var p = Profile(aggression: 0f, blockShare: 1f);
            var high = Decide(p, Snap(0f), Snap(0.9f, FighterStateId.Attack, Jab(), moveFrame: 2), Thrust());
            Assert.AreEqual(AiAction.Block, high.Action);

            var sweep = Sweep();
            var low = Decide(p, Snap(0f), Snap(1.2f, FighterStateId.Attack, sweep, moveFrame: 2), Thrust());
            Assert.AreEqual(AiAction.BlockLow, low.Action);
        }

        [Test]
        public void Parry_WaitsForTheStrike_SoItLandsMidWindow()
        {
            var p = Profile(aggression: 0f, parryShare: 1f);
            p.reactionFrames = 0;
            // Выпад: опасен с кадра 12. Видим кадр 0 → удар через 12 кадров; окно парирования 2..8, середина 5 → ждать 7.
            var d = Decide(p, Snap(0f), Snap(1.8f, FighterStateId.Attack, Thrust(), moveFrame: 0), Thrust());
            Assert.AreEqual(AiAction.Parry, d.Action);
            Assert.AreEqual(7, d.DelayFrames);
        }

        [Test]
        public void Parry_TooLate_FallsBackToBlock()
        {
            var p = Profile(aggression: 0f, parryShare: 1f);
            p.reactionFrames = 16;
            // Джеб опасен с кадра 5; видим кадр 2 + 16 кадров реакции — удар уже прошёл бы, парировать поздно.
            var d = Decide(p, Snap(0f), Snap(0.9f, FighterStateId.Attack, Jab(), moveFrame: 2), Thrust());
            Assert.AreEqual(AiAction.Block, d.Action);
        }

        [Test]
        public void OpponentStandingBlock_IsAttackedLow()
        {
            var sweep = Sweep();
            var blocking = new FighterSnapshot(0, 1.8f, -1, true, FighterStateId.Block, null, -1, 100f, false, Half, GuardType.StandingBlock);
            for (var seed = 1; seed <= 20; seed++)
            {
                var d = new AiBrain(Profile(defense: 0f, punish: 0f), seed).Decide(Snap(0f), blocking, new[] { Thrust(), sweep }, DodgeCost);
                Assert.AreSame(sweep, d.Move, $"seed {seed}: против блока стоя — подсечка");
            }
        }

        [Test]
        public void OpponentGuardBroken_IsPunished()
        {
            var thrust = Thrust();
            var broken = Snap(1.8f, FighterStateId.GuardBroken);
            var d = Decide(Profile(aggression: 0f, defense: 0f), Snap(0f), broken, thrust);
            Assert.AreEqual(AiAction.Attack, d.Action);
            Assert.AreSame(thrust, d.Move);
        }

        private static MoveData Sweep()
        {
            var m = ScriptableObject.CreateInstance<MoveData>();
            m.displayName = "Подсечка";
            m.button = FighterButtons.Kick;
            m.stance = MoveStance.Crouching;
            m.height = AttackHeight.Low;
            m.hitboxOffset = new Vector2(1.3f, 0.2f);
            m.hitboxSize = new Vector2(1.0f, 0.25f);
            m.forwardMovement = 0.1f;
            m.startupFrames = 14; m.activeFrames = 5; m.recoveryFrames = 24;
            m.staminaCost = 9f;
            return m;
        }

        [Test]
        public void BlockingOpponent_InGrabRange_IsThrown_JustOutside_IsApproached()
        {
            var p = Profile(aggression: 0f, defense: 0f, punish: 0f);
            p.throwChance = 1f;
            var near = new FighterSnapshot(0, 0.8f, -1, true, FighterStateId.Block, null, -1, 100f, false, Half, GuardType.StandingBlock);
            var far = new FighterSnapshot(0, 1.4f, -1, true, FighterStateId.Block, null, -1, 100f, false, Half, GuardType.StandingBlock);

            Assert.AreEqual(AiAction.Throw, new AiBrain(p, 1).Decide(Snap(0f), near, new[] { Thrust() }, DodgeCost, throwRange: 0.95f).Action);
            Assert.AreEqual(AiAction.WalkForward, new AiBrain(p, 1).Decide(Snap(0f), far, new[] { Thrust() }, DodgeCost, throwRange: 0.95f).Action);
        }

        [Test]
        public void KnockedDownOpponent_IsNotThrown()
        {
            var p = Profile(aggression: 0f, defense: 0f, punish: 0f);
            p.throwChance = 1f; p.randomThrowChance = 1f;
            var down = Snap(0.8f, FighterStateId.Knockdown);
            Assert.AreNotEqual(AiAction.Throw, new AiBrain(p, 1).Decide(Snap(0f), down, new[] { Thrust() }, DodgeCost, throwRange: 0.95f).Action);
        }

        [Test]
        public void NotEnoughStamina_DoesNotAttack()
        {
            var p = Profile(aggression: 1f);
            p.staminaReserve = 50f;
            var self = new FighterSnapshot(0, 0f, 1, true, FighterStateId.Idle, null, -1, 20f, false, Half);
            var d = new AiBrain(p, 1).Decide(self, Snap(1.8f), new[] { Thrust() }, DodgeCost);
            Assert.AreNotEqual(AiAction.Attack, d.Action);
        }
    }
}
