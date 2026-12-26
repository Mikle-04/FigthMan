using NUnit.Framework;
using PutMastera.Combat;
using UnityEngine;

namespace PutMastera.Tests
{
    /// <summary>Этап 10В: зоны тела, выбор зоны и точки контакта, «след» хитбокса между логическими кадрами.</summary>
    public class HitZoneTests
    {
        // Стоя: 1,8 м, корпус с 0,455, голова с 0,775 (замер по костям боевой стойки героя).
        private static HurtZones Standing(float x = 0f, float bottom = 0f) => new HurtZones(x, bottom, 0.3f, 1.8f, 0.455f, 0.775f);

        [Test]
        public void Zones_SplitByMeasuredHeights_AndFollowJump()
        {
            var z = Standing();
            Assert.AreEqual(0.819f, z.Legs.Top, 1e-3f);
            Assert.AreEqual(1.395f, z.Body.Top, 1e-3f);
            Assert.AreEqual(1.8f, z.Head.Top, 1e-3f);

            var air = Standing(bottom: 0.6f);
            Assert.AreEqual(0.6f + 1.395f, air.Head.Bottom, 1e-3f, "в прыжке зоны едут вместе с бойцом");

            var crouch = new HurtZones(0f, 0f, 0.3f, 1.15f, 0.43f, 0.9f);
            Assert.AreEqual(1.035f, crouch.Head.Bottom, 1e-3f);
        }

        [Test]
        public void Contact_PicksZoneWithLargestOverlap_AndCentreOfOverlap()
        {
            var zones = Standing(1f);
            // Джеб по замеру: центр 0,63 / 1,415, 0,28 × 0,21 — от бойца в 0,4 м левее.
            var jab = new CombatBox(new Vector2(0.4f + 0.63f, 1.415f), new Vector2(0.14f, 0.105f));
            Assert.IsTrue(HitZoneRules.TryContact(jab, zones, out var head));
            Assert.AreEqual(HitZone.Head, head.Zone, "кулак на 1,31–1,52 м больше заходит в голову (с 1,395)");
            Assert.AreEqual(1.4575f, head.Point.y, 1e-3f, "точка — центр пересечения с головой");

            var lowKick = new CombatBox(new Vector2(1.1f, 0.39f), new Vector2(0.16f, 0.1f));
            Assert.IsTrue(HitZoneRules.TryContact(lowKick, zones, out var legs));
            Assert.AreEqual(HitZone.Legs, legs.Zone);

            var miss = new CombatBox(new Vector2(1.6f, 1f), new Vector2(0.1f, 0.1f));
            Assert.IsFalse(HitZoneRules.TryContact(miss, zones, out _));
        }

        [Test]
        public void Sweep_CatchesFastStrikeBetweenLogicalFrames()
        {
            var target = Standing(1f).Whole; // x 0,7…1,3
            // Узкий хитбокс за кадр перескочил цель: до 0,6, после 1,4 — ни один кадр отдельно не касается.
            var before = new CombatBox(new Vector2(0.55f, 1f), new Vector2(0.05f, 0.1f));
            var after = new CombatBox(new Vector2(1.45f, 1f), new Vector2(0.05f, 0.1f));
            Assert.IsFalse(before.Overlaps(target));
            Assert.IsFalse(after.Overlaps(target));
            Assert.IsTrue(HitZoneRules.Sweep(before, after).Overlaps(target));
        }
    }
}
