using NUnit.Framework;
using PutMastera.Combat;
using PutMastera.Controls;
using PutMastera.Data;
using UnityEngine;

namespace PutMastera.Tests
{
    /// <summary>Ввод этапа 10Б: геймпадные слоты, обстановка нажатия, peek/commit, контекст, аккорд RB + LB, привязки.</summary>
    public class InputLayoutTests
    {
        private const FighterButtons A = FighterButtons.SlotA, B = FighterButtons.SlotB, X = FighterButtons.SlotX, Y = FighterButtons.SlotY;

        [Test]
        public void Record_KeepsEveryBit_IncludingSlotsAndModifiers()
        {
            var buffer = new InputBuffer();
            buffer.Record(Y | FighterButtons.ModLB | FighterButtons.Dodge, 10);
            Assert.IsTrue(buffer.TryConsume(Y, 10), "слот Y (бит выше Dodge) записан");
            Assert.IsTrue(buffer.TryConsume(FighterButtons.ModLB, 10));
            Assert.IsTrue(buffer.TryConsume(FighterButtons.Dodge, 10));
        }

        [Test]
        public void Press_RemembersStanceModifierAndDirection_AtPressTime()
        {
            var buffer = new InputBuffer();
            buffer.Record(A, FighterButtons.Down | FighterButtons.ModRB | FighterButtons.Block, -1, 5);

            Assert.IsTrue(buffer.TryPeekOldest(FighterButtonGroups.Attacks, 9, out var press, out _));
            Assert.IsTrue(press.Crouching);
            Assert.AreEqual(FighterButtons.ModRB, press.Modifiers);
            Assert.AreEqual(-1, press.RelativeDirection);
            Assert.AreEqual(BindingModifier.RB, MoveBindingProfile.ModifierOf(press.Held));
        }

        [Test]
        public void Peek_DoesNotSpend_Commit_Does_AndQueueKeepsPressOrder()
        {
            var buffer = new InputBuffer();
            buffer.Record(B, 3);
            buffer.Record(X, 4);

            Assert.IsTrue(buffer.TryPeekOldest(FighterButtonGroups.Attacks, 5, out var first, out var handle));
            Assert.AreEqual(B, first.Button, "сначала более раннее нажатие");
            Assert.IsTrue(buffer.TryPeekOldest(FighterButtonGroups.Attacks, 5, out var again, out _));
            Assert.AreEqual(B, again.Button, "peek не тратит");

            buffer.Commit(handle);
            Assert.IsTrue(buffer.TryPeekOldest(FighterButtonGroups.Attacks, 5, out var next, out _));
            Assert.AreEqual(X, next.Button);
        }

        [Test]
        public void NewContext_HidesOldPresses()
        {
            var buffer = new InputBuffer();
            buffer.Record(A, 1);
            buffer.BeginContext();
            Assert.IsFalse(buffer.TryPeekOldest(FighterButtonGroups.Attacks, 2, out _, out _), "нажатие из прежнего контекста не просачивается");
            buffer.Record(A, 2);
            Assert.IsTrue(buffer.TryConsume(A, 2));
        }

        [Test]
        public void SidesSwapped_ClearsBufferedDirections()
        {
            var buffer = new InputBuffer();
            buffer.Record(A, FighterButtons.None, 1, 1);
            buffer.ClearDirections();
            Assert.IsTrue(buffer.TryPeekOldest(A, 2, out var press, out _));
            Assert.AreEqual(0, press.RelativeDirection);
        }

        [Test]
        public void GrabPair_HandPlusLeg_OnGamepadAndKeyboard()
        {
            var pad = new InputBuffer();
            pad.Record(A, 10);
            pad.Record(X, 12);
            Assert.IsTrue(pad.TryConsumePair(FighterButtonGroups.HandPresses, FighterButtonGroups.LegPresses, 12), "A + X — пара");

            var twoHands = new InputBuffer();
            twoHands.Record(A | B, 10);
            Assert.IsFalse(twoHands.TryConsumePair(FighterButtonGroups.HandPresses, FighterButtonGroups.LegPresses, 10), "две руки — не захват");

            var keys = new InputBuffer();
            keys.Record(FighterButtons.Punch | FighterButtons.Kick, 7);
            Assert.IsTrue(keys.TryConsumePair(FighterButtonGroups.HandPresses, FighterButtonGroups.LegPresses, 7), "J + K как раньше");
        }

