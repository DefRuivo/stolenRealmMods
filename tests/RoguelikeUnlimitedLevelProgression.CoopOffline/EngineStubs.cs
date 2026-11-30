// Only engine dependencies are faked. The gate, XP policy and reward prefix are the plugin sources.
using System.Collections.Generic;
using RoguelikeUnlimitedLevelProgression.Runtime;

namespace HarmonyLib { }
namespace BepInEx.Logging
{
    internal sealed class ManualLogSource
    {
        public void LogInfo(string _) { }
        public void LogWarning(string _) { }
        public void LogError(string _) { }
    }
}

namespace Burst2Flame
{
    internal sealed class Game
    {
        public static Game Instance;
        public bool RoguelikeModeActive { get; set; } = true;
    }
}

namespace RoguelikeUnlimitedLevelProgression.Runtime
{
    internal static class PatchRegistryEvidence { public static void FirstHook(string _) { } }
}

namespace RoguelikeUnlimitedLevelProgression.Patches
{
    internal static class PatchRegistry { public static void LogOwnership(string _) { } }
}

public sealed class Character
{
    public int OwnerID;
    public bool Owned => OwnerID == NetworkingManager.Instance.NetworkManager.NetworkId && !IsAI;
    public bool IsAI;
    public bool IsRoguelikeCharacter = true;
    public bool IsLoaded = true;
    public CharacterSaveFile CharacterSaveFile;
    public string CharacterName => "fixture";
    public int Level = 20;
    public int XpCalls;
    public bool IgnoreXp;
    public float this[string _] => 0;
    public float ExpForNextLevel => 100;
    public void GiveExperience(float amount, bool showMessage = false)
    {
        XpCalls++;
        if (!IgnoreXp && amount == ExpForNextLevel && Level < Policy.EffectiveMaxLevel(this, 20)) Level++;
    }
    public static float GetExperienceFloorForLevel(int level) => 100 * level;
}

public sealed class CharacterSaveFile { public float ExperienceLevel; }
public sealed class RoguelikeSettings { public int RoguelikeMaxLevel = 20; }
public sealed class GlobalSettings { public int NumStatsPerNewLevel = 5; }
public sealed class GlobalSettingsManager
{
    public static GlobalSettingsManager instance;
    public RoguelikeSettings roguelikeManager = new RoguelikeSettings();
    public GlobalSettings globalSettings = new GlobalSettings();
}

internal sealed class GameLogic
{
    public static GameLogic instance;
    public List<Character> ControlledCharacters = new List<Character>();
    public List<Character> AllMyCharacters = new List<Character>();
}

internal sealed class NetworkingManager
{
    public static NetworkingManager Instance;
    public ObservableNetwork NetworkManager = new ObservableNetwork();
}

internal sealed class ObservableNetwork
{
    public Root Root = new Root();
    public int NetworkId;
}

internal sealed class Root { public bool PlayingMultiplayer; }