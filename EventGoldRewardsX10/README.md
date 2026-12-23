# Event Gold Rewards x10

Every event reward that pays gold pays ten times as much. If the event would normally hand you 2,500 gold, you get 25,000 instead. The gold amount in the event text is updated to match, so the number you read is the number you receive.

- **Version:** 0.1.2
- **Game:** Stolen Realm, Campaign and Roguelike. Built and tested in game on Steam build 26878331 (1.4.9); public build 27153428 (1.4.11) passed a static/offline compatibility review (build, guard pin and native targets) but has not been exercised in a running game yet.
- **Requires:** `BepInEx-BepInExPack-5.4.2305`. No other mod is required.
- **BepInEx GUID:** `com.gumatos.eventgoldrewardsx10`

## What it does

- Multiplies the **positive gold payout of an event** by ten, after the game has applied your party's gold bonus and rounded the result up.
- Rewrites the dynamic `[gold]` text of the event so the reward button shows the boosted amount.
- Works in Campaign and in Roguelike, for both the shared party events and the personal gold events.
- Does nothing else: the game still picks the recipient, validates the reward and leaves the event data itself untouched, so a reloaded save reads the same event it always did.

## In-game

![Event option showing 15,000 gold](https://raw.githubusercontent.com/DefRuivo/stolenRealmMods/main/docs/img/mods/egr-gold-15000.png)

*Real event option: the reward text shows **15,000 gold** after the ten-times rule. Captured on an earlier Stolen Realm 1.4.x build; the event window is unchanged in 1.4.11.*

![Steal option showing 312,000 gold with the 3,000 gold donation cost unchanged](https://raw.githubusercontent.com/DefRuivo/stolenRealmMods/main/docs/img/mods/egr-gold-312000.png)

*Real event option: the steal reward shows **312,000 gold** while the **3,000 gold** donation cost stays native. Captured on an earlier Stolen Realm 1.4.x build; the event window is unchanged in 1.4.11.*

## Examples measured in game

Level 1 character, no gold bonus. These are real payouts read from the running game, not estimates:

```
Event                                    Event pays   With this mod
Large Pile of Gold (personal event)            1,500           15,000
Heavy Safe (shared party event)                7,500           75,000
```

Other events that pay gold and are multiplied the same way, with the amount the game authored for them (some events scale their reward with island level, so your run can differ):

```
Small Pile of Gold                                  175
Pile of Gold                                        600
Unidentified Remains (Search)                       300
Shrine to the Seraph (Steal)                      1,000
Ogre Debt Collector Battle Victory (Loot)         1,800
Treasure Hoard                                   14,000
```

## What does not change

- **Costs and losses.** `Shrine to the Seraph` still asks 100 gold to donate and `Ogre Debt Collector` still charges 4,500 to pay him off.
- **Experience, items and shop prices.** Only gold that comes out of an event reward is scaled.
- **Battle and quest payouts.** Gold from finishing a battle or a quest keeps its native amount; the mod scales the event reward only.
- **How much you get.** The mod changes the amount, never the number of rewards, the recipients or the eligibility rules.

## Multiplayer

Tested in solo runs (Campaign and Roguelike). The code has no host-only gate, but the game resolves the two kinds of event differently, so the practical rule is:

- **Shared party events** (`AllPartyCharacters`, e.g. `Heavy Safe`) are resolved by the **host**. With the mod on the host, the whole party receives the boosted payout.
- **Personal events** (the gold piles, `Treasure Hoard`) are resolved on **each player's own game**. A player without the mod keeps the native amount on their own characters.

So install it on **every player** for a consistent run. A two-player session with real Steam peers has not been tested by the author yet; the solo runs cover both code paths the game uses.

## Configure or remove

- `General.Enabled` in `BepInEx/config/com.gumatos.eventgoldrewardsx10.cfg` turns the mod off without uninstalling.
- `General.Verbose` logs each event payout it boosts, which is useful when checking a specific event.

To uninstall, close the game and delete `BepInEx/plugins/EventGoldRewardsX10/`. Gold you already received stays in your save; there is no migration.

## Build from source

Use the Stolen Realm references in the local `lib/` folder and build Release without deploying:

```sh
dotnet build EventGoldRewardsX10/EventGoldRewardsX10.csproj -c Release -p:DeployToBepInEx=false
```

## Português (Brasil)

Todo evento que dá ouro como recompensa passa a dar **dez vezes** mais: 2.500 vira 25.000, e o valor mostrado no texto do evento é atualizado junto.

- Vale para Campanha e Roguelike; o bônus de ouro da party continua sendo aplicado antes da multiplicação.
- **Não muda** custos nem perdas (doar 100 ou pagar 4.500 continuam iguais), XP, itens, preços de loja, loot de batalha e ouro de conclusão de missão.
- Exemplos medidos no jogo, nível 1, sem bônus de ouro: pilha grande de ouro **1.500 → 15.000**; `Heavy Safe` **7.500 → 75.000**.
- **Co-op:** eventos de party são resolvidos pelo host; pilhas de ouro e baú do Treasure são resolvidos no jogo de cada jogador — instale em todos.
