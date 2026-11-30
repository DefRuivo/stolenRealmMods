using System;
using System.Globalization;
using System.Text;

namespace RoguelikeCharacterSearchBar
{
    /// <summary>
    /// Regras de casamento puras (sem tipos UnityEngine) para poderem rodar no projeto offline.
    /// Normaliza caixa e acentos e exige TODOS os termos da consulta em qualquer campo.
    /// </summary>
    public static class SearchQuery
    {
        public static string Normalize(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            string decomposed = value.Normalize(NormalizationForm.FormD);
            var buffer = new StringBuilder(decomposed.Length);
            bool pendingSpace = false;
            foreach (char c in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                {
                    continue;
                }

                if (char.IsWhiteSpace(c))
                {
                    pendingSpace = buffer.Length > 0;
                    continue;
                }

                if (pendingSpace)
                {
                    buffer.Append(' ');
                    pendingSpace = false;
                }

                buffer.Append(char.ToLowerInvariant(c));
            }

            return buffer.ToString();
        }

        /// <summary>Consulta vazia (ou só espaços) aceita tudo.</summary>
        public static bool Matches(string query, params string[] fields)
        {
            string normalizedQuery = Normalize(query);
            if (normalizedQuery.Length == 0)
            {
                return true;
            }

            var haystack = new StringBuilder();
            if (fields != null)
            {
                foreach (string field in fields)
                {
                    string normalized = Normalize(field);
                    if (normalized.Length == 0)
                    {
                        continue;
                    }

                    if (haystack.Length > 0)
                    {
                        haystack.Append(' ');
                    }

                    haystack.Append(normalized);
                }
            }

            string text = haystack.ToString();
            foreach (string term in normalizedQuery.Split(' '))
            {
                if (term.Length > 0 && text.IndexOf(term, StringComparison.Ordinal) < 0)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
