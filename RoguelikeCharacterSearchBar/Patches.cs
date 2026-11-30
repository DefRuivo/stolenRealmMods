using System;
using HarmonyLib;

namespace RoguelikeCharacterSearchBar
{
    internal static class SearchPatch
    {
        internal static void Run(Action update, string surface)
        {
            try
            {
                update();
            }
            catch (Exception error)
            {
                // The search bar is optional; failure must not abort a native window transition.
                Plugin.Log.LogWarning($"RCS: {surface}: {error}");
            }
        }
    }

    [HarmonyPatch(typeof(PresetManager), nameof(PresetManager.OpenWindow), new Type[] { })]
    internal static class Patch_CreationWindow
    {
        [HarmonyPostfix]
        private static void Postfix(PresetManager __instance)
        {
            SearchPatch.Run(() => SearchCoordinator.OnCreationOpened(__instance), "creation");
        }
    }

    /// <summary>
    /// PresetManager.UpdateRoguelikeCharacterPresetTiles (l.690): a lista de cards foi reconstruida
    /// (abertura, desbloqueio). Reaplicar o filtro e garantir a caixa.
    /// </summary>
    [HarmonyPatch(typeof(PresetManager), nameof(PresetManager.UpdateRoguelikeCharacterPresetTiles), new Type[] { })]
    internal static class Patch_PresetTiles
    {
        [HarmonyPostfix]
        private static void Postfix(PresetManager __instance)
        {
            SearchPatch.Run(() => SearchCoordinator.OnPresetTilesRebuilt(__instance), "preset list");
        }
    }

    // GUIManager calls OpenWindow directly after creating a character. The convenience opener
    // OpenCharacterChoiceManager routes to the same window, but is not the only entry point.
    [HarmonyPatch(typeof(CharacterChoiceManager), nameof(CharacterChoiceManager.OpenWindow), new Type[] { })]
    internal static class Patch_SelectionWindow
    {
        [HarmonyPostfix]
        private static void Postfix(CharacterChoiceManager __instance)
        {
            SearchPatch.Run(() => SearchCoordinator.OnSelectionOpened(__instance), "selection");
        }
    }
}
