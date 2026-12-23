# Changelog

## 0.1.2

- **Compatibility with Stolen Realm 1.4.11 (Steam public build 27153428).** Updated the build identity check for the current public game. The rarity-scaling calculation and its multipliers are unchanged.
- The offline suite passed against the 1.4.11 assembly and the native target checks passed. Gameplay was not re-measured in a running 1.4.11 session; the measurements below were taken on 1.4.9.

## 0.1.1

- Remove the 12-modifier limit from the reward calculation. Every distinct modifier on a defeated, eligible enemy counts, with no cap per enemy or battle.
- Keep the same rarity multipliers and item slots. The mod does not change how many modifiers enemies spawn with.

## 0.1.0

- First release. Scale post-victory item rarity in solo Roguelike by the modifiers carried by the enemies you defeated.
- Count distinct modifiers per enemy, add them across enemies, cap at 12 and ignore summons.
- Lower Common and Uncommon rolls and raise eligible Rare, Legendary and Mythic rolls.
- Keep native level requirements, item pools, Treasure Find, boss tables and Mischievous Familiar drops untouched.
- Leave defeat, campaign and skill rerolls exactly as the game does.
- Support co-op: each peer rolls its own characters' rewards, so the host and the guests get the same rule independently.
- Document the measured example table of modifiers versus difficulty and the resulting per-rarity roll chance.
