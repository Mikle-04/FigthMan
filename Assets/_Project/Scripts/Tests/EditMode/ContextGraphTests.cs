using NUnit.Framework;
using PutMastera.Controls;
using PutMastera.Data;
using PutMastera.Fighters.States;
using UnityEngine;

namespace PutMastera.Tests
{
    /// <summary>Этап 10Г: граф контекстов (клинч, партер) и кнопки в паре.</summary>
    public class ContextGraphTests
    {
        private static ContextGraph Graph()
        {
            var g = ScriptableObject.CreateInstance<ContextGraph>();
            g.nodes = new[]
            {
                new ContextNodeInfo { node = ContextNode.ClinchControl, displayName = "клинч" },
                new ContextNodeInfo { node = ContextNode.GroundSide, displayName = "партер: сбоку", ground = true },
                new ContextNodeInfo { node = ContextNode.GroundMount, displayName = "партер: верхом", ground = true },
            };
            g.skills = new[]
            {
                new ContextSkill { displayName = "Серия коленями", node = ContextNode.ClinchControl, role = ContextRole.Controller, slot = FighterButtons.SlotY },
                new ContextSkill { displayName = "Вырваться", node = ContextNode.ClinchControl, role = ContextRole.Defender, slot = FighterButtons.SlotA },
                new ContextSkill { displayName = "Удушающий", node = ContextNode.GroundMount, role = ContextRole.Controller, slot = FighterButtons.SlotY },
            };
            return g;
        }

        [Test]
        public void Find_ByNodeRoleAndSlot()
        {
            var g = Graph();
            Assert.AreEqual("Серия коленями", g.Find(ContextNode.ClinchControl, ContextRole.Controller, FighterButtons.SlotY).displayName);
            Assert.AreEqual("Вырваться", g.Find(ContextNode.ClinchControl, ContextRole.Defender, FighterButtons.SlotA).displayName);
            Assert.IsNull(g.Find(ContextNode.ClinchControl, ContextRole.Controller, FighterButtons.SlotA), "роли не смешиваются");
            Assert.IsNull(g.Find(ContextNode.GroundSide, ContextRole.Controller, FighterButtons.SlotY));
        }

        [Test]
        public void Elsewhere_PrefersSameKindOfNode()
        {
            var g = Graph();
            // Сбоку Y нет: подсказка — удушающий «верхом» (партер), а не колени из клинча.
            Assert.AreEqual("Удушающий", g.FindElsewhere(ContextNode.GroundSide, ContextRole.Controller, FighterButtons.SlotY).displayName);
            // В клинче Y есть; если бы не было — колени не подсказка для партера и наоборот.
            Assert.AreEqual("Серия коленями", g.FindElsewhere(ContextNode.GroundMount, ContextRole.Controller, FighterButtons.SlotY).displayName,
                "если в партере больше нет — любой другой узел");
        }

        [Test]
        public void CounterWindow_IsSeparate_NoHintsInOrOut()
        {
            var g = Graph();
            g.nodes = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Append(g.nodes,
                new ContextNodeInfo { node = ContextNode.CounterOffer, displayName = "окно ответа" }));
            g.skills = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Append(g.skills,
                new ContextSkill { displayName = "Серия вин-чун", node = ContextNode.CounterOffer, role = ContextRole.Controller, slot = FighterButtons.SlotA }));
            Assert.IsNull(g.FindElsewhere(ContextNode.CounterOffer, ContextRole.Defender, FighterButtons.SlotA),
                "в окне ответа не подсказываем навыки клинча");
            Assert.IsNull(g.FindElsewhere(ContextNode.ClinchControl, ContextRole.Controller, FighterButtons.SlotA),
                "в клинче не подсказываем контратаки окна ответа");
        }

        [Test]
        public void Keyboard_MapsToSlots_InPair()
        {
            Assert.AreEqual(FighterButtons.SlotA, PairedState.ToSlot(FighterButtons.Punch));
            Assert.AreEqual(FighterButtons.SlotB, PairedState.ToSlot(FighterButtons.Kick));
            Assert.AreEqual(FighterButtons.SlotX, PairedState.ToSlot(FighterButtons.Parry));
            Assert.AreEqual(FighterButtons.SlotY, PairedState.ToSlot(FighterButtons.Dodge));
            Assert.AreEqual(FighterButtons.SlotY, PairedState.ToSlot(FighterButtons.SlotY));
        }
    }
}
