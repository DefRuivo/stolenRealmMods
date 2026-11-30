using System;
using System.Collections;
using System.Collections.Generic;
using Burst2Flame;
using BetterRiskRewardLoot.Core;

namespace BetterRiskRewardLoot.Runtime;

internal static class RuntimeStatus
{
    internal static bool Ready { get; set; }
    internal static Func<bool> Enabled = () => true;
    internal static Action<string> Warn = _ => { };
    internal static Action<string> Detail = _ => { };
    internal static bool Active => Ready && Enabled();

    internal static void Fault(Exception ex)
    {
        try { Warn("BRRL: mantendo comportamento nativo: " + ex.GetType().Name + ": " + ex.Message); }
        catch { /* Diagnostics cannot interrupt the game. */ }
    }
}

internal static class BattleHooks
{
    private static readonly RewardFlow Flow = new RewardFlow();

    internal sealed class Pending
    {
        internal readonly RewardFlow.Victory Ticket;
        internal readonly List<CharacterLevelUpInfo> Queue;
        internal readonly int OldCount;
        internal Pending(RewardFlow.Victory ticket, List<CharacterLevelUpInfo> queue)
        { Ticket = ticket; Queue = queue; OldCount = queue.Count; }
    }

    private sealed class Window
    {
        internal readonly RoguelikeManager Manager;
        internal readonly CharacterLevelUpInfo Entry;
        internal Window(RoguelikeManager manager, CharacterLevelUpInfo entry) { Manager = manager; Entry = entry; }
    }

    private static bool TryIdentity(out Root root, out BattleIdentity identity)
    {
        var net = NetworkingManager.Instance;
        root = net?.NetworkManager?.Root;
        identity = default;
        // Co-op is supported: every peer rolls the reward for its own characters, so the
        // guard cannot depend on IsServer or on PlayingMultiplayer.
        if (!RuntimeStatus.Active || net == null || root == null ||
            !root.PlayingRoguelike || root.ObservableQuestData == null) return false;
        identity = new BattleIdentity(root, root.ObservableQuestData, net.SessionGeneration);
        return true;
    }

    internal static void Started(GameLogic __instance, bool __runOriginal)
    {
        if (!__runOriginal) return;
        try
        {
            if (TryIdentity(out var root, out var identity) && root.BattleCurrentlyActive &&
                ReferenceEquals(__instance, GameLogic.instance)) Flow.Begin(identity, __instance.CurrentBattle);
            else Flow.Clear();
        }
        catch (Exception ex) { Flow.Clear(); RuntimeStatus.Fault(ex); }
    }

    internal static void Result(bool victory, List<Character> roguelikeCharactersToLevel, bool __runOriginal, ref IEnumerator __result)
    {
        if (!__runOriginal || __result == null) return;
        try
        {
            if (!TryIdentity(out var root, out var identity) || root.BattleCurrentlyActive || root.FledBattle ||
                root.LastBattleWasVictory != victory) return;
            var game = GameLogic.instance;
            if (game == null) return;
            // The host takes its ticket from InitBattleAndStart; a co-op peer never runs that path,
            // because it only receives the battle state. Derive the ticket here for those peers.
            object key = game.CurrentBattle ?? (object)game;
            if (!Flow.IsAwaiting(identity, key))
            {
                var net = NetworkingManager.Instance;
                if (net == null || net.IsServer) return;
                Flow.Begin(identity, key);
                if (!Flow.IsAwaiting(identity, key)) return;
            }
            int n = victory && roguelikeCharactersToLevel != null && roguelikeCharactersToLevel.Count != 0 ? CountAffixes(game) : 0;
            var ticket = Flow.Finish(identity, key, victory, n, roguelikeCharactersToLevel);
            if (ticket == null) return;
            RuntimeStatus.Detail("BRRL: victoria com afixos=" + ticket.Affixes);
            __result = new RewardSequence(__result, ticket);
        }
        catch (Exception ex) { Flow.Clear(); RuntimeStatus.Fault(ex); }
    }

    private static int CountAffixes(GameLogic game)
    {
        var counter = new AffixCounter();
        foreach (var enemy in game.RewardedKills())
        {
            if (enemy == null || enemy.TeamIndex != 1 || enemy.IsSummon || enemy.CharacterType != CharacterType.Normal) continue;
            counter.Add(enemy, AffixIds(enemy.EnemyMods));
            if (counter.Total >= AffixCurve.MaxAffixes) break;
        }
        return counter.Total;
    }

    private static IEnumerable<Guid> AffixIds(List<EnemyMod> mods)
    {
        if (mods == null) yield break;
        foreach (var mod in mods) if (mod != null) yield return mod.Guid;
    }

    private sealed class RewardSequence : IEnumerator, IDisposable
    {
        private readonly IEnumerator original;
        private readonly RewardFlow.Victory ticket;
        private bool completed;
        internal RewardSequence(IEnumerator original, RewardFlow.Victory ticket) { this.original = original; this.ticket = ticket; }
        public object Current => original.Current;
        public bool MoveNext()
        {
            using (LocalScope<RewardFlow.Victory>.Push(ticket))
            {
                try { var more = original.MoveNext(); if (!more) completed = true; return more; }
                catch { Flow.Cancel(ticket); throw; }
            }
        }
        public void Reset() => original.Reset();
        public void Dispose()
        {
            if (!completed) Flow.Cancel(ticket);
            (original as IDisposable)?.Dispose();
        }
    }

