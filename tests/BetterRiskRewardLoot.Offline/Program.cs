using System;
using System.Collections.Generic;
using System.Linq;
using BetterRiskRewardLoot.Core;

internal static partial class Tests
{
    private static int Main(string[] args)
    {
        var tests = new Dictionary<string, Action>
        {
            ["vanilla-no-affixes"] = () => {
                foreach (LootRank rank in Enum.GetValues<LootRank>())
                    Equal(105f, AffixCurve.Weight(rank, 105f, 0));
                Equal(0.05f, AffixCurve.Roll(LootRank.Mythic, 0.05f, -1));
            },
            ["common-and-uncommon-decrease"] = () => {
                Equal(3.5f, AffixCurve.Roll(LootRank.Common, 5f, 6));
                Equal(3.5f, AffixCurve.Roll(LootRank.Uncommon, 5f, 6));
            },
            ["rare-legendary-mythic-increase"] = () => {
                Equal(2.2f, AffixCurve.Roll(LootRank.Rare, 1f, 6));
                Equal(0.68f, AffixCurve.Roll(LootRank.Legendary, 0.2f, 6));
                Equal(0.23f, AffixCurve.Roll(LootRank.Mythic, 0.05f, 6));
            },
            ["treasure-find-is-kept"] = () => Equal(0.46f, AffixCurve.Roll(LootRank.Mythic, 0.1f, 6)),
            ["no-new-rarity-or-drop"] = () => {
                Equal(0f, AffixCurve.Roll(LootRank.Mythic, 0f, 12));
                Equal(7f, AffixCurve.Weight((LootRank)42, 7f, 12));
                Equal(-1f, AffixCurve.Weight(LootRank.Rare, -1f, 12));
                Must(float.IsNaN(AffixCurve.Weight(LootRank.Rare, float.NaN, 12)), "NaN unchanged");
            },
            ["rarity-rolls-keep-scaling-past-the-old-count-cap"] = () => {
                Equal(3.4f, AffixCurve.Roll(LootRank.Rare, 1f, 12));
                Equal(4.2f, AffixCurve.Roll(LootRank.Rare, 1f, 16));
                Equal(1.48f, AffixCurve.Roll(LootRank.Legendary, 0.2f, 16));
                Equal(0.53f, AffixCurve.Roll(LootRank.Mythic, 0.05f, 16));
                Equal(1.01f, AffixCurve.Roll(LootRank.Mythic, 0.05f, 32));
            },
            ["roll-ceiling-and-common-floor-do-not-cap-rare-weights"] = () => {
                Equal(100f, AffixCurve.Roll(LootRank.Mythic, 50f, 90));
                Equal(2750f, AffixCurve.Weight(LootRank.Mythic, 50f, 90));
                Equal(2.5f, AffixCurve.Weight(LootRank.Common, 5f, 90));
                Equal(2.5f, AffixCurve.Roll(LootRank.Uncommon, 5f, int.MaxValue));
                Equal(100f, AffixCurve.Roll(LootRank.Mythic, 0.05f, int.MaxValue));
            },
            ["exact-native-world-tags"] = () => {
                Must(AffixCurve.TryWorldRank("Global Rare", out var rarity) && rarity == LootRank.Rare, "native world tag");
                foreach (string tag in new[] { null, "Rare", "Unassigned Rare", "Said: Global Rare", "Global Raro", "global Rare", "Global Rare " })
                    Must(!AffixCurve.TryWorldRank(tag, out _), "unexpected tag selected: " + tag);
            }
        };
        AddLifecycleTests(tests);
        AddAdapterTests(tests);
        int run = 0, failed = 0;
        foreach (var pair in tests.Where(pair => args.Length == 0 || args.Contains(pair.Key)))
        {
            ++run;
            try { pair.Value(); Console.WriteLine("PASS " + pair.Key); }
            catch (Exception ex) { ++failed; Console.WriteLine("FAIL " + pair.Key + ": " + ex.Message); }
        }
        if (run == 0 || (args.Length != 0 && args.Distinct().Count() != run)) return 2;
        Console.WriteLine($"RESULT {run - failed}/{run}");
        return failed == 0 ? 0 : 1;
    }

    static partial void AddLifecycleTests(Dictionary<string, Action> tests);
    static partial void AddAdapterTests(Dictionary<string, Action> tests);
    private static void Must(bool condition, string failure)
    {
        if (!condition) throw new InvalidOperationException(failure);
    }
    private static void Equal(float expected, float got) =>
        Must(Math.Abs(expected - got) < 0.0001f, $"expected {expected}, got {got}");
}
