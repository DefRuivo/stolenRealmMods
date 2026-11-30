using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace BetterRiskRewardLoot.Core;

internal readonly struct BattleIdentity
{
    private readonly object root, quest;
    private readonly int generation;
    internal BattleIdentity(object root, object quest, int generation)
    { this.root = root; this.quest = quest; this.generation = generation; }

    internal bool Valid => root != null && quest != null;
    internal bool Matches(BattleIdentity other) => Valid && generation == other.generation &&
        ReferenceEquals(root, other.root) && ReferenceEquals(quest, other.quest);
}

internal sealed class RefComparer : IEqualityComparer<object>
{
    internal static readonly RefComparer Instance = new RefComparer();
    public new bool Equals(object a, object b) => ReferenceEquals(a, b);
    public int GetHashCode(object subject) => RuntimeHelpers.GetHashCode(subject);
}

internal sealed class AffixCounter
{
    private readonly HashSet<object> enemies = new HashSet<object>(RefComparer.Instance);
    internal int Total { get; private set; }
    internal void Add(object actor, IEnumerable<Guid> affixes)
    {
        if (actor == null || affixes == null || Total >= AffixCurve.MaxAffixes || !enemies.Add(actor)) return;
        var unique = new HashSet<Guid>();
        foreach (Guid affix in affixes)
        {
            if (affix == Guid.Empty || !unique.Add(affix)) continue;
            if (++Total == AffixCurve.MaxAffixes) break;
        }
    }
}

internal sealed class RewardFlow
{
    internal sealed class Victory
    {
        internal readonly int Affixes;
        internal readonly HashSet<object> Eligible = new HashSet<object>(RefComparer.Instance);
        internal Victory(int affixes, IEnumerable<object> recipients)
        {
            Affixes = Math.Min(AffixCurve.MaxAffixes, affixes);
            foreach (object recipient in recipients) if (recipient != null) Eligible.Add(recipient);
        }
    }

    private BattleIdentity identity;
    private object battle;
    private bool awaitingResult;
    private Victory granted;
    private readonly Dictionary<object, object> entries = new Dictionary<object, object>(RefComparer.Instance);

    internal void Begin(BattleIdentity context, object battle)
    {
        if (IsAwaiting(context, battle)) return;
        Clear();
        if (!context.Valid || battle == null) return;
        identity = context;
        this.battle = battle;
        awaitingResult = true;
    }

    internal bool IsAwaiting(BattleIdentity context, object observedBattle) => awaitingResult &&
        identity.Matches(context) && ReferenceEquals(battle, observedBattle);

    internal Victory Finish(BattleIdentity context, object battle, bool won, int affixes, IEnumerable<object> recipients)
    {
        if (!IsAwaiting(context, battle)) return null;
        awaitingResult = false;
        this.battle = null;
        if (!won || affixes <= 0 || recipients == null) return null;
        var ticket = new Victory(affixes, recipients);
        if (ticket.Eligible.Count == 0) return null;
        return granted = ticket;
    }

    internal bool CanBind(BattleIdentity context, Victory victory, object character) =>
        victory != null && ReferenceEquals(granted, victory) && identity.Matches(context) &&
        character != null && victory.Eligible.Contains(character);

    internal bool Bind(BattleIdentity context, Victory victory, object character, object entry)
    {
        if (entry == null || !CanBind(context, victory, character) || entries.ContainsKey(entry)) return false;
        entries.Add(entry, character);
        victory.Eligible.Remove(character);
        return true;
    }

    internal int CountFor(BattleIdentity context, object character, object entry) =>
        granted != null && identity.Matches(context) && entry != null &&
        entries.TryGetValue(entry, out object recipient) && ReferenceEquals(recipient, character) ? granted.Affixes : 0;

    internal void Cancel(Victory victory)
    {
        if (victory != null && ReferenceEquals(granted, victory)) Clear();
    }

    internal void Clear()
    {
        identity = default;
        awaitingResult = false;
        battle = null;
        granted = null;
        entries.Clear();
    }
}

internal static class LocalScope<T> where T : class
{
    [ThreadStatic] private static T current;
    internal static T Current => current;
    internal static IDisposable Push(T next)
    {
        var lease = new Lease(current);
        current = next;
        return lease;
    }

    private sealed class Lease : IDisposable
    {
        private readonly T previous;
        private bool disposed;
        internal Lease(T previous) { this.previous = previous; }
        public void Dispose()
        {
            if (disposed) return;
            current = previous;
            disposed = true;
        }
    }
}
