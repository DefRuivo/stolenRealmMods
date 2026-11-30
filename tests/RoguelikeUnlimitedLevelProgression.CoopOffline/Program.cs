using System;
using System.Collections.Generic;
using RoguelikeUnlimitedLevelProgression.Patches;
using RoguelikeUnlimitedLevelProgression.Runtime;

internal static class Program
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    private static void Session(bool multiplayer, int networkId)
    {
        PluginState.Reset();
        PluginState.GameplayGroupApplied = true;
        PluginState.MaxLevelConfig = 25;
        NetworkingManager.Instance = new NetworkingManager();
        var network = NetworkingManager.Instance.NetworkManager;
        network.NetworkId = networkId;
        network.Root.PlayingMultiplayer = multiplayer;
        Burst2Flame.Game.Instance = new Burst2Flame.Game();
        GameLogic.instance = new GameLogic();
        GlobalSettingsManager.instance = new GlobalSettingsManager();
    }

    private static Character Add(int owner, int level = 20)
    {
        var character = new Character { OwnerID = owner, Level = level };
        var logic = GameLogic.instance;
        // Intentionally adversarial: even if a stale local list exposes a remote copy, never award it XP.
        logic.ControlledCharacters.Add(character);
        logic.AllMyCharacters.Add(character);
        return character;
    }

    private static void Award(bool multiplayer, int localId)
    {
        Session(multiplayer, localId);
        var local = Add(localId);
        var remote = Add(localId == 0 ? 1 : 0);
        var registeredByVanilla = Add(localId, 19);
        var localButNotRostered = Add(localId);
        GameLogic.instance.AllMyCharacters.Remove(localButNotRostered);
        var rewards = new List<Character> { registeredByVanilla };
        PostBattleFailsafePatches.Prefix(true, rewards);
        Check(local.Level == 21 && local.XpCalls == 1 && rewards.Count == 2 && rewards[1] == local,
            "the level-20 character owned by this peer did not unlock exactly one reward");
        PostBattleFailsafePatches.Prefix(true, rewards);
        Check(local.Level == 21 && local.XpCalls == 1 && rewards.Count == 2,
            "the same reward list triggered a duplicate");
        Check(remote.XpCalls == 0 && localButNotRostered.XpCalls == 0 && registeredByVanilla.XpCalls == 0,
            "the prefix granted XP outside the local native roster or twice");
    }

    private static void Scope(bool multiplayer, int localId)
    {
        Session(multiplayer, localId);
        var local = Add(localId);
        var remote = Add(localId == 0 ? 1 : 0, 21);
        Check(ExtensionScope.AppliesTo(local) && ExtensionScope.AppliesTo(remote), "extended XP readers must work on both replicas");
        Check(Policy.EffectiveMaxLevel(local, 20) == 25, "the getter still blocks extended XP");
        Check(Policy.BuildCodeLevelOverride(27, 20) == 27, "the existing opted-in build code policy changed in co-op");
    }

    private static void Guards()
    {
        Session(true, 1);
        var local = Add(1, 25);
        var ai = Add(1); ai.IsAI = true;
        var notRoguelike = Add(1); notRoguelike.IsRoguelikeCharacter = false;
        var noLevelGained = Add(1); noLevelGained.IgnoreXp = true;
        var rewards = new List<Character>();
        PostBattleFailsafePatches.Prefix(false, rewards);
        Check(rewards.Count == 0 && noLevelGained.XpCalls == 0, "a defeat granted XP");
        PostBattleFailsafePatches.Prefix(true, rewards);
        Check(local.XpCalls == 0 && ai.XpCalls == 0 && notRoguelike.XpCalls == 0 && rewards.Count == 0 && noLevelGained.XpCalls == 1,
            "the cap/mode/AI guard failed, or a failed XP grant still queued a reward");
        Burst2Flame.Game.Instance.RoguelikeModeActive = false;
        PostBattleFailsafePatches.Prefix(true, rewards);
        Check(noLevelGained.XpCalls == 1 && rewards.Count == 0, "campaign granted extended XP");
        Burst2Flame.Game.Instance.RoguelikeModeActive = true;
        NetworkingManager.Instance.NetworkManager.Root = null;
        PostBattleFailsafePatches.Prefix(true, rewards);
        Check(!ExtensionScope.AppliesTo(noLevelGained) && noLevelGained.XpCalls == 1 && rewards.Count == 0,
            "unknown session granted XP");
        Check(!Policy.CanAdvance(noLevelGained, null) && !Policy.BuildCodeLevelOverride(27, 20).HasValue,
            "unknown session exposed extended level policies");
        local.IsLoaded = false;
        local.Level = 1;
        local.CharacterSaveFile = new CharacterSaveFile { ExperienceLevel = 35 };
        Check(Policy.EffectiveMaxLevel(local, 20) == 35, "the fail-closed mode lowered a saved character");
    }

    public static int Main()
    {
        var tests = new (string, Action)[] {
            ("solo award", () => Award(false, 0)),
            ("co-op host award", () => Award(true, 0)),
            ("co-op guest award", () => Award(true, 1)),
            ("co-op host XP and build code scope", () => Scope(true, 0)),
            ("co-op guest XP and build code scope", () => Scope(true, 1)),
            ("defeat, cap, non-roguelike, unknown session and load floor", Guards),
        };
        int passed = 0;
        foreach (var (name, test) in tests)
        {
            try { test(); Console.WriteLine("PASS " + name); passed++; }
            catch (Exception e) { Console.WriteLine("FAIL " + name + ": " + e.Message); }
        }
        Console.WriteLine($"RESULT {passed}/{tests.Length}");
        return passed == tests.Length ? 0 : 1;
    }
}