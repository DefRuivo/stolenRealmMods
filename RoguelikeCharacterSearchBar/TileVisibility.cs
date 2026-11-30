using System.Collections.Generic;
using UnityEngine;

namespace RoguelikeCharacterSearchBar
{
    internal static class TileVisibility
    {
        internal static void Apply(GameObject target, bool matches, HashSet<GameObject> hiddenByUs)
        {
            if (target == null)
            {
                return;
            }

            switch (VisibilityFilter.Decide(target.activeSelf, matches, hiddenByUs.Contains(target)))
            {
                case VisibilityAction.Hide:
                    target.SetActive(false);
                    hiddenByUs.Add(target);
                    break;
                case VisibilityAction.Show:
                    target.SetActive(true);
                    hiddenByUs.Remove(target);
                    break;
            }
        }

        /// <summary>Devolve ao jogo tudo o que este mod escondeu (nunca mexe no que o jogo escondeu).</summary>
        internal static void RestoreAll(HashSet<GameObject> hiddenByUs)
        {
            foreach (GameObject go in hiddenByUs)
            {
                if (go != null && !go.activeSelf)
                {
                    go.SetActive(true);
                }
            }

            hiddenByUs.Clear();
        }
    }
}
