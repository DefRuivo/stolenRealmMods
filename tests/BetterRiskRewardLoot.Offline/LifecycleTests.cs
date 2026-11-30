using System;
using System.Collections.Generic;
using System.Threading;
using BetterRiskRewardLoot.Core;

internal static partial class Tests
{
    static partial void AddLifecycleTests(Dictionary<string, Action> tests)
    {
        tests.Add("distinct-affixes-per-enemy", () => {
            var c = new AffixCounter(); var a = new object(); var b = new object(); var guid = Guid.NewGuid();
            c.Add(a, new[] { guid, guid, Guid.Empty, Guid.NewGuid() });
            c.Add(a, new[] { Guid.NewGuid() });
            c.Add(b, new[] { guid });
            Must(c.Total == 3, "expected two unique on A and one on B; duplicate actor ignored");
        });
        tests.Add("all-distinct-affixes-count-even-past-twelve-on-one-enemy", () => {
            var c = new AffixCounter();
            var mods = new List<Guid>();
            for (int i = 0; i < 16; i++) mods.Add(Guid.NewGuid());
            mods.Add(mods[15]); mods.Add(Guid.Empty);
            var first = new object();
            c.Add(first, mods);
            Must(c.Total == 16, "all 16 distinct affixes on a single enemy count");
            c.Add(first, mods);
            c.Add(new object(), mods);
            Must(c.Total == 32, "same affixes on another eligible enemy count again");
        });
        tests.Add("victory-carries-the-full-affix-count-into-the-reward", () => {
            var flow = new RewardFlow(); var key = Identity(); var battle = new object();
            var actor = new object(); var entry = new object();
            flow.Begin(key, battle);
            var ticket = flow.Finish(key, battle, true, 32, new[] { actor });
            Must(ticket != null && flow.Bind(key, ticket, actor, entry), "reward binds");
            Must(flow.CountFor(key, actor, entry) == 32, "ticket keeps all 32 affixes");
        });
        tests.Add("victory-tags-only-the-exact-entry", () => {
            var flow = new RewardFlow(); var key = Identity(); var battle = new object();
            var actor = new object(); var teammate = new object(); var entry = new object();
            flow.Begin(key, battle);
            var grant = flow.Finish(key, battle, true, 6, new[] { actor });
            Must(grant != null && flow.Bind(key, grant, actor, entry), "victory grants a ticket");
            Equal(6, flow.CountFor(key, actor, entry));
            Equal(0, flow.CountFor(key, teammate, entry));
            Equal(0, flow.CountFor(key, actor, new object()));
        });
        tests.Add("one-new-entry-per-recipient", () => {
            var flow = new RewardFlow(); var key = Identity(); var battle = new object();
            var a = new object(); var b = new object(); var x = new object(); var y = new object();
            flow.Begin(key, battle);
            var grant = flow.Finish(key, battle, true, 4, new[] { a, b });
            Must(flow.Bind(key, grant, a, x), "A binds");
            Must(!flow.Bind(key, grant, a, y), "old progress for A must not get another bonus");
            Must(!flow.Bind(key, grant, b, x), "one entry cannot belong to two characters");
            Must(flow.Bind(key, grant, b, y), "B can still bind its entry");
            Equal(4, flow.CountFor(key, b, y));
        });
        tests.Add("no-reward-from-old-attempt-or-defeat", () => {
            var flow = new RewardFlow(); var key = Identity(); var old = new object(); var next = new object();
            flow.Begin(key, old); flow.Begin(key, next);
            var actor = new object();
            Must(flow.Finish(key, old, true, 12, new[] { actor }) == null, "wrong battle");
            Must(flow.Finish(key, next, false, 12, new[] { actor }) == null, "defeat");
            Must(flow.Finish(key, next, true, 12, new[] { actor }) == null, "defeat closes attempt");
        });
        tests.Add("same-battle-reference-new-attempt", () => {
            var flow = new RewardFlow(); var key = Identity(); var battle = new object(); var actor = new object(); var e = new object();
            flow.Begin(key, battle); flow.Begin(key, battle);
            var old = flow.Finish(key, battle, true, 1, new[] { actor });
            Must(flow.Bind(key, old, actor, e), "first attempt");
            Must(flow.Finish(key, battle, true, 9, new[] { actor }) == null, "duplicate result");
            Equal(1, flow.CountFor(key, actor, e));
            flow.Begin(key, battle);
            Equal(0, flow.CountFor(key, actor, e));
            Must(!flow.Bind(key, old, actor, new object()), "old ticket fails");
            var fresh = flow.Finish(key, battle, true, 2, new[] { actor });
            Must(!ReferenceEquals(old, fresh) && flow.Bind(key, fresh, actor, e), "retry creates a new grant");
            Equal(2, flow.CountFor(key, actor, e));
        });
        tests.Add("session-quest-and-root-are-not-interchangeable", () => {
            var flow = new RewardFlow(); var root = new object(); var quest = new object(); var battle = new object();
            var key = new BattleIdentity(root, quest, 12); var actor = new object(); var entry = new object();
            flow.Begin(key, battle);
            var grant = flow.Finish(key, battle, true, 3, new[] { actor });
            Must(flow.Bind(key, grant, actor, entry), "baseline grant");
            Equal(0, flow.CountFor(new BattleIdentity(root, quest, 13), actor, entry));
            Equal(0, flow.CountFor(new BattleIdentity(root, new object(), 12), actor, entry));
            Equal(0, flow.CountFor(new BattleIdentity(new object(), quest, 12), actor, entry));
            Equal(3, flow.CountFor(key, actor, entry));
            flow.Clear();
            Equal(0, flow.CountFor(key, actor, entry));
        });
        tests.Add("scope-nesting-thread-and-finally", () => {
            var pin = new object();
            Must(LocalScope<object>.Current == null, "clean start");
            using (LocalScope<object>.Push(pin))
            {
                Must(ReferenceEquals(pin, LocalScope<object>.Current), "outer scope");
                bool isolated = false;
                var worker = new Thread(() => isolated = LocalScope<object>.Current == null);
                worker.Start(); worker.Join();
                Must(isolated, "other thread did not inherit it");
                try
                {
                    using (LocalScope<object>.Push(null))
                    {
                        Must(LocalScope<object>.Current == null, "nested unrelated scope masks outer");
                        throw new ArgumentException("from vanilla");
                    }
                }
                catch (ArgumentException) { }
                Must(ReferenceEquals(pin, LocalScope<object>.Current), "restore on exception");
            }
            Must(LocalScope<object>.Current == null, "exit clean");
        });
    }

    private static BattleIdentity Identity() => new BattleIdentity(new object(), new object(), 1);
}
