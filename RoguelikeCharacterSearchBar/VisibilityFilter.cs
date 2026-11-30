namespace RoguelikeCharacterSearchBar
{
    public enum VisibilityAction
    {
        None = 0,
        Hide = 1,
        Show = 2
    }

    /// <summary>
    /// Regra de "esconder sem mostrar o que o jogo escondeu". Só é permitido esconder o que estava
    /// visível, e só é permitido reexibir o que NÓS escondemos antes.
    /// </summary>
    public static class VisibilityFilter
    {
        public static VisibilityAction Decide(bool activeNow, bool matches, bool hiddenByUs)
        {
            if (!matches)
            {
                return activeNow ? VisibilityAction.Hide : VisibilityAction.None;
            }

            return hiddenByUs ? VisibilityAction.Show : VisibilityAction.None;
        }
    }
}
