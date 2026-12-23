# Changelog

## 0.1.2 — 2026-12-23

- Documentation: add real in-game screenshots of the boosted event gold text (15,000 and 312,000 gold) and the unchanged 3,000 gold donation cost. No behaviour change.

## 0.1.1

- **Compatibility with Stolen Realm 1.4.11 (Steam public build 27153428).** Updated the build pin and verified the native event payout targets against the current public game. The gold multiplication rule is unchanged.
- The offline suite and the target checks passed against the 1.4.11 assembly. This update has not been exercised in a running 1.4.11 session yet; the in-game payout measurements below are from 1.4.9.

## 0.1.0

- Multiply positive event gold payouts by ten, after the game's own gold bonus and rounding, and show the boosted amount in the event text.
- Scale only the event's own reward: costs, losses, grants from other systems, XP, items, shop prices, battle loot and quest payouts keep their native amounts.
- Work through the native payout and text paths instead of editing event data, so the reward stays the same object the game generated.
- Cover personal and shared party events; document that the host resolves shared events while each player resolves personal ones.
- Add an offline suite of 13 cases (rounding, ceiling, token rewriting, coroutine scope, per-peer grant matching) and a disposable-save bench that measured 1,500 -> 15,000 and 7,500 -> 75,000.