        [Test]
        public void Chord_RbLb_OnceWithinWindow_NotOnLongGap()
        {
            var buffer = new InputBuffer();
            buffer.Record(FighterButtons.ModRB, 10);
            buffer.Record(FighterButtons.ModLB, 13);
            Assert.IsTrue(buffer.TryConsumePair(FighterButtons.ModRB, FighterButtons.ModLB, 13, InputBuffer.DefaultWindowFrames, 4));
            Assert.IsFalse(buffer.TryConsumePair(FighterButtons.ModRB, FighterButtons.ModLB, 14, InputBuffer.DefaultWindowFrames, 4),
                "удержание не повторяет аккорд");

            var late = new InputBuffer();
            late.Record(FighterButtons.ModRB, 10);
            late.Record(FighterButtons.ModLB, 16);
            Assert.IsFalse(late.TryConsumePair(FighterButtons.ModRB, FighterButtons.ModLB, 16, InputBuffer.DefaultWindowFrames, 4),
                "больше окна аккорда — это два модификатора, не клинч");
        }

        [Test]
        public void ChordConsumesFaceButtons_SoNoSecondAttack()
        {
            var buffer = new InputBuffer();
            buffer.Record(FighterButtons.ModRB | A, 10);
            buffer.Record(FighterButtons.ModLB, 11);
            Assert.IsTrue(buffer.TryConsumePair(FighterButtons.ModRB, FighterButtons.ModLB, 11, InputBuffer.DefaultWindowFrames, 4));
            buffer.ConsumeAll(FighterButtonGroups.Slots, 11, 4);
            Assert.IsFalse(buffer.TryPeekOldest(FighterButtonGroups.Attacks, 11, out _, out _));
        }

        [Test]
        public void BindingProfile_ExplicitModifier_ExactDirectionFirst_UnassignedIsNull()
        {
            var jab = ScriptableObject.CreateInstance<MoveData>();
            var hook = ScriptableObject.CreateInstance<MoveData>();
            var sweep = ScriptableObject.CreateInstance<MoveData>();
            var low = ScriptableObject.CreateInstance<MoveData>();
            var profile = ScriptableObject.CreateInstance<MoveBindingProfile>();
            profile.bindings = new[]
            {
                new MoveBindingProfile.Binding { slot = A, move = jab },
                new MoveBindingProfile.Binding { slot = A, modifier = BindingModifier.RB, move = hook },
                new MoveBindingProfile.Binding { slot = Y, stance = MoveStance.Crouching, move = low },
                new MoveBindingProfile.Binding { slot = Y, stance = MoveStance.Crouching, direction = MoveDirection.Back, move = sweep },
            };

            Assert.AreSame(jab, profile.Find(InputContextKind.Normal, A, BindingModifier.None, MoveStance.Standing, MoveDirection.Forward),
                "нейтральная привязка подходит к любому направлению");
            Assert.AreSame(hook, profile.Find(InputContextKind.Normal, A, BindingModifier.RB, MoveStance.Standing, MoveDirection.Neutral));
            Assert.AreSame(sweep, profile.Find(InputContextKind.Normal, Y, BindingModifier.None, MoveStance.Crouching, MoveDirection.Back));
            Assert.AreSame(low, profile.Find(InputContextKind.Normal, Y, BindingModifier.None, MoveStance.Crouching, MoveDirection.Forward));
            Assert.IsNull(profile.Find(InputContextKind.Normal, A, BindingModifier.LB, MoveStance.Standing, MoveDirection.Neutral),
                "LB + A не назначено — не подменяется джебом");
            Assert.IsNull(profile.Find(InputContextKind.Clinch, A, BindingModifier.None, MoveStance.Standing, MoveDirection.Neutral),
                "в другом контексте обычные удары не срабатывают");
            Assert.AreEqual(BindingModifier.None, MoveBindingProfile.ModifierOf(FighterButtons.ModRB | FighterButtons.ModLB),
                "RB + LB вместе — аккорд, а не модификатор");

            Assert.IsTrue(profile.TryFindBinding(hook, InputContextKind.Normal, out var binding));
            Assert.AreEqual(A, binding.slot);
            Assert.AreEqual(BindingModifier.RB, binding.modifier);
        }

        [Test]
        public void DoubleTap_NeedsReturnToNeutral_AndResetClearsIt()
        {
            var held = new DirectionTapDetector();
            for (var f = 0; f < 10; f++)
                held.Record(-1, f);
            Assert.IsFalse(held.TryConsumeDoubleTap(-1, 9, 12), "удержание — не двойное нажатие");

            var taps = new DirectionTapDetector();
            taps.Record(-1, 0);
            taps.Record(0, 3);
            taps.Record(-1, 6);
            Assert.IsTrue(taps.TryConsumeDoubleTap(-1, 6, 12), "назад, нейтраль, назад — отскок");

            var reset = new DirectionTapDetector();
            reset.Record(1, 0);
            reset.Record(0, 2);
            reset.Record(1, 4);
            reset.Reset();
            Assert.IsFalse(reset.TryConsumeDoubleTap(1, 4, 12), "после смены сторон недоигранный тап сброшен");
        }
    }
}
