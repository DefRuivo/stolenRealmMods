namespace RoguelikeCharacterSearchBar
{
    /// <summary>
    /// Monta os textos pesquisaveis. A classe aparece DUAS vezes de proposito: o nome localizado
    /// (Monge) e o nome cru/chave (Monk) — classes injetadas por outros mods (Shadowbringer) nao
    /// tem traducao e so casam pelo cru.
    /// </summary>
    internal static class SearchTargets
    {
        internal static string[] Fields(Character character)
        {
            if (character == null)
            {
                return new[] { string.Empty };
            }

            CharacterPresetFile preset = character.CharacterPresetFile;
            string raw = preset != null ? preset.PresetName : string.Empty;
            return new[] { character.CharacterName, Localized(raw), raw };
        }

        internal static string[] Fields(CharacterPresetFile preset)
        {
            if (preset == null)
            {
                return new[] { string.Empty };
            }

            return new[] { Localized(preset.PresetName), preset.PresetName };
        }

        private static string Localized(string presetName)
        {
            return string.IsNullOrEmpty(presetName) ? string.Empty : OptionsManager.Localize(presetName);
        }
    }
}
