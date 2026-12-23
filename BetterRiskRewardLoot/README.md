# Better Risk Reward Loot

The harder the fight, the better the loot. This mod reads how many modifiers the enemies you defeated were carrying and uses that number to tilt the post-battle item rolls in Roguelike: the more modifiers, the better the odds of Rare, Legendary and Mythic items, and the lower the odds of Common and Uncommon ones.

- **Version:** 0.1.2
- **Game:** Stolen Realm, Roguelike mode, solo and co-op. Built for Steam build 26878331 (1.4.9) and updated for public build 27153428 (1.4.11); the 1.4.11 update passed the offline suite and static compatibility checks but has not yet been exercised in a running game.
- **Requires:** `BepInEx-BepInExPack-5.4.2305`. No other mod is required.
- **BepInEx GUID:** `com.gumatos.betterriskrewardloot`

## How the count works

- Each **distinct** modifier on a defeated enemy counts once; the same modifier on two different enemies counts twice.
- Summons do not count, and neither do enemies that left the battlefield without rewards.
- There is no cap in the reward calculation: an enemy with 16 distinct modifiers contributes all 16, and the total also grows across enemies.
- The bonus applies only to a victory. Defeat, campaign, skill rerolls and a new battle keep the original rules.
- Works in co-op. Each player rolls the reward for their **own** characters on their own machine, so install the mod on every player who wants it; it does not need to be on the host for a guest to benefit.

## What changes

With `n` modifiers, the chance of each rarity roll is multiplied by:

- **Common / Uncommon:** the larger of 0.50 or `1 - 0.05n`
- **Rare:** `1 + 0.20n`
- **Legendary:** `1 + 0.40n`
- **Mythic:** `1 + 0.60n`

These are multipliers on individual rolls, not percentage points or the odds of seeing a rarity among all offered items. A roll chance cannot exceed 100%. Level requirements, item pools, Treasure Find, and the boss and Mischievous Familiar tables keep working exactly as before. The mod does not add reward slots or change how many items you get.

## Example: what the roll looks like

Chance **per roll**, without Treasure Find. The base values are the game's own (Common 5%, Uncommon 5%, Rare 1%, Legendary 0.2%, Mythic 0.05%).

```
Modifiers   Scenario                          Common  Uncommon   Rare  Legendary  Mythic
0           no modifiers                      5.00%     5.00%  1.00%      0.20%  0.05%
2           Difficulty I, 6 enemies           4.50%     4.50%  1.40%      0.36%  0.11%
5           Difficulty II, 6 enemies          3.75%     3.75%  2.00%      0.60%  0.20%
6           Difficulty III+, 6 enemies        3.50%     3.50%  2.20%      0.68%  0.23%
9           Difficulty III+ with a super      2.75%     2.75%  2.80%      0.92%  0.32%
            elite (3 modifiers on one enemy)
12          12 modifiers in total             2.50%     2.50%  3.40%      1.16%  0.41%
16          16 modifiers in total             2.50%     2.50%  4.20%      1.48%  0.53%
32          32 modifiers in total             2.50%     2.50%  7.40%      2.76%  1.01%
```

How many modifiers you actually meet is decided by the game, not by this mod: each battle has a modifier budget of `(level curve + difficulty bonus)` percent of its enemy points, and a normal enemy carries at most one modifier. Measured in 1.4.9:

- **Level curve:** 0% on battle level 1, **35% from level 4 on**.
- **Difficulty bonus:** Difficulty I **+0%**, II **+50%**, III and above **+100%**.
- **Exceptions:** a super elite carries exactly 3; an uber boss pulls 3 from its own pool; quest modifiers can add more; a normal boss uses its own tables.

On high difficulties almost every enemy carries a modifier, which is where the mod shows most; on Difficulty I at low level it is a small nudge. The same numbers hold at levels 5, 10 and 15, because the roll chance is a global constant and the eligible item pool is identical once every item meets its level requirement.

## Multiplayer

Stolen Realm builds the post-battle item choices on each player's own machine for that player's characters, so the mod runs the same way in co-op: whoever has it installed gets the improved rolls for their own rewards, and players without it keep vanilla. Nothing is sent to the other players beyond the item the game already hands out, and a guest who joins mid-run still reads the enemy modifiers from the battle state it receives.

## Configure or remove

`General.Enabled` in `BepInEx/config/com.gumatos.betterriskrewardloot.cfg` turns the bonus off. `General.Verbose` logs the defeated modifier count at each victory.

To uninstall, close the game and remove `BepInEx/plugins/BetterRiskRewardLoot/` or disable the package in your mod manager. There is no save migration; items you already earned stay yours.

## Build from source

Use the Stolen Realm references in the local `lib/` folder and build Release without deploying:

```sh
dotnet build BetterRiskRewardLoot/BetterRiskRewardLoot.csproj -c Release -p:DeployToBepInEx=false
```

## Português (Brasil)

Quanto mais modificadores nos inimigos que você derrotou, maior a chance de opções mais raras depois da vitória no Roguelike.

- Cada modificador **distinto** de cada inimigo elegível conta uma vez; o mesmo modificador em dois inimigos conta duas vezes. Invocações não contam. Não há teto na contagem por inimigo nem por batalha, e o mod não altera quantos modificadores o jogo gera.
- Com `n` modificadores: comuns/incomuns × máx(0,50 ; 1 − 0,05n), raros × (1 + 0,20n), lendários × (1 + 0,40n), míticos × (1 + 0,60n).
- É multiplicador da chance por rolagem (até 100%), não garantia de ver uma raridade na tela. Nível, tabelas, Achado de Tesouro e os drops do Familiar continuam valendo. A quantidade de opções não muda.
- Derrota, campanha e reroll de habilidade ficam como no jogo original.
- Funciona em co-op: cada jogador rola a recompensa dos próprios personagens na própria máquina, então instale o mod em quem quiser o efeito — não precisa estar no host para o convidado se beneficiar.

Tabela de exemplo (chance por rolagem, sem Achado de Tesouro):

```
Modificadores  Cenário                            Comum  Incomum   Raro  Lendário  Mítico
0              sem modificadores                  5,00%    5,00%  1,00%     0,20%  0,05%
2              Dificuldade I, 6 inimigos          4,50%    4,50%  1,40%     0,36%  0,11%
5              Dificuldade II, 6 inimigos         3,75%    3,75%  2,00%     0,60%  0,20%
6              Dificuldade III+, 6 inimigos       3,50%    3,50%  2,20%     0,68%  0,23%
9              Dificuldade III+ com super elite   2,75%    2,75%  2,80%     0,92%  0,32%
12             12 modificadores no total          2,50%    2,50%  3,40%     1,16%  0,41%
16             16 modificadores no total          2,50%    2,50%  4,20%     1,48%  0,53%
32             32 modificadores no total          2,50%    2,50%  7,40%     2,76%  1,01%
```

No jogo, quantos modificadores aparecem é decidido pelo próprio Stolen Realm: a batalha tem um orçamento de `(curva de nível + bônus da dificuldade)` por cento dos pontos, e cada inimigo normal carrega no máximo um. Medido na 1.4.9: curva de 0% no nível 1 e **35% do nível 4 em diante**; dificuldade I **+0%**, II **+50%**, III em diante **+100%**. Super elite carrega 3; uber boss puxa 3 do próprio pool. Os mesmos números valem nos níveis 5, 10 e 15.
