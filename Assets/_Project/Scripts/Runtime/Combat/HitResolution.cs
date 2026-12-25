namespace PutMastera.Combat
{
    /// <summary>Правила одновременных попаданий.</summary>
    public static class HitResolution
    {
        /// <summary>
        /// Оба удара достали в одном кадре: более тяжёлый побеждает, равные — размен (бьют оба).
        /// </summary>
        public static (bool aHits, bool bHits) ResolveTrade(bool aConnects, AttackWeight aWeight, bool bConnects, AttackWeight bWeight)
        {
            if (!aConnects || !bConnects)
                return (aConnects, bConnects);
            if (aWeight > bWeight)
                return (true, false);
            if (bWeight > aWeight)
                return (false, true);
            return (true, true);
        }
    }
}