    internal static void BeforeEnqueue(RoguelikeManager __instance, Character character, bool isReroll, int forcedTier, bool immediateShow, out Pending __state)
    {
        __state = null;
        var ticket = LocalScope<RewardFlow.Victory>.Current;
        if (ticket == null || isReroll || forcedTier != -1 || immediateShow) return;
        try
        {
            if (character == null || !character.Owned || !character.IsRoguelikeCharacter ||
                !TryIdentity(out var root, out var id) || root.BattleCurrentlyActive || !root.LastBattleWasVictory ||
                !Flow.CanBind(id, ticket, character)) return;
            var queue = __instance.CharactersWaitingForLevelUp;
            if (queue != null) __state = new Pending(ticket, queue);
        }
        catch (Exception ex) { RuntimeStatus.Fault(ex); }
    }

    internal static void AfterEnqueue(RoguelikeManager __instance, Character character, bool __runOriginal, Pending __state)
    {
        if (!__runOriginal || __state == null) return;
        try
        {
            if (!TryIdentity(out var root, out var id) || root.BattleCurrentlyActive || !root.LastBattleWasVictory) return;
            var queue = __instance.CharactersWaitingForLevelUp;
            if (!ReferenceEquals(queue, __state.Queue) || queue.Count <= __state.OldCount) return;
            // If several entries were appended, only the final one is for the freshly earned level.
            var entry = queue[queue.Count - 1];
            if (entry != null && !entry.IsReroll && ReferenceEquals(entry.Character, character))
                Flow.Bind(id, __state.Ticket, character, entry);
        }
        catch (Exception ex) { RuntimeStatus.Fault(ex); }
    }

    internal static void BeforeWindow(RoguelikeManager __instance, CharacterLevelUpInfo characterLevelUpInfo, out IDisposable __state)
    {
        Window value = null;
        if (characterLevelUpInfo != null && !characterLevelUpInfo.IsReroll)
            value = new Window(__instance, characterLevelUpInfo);
        // A nested window, including a reroll, must not inherit the previous entry.
        __state = LocalScope<Window>.Push(value);
    }

    internal static Exception AfterWindow(Exception __exception, IDisposable __state)
    { __state?.Dispose(); return __exception; }

    internal static int AffixesFor(RoguelikeManager manager, Character recipient)
    {
        var window = LocalScope<Window>.Current;
        if (window == null || !ReferenceEquals(window.Manager, manager) || !ReferenceEquals(window.Entry.Character, recipient)) return 0;
        try
        {
            if (recipient == null || !recipient.Owned || !TryIdentity(out var root, out var id) ||
                root.BattleCurrentlyActive || !root.LastBattleWasVictory || root.FledBattle) return 0;
            return Flow.CountFor(id, recipient, window.Entry);
        }
        catch (Exception ex) { RuntimeStatus.Fault(ex); return 0; }
    }
}

internal static class RarityHooks
{
    private sealed class RollContext
    {
        internal readonly int Affixes;
        internal readonly bool Boss;
        internal RollContext(int affixes, bool boss) { Affixes = affixes; Boss = boss; }
    }
    private sealed class PersonalRoll { internal static readonly PersonalRoll Marker = new PersonalRoll(); }

    // This replacement call is inside PopulateItemChoices, before it merges special/familiar drops.
    internal static List<Item> ItemChoices(RoguelikeManager manager, int level, Character recipient, CharacterInfo boss)
    {
        int count = BattleHooks.AffixesFor(manager, recipient);
        if (count == 0 && LocalScope<RollContext>.Current == null) return manager.GetItemChoices(level, recipient, boss);
        var context = count == 0 ? null : new RollContext(count, boss != null);
        using (LocalScope<RollContext>.Push(context)) return manager.GetItemChoices(level, recipient, boss);
    }

    internal static void WorldRoll(ref float percentage, string message)
    {
        var context = LocalScope<RollContext>.Current;
        if (context != null && LocalScope<PersonalRoll>.Current == null && AffixCurve.TryWorldRank(message, out var rarity))
            percentage = AffixCurve.Roll(rarity, percentage, context.Affixes);
    }

    internal static void PersonalChance(ItemLootChance __instance, ref float __result)
    {
        var context = LocalScope<RollContext>.Current;
        if (context == null || !context.Boss) return;
        try
        {
            var info = __instance.ItemInfo;
            if (info != null) __result = AffixCurve.Weight((LootRank)info.Rarity, __result, context.Affixes);
        }
        catch (Exception ex) { RuntimeStatus.Fault(ex); }
    }

    // The Random/float/string overload accepts personal item names and delegates to the
    // float/string overload when its RNG is null: do not classify those names as world tags.
    internal static void BeforePersonalRoll(out IDisposable __state) =>
        __state = LocalScope<RollContext>.Current == null ? null : LocalScope<PersonalRoll>.Push(PersonalRoll.Marker);

    internal static Exception AfterPersonalRoll(Exception __exception, IDisposable __state)
    { __state?.Dispose(); return __exception; }

    internal static ChanceByQuality WeightedChance(List<ChanceByQuality> items, Func<ChanceByQuality, float> getWeight, Random rand)
    {
        var context = LocalScope<RollContext>.Current;
        if (context == null) return Game.RandomBasedOnWeight(items, getWeight, rand);
        return Game.RandomBasedOnWeight(items, item => AffixCurve.Weight((LootRank)item.rarity, getWeight(item), context.Affixes), rand);
    }
}
