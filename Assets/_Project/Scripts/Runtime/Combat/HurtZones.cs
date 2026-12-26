using UnityEngine;

namespace PutMastera.Combat
{
    /// <summary>
    /// Зоны тела, по которым можно попасть (этап 10В): ноги, корпус, голова — один хёртбокс, разрезанный по высоте.
    /// Доли высоты — из FighterStats (замерены по костям боевой стойки и приседа). В прыжке зоны едут вместе с бойцом.
    /// </summary>
    public readonly struct HurtZones
    {
        public readonly CombatBox Whole;
        public readonly CombatBox Legs;
        public readonly CombatBox Body;
        public readonly CombatBox Head;

        public HurtZones(float x, float bottom, float halfWidth, float height, float bodyFrom, float headFrom)
        {
            var legsTop = height * Mathf.Clamp01(bodyFrom);
            var bodyTop = height * Mathf.Clamp(headFrom, Mathf.Clamp01(bodyFrom), 1f);
            Whole = CombatBox.FromBottom(x, bottom, halfWidth, height);
            Legs = CombatBox.FromBottom(x, bottom, halfWidth, legsTop);
            Body = CombatBox.FromBottom(x, bottom + legsTop, halfWidth, bodyTop - legsTop);
            Head = CombatBox.FromBottom(x, bottom + bodyTop, halfWidth, height - bodyTop);
        }

        public CombatBox this[HitZone zone] => zone == HitZone.Head ? Head : zone == HitZone.Body ? Body : Legs;
    }

    /// <summary>Логический контакт удара: какая зона, где точка контакта (центр пересечения с этой зоной).</summary>
    public readonly struct HitContact
    {
        public readonly HitZone Zone;
        public readonly Vector2 Point;

        public HitContact(HitZone zone, Vector2 point)
        {
            Zone = zone;
            Point = point;
        }
    }

    public static class HitZoneRules
    {
        /// <summary>
        /// Контакт хитбокса с зонами: зона — с наибольшей площадью пересечения (при равенстве — выше по телу),
        /// точка — центр пересечения. false — не достаёт.
        /// </summary>
        public static bool TryContact(CombatBox hitbox, in HurtZones zones, out HitContact contact)
        {
            contact = default;
            if (!hitbox.Overlaps(zones.Whole))
                return false;

            var best = -1f;
            foreach (var zone in new[] { HitZone.Head, HitZone.Body, HitZone.Legs })
            {
                var area = OverlapArea(hitbox, zones[zone], out var center);
                if (area > best + 1e-6f)
                {
                    best = area;
                    contact = new HitContact(zone, center);
                }
            }

            return best > 0f;
        }

        /// <summary>«След» хитбокса между двумя логическими кадрами — чтобы быстрый удар не проскочил цель.</summary>
        public static CombatBox Sweep(CombatBox previous, CombatBox current)
        {
            var min = Vector2.Min(previous.Center - previous.HalfSize, current.Center - current.HalfSize);
            var max = Vector2.Max(previous.Center + previous.HalfSize, current.Center + current.HalfSize);
            return new CombatBox((min + max) * 0.5f, (max - min) * 0.5f);
        }

        public static float OverlapArea(CombatBox a, CombatBox b, out Vector2 center)
        {
            var min = Vector2.Max(a.Center - a.HalfSize, b.Center - b.HalfSize);
            var max = Vector2.Min(a.Center + a.HalfSize, b.Center + b.HalfSize);
            center = (min + max) * 0.5f;
            var size = max - min;
            return size.x > 0f && size.y > 0f ? size.x * size.y : 0f;
        }
    }
}
