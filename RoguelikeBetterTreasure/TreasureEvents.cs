using System;
using System.Collections.Generic;
using System.Linq;
using Burst2Flame;
using MapNodeSystem;
using RoguelikeBetterTreasure.Core;

namespace RoguelikeBetterTreasure;

internal static class TreasureEvents
{
    // This is the game's event initializer, not the world loot table or the network grant.
    // The native method is called on every peer and also initializes minor/chained events.
    internal static void Prefix(ObservableRoomData observableRoomData, PartyEvent partyEvent, NodeType nodeType, out bool __state)
    {
        __state = false;
        try
        {
            if (!Plugin.Active || !UnityEngine.Application.isPlaying || observableRoomData == null || partyEvent == null) return;
            bool main = Guid.TryParse(observableRoomData.MainEventGuidString, out Guid id) && id == partyEvent.Id;
            __state = TreasureRules.InScope(Game.Instance?.RoguelikeModeActive == true,
                nodeType == NodeType.Treasure && observableRoomData.NodeType == NodeType.Treasure, main,
                EventWindow.EventGuidInitList.Contains(partyEvent.Id.ToString()));
        }
        catch (Exception ex) { Plugin.Warn("scope check failed: " + ex.Message); }
    }

    internal static void Postfix(ObservableRoomData observableRoomData, PartyEvent partyEvent, bool __state, bool __runOriginal)
    {
        if (!__state || !__runOriginal || !Plugin.Active) return;
        try
        {
            // Native event equipment uses the first party member's level, not the difficulty index.
            int level = RoguelikeManager.RoguelikeBattleLevel;
            if (level < 1) return;
            var rng = new Random(unchecked(observableRoomData.EventRandomSeed * 397 ^ partyEvent.Id.GetHashCode()));
            foreach (var option in partyEvent.eventOptions)
                foreach (var action in option.eventActions)
                    foreach (var effect in action.GetEventActionEffects())
                        if (effect.giveItems && effect.rolledItems != null)
                            Improve(effect, level, rng, partyEvent.EventName);
        }
        catch (Exception ex) { Plugin.Warn("could not upgrade Treasure equipment: " + ex.Message); }
    }

    private static Rank? GearRank(ItemInfo? item) => item != null && item.IsEquippable ? (Rank)item.Rarity : null;

    private static ItemInfo? Pick(ItemInfo from, Rank minimum, int level, Random rng)
    {
        var settings = GlobalSettingsManager.instance.globalSettings;
        var matching = Game.Instance.WorldLootItems.Where(i => i != null && i.IsEquippable && i.ItemType == from.ItemType);
        var pool = TreasureRules.Pool(matching, level, settings.minLevelForLegendaries, minimum,
            i => (Rank)i.Rarity, i => i.MinLevel, i => i.MeetsLevelReqs(level));
        if (pool.Length == 0) return null;
        var tiers = new HashSet<ItemQuality>(pool.Select(i => i.Rarity));
        var weights = settings.UnassignedItemChancePercentage.Where(x => tiers.Contains(x.rarity) &&
            x.chance > 0f && !float.IsInfinity(x.chance)).ToList();
        if (weights.Count > 0)
        {
            ItemQuality tier = Game.RandomBasedOnWeight(weights, x => x.chance, rng).rarity;
            return LootTable.GetRandomItemWithTypesWeightedEqually(pool.Where(i => i.Rarity == tier).ToList(), rng);
        }
        return LootTable.GetRandomItemWithTypesWeightedEqually(pool.ToList(), rng);
    }

    private static void Improve(EventActionEffects effect, int level, Random rng, string eventName)
    {
        var old = effect.rolledItems;
        var definitions = old.Select(i => i?.ItemInfo).ToArray();
        if (!TreasureRules.TryImprove<ItemInfo?>(definitions, GearRank, (i, minimum) => i == null ? null : Pick(i, minimum, level, rng),
            out var plan))
        {
            Plugin.Warn("no complete equipment upgrade in the loaded catalog for " + eventName);
            return;
        }
        if (plan == null) return;

        var next = new List<Item>(old);
        var randomState = UnityEngine.Random.state;
        try
        {
            for (int i = 0; i < plan.Length; i++)
            {
                if (ReferenceEquals(plan[i], definitions[i])) continue;
                var source = old[i];
                var template = plan[i] ?? throw new InvalidOperationException("empty equipment replacement");
                var item = GameLogic.instance.CreateItem(template, source.EffectiveLevel, level, source.numStacks);
                if (item == null || item.ItemInfo != template || item.EffectiveLevel != source.EffectiveLevel ||
                    item.numStacks != source.numStacks) throw new InvalidOperationException("native gear creation failed");
                next[i] = item;
            }
        }
        finally { UnityEngine.Random.state = randomState; }
        // Preview and award both read this runtime list. Publish only after the whole list is ready.
        effect.rolledItems = next;
        Plugin.Detail(eventName + " -> " + string.Join(", ", next.Where(i => GearRank(i?.ItemInfo).HasValue).Select(i => i.ItemInfo.Rarity)));
    }
}