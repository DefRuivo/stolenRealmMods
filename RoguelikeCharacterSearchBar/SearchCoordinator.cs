namespace RoguelikeCharacterSearchBar
{
    internal static class SearchCoordinator
    {
        internal static void OnCreationOpened(PresetManager manager)
        {
            if (manager == null || manager.RogulikeWindow == null || !manager.RogulikeWindow.activeInHierarchy) return;
            var creation = manager.GetComponent<CreationSearchUi>();
            if (creation == null) creation = manager.gameObject.AddComponent<CreationSearchUi>();
            creation.Ensure(manager);
        }

        internal static void OnPresetTilesRebuilt(PresetManager manager)
        {
            if (manager == null) return;
            var creation = manager.GetComponent<CreationSearchUi>();
            if (creation != null) creation.Apply();
        }

        internal static void OnSelectionOpened(CharacterChoiceManager manager)
        {
            if (manager == null) return;
            var selection = manager.GetComponent<SelectionSearchUi>();
            var networking = NetworkingManager.Instance;
            if (networking == null || networking.NetworkManager?.Root?.PlayingRoguelike != true)
            {
                if (selection != null) selection.Deactivate();
                return;
            }

            if (selection == null) selection = manager.gameObject.AddComponent<SelectionSearchUi>();
            selection.Ensure(manager);
        }
    }
}
