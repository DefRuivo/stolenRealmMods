#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace RoguelikeBetterTreasure.Core;

internal enum Rank { Common, Uncommon, Rare, Legendary, Mythic }

internal static class TreasureRules
{
    internal static bool InScope(bool roguelike, bool treasure, bool mainEvent, bool initialized) =>
        roguelike && treasure && mainEvent && !initialized;

    internal static bool TryImprove<T>(IReadOnlyList<T> items, Func<T, Rank?> rank, Func<T, Rank, T?> pick,
        out T[]? result) where T : class?
    {
        result = null;
        var ranks = new Rank?[items.Count];
        bool hasEquipment = false, hasPremium = false;
        for (int i = 0; i < items.Count; i++)
        {
            ranks[i] = rank(items[i]);
            hasEquipment |= ranks[i].HasValue;
            hasPremium |= AtLeast(ranks[i], Rank.Legendary);
        }
        if (!hasEquipment) return true;

        T[]? planned = null;
        // Prefer promoting a low slot that would already need replacement, then try a rare one.
        int promoted = -1;
        if (!hasPremium)
        {
            for (int pass = 0; pass < 2 && promoted < 0; pass++)
                for (int i = 0; i < ranks.Length; i++)
                {
                    if (!ranks[i].HasValue || (ranks[i] == Rank.Rare) != (pass == 1)) continue;
                    T? chosen = pick(items[i], Rank.Legendary);
                    if (chosen == null || !AtLeast(rank(chosen), Rank.Legendary)) continue;
                    (planned ??= items.ToArray())[i] = chosen;
                    promoted = i;
                    break;
                }
            if (promoted < 0) return false;
        }

        for (int i = 0; i < ranks.Length; i++)
        {
            if (i == promoted || !ranks[i].HasValue || AtLeast(ranks[i], Rank.Rare)) continue;
            T? chosen = pick(items[i], Rank.Rare);
            if (chosen == null || !AtLeast(rank(chosen), Rank.Rare)) return false;
            (planned ??= items.ToArray())[i] = chosen;
        }
        result = planned;
        return true;
    }

    private static bool AtLeast(Rank? quality, Rank minimum) => quality.HasValue &&
        quality.Value >= minimum && quality.Value <= Rank.Mythic;

    // Early chests may give one legendary before the global loot unlock; do not bypass per-item
    // minimum levels, or the normal mythic unlock. Neither world loot nor the event asset is edited.
    internal static T[] Pool<T>(IEnumerable<T> items, int level, int legendaryUnlock, Rank minimum,
        Func<T, Rank> rank, Func<T, int> assetMin, Func<T, bool> nativeEligible)
    {
        var matching = items.Where(i => AtLeast(rank(i), minimum)).ToArray();
        var native = matching.Where(nativeEligible).ToArray();
        if (native.Length != 0 || minimum != Rank.Legendary || level >= legendaryUnlock) return native;
        return matching.Where(i => rank(i) == Rank.Legendary && assetMin(i) <= level).ToArray();
    }
}