using System;
using System.Collections;
using System.Collections.Generic;
using BetterRiskRewardLoot.Runtime;

internal static partial class Tests
{
    private sealed class Fixture
    {
        internal readonly RoguelikeManager Manager = new RoguelikeManager();
        internal readonly Character Hero = new Character { Owned = true, IsRoguelikeCharacter = true };
        internal readonly Root Root;
        internal Fixture()
        {
            RuntimeStatus.Ready = true;
            NetworkingManager.Instance = new NetworkingManager { SessionGeneration = 10 };
            GameLogic.instance = new GameLogic();
            Root = NetworkingManager.Instance.NetworkManager.Root;
        }
        internal void Load(int mods)
        {
            Root.BattleCurrentlyActive = true;
            GameLogic.instance.Enemies.Clear();
            var shared = Guid.NewGuid();
            var good = new Character { IsAI = true, TeamIndex = 1, IsDead = true };
            for (int i = 0; i < mods; i++) good.EnemyMods.Add(new EnemyMod { Guid = i == 0 ? shared : Guid.NewGuid() });
            if (mods > 0) good.EnemyMods.Add(new EnemyMod { Guid = shared });
            GameLogic.instance.Enemies.Add(good);
            foreach (var bad in new[] {
                new Character { IsAI = true, TeamIndex = 1, IsDead = true, IsSummon = true },
                new Character { IsAI = true, TeamIndex = 1, IsDead = false },
                new Character { IsAI = true, TeamIndex = 1, IsDead = true, DespawnedNoRewards = true },
                new Character { IsAI = true, TeamIndex = 1, IsDead = true, CharacterType = CharacterType.Destructable },
                new Character { IsAI = true, TeamIndex = 2, IsDead = true }
            })
            {
                for (int i = 0; i < 12; ++i) bad.EnemyMods.Add(new EnemyMod { Guid = Guid.NewGuid() });
                GameLogic.instance.Enemies.Add(bad);
            }
        }
        internal void Start(int mods)
        {
            Load(mods);
            BattleHooks.Started(GameLogic.instance, true);
        }
        internal IEnumerator Result(bool victory, IEnumerator native, bool ran = true)
        {
            Root.BattleCurrentlyActive = false;
            Root.LastBattleWasVictory = victory;
            BattleHooks.Result(victory, new List<Character> { Hero }, ran, ref native);
            return native;
        }
        internal CharacterLevelUpInfo Append(bool reroll = false, int count = 1, bool ran = true)
        {
            BattleHooks.BeforeEnqueue(Manager, Hero, reroll, -1, false, out var state);
            for (int i = 0; i < count; ++i) Manager.CharactersWaitingForLevelUp.Add(new CharacterLevelUpInfo { Character = Hero, IsReroll = reroll });
            BattleHooks.AfterEnqueue(Manager, Hero, ran, state);
            return Manager.CharactersWaitingForLevelUp[^1];
        }
        internal float Offer(CharacterLevelUpInfo entry, string tag = "Global Rare", Character recipient = null)
        {
            float observed = -1f;
            Manager.ItemChoices = (level, owner, boss) => {
                float chance = 1f;
                RarityHooks.WorldRoll(ref chance, tag);
                observed = chance;
                return new List<Item>();
            };
            BattleHooks.BeforeWindow(Manager, entry, out var state);
            try { RarityHooks.ItemChoices(Manager, 7, recipient ?? Hero, null); }
            finally { BattleHooks.AfterWindow(null, state); }
            return observed;
        }
    }

    private static IEnumerator EnqueueAfterWait(Action enqueue)
    {
        yield return "native-yield";
        enqueue();
    }

    private static CharacterLevelUpInfo Earn(Fixture f, int mods)
    {
        f.Start(mods);
        CharacterLevelUpInfo earned = null;
        var seq = f.Result(true, EnqueueAfterWait(() => earned = f.Append()));
        Must(seq.MoveNext() && (string)seq.Current == "native-yield" && !seq.MoveNext(), "sequence forwards native yield and exhaustion");
        return earned;
    }

