using System;
using System.Collections.Generic;
using System.Linq;

// Behavioural fixtures for the adapter. Native signatures and interception are checked separately.
namespace Burst2Flame
{
    public class CharacterInfo { }
    public class BattleInfo { }
    public static class Game
    {
        public static T RandomBasedOnWeight<T>(List<T> items, Func<T, float> getWeight, Random rand) =>
            items.OrderByDescending(getWeight).FirstOrDefault();
    }
}

public enum CharacterType { Normal, Destructable }
public enum ItemQuality { Common, Uncommon, Rare, Legendary, Mythic }
public sealed class ItemInfo { public ItemQuality Rarity; }
public sealed class Item { public ItemInfo ItemInfo; }
public sealed class ItemLootChance { public ItemInfo ItemInfo; }
public sealed class ChanceByQuality { public ItemQuality rarity; public float chance; }
public sealed class EnemyMod { public Guid Guid; }
public sealed class Character
{
    public bool Owned, IsDead, IsSummon, IsRoguelikeCharacter, IsAI, DespawnedNoRewards;
    public int TeamIndex;
    public CharacterType CharacterType;
    public List<EnemyMod> EnemyMods { get; } = new List<EnemyMod>();
}
public sealed class CharacterLevelUpInfo { public Character Character; public bool IsReroll; }
public sealed class Root
{
    public bool PlayingRoguelike = true;
    public bool PlayingMultiplayer, BattleCurrentlyActive, LastBattleWasVictory, FledBattle;
    public object ObservableQuestData = new object();
}
public sealed class TestNetwork { public Root Root = new Root(); }
public sealed class NetworkingManager
{
    public static NetworkingManager Instance;
    public TestNetwork NetworkManager = new TestNetwork();
    public bool IsServer = true;
    public int SessionGeneration;
}
public sealed class GameLogic
{
    public static GameLogic instance;
    public Burst2Flame.BattleInfo CurrentBattle = new Burst2Flame.BattleInfo();
    public List<Character> Enemies = new List<Character>();
    public IEnumerable<Character> RewardedKills() => Enemies.Where(x => x.IsAI && x.TeamIndex != 0 && x.TeamIndex != 2 && x.IsDead && !x.DespawnedNoRewards);
}
public sealed class RoguelikeManager
{
    public List<CharacterLevelUpInfo> CharactersWaitingForLevelUp = new List<CharacterLevelUpInfo>();
    public Func<int, Character, Burst2Flame.CharacterInfo, List<Item>> ItemChoices;
    public List<Item> GetItemChoices(int level, Character recipient, Burst2Flame.CharacterInfo boss) => ItemChoices(level, recipient, boss);
}
