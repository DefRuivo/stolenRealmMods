using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace RoguelikeCharacterSearchBar
{
    /// <summary>
    /// Caixa de busca da tela "Character Selection / Panels / Available Characters". Filtra SOMENTE
    /// os cards de notInPartyHolder. O card de criar personagem e o card selecionado nunca são
    /// escondidos; os cards do grupo atual (partyHolder) não são tocados.
    /// </summary>
    internal sealed class SelectionSearchUi : MonoBehaviour
    {
        private const string BoxName = "RCS Search (Selection)";
        private static readonly System.Reflection.FieldInfo SlotsField = AccessTools.Field(typeof(CharacterChoiceManager), "notInPartySlots");
        private static readonly System.Reflection.FieldInfo CharactersField = AccessTools.Field(typeof(CharacterChoiceManager), "notInPartyChars");

        private readonly HashSet<GameObject> hiddenByUs = new HashSet<GameObject>();
        private CharacterChoiceManager manager;
        private InputField box;
        private RectTransform title;
        private string query = string.Empty;
        private bool announcedDiagnostics;

        internal void Ensure(CharacterChoiceManager choiceManager)
        {
            if (choiceManager == null)
            {
                return;
            }

            if (SlotsField?.FieldType != typeof(List<CharacterChoiceItem>) || CharactersField?.FieldType != typeof(List<Character>))
            {
                Plugin.Log.LogWarning("RCS: lista nativa de personagens indisponivel; busca da selecao desativada.");
                return;
            }

            if (manager != choiceManager)
            {
                Deactivate();
                manager = choiceManager;
            }
            if (box != null)
            {
                if (title != null && box.transform.parent == title.parent)
                {
                    ResetQuery();
                    return;
                }

                DestroyBox();
            }

            title = UiPlacement.FindTitle(choiceManager.transform, OptionsManager.Localize("Available Characters"));
            if (title == null || !(title.parent is RectTransform header))
            {
                Plugin.Log.LogWarning("RCS: cabecalho 'Available Characters' nao encontrado na selecao; caixa nao criada.");
                return;
            }

            box = UiPlacement.CreateBox(choiceManager.renameCharacterInput, header, BoxName, OnChanged);
            ResetQuery();
        }

        private void LateUpdate()
        {
            if (box == null || manager == null)
            {
                return;
            }

            if (!manager.gameObject.activeInHierarchy)
            {
                Restore();
                return;
            }

            bool interval = Time.frameCount % 15 == 0;
            if (interval || !box.gameObject.activeSelf)
            {
                bool fits = UiPlacement.TryFitLeftOfTitle((RectTransform)box.transform, title);
                if (box.gameObject.activeSelf != fits)
                {
                    if (!fits) ResetQuery();
                    box.gameObject.SetActive(fits);
                }

                if (fits && !announcedDiagnostics)
                {
                    announcedDiagnostics = true;
                    Plugin.Log.LogInfo("RCS: caixa de busca criada na tela de selecao.");
                }
            }

            if (interval && box.gameObject.activeSelf)
            {
                Apply();
            }
        }

        private void Apply()
        {
            ApplyToNativeSlots(query);
            if (query.Length == 0) hiddenByUs.Clear();
        }

        private void ApplyToNativeSlots(string filter)
        {
            if (manager == null || !(SlotsField.GetValue(manager) is List<CharacterChoiceItem> slots) ||
                !(CharactersField.GetValue(manager) is List<Character> available))
            {
                return;
            }

            // Native refresh packs the list into the leading slots. It deactivates excess
            // pooled slots without clearing their old Character, which can even appear twice.
            // Only the game's current slot/character pairs can be hidden OR restored by us.
            CharacterChoiceItem selected = manager.selectedCharacterChoiceItem;
            int count = Mathf.Min(slots.Count, available.Count);
            for (int i = 0; i < count; i++)
            {
                var slot = slots[i];
                var character = available[i];
                if (slot == null || character == null || slot.Character != character || character.IsDeleted || character.SelectedForBattle)
                {
                    continue;
                }

                bool matches = filter.Length == 0 || slot == selected || SearchQuery.Matches(filter, SearchTargets.Fields(character));
                TileVisibility.Apply(slot.gameObject, matches, hiddenByUs);
            }
        }

        private void OnChanged(string value)
        {
            query = value ?? string.Empty;
            Apply();
        }

        private void ResetQuery()
        {
            if (box != null)
            {
                box.SetTextWithoutNotify(string.Empty);
            }

            query = string.Empty;
            Restore();
        }

        private void Restore()
        {
            if (hiddenByUs.Count > 0)
            {
                ApplyToNativeSlots(string.Empty);
                hiddenByUs.Clear();
            }
        }

        private void OnDisable() => Restore();

        private void DestroyBox()
        {
            Restore();
            if (box != null)
            {
                box.gameObject.SetActive(false);
                Object.Destroy(box.gameObject);
                box = null;
            }

            query = string.Empty;
        }

        internal void Deactivate()
        {
            DestroyBox();
            manager = null;
            title = null;
        }
    }
}
