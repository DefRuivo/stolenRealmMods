# Event Gold Rewards x10

- **Version:** 0.1.0
- **Game:** Stolen Realm 1.4.9 (Steam build 26878331)
- **Requires:** BepInEx 5; no other mods required

Positive gold rewards from events in **Campaign** and **Roguelike** are multiplied by ten. If the event would normally pay 2,500 gold after party bonuses and rounding, it pays 25,000 instead. Dynamic gold reward text shows the boosted payout.

- Event costs and gold losses keep their original amounts. Items, experience, shops, battle loot, and quest completion rewards do not change.
- When the game itself converts an event's experience reward into gold, that gold is boosted too. The mod does not convert experience on its own.
- The game still chooses recipients and awards the gold; the mod changes only the amount.
- **Co-op: every player should install it.** Shared party events (`AllPartyCharacters`, e.g. Heavy Safe) are resolved by the host, so the host's install already covers the whole party. Personal events resolved on the player's own game (the gold piles, Treasure Hoard) only pay 10x to characters whose player has the mod; without it that player keeps the native amount.
- The mod works independently of Roguelike Better Treasure: one changes event gold, the other changes Treasure equipment.

Import the ZIP as a local mod, or place the DLL in `BepInEx/plugins/EventGoldRewardsX10/`. To disable, remove the plugin or set `General.Enabled = false` and restart. Gold already awarded is not removed.

## Português (Brasil)

O ouro recebido como recompensa de eventos na **Campanha** e no **Roguelike** vale **10×** o pagamento normal: **2.500 → 25.000**. Compras, taxas, perdas, XP, itens e recompensas de batalha ou conclusão de missão não mudam.

Em **co-op**, todos devem instalar: eventos de party são resolvidos pelo host, mas as pilhas de ouro e o baú do Treasure são resolvidos no jogo de cada jogador.