# Roguelike Character Search Bar

Find the class you want to play or the character you already created without scrolling through every card. Search updates while you type.

- **Version:** 0.1.0
- **Game:** Stolen Realm, Roguelike mode. Tested on Steam build 26878331 (1.4.9), in single-player.
- **Requires:** `BepInEx-BepInExPack-5.4.2305`. No other mod is required.
- **BepInEx GUID:** `com.gumatos.roguelikecharactersearchbar`

## Where to search

- **Character creation:** use **Search** to the left of the character panel. It matches class or preset names, including the name shown in your current language. The field uses the same size and visual style as **Character Name**, with a blinking caret when focused.
- **Select Party:** use **Search** to the left of **Available Characters**. Type all or part of a character name or its class. A Monk called Arthur can be found using `Arthur`, `Monk`, or `Monge` with the Brazilian Portuguese interface.

Search ignores capitalization and accents. If you type several words, each must match. Clear the field to restore the list. The selected card and **Create New Character** remain visible if the game has them available; **Current Party** is not filtered.

This mod only adds local UI. It does not change characters, saves, class unlocks, or game rules. It does not require the host to install anything; multiplayer was not part of the release test.

## Install or remove

1. Select **Stolen Realm** in your mod manager and install **RoguelikeCharacterSearchBar** by **DefRuivo_StolenRealmMods**. The manager installs BepInEx if needed.
2. Launch the game with **Start modded**. No configuration is required.

If you used the private preview, remove the old `RoguelikeCharacterSearch.dll` from your profile before installing this package. The release does not run alongside the preview.

For a manual installation, install BepInEx first and extract the ZIP's `plugins` folder into `BepInEx`. To uninstall, disable the mod in your manager or remove `BepInEx/plugins/RoguelikeCharacterSearchBar/` with the game closed. There is no save migration.

## Build from source

Use the Stolen Realm references in the local `lib/` folder and build Release without deploying:

```sh
dotnet build RoguelikeCharacterSearchBar/RoguelikeCharacterSearchBar.csproj -c Release -p:DeployToBepInEx=false
```

## Português (Brasil)

Na criação do Roguelike, **Buscar** fica à esquerda do painel e filtra as classes enquanto você digita. Em **Personagens Disponíveis**, procure pelo nome ou pela classe: o Arthur pode aparecer tanto com `Arthur` quanto com `Monge`. Apagar a busca restaura a lista. O **Grupo Atual** não é filtrado.

Instale **RoguelikeCharacterSearchBar** no perfil do Stolen Realm e abra o jogo pelo gerenciador no modo modado. Se tiver a versão de teste `RoguelikeCharacterSearch.dll`, retire-a antes de instalar a pública.
