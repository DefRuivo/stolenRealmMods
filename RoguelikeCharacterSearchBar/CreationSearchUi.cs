using System.Collections.Generic;
using UnityEngine;


namespace RoguelikeCharacterSearchBar
{
    /// <summary>
    /// Caixa de busca da tela "Character Creation / UI / Roguelike". Filtra
    /// PresetManager.CharacterPresetTiles. O card da classe SELECIONADA nunca é escondido, para
    /// que o jogador continue vendo o que o botão Accept vai criar.
    /// </summary>
    internal sealed class CreationSearchUi : MonoBehaviour
    {
        private const string BoxName = "RCS Search (Creation)";

        private readonly HashSet<GameObject> hiddenByUs = new HashSet<GameObject>();
        private PresetManager manager;
        private CreationSearchField field;
        private string query = string.Empty;
        private bool announcedDiagnostics;

        internal void Ensure(PresetManager presetManager)
        {
            if (presetManager == null)
            {
                return;
            }

            manager = presetManager;
            GameObject window = presetManager.RogulikeWindow;
            if (window == null || !(window.transform is RectTransform panel))
            {
                Plugin.Log.LogWarning("RCS: RogulikeWindow nulo; caixa de busca da criacao nao criada.");
                return;
            }

            if (!window.activeInHierarchy) return;

            if (field != null)
            {
                if (field.transform.parent == panel)
                {
                    Apply();
                    return;
                }

                DestroyBox();
            }

            var header = panel.Find("Header") as RectTransform;
            field = CreationSearchField.Create(panel, header, presetManager.nameFieldRoguelike, BoxName, OnChanged);
            if (field == null)
            {
                Plugin.Log.LogWarning("RCS: cabecalho ou campo de nome nativo indisponivel; busca da criacao nao criada.");
                return;
            }

            query = string.Empty;
            LogDiagnostics(panel, (RectTransform)field.transform);
            Plugin.Log.LogInfo("RCS: caixa de busca criada na tela de criacao.");
        }

        private void LateUpdate()
        {
            if (field == null || manager == null)
            {
                return;
            }

            GameObject window = manager.RogulikeWindow;
            if (window == null || !window.activeInHierarchy)
            {
                Restore();
                return;
            }

            if (Time.frameCount % 15 == 0)
            {
                Apply();
            }
        }

        internal void Apply()
        {
            if (manager == null)
            {
                return;
            }

            List<CharacterPresetTile> tiles = manager.CharacterPresetTiles;
            if (tiles == null)
            {
                return;
            }

            CharacterPresetFile selected = manager.CharacterPreset;
            foreach (CharacterPresetTile tile in tiles)
            {
                if (tile == null)
                {
                    continue;
                }

                CharacterPresetFile preset = tile.CharacterPresetFile;
                bool matches = preset == null || preset == selected || SearchQuery.Matches(query, SearchTargets.Fields(preset));
                TileVisibility.Apply(tile.gameObject, matches, hiddenByUs);
            }
        }

        private void OnChanged(string value)
        {
            query = value ?? string.Empty;
            Apply();
        }

        private void Restore()
        {
            if (hiddenByUs.Count > 0)
            {
                TileVisibility.RestoreAll(hiddenByUs);
            }
        }

        private void OnDisable() => Restore();

        private void DestroyBox()
        {
            Restore();
            if (field != null)
            {
                field.gameObject.SetActive(false);
                Object.Destroy(field.gameObject);
                field = null;
            }

            query = string.Empty;
        }

        private void LogDiagnostics(RectTransform panel, RectTransform dock)
        {
            if (announcedDiagnostics)
            {
                return;
            }

            announcedDiagnostics = true;
            Plugin.Log.LogInfo($"RCS DIAG criacao layout=left-of-panel panel='{panel.name}' dock={dock.rect.width:F1}x{dock.rect.height:F1}");
        }
    }
}
