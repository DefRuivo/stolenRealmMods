// Dublês mínimos para executar as classes reais do mod; não substituem prova em Unity/Mono.
using FollowUpMod;

internal sealed class Character
{
    private float _level = 1f;
    public string Guid { get; set; } = System.Guid.NewGuid().ToString();
    public int SaveIndex { get; set; }
    public int OwnerID { get; set; } = 7;
    public string CharacterName { get; set; } = "fixture";
    public float MaxLevel { get; set; } = 20f;
    public bool IsRoguelikeCharacter { get; set; } = true;
    public bool IsNetworkLoaded { get; set; } = true;
    public bool HardcoreDeath { get; set; }
    public bool IsDeleted { get; set; }
    public bool IsLocalOnlyCharacter { get; set; }
    public bool IsAI { get; set; }
    public bool Owned => OwnerID == NetworkingManager.Instance.NetworkManager.NetworkId && !IsAI;
    public bool FailRestore { get; set; }
    public bool SavingDisabled { get; set; }
    public int Level => (int)ExperienceLevel;
    public float ExperienceLevel
    {
        get => _level;
        set
        {
            if (FailRestore && value < _level) throw new InvalidOperationException("setter de teste");
            _level = value;
            QueueCharacterSave(); // SaveDataThrottler.ProcessSaveData é síncrono na build de referência.
        }
    }
    public int SaveAttempts { get; private set; }
    public List<(float Level, bool Deleted)> Saves { get; } = new();
    public List<(string Name, bool Force)> SaveDetails { get; } = new();
    public bool SelectedForBattle { get; set; }
    public void SelectedForBattleDidSet(bool val) { }
    public void QueueCharacterSave(bool switchSpecific = false) => Save();
    public void Save(bool force = false)
    {
        SaveAttempts++;
        if (!AdmissionTests.AllowSave(this, force)) return;
        if (!SavingDisabled && !IsLocalOnlyCharacter && (force || IsNetworkLoaded) && GameLogic.instance.AllMyCharacters.Contains(this))
        {
            Saves.Add((ExperienceLevel, IsDeleted));
            SaveDetails.Add((CharacterName, force));
        }
    }
}

internal sealed class GameLogic
{
    public static GameLogic instance = new();
    public List<Character> AllMyCharacters { get; } = new();
    private void AcceptCharacterChoicesHelper(bool loadingFromSave, bool hasCharactersInPartyDueToDiconnection) { }
}

internal sealed class Root
{
    public bool PlayingMultiplayer { get; set; } = true;
    public bool PlayingRoguelike { get; set; } = true;
    public List<Character> AllCharacters { get; } = new();
    public HashSet<Character> PendingLocalReplication { get; } = new();
    public Dictionary<int, bool> AcceptedPartyByConnection { get; } = new();
    public List<Character> PartyCharactersUnaccepted => AllCharacters.Where(c => !c.IsAI && c.SelectedForBattle).ToList();
    public List<Character> MyPartyCharacters => PartyCharactersUnaccepted.Where(c => c.Owned && !PendingLocalReplication.Contains(c) && AcceptedPartyByConnection.GetValueOrDefault(c.OwnerID)).ToList();
}

internal sealed class NetworkManager
{
    public Root Root { get; set; } = new();
    public byte NetworkId { get; set; } = 7;
}

internal sealed class NetworkingManager
{
    public static NetworkingManager Instance = new();
    public NetworkManager NetworkManager { get; } = new();
    public List<Character> MyPartyCharacters => NetworkManager.Root.MyPartyCharacters;
    public List<Character> PartyCharacters => NetworkManager.Root.PartyCharactersUnaccepted;
    public bool IsServer => NetworkManager.NetworkId == 0;
    public int SessionGeneration { get; set; } = 1;
    public void NoteSessionStarted() => SessionGeneration++;
    public void ExitToMainMenu(string text, bool shouldShutdownServer) { }
    private System.Collections.IEnumerator ExecuteExitToMainMenu() { yield break; }
}

internal sealed class CharacterChoiceItem
{
    public Character? Character { get; set; }
    public void MouseDown(int controllerPlayerId) { }
}