    static partial void AddAdapterTests(Dictionary<string, Action> tests)
    {
        tests.Add("one-enemy-with-sixteen-affixes-boosts-the-native-reward", () => {
            var f = new Fixture();
            Equal(4.2f, f.Offer(Earn(f, 16)));
        });
        tests.Add("enemies-after-the-old-limit-still-contribute-to-the-native-reward", () => {
            var f = new Fixture(); f.Start(16);
            var second = new Character { IsAI = true, TeamIndex = 1, IsDead = true };
            second.EnemyMods.Add(new EnemyMod { Guid = GameLogic.instance.Enemies[0].EnemyMods[0].Guid });
            GameLogic.instance.Enemies.Add(second);
            CharacterLevelUpInfo earned = null;
            var seq = f.Result(true, EnqueueAfterWait(() => earned = f.Append()));
            Must(seq.MoveNext() && !seq.MoveNext(), "native result finishes");
            Equal(4.4f, f.Offer(earned));
        });
        tests.Add("native-queue-coroutine-scopes-victory", () => {
            var f = new Fixture(); f.Start(6); CharacterLevelUpInfo earned = null;
            var seq = f.Result(true, EnqueueAfterWait(() => earned = f.Append(count: 2)));
            Must(seq.MoveNext() && (string)seq.Current == "native-yield", "forward yield unchanged");
            var unrelated = f.Append();
            Must(!seq.MoveNext(), "forward exhaustion");
            Equal(1, f.Offer(unrelated));
            Equal(1, f.Offer(f.Manager.CharactersWaitingForLevelUp[1]));
            Equal(2.2f, f.Offer(earned));
            Equal(1, f.Offer(earned, recipient: new Character { Owned = true }));
            Equal(1, f.Offer(f.Append(reroll: true)));
        });
        tests.Add("scope-does-not-escape-next-battle-or-session", () => {
            var f = new Fixture(); var earned = Earn(f, 6);
            Equal(2.2f, f.Offer(earned));
            f.Root.LastBattleWasVictory = false;
            Equal(1, f.Offer(earned));
            f.Root.LastBattleWasVictory = true;
            NetworkingManager.Instance.SessionGeneration++;
            Equal(1, f.Offer(earned));
            f.Start(2);
            Equal(1, f.Offer(earned));
        });
        tests.Add("skipped-native-result-cannot-tag-a-replacement-iterator", () => {
            var f = new Fixture(); f.Start(5);
            CharacterLevelUpInfo synthetic = null;
            var replacement = EnqueueAfterWait(() => synthetic = f.Append());
            var notNative = f.Result(true, replacement, ran: false);
            Must(notNative.MoveNext() && !notNative.MoveNext(), "foreign sequence still executes as supplied");
            Equal(1f, f.Offer(synthetic));
            Must(ReferenceEquals(replacement, notNative), "a skipped result is not wrapped");

            CharacterLevelUpInfo earned = null;
            var native = f.Result(true, EnqueueAfterWait(() => earned = f.Append()));
            Must(native.MoveNext() && !native.MoveNext(), "real result still executes");
            Equal(2f, f.Offer(earned));
            Equal(1f, f.Offer(synthetic));
        });
        tests.Add("vanilla-on-defeat-zero-campaign-and-skipped-enqueue", () => {
            foreach (int i in new[] { 0, 1, 2, 3 })
            {
                var f = new Fixture();
                if (i == 2) f.Root.PlayingRoguelike = false;
                f.Start(i == 0 ? 0 : 6);
                CharacterLevelUpInfo entry = null;
                var seq = f.Result(i != 1, EnqueueAfterWait(() => entry = f.Append(ran: i != 3)));
                seq.MoveNext(); seq.MoveNext();
                Equal(1, f.Offer(entry));
            }
        });
        tests.Add("coop-host-with-multiplayer-flag-still-scales", () => {
            var f = new Fixture(); f.Root.PlayingMultiplayer = true; f.Start(6);
            CharacterLevelUpInfo earned = null;
            var seq = f.Result(true, EnqueueAfterWait(() => earned = f.Append()), ran: true);
            Must(seq.MoveNext() && !seq.MoveNext(), "host sequence still runs");
            f.Root.PlayingMultiplayer = false;
            Equal(2.2f, f.Offer(earned));
        });
        tests.Add("coop-client-derives-ticket-without-native-battle-start", () => {
            var f = new Fixture();
            NetworkingManager.Instance.IsServer = false;
            f.Root.PlayingMultiplayer = true;
            f.Load(6);                       // a peer only receives the battle state
            CharacterLevelUpInfo earned = null;
            var seq = f.Result(true, EnqueueAfterWait(() => earned = f.Append()));
            Must(seq.MoveNext() && !seq.MoveNext(), "peer sequence runs");
            Equal(2.2f, f.Offer(earned));
            // A later, unrelated entry of the same peer stays vanilla.
            f.Root.PlayingMultiplayer = false;
            Equal(1, f.Offer(f.Append()));
        });
        tests.Add("coop-host-without-native-battle-start-does-not-invent-ticket", () => {
            var f = new Fixture(); f.Load(6);
            CharacterLevelUpInfo earned = null;
            var seq = f.Result(true, EnqueueAfterWait(() => earned = f.Append()));
            Must(seq.MoveNext() && !seq.MoveNext(), "host sequence runs");
            Equal(1, f.Offer(earned));
        });
        tests.Add("native-world-personal-and-fallback-remain-distinct", () => {
            var f = new Fixture(); var earned = Earn(f, 6);
            var rare = new ChanceByQuality { rarity = ItemQuality.Rare, chance = 1f };
            var common = new ChanceByQuality { rarity = ItemQuality.Uncommon, chance = 2f };
            var source = new List<ChanceByQuality> { common, rare };
            var personal = new ItemLootChance { ItemInfo = new ItemInfo { Rarity = ItemQuality.Legendary } };
            var item = new Item { ItemInfo = personal.ItemInfo };
            f.Manager.ItemChoices = (lvl, who, boss) => {
                Must(lvl == 7 && ReferenceEquals(who, f.Hero) && boss != null, "forward native inputs");
                float pct = 5f; RarityHooks.WorldRoll(ref pct, "Global Uncommon"); Equal(3.5f, pct);
                pct = 1f; RarityHooks.WorldRoll(ref pct, "Unassigned Rare"); Equal(1f, pct);
                RarityHooks.BeforePersonalRoll(out var bypass);
                try { RarityHooks.WorldRoll(ref pct, "Global Rare"); Equal(1f, pct); }
                finally { RarityHooks.AfterPersonalRoll(null, bypass); }
                RarityHooks.PersonalChance(personal, ref pct); Equal(3.4f, pct);
                Must(ReferenceEquals(rare, RarityHooks.WeightedChance(source, entry => entry.chance, new Random(0))), "weighted fallback favours the rarer item");
                Must(source.Count == 2 && common.chance == 2f && rare.chance == 1f, "no shared rarity table mutation");
                return new List<Item> { item };
            };
            BattleHooks.BeforeWindow(f.Manager, earned, out var scope);
            try { Must(ReferenceEquals(item, RarityHooks.ItemChoices(f.Manager, 7, f.Hero, new Burst2Flame.CharacterInfo())[0]), "native item identity preserved"); }
            finally { BattleHooks.AfterWindow(null, scope); }
            Must(ReferenceEquals(common, RarityHooks.WeightedChance(source, entry => entry.chance, new Random(0))), "unscoped fallback vanilla");
        });
        tests.Add("exception-nested-unrelated-window-and-cleanup", () => {
            var f = new Fixture(); var earned = Earn(f, 6); var expected = new InvalidOperationException("native exception");
            BattleHooks.BeforeWindow(f.Manager, earned, out var scope);
            f.Manager.ItemChoices = (lvl, who, boss) => {
                Must(f.Offer(new CharacterLevelUpInfo { Character = f.Hero, IsReroll = true }) == 1f, "nested unrelated window cannot borrow outer grant");
                float chance = 1f; RarityHooks.WorldRoll(ref chance, "Global Rare"); Equal(2.2f, chance);
                throw expected;
            };
            try { RarityHooks.ItemChoices(f.Manager, 7, f.Hero, null); throw new Exception("exception lost"); }
            catch (InvalidOperationException ex) { Must(ReferenceEquals(expected, BattleHooks.AfterWindow(ex, scope)), "original exception propagated unchanged"); }
            float native = 1f; RarityHooks.WorldRoll(ref native, "Global Rare"); Equal(1f, native);
        });
        tests.Add("coroutine-disposal-and-not-rewarding-aborted-queue", () => {
            var f = new Fixture(); f.Start(6);
            bool disposed = false;
            IEnumerator Source() { try { yield return new object(); } finally { disposed = true; } }
            var seq = f.Result(true, Source()); Must(seq.MoveNext(), "started");
            ((IDisposable)seq).Dispose(); Must(disposed, "original iterator disposed");
            Equal(1, f.Offer(f.Append()));
        });
    }
}
