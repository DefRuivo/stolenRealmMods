# Changelog

## 0.1.0

- **Compatibility with Stolen Realm 1.4.11 (Steam public build 27153428).** First public release for the current public game; the build check is pinned to the 1.4.11 assembly. The compatibility update passed offline tests and metadata checks but has not yet been exercised in a running 1.4.11 session.
- First release. Roguelike Treasure equipment rewards give at least one Legendary or Mythic item, with Rare as the floor for the other gear.
- Remove Common and Uncommon gear from the reward; keep item count, slots and authored item levels.
- Roll real gear from the game's own pool instead of repainting a lower-rarity item; leave non-equipment rewards, gold, materials and other routes untouched.
- In 1.4.9, measured in game (level 1, `Weapon Chest - Roguelike`): vanilla gave two Rare pieces, the mod gave one Legendary plus one Rare, both granted to the character.
- In 1.4.9, verified with the offline suite (14 rule cases plus the assembly identity check) and two disposable-save runs (vanilla and with the mod); a two-player session has not been tested.