internal sealed class CharacterChoiceManager
{
    public static bool IsNotNullAndIsActive { get; set; }
    public CharacterChoiceItem? selectedCharacterChoiceItem;
    public bool AcceptedParty { get; set; }
    public bool CanAddCharacter { get; set; } = true;
    public void ToggleSelectedCharacter(int controllerPlayerId) { }
    public void CancelOutOfExecuteAcceptCharacterChoicesCoroutine() { }
}

namespace UnityEngine { internal sealed class Coroutine { } }
internal sealed class DifficultySettingManager { private void CloseSelectDifficultyWindow() { } }
internal enum GUIState { ChoosingCharacter, InTown, InWorldMap, InBattle }
internal sealed class GUIManager
{
    public static GUIManager instance = new();
    public GUIState CurrentGuiState { get; set; }
}
internal sealed class LoadingScreen
{
    public static LoadingScreen Instance = new();
    public bool MainFadeActive { get; set; }
    public bool IsLoading { get; set; }
}
internal sealed class PortalManager
{
    public static PortalManager Instance = new();
    public bool OpeningIsland { get; set; }
    public bool IslandGenerationInProgress { get; set; }
    public bool CompletedIslandGeneration { get; set; }
    public object? CurrentIsland { get; set; }
}
internal sealed class TownManager
{
    public static TownManager Instance = new();
    public object? CurrentTownInfo { get; set; }
}
internal enum LevelUpStage { Skills, Items, Attributes, Currency }
internal sealed class CharacterLevelUpInfo
{
    public Character? Character { get; init; }
    public bool IsReroll { get; init; }
    public int CurrencyEarned { get; init; }
}

internal sealed class RoguelikeManager
{
    public static RoguelikeManager? Instance { get; set; } = new();
    public static RoguelikeManager? ForcedInstance => Instance;
    public List<CharacterLevelUpInfo> CharactersWaitingForLevelUp { get; } = new();
    public LevelUpStage[]? LevelUpSequenceOrder { get; set; }
    public bool FailQueue { get; set; }
    public int QueueCalls { get; private set; }
    private void Start() { }
    private void Update() { }
    public void ConfirmLevelUpSelection() { }
    public int GetRoguelikeLevelsNeededCount(Character c) => c.Level - 1 - CharactersWaitingForLevelUp.Count(x => ReferenceEquals(x.Character, c));
    public void CheckIfMyCharactersNeedLevels()
    {
        foreach (var c in NetworkingManager.Instance.MyPartyCharacters)
            if (GetRoguelikeLevelsNeededCount(c) > 0) AddToSkillSelectionQueue(c, false, 0);
    }
    public void AddToSkillSelectionQueue(Character character, bool isReroll, int currencyEarned, int forcedTier = -1, bool immediateShow = false)
    {
        QueueCalls++;
        if (FailQueue) throw new InvalidOperationException("fila de teste");
        int count = GetRoguelikeLevelsNeededCount(character);
        for (int i = 0; i < count; i++) CharactersWaitingForLevelUp.Add(new CharacterLevelUpInfo { Character = character, IsReroll = isReroll, CurrencyEarned = currencyEarned });
    }
}

namespace Burst2Flame
{
    internal sealed class Game
    {
        public static Game Instance = new();
        public bool RoguelikeModeActive { get; set; } = true;
    }
}

internal struct FakeLobby { public string GetData(string key) => ""; }
internal sealed class SteamManager
{
    public static SteamManager? instance;
    public FakeLobby? CurrentLobby { get; set; }
}

namespace FollowUpMod
{
    internal static class FollowUpModPlugin
    {
        public static bool AdmissionHooksReady { get; set; } = true;
        public static FakeLog Log { get; } = new();
    }
    internal sealed class FakeLog
    {
        public void LogInfo(string msg) { }
        public void LogWarning(string msg) { }
    }
    internal static class Diag { public static void Write(string msg) { } }
    internal static class HostAnnouncer { public static void Publish() { } }
    internal static class LevelUpFlow { public static bool Handle(RoguelikeManager manager) => false; }
}