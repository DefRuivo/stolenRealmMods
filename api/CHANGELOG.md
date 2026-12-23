# Changelog — RealmApi

> Dates use ISO 8601 (BRT, UTC−03:00). Implementation/audit dates are not publication dates.
> CHG-REV documentation audit: 2026-10-16. No publication performed.

## 0.1.3 — 2026-12-23

- **Compatibility with Stolen Realm 1.4.11 (Steam public build 27153428).** The runtime identity check now targets the current public game version and assembly hash; the previous 1.4.8 beta identity is rejected. The optional hooks remain disabled by default.
- The offline smoke suite and metadata checks were updated for the new identity; the suite ran 65 tests with 0 failures against the installed 1.4.11 assembly. No in-game hook session was run for this update.

## 0.1.2 — 2026-11-23

- **Compatibilidade com a nova versão beta do jogo: 1.4.8 / buildid 26767595 (Bard Pack).** Esta versão existe para a API funcionar nessa build; o comportamento na 1.3.1 estável deixa de ser aceito pelo gate por decisão de política (pin único e exato).
- **Correção de registro:** a entrada 0.1.1 abaixo dizia que a 0.1.1 "nunca foi publicada". Isso estava errado — a **0.1.1 está publicada desde 2026-10-19** (`release/mods.json`). Como a Thunderstore recusa reenvio da mesma versão, o re-pin do alvo para a beta **não podia** entrar na 0.1.1: por isso a 0.1.2.
- `ApiIdentity` = `0.1.2`, `GameVersion=1.4.8`, `SteamBuildId=26767595`, `AssemblySha256=6e97d5f5…d7a`; `Safety.EnableHooks` continua `false` por decisão do dono; o log de recusa informa esperado e medido.
- `SkillTree` mantém `Bard=13` e `Basic=14` no fim do enum. **Ordem de publicação obrigatória:** esta 0.1.2 **antes** do RoguelikeSkillTreeVisualizer 0.3.6, que passou a declarar `RealmApi-0.1.2` — a Thunderstore recusa dependência para versão inexistente.


## 0.1.1 — in preparation (2026-10-19)

- **Source and contributions:** the README now links to the source repository, so users can report issues, contribute or make a fork: https://github.com/DefRuivo/stolenRealmMods.
- Aligned all three project/assembly versions (`RealmApi`, `RealmApi.Core`, `RealmApi.Hooks`), `ApiIdentity.Version`, the manifest and the README at 0.1.1. The plugin's two versioned log messages now use `ApiIdentity.Version`, so they cannot keep announcing 0.1.0 after a bump.
- The offline plugin-metadata test now derives its expected assembly version from `ApiIdentity.Version` instead of a hardcoded 0.1.0.0.
- Rebuilt the Release package with all three DLLs together in `plugins/RealmApi/`. Hook defaults, target guards and the UI surface are unchanged; this preparation neither installs nor publishes anything.
- **SR-BETA-06 — alvo re-pinado para a build em uso (1.4.8).** `ApiIdentity` passa a `GameVersion=1.4.8`, `SteamBuildId=26767595` e `AssemblySha256=6e97d5f543b631443af6b5c9b4737c46ce72bf3b4b2bd909abc8f478b2782d7a` (medido no `Assembly-CSharp.dll` instalado, branch `open_beta`). Política: **pin único e exato**, não faixa — a build 1.3.1 (`25240684` / `8bb4a7c5…`) deixa de ser aceita pelo gate. `Safety.EnableHooks` continua `false` por decisão do dono; o log de recusa agora diz versão/build/hash esperados e medidos, para o dono saber por que nada foi instalado. `SkillTree` ganhou `Bard=13` e `Basic=14` **no fim** do enum (nada foi renumerado; mapeamento para `SkillType` documentado no próprio arquivo). Versão do pacote **não** subiu: 0.1.1 nunca foi publicada e a mudança é aditiva — consumidores (RSTV) não precisam recompilar.

## 0.1.0 — initial version in preparation (revised on 2026-10-16)

- Base implemented in commit `097f950` (2026-10-11); the manifest and the distribution changelog were prepared locally, still without a commit of their own when this audit was captured. Its own, independent identity: `com.gumatos.realmapi`, namespace `Gumatos.RealmApi`, three assemblies of its own (`RealmApi.dll`, `RealmApi.Core.dll`, `RealmApi.Hooks.dll`).
- `RealmAccess.ReadProperty` offers an explicit reflective read of a public property, with no cache of Unity objects. The catalog resolves exact signatures; the installation checks owner/postfix, undoes a partial installation on failure and removes only its own owner. The plugin keeps the hooks during the destruction of the host and discards the installation in `Application.quitting`, not in `OnDestroy`.
- AppID 1330000, Steam build 25240684 and Unity 2022.3.62f2 are documented identity of the inspected target, not three additional checks of the runtime gate. There is no general implementation of detailed combat, enemies, quests or persistence just because those domains appear in the inventory.

- UI family implemented in `Gumatos.RealmApi.UI`: `UIFactory`, `ActionBarUI`, `SkillTreeUI`, `MenuUI` and `TooltipHelper`. Explicit binding through `UiFamily.Bind`, requirement resolution by signature, thread guard and a separate mutation opt-in (`allowMutation: true`).
- Helpers to clone native UI, wire clicks, copy layout, change UGUI text/icon and destroy objects. `AddButton`/`AddTab` register requests and ask the host to rebuild; they do not create the complete visual element. TextMeshPro and full tooltip filling are not covered.
- Four observational hooks: `game.awake`, `ui.skill-tree.updated`, `ui.localized` and `combat.turn-started`. A notification bus with disposable subscription and isolation of subscriber failures.
- Hooks disabled by default (`Safety.EnableHooks=false`). Even with the opt-in, installation by the plugin requires the game version `1.3.1` and the SHA-256 of `Assembly-CSharp.dll` to equal the declared identity; missing or divergent values refuse the installation. This gate protects the plugin hooks, it is not a global lock of the UI family.
- Existing consumers in the project code: RoguelikeSkillTreeVisualizer (RSTV, `UIFactory.Clone` and `UIFactory.BindClick`), RoguelikeDebugger (optional probe of the identity by reflection, keeping local mode without the API) and the observational bridge RealmApi → KitSdk (separate adapter, explicitly wired by the host). These consumers are not included in this package.
- Offline validation recorded in `api/docs/smoke-result.json` (2026-10-11): smoke suite with 62 tests and zero failures; public UI signatures checked by metadata. That is an earlier result, not a new execution by the CHG-REV audit. It does not replace validation inside the game process: BepInEx/Unity runtime, gameplay, saves, multiplayer and visual composition remain unexercised in this preparation.
- Metadata and package page prepared as a Mod, category `mods` of the `stolen-realm` community. Official 256×256 icon provided by the author (`api/icon.png`, 107.728 bytes, SHA-256 `2b6673512d4250db…`), replacing the previous placeholder.

This entry describes the current implementation, not a completed publication. The project packer already assembles the package with `RealmApi.dll`, `RealmApi.Core.dll` and `RealmApi.Hooks.dll` together in `plugins/RealmApi/`, generating `dist/gumatos-RealmApi-0.1.0.zip`. No installation or publication is authorized by this changelog.
