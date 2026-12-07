using System;
using System.Collections.Generic;

namespace BetterPortuguese.Core;

/// <summary>
/// Decisão PURA das linhas dinâmicas de evento (DIN-01/DIN-02).
///
/// Por que existe separado do patch: o texto dessas linhas não passa por `OptionsManager.Localize`
/// no caminho que interessa — ele é composto por `EventResultEffect.GetActionDetails` (enum de
/// dificuldade + fragmentos localizados + tokens de efeito) e pelos `manualEffectText` do asset,
/// que entram CRUS. A regra só pode trocar as linhas manuais conhecidas e o enum de dificuldade;
/// qualquer outra coisa (tags/link, números, ouro, resultado, voto) fica byte a byte como veio.
///
/// Toda a função consulta o MESMO estado das outras camadas (`Composition.Enabled`): Original,
/// Ativo=false, config inválida e idioma diferente de pt-BR devolvem o texto NATIVO intacto.
/// </summary>
internal static class EventText
{
    // manualEffectText conhecidos: o jogo concatena esses textos com ", " e nunca os localiza.
    private static readonly Dictionary<string, string> Effects = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Reroll a skill"] = "Rerolar uma habilidade",
        ["Level up Fortunes"] = "Aumente o nível das suas Fortunas",
    };

    // `EventAction.battleDifficultyType.ToString()` entra cru via GUIManager.SpaceOutString:
    // Battle / HardBattle / BossBattle viram "Battle" / "Hard Battle" / "Boss Battle".
    private static readonly Dictionary<string, string> Difficulties = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Battle"] = "Batalha",
        ["Hard Battle"] = "Batalha Difícil",
        ["Boss Battle"] = "Batalha contra o Chefe",
    };

    // Rótulo do nó de votação: `NavNodeVotingButton.NodeType` troca o enum por Battle/Hard Battle/Rest
    // e depois chama Localize; quando o funil devolve a fonte em inglês, o postfix fecha pelo display.
    private static readonly Dictionary<string, string> Nodes = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Battle"] = "Batalhar",
        ["Hard Battle"] = "Batalha Difícil",
        ["Rest"] = "Descanso",
    };

    public const string Unknown = "linha sem traducao";

    /// <summary>
    /// Linha de efeito composta (GetActionDetails/TailorEventText ou manualEffectText).
    /// Só substitui segmentos separados por ", " que sejam EXATAMENTE uma linha manual conhecida
    /// ou o enum de dificuldade. O restante — tags, links, números, ouro e resultado — é preservado.
    /// </summary>
    public static string Line(string incoming, bool portuguese, Settings settings, out string reason)
    {
        if (incoming == null) { reason = "texto nulo"; return null; }
        if (!Composition.Enabled(settings, portuguese, out reason)) return incoming;

        string result = TranslateSegments(incoming, Effects, Difficulties);
        if (result == incoming) { reason = Unknown; return incoming; }
        reason = null;
        return result;
    }

    /// <summary>Rótulo de nó de votação; casamento é da string inteira (nada de substring).</summary>
    public static string NodeLabel(string incoming, bool portuguese, Settings settings, out string reason)
    {
        if (incoming == null) { reason = "texto nulo"; return null; }
        if (!Composition.Enabled(settings, portuguese, out reason)) return incoming;
        if (Nodes.TryGetValue(incoming, out string translated)) { reason = null; return translated; }
        reason = Unknown;
        return incoming;
    }

    // Quebra em segmentos nos ", " de nível zero (fora de <...>, [...] e {...}) e só troca o
    // segmento cujo texto inteiro casa. Reconstrução usa os separadores originais: sem casamento,
    // a string devolvida é idêntica à de entrada.
    private static string TranslateSegments(string text, Dictionary<string, string> effects, Dictionary<string, string> difficulties)
    {
        var pieces = new List<(int Start, int Length, bool Separator)>();
        int start = 0;
        int depthAngle = 0, depthSquare = 0, depthBrace = 0;
        for (int i = 0; i + 1 < text.Length; i++)
        {
            char c = text[i];
            if (c == '<') depthAngle++;
            else if (c == '>' && depthAngle > 0) depthAngle--;
            else if (c == '[') depthSquare++;
            else if (c == ']' && depthSquare > 0) depthSquare--;
            else if (c == '{') depthBrace++;
            else if (c == '}' && depthBrace > 0) depthBrace--;
            if (c == ',' && text[i + 1] == ' ' && depthAngle == 0 && depthSquare == 0 && depthBrace == 0)
            {
                pieces.Add((start, i - start, false));
                pieces.Add((i, 2, true));
                start = i + 2;
                i++;
            }
        }
        pieces.Add((start, text.Length - start, false));

        bool changed = false;
        var builder = new System.Text.StringBuilder(text.Length + 8);
        foreach (var piece in pieces)
        {
            if (piece.Separator) { builder.Append(", "); continue; }
            string segment = text.Substring(piece.Start, piece.Length);
            if (effects.TryGetValue(segment, out string translated) || difficulties.TryGetValue(segment, out translated))
            {
                builder.Append(translated);
                changed = true;
            }
            else
            {
                builder.Append(segment);
            }
        }
        return changed ? builder.ToString() : text;
    }
}
