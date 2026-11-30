using System;

namespace BetterRiskRewardLoot.Core;

internal enum LootRank { Common, Uncommon, Rare, Legendary, Mythic }

internal static class AffixCurve
{
    internal const int MaxAffixes = 12;

    private static double Factor(LootRank rarity, int affixes)
    {
        int n = Math.Min(MaxAffixes, Math.Max(0, affixes));
        return rarity switch
        {
            LootRank.Common or LootRank.Uncommon => Math.Max(0.50d, 1d - 0.05d * n),
            LootRank.Rare => 1d + 0.20d * n,
            LootRank.Legendary => 1d + 0.40d * n,
            LootRank.Mythic => 1d + 0.60d * n,
            _ => 1d
        };
    }

    internal static float Weight(LootRank rarity, float native, int affixes) =>
        Scale(rarity, native, affixes, float.MaxValue);

    internal static float Roll(LootRank rarity, float native, int affixes) =>
        Scale(rarity, native, affixes, 100f);

    private static float Scale(LootRank rarity, float native, int affixes, float ceiling)
    {
        if (!(native > 0f) || float.IsInfinity(native)) return native;
        double factor = Factor(rarity, affixes);
        return factor == 1d ? native : (float)Math.Min(ceiling, native * factor);
    }

    // The native world roller emits these internal, untranslated labels. Personal tables
    // use item names; callers must separately prove this call came from the world roller.
    internal static bool TryWorldRank(string message, out LootRank rarity)
    {
        switch (message)
        {
            case "Global Common": rarity = LootRank.Common; return true;
            case "Global Uncommon": rarity = LootRank.Uncommon; return true;
            case "Global Rare": rarity = LootRank.Rare; return true;
            case "Global Legendary": rarity = LootRank.Legendary; return true;
            case "Global Mythic": rarity = LootRank.Mythic; return true;
            default: rarity = default; return false;
        }
    }
}
