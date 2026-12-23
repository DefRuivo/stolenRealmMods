# Roguelike Better Treasure

Take the **Treasure** path in a Roguelike run and the equipment you find is worth taking. If the main event gives gear, at least one piece is **Legendary or Mythic**, and everything else in that reward is **Rare or better**. Nothing else about the reward changes.

- **Version:** 0.1.0
- **Game:** Stolen Realm, Roguelike mode. Built and measured in game on Steam build 26878331 (1.4.9); updated for public build 27153428 (1.4.11) with the offline suite and static compatibility checks. It has not yet been exercised in a running 1.4.11 game.
- **Requires:** `BepInEx-BepInExPack-5.4.2305`. No other mod is required.
- **BepInEx GUID:** `com.gumatos.roguelikebettertreasure`

## What it does

- Only the **main Treasure event of a Roguelike run**, and only when the reward is equipment.
- Guarantees at least one **Legendary or Mythic** piece. A one-piece reward is that piece.
- Removes **Common and Uncommon** gear from the reward and raises the remaining gear to **Rare** or better.
- Keeps the item count, the equipment slot of each piece, the item level the game authored and any material or gold in the same reward.
- Rolls real gear from the game's own item pool; it never just repaints a lower-rarity item.

## What does not change

- Quantity of items, item levels and slots.
- Gold, materials, consumables, experience and every non-equipment reward.
- Other routes (Rest, Shop, Event, fights), lesser events, chained events and already-initialized events.
- Post-battle loot and the chance of a Treasure path appearing on the map.
- Mythic still requires the game's normal unlock. An early chest can give a Legendary before the usual global unlock, which is the point of the mod.

## Example measured in game

Level 1 run, `Weapon Chest - Roguelike` forced on a Treasure node, rewards read from the running game and then granted to the character:

```
                                  reward
Vanilla                           Pirate Sidearm: Rare      Iron Scepter: Rare
With this mod                     Sharpshooter: Legendary   Hero's Blade: Rare
```

Both pieces reached the character in both runs (2 items granted, same count), so the mod changes the rarity of the reward, not how it is delivered.

## Multiplayer

The upgrade happens where the game builds the event's reward list, which runs on each peer for its own characters, so install it on every player who wants it. The mod does not replace the game's item delivery. Verification was done in solo runs; a two-player session with real Steam peers has not been tested by the author.

## Configure or remove

- `General.Enabled` in `BepInEx/config/com.gumatos.roguelikebettertreasure.cfg` turns the mod off.
- `General.Verbose` logs each reward it upgraded.

To uninstall, close the game and delete `BepInEx/plugins/RoguelikeBetterTreasure/`. Items already awarded are not changed.

## Build from source

Use the Stolen Realm references in the local `lib/` folder and build Release without deploying:

```sh
dotnet build RoguelikeBetterTreasure/RoguelikeBetterTreasure.csproj -c Release -p:DeployToBepInEx=false
```

## Português (Brasil)

No Roguelike, escolha o caminho **Tesouro (Treasure)**: se o evento principal der **equipamentos**, pelo menos um será **Lendário ou Mítico** e os demais serão **Raros ou melhores**. Se o tesouro der só uma peça, ela será Lendária ou Mítica.

- Não muda a quantidade, o nível nem o slot das peças, e não mexe em ouro, materiais, consumíveis, outros caminhos nem loot de batalha.
- Tira Comum e Incomum da recompensa; o resto sobe para Raro no mínimo.
- Medido em jogo, nível 1, no `Weapon Chest - Roguelike`: sem o mod saíram duas peças Raras; com o mod, uma Lendária + uma Rara, e as duas chegaram ao personagem.
- Um baú inicial pode dar Lendário antes do desbloqueio global; o Mítico continua no desbloqueio normal do jogo.
