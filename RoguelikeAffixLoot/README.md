# Roguelike Affix Loot

Defeat enemies with modifiers to improve the rarity of your post-battle item choices in solo Roguelike. The more modifiers you defeat, the more likely eligible rare, legendary, and mythic items are to appear instead of common and uncommon items.

- **Version:** 0.1.0
- **Target:** Stolen Realm 1.4.9 (Steam build 26878331), solo Roguelike only. The mod leaves unsupported builds unchanged.
- **Requires:** `BepInEx-BepInExPack-5.4.2305`. No other mod is required.

## What changes

Each distinct modifier counts once per defeated enemy that qualifies for rewards. The same modifier on two enemies counts twice. Summons do not count. The bonus is capped at 12 modifiers per battle.

- **Common / Uncommon:** subtract 5% of the original chance per modifier, to a minimum of half.
- **Rare:** add 20% of the original chance per modifier.
- **Legendary:** add 40% of the original chance per modifier.
- **Mythic:** add 60% of the original chance per modifier.

These are changes to individual roll chances or selection weights, not percentage points or guarantees for the final screen. Level requirements, item types, Treasure Find, and the game's loot tables still apply. This mod does not add more reward slots or change Mischievous Familiar drops. Victories without modifiers, campaign, co-op, and skill rerolls use the original rules.

## Configure or remove

Use `General.Enabled` in `BepInEx/config/com.gumatos.roguelikeaffixloot.cfg` to disable the bonus. To uninstall, close the game and remove `BepInEx/plugins/RoguelikeAffixLoot/` or disable the package in your mod manager. No save migration is needed; items you already earned remain yours.

## Build without installing

```sh
dotnet build RoguelikeAffixLoot/RoguelikeAffixLoot.csproj -c Release -p:DeployToBepInEx=false
```

## Português (Brasil)

No Roguelike solo, cada modificador distinto em um inimigo derrotado que dá recompensa conta para melhorar as opções de itens daquela vitória. Com 5 modificadores, os pesos ou chances por rolagem ficam em ×0,75 para comuns/incomuns, ×2 para raros, ×3 para lendários e ×4 para míticos. O nível e a tabela de loot ainda precisam permitir o item. A regra não altera a quantidade de opções nem garante uma raridade.
