# Changelog — FollowUpMod

> Dates use ISO 8601 (BRT, UTC−03:00). Published on Thunderstore as `DefRuivo_StolenRealmMods-FollowUpMod`.

## 0.1.1 — 2026-12-07

- **Mudança de semântica: o nível promovido passa a ser persistido no save.** Antes a promessa era
  *session-only* — o save do personagem ficava bloqueado enquanto ele estava promovido e o nível era
  devolvido no fim da sessão. Agora o nível sobe **antes** da comparação do jogo e, depois que o
  personagem é aceito na party, a marca é removida (`SessionGuard.Confirm`) e o save é liberado: o nível
  promovido é gravado como qualquer progresso normal e o personagem volta com ele ao reabrir o jogo.
  Motivo: o personagem precisa manter o nível — sem isso o convidado volta ao nível 1 na sessão seguinte
  e a promoção valia só para uma partida. Nada é gravado antes do aceite: seleção desfeita ou recusada
  continua devolvendo o nível e limpando a fila de recompensas.
- **Prova de ancoragem em vez de fé no `Patch`.** Cada gancho agora é registrado à mão e conferido em
  `Harmony.GetPatchInfo`: se o `owner` do patch não for o GUID do mod, a ancoragem é tratada como falha.
  Um `Finalizer` que falte também reprova, em vez de passar silenciosamente.
- **Conjunto obrigatório de ganchos.** `AdmissionHooksReady` só é verdadeiro quando todos os ganchos de
  aceitação entraram (SaveGuard, AceiteNativo, FilaNaChegada, Retirada, CancelarEspera, CancelarDificuldade,
  SessionStart, SessionEnd, OrdemNivel, FluxoNivel, SelectionGate). Faltando um, a promoção é desativada com
  `FU-CICLO: promoção desativada` no log — o mod deixa de mudar nível a meio caminho.
- **Ganchos novos:** aceitação nativa (`AcceptCharacterChoicesHelper`), fila de recompensas na chegada
  (`RoguelikeManager.Update`), retirada da seleção, cancelamento da espera do convidado, cancelamento da
  janela de dificuldade e início de sessão (`NoteSessionStarted`).
- **Correção de alvo:** a sessão passou a ser observada em `NetworkingManager.ExitToMainMenu` (o alvo
  anterior, `ExecuteExitToMainMenu`, não era o método que o jogo chama nesse fluxo).
- **Marcador de vida:** o log de boot passa a dizer `carregado.` (a regra 4 de `check_patches` exige esse
  marcador; sem ele o teste de ciclo não distingue "subiu" de "silêncio").

## 0.1.0 — 2026-11-27

- **First version.** A character picked for a co-op Roguelike party is raised to the level of the first character already accepted in that party — the same number the game compares — before the game compares levels, so a level-1 character in a party whose first accepted member is level 18 enters at 18 with the native rewards (skill, item and attribute choices).
- **Never lowers a character.** Characters at or above that reference level are untouched; acceptance stays the game's own rule, including its original ±2 level tolerance. Only co-op Roguelike is affected — campaign and singleplayer keep vanilla behaviour. The gate does not check the Hardcore flag.
- **Promotion kept out of the save (0.1.0 behaviour; superseded in 0.1.1).** While a character was promoted its save was not written at all (`Character.Save` prefix), so neither the promoted level, the rewards of that group nor any other progress of that character in the session reached the file, and the level was restored when the session ended. From 0.1.1 on, the accepted character keeps the promoted level and it is persisted — see the first item above.
- **Host announces the party rule.** When it is the server, the host publishes the group minimum into the Steam lobby (`followup.level`) — on becoming the server and on every party change. The entry is a marker plus a diagnostic number: **no client reads the value**, the promotion is always computed locally from the synced party. A host without the mod simply never publishes it.
- **Client mode.** When the host has not announced the rule, a modded client still adjusts the character locally instead of staying idle, and the game decides acceptance with the corrected level.
- **Auto-revert when the character leaves the party.** Its level is restored immediately *and* its pending level-up entries are removed from `RoguelikeManager.CharactersWaitingForLevelUp` — the queue, not the level, is what the UI charges, and leaving it behind made players owe attribute/skill/item picks for a promotion that no longer applied.
- **Level-up order resolved by stage.** A promotion of N levels used to repeat *skills → items → attributes* N times. The queue is now rotated stage by stage: all skill choices, then all items, then a single attributes block. Rerolls keep the native single-stage path; no unspent stat points skips the attributes block.
- **Level-up sequence guarded to `Skills > Items > Attributes`.** Written at `RoguelikeManager.Start` from the prefab value, preserving the presence of a `Currency` stage if a future build adds one. In 1.4.9 the prefab already ships that order, so the write is a no-op there (the log shows the same order on both sides of the arrow).
- **Diagnostics.** `BepInEx/FollowUpMod.diag.log` records boot, patch attachment (`DMD<...>`), gate context, anchors, tile clicks and each level-up confirmation stage; `LogOutput.log` keeps the human-readable `FU:` lines.
- **Reliability fix.** The plugin no longer unpatches itself on `OnDestroy`. BepInEx can destroy and recreate the plugin object right after `Awake`, and the self-unpatch removed every hook silently (symptom: *"patch aplicado"* logged and no hook ever running).
- **Verified in game (client mode):** Choquinho level 1 → 18 inside a level-18 Roguelike party, 17 level-up entries resolved in the stage order above, and the level restored when the character left the party. That session had no host announcement (`regra=False`) and never showed a character *above* the reference level being refused, so those branches (announce, two modded machines, `ceiling_limited`, the native refusal of a higher character) remain unexercised in game — see the README section *Not verified in game yet*.
