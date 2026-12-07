using System;
using BetterPortuguese.Core;

internal static class EventTextTests
{
    private static void Check(bool yes, string message = "BP-EVENTO assertion") { if (!yes) throw new Exception(message); }

    private static void Same(string incoming, string expected, string label, bool portuguese = true, Settings settings = null, string expectedReason = null)
    {
        if (settings == null) settings = new Settings();
        string result = EventText.Line(incoming, portuguese, settings, out string reason);
        Check(result == expected, label + ": veio " + Quote(result) + " esperado " + Quote(expected));
        if (expectedReason != null) Check(reason == expectedReason, label + ": motivo " + Quote(reason) + " esperado " + Quote(expectedReason));
        if (result == incoming) Check(result == incoming && EventText.Line(result, portuguese, settings, out _) == result, label + ": nao e idempotente");
    }

    private static void Node(string incoming, string expected, string label, bool portuguese = true, Settings settings = null, string expectedReason = null)
    {
        if (settings == null) settings = new Settings();
        string result = EventText.NodeLabel(incoming, portuguese, settings, out string reason);
        Check(result == expected, label + ": veio " + Quote(result) + " esperado " + Quote(expected));
        if (expectedReason != null) Check(reason == expectedReason, label + ": motivo " + Quote(reason) + " esperado " + Quote(expectedReason));
    }

    private static string Quote(string text) => text == null ? "<null>" : "\"" + text + "\"";

    // Reimplementação LITERAL da regra que a DLL 0.2.6 executava: tabela por igualdade exata,
    // aplicada sem consultar Ativo/Variante/idioma. Serve só como controle negativo do defeito
    // reproduzido (DIN-01) — não é chamada pelo produto.
    private static string LegacyApply(string atual, string english, string portuguese)
        => atual == "Reroll a skill" ? portuguese : english;

    public static void Run(Action<string, Action> test)
    {
        // ---- Reprodução do defeito (DIN-01) pelo comportamento legado ----
        test("DIN-01 legado traduz mesmo em ingles e em Original", () =>
        {
            Check(LegacyApply("Reroll a skill", "Reroll a skill", "Rerolar uma habilidade") == "Rerolar uma habilidade",
                "o controle legado deveria reproduzir a troca indevida");
            Check(EventText.Line("Reroll a skill", portuguese: false, new Settings(), out _) == "Reroll a skill",
                "a regra corrigida NAO pode traduzir em ingles");
            Check(EventText.Line("Reroll a skill", portuguese: true, new Settings(variant: Conjunto.Original), out _) == "Reroll a skill",
                "a regra corrigida NAO pode traduzir em Original");
        });

        // ---- PT-BR + Corrigido + Ativo: caminho positivo ----
        Same("Reroll a skill", "Rerolar uma habilidade", "reroll linha inteira", expectedReason: null);
        Same("Level up Fortunes", "Aumente o nível das suas Fortunas", "fortunas linha inteira");
        Same("Battle, <neg>50 gold</neg>", "Batalha, <neg>50 gold</neg>", "dificuldade + ouro");
        Same("Hard Battle", "Batalha Difícil", "dificuldade dificil isolada");
        Same("Boss Battle", "Batalha contra o Chefe", "dificuldade chefe");

        // Composição real: enum + fragmento + manualEffectText, separados por ", ".
        Same("Battle, 50 gold, Level up Fortunes", "Batalha, 50 gold, Aumente o nível das suas Fortunas",
            "texto misto com numero", expectedReason: null);

        // Tags/links e identificadores ficam intactos; só o segmento manual muda.
        Same("Reroll a skill, <link=1234><color=#FFFFFF>[Skill]</color></link>",
            "Rerolar uma habilidade, <link=1234><color=#FFFFFF>[Skill]</color></link>", "tags e link preservados");
        Same("Battle, <pos>[Fortuna]</pos>, Level up Fortunes", "Batalha, <pos>[Fortuna]</pos>, Aumente o nível das suas Fortunas",
            "tres segmentos com tag");
        Same("Level up Fortunes, {STA=12}", "Aumente o nível das suas Fortunas, {STA=12}", "STA preservado");

        // CONTROLES NEGATIVOS: nada de substring/heurística, nada de tradução aleatória.
        Same("Reroll a skill!", "Reroll a skill!", "pontuacao impede casamento", expectedReason: EventText.Unknown);
        Same("Reroll a skill extra", "Reroll a skill extra", "texto maior nao casa", expectedReason: EventText.Unknown);
        Same("Battlefield", "Battlefield", "substring nao casa", expectedReason: EventText.Unknown);
        Same("Um texto qualquer do evento", "Um texto qualquer do evento", "linha desconhecida", expectedReason: EventText.Unknown);
        Same("Battle, Battlefield", "Batalha, Battlefield", "misto: so o segmento exato muda");

        // ---- Guardas de estado: nativo intacto em todos os postfixes ----
        foreach (var (settings, reason) in new[]
                 {
                     (new Settings(active: false), "Ativo=false"),
                     (new Settings(variant: Conjunto.Original), "Conjunto=Original"),
                     (new Settings(valid: false), "config invalida"),
                 })
        {
            Same("Reroll a skill", "Reroll a skill", "guarda linha " + reason, settings: settings, expectedReason: reason);
            Same("Battle, 50 gold", "Battle, 50 gold", "guarda composicao " + reason, settings: settings, expectedReason: reason);
            Node("Battle", "Battle", "guarda no " + reason, settings: settings, expectedReason: reason);
        }
        Same("Reroll a skill", "Reroll a skill", "idioma ingles", portuguese: false, expectedReason: "idioma diferente de pt-BR");
        Same("Battle, 50 gold", "Battle, 50 gold", "idioma ingles composicao", portuguese: false, expectedReason: "idioma diferente de pt-BR");
        Node("Hard Battle", "Hard Battle", "idioma ingles no", portuguese: false, expectedReason: "idioma diferente de pt-BR");

        // Troca de idioma em runtime: a decisao e por chamada, sem cache.
        test("BP-EVENTO troca de idioma em runtime sem cache", () =>
        {
            var settings = new Settings();
            Check(EventText.Line("Reroll a skill", true, settings, out _) == "Rerolar uma habilidade");
            Check(EventText.Line("Reroll a skill", false, settings, out _) == "Reroll a skill");
            Check(EventText.Line("Reroll a skill", true, settings, out _) == "Rerolar uma habilidade");
        });

        // ---- Rotulos de no (NavNodeVotingButton) ----
        Node("Battle", "Batalhar", "no batalha");
        Node("Hard Battle", "Batalha Difícil", "no batalha dificil");
        Node("Rest", "Descanso", "no descanso");
        Node("Shop", "Shop", "no desconhecido", expectedReason: EventText.Unknown);
        Node("Battlefield", "Battlefield", "no substring", expectedReason: EventText.Unknown);
        Node("", "", "no vazio", expectedReason: EventText.Unknown);

        // Nulo nao lanca e nao inventa.
        test("BP-EVENTO nulo nao lanca", () =>
        {
            Check(EventText.Line(null, true, new Settings(), out string reason1) == null && reason1 != null);
            Check(EventText.NodeLabel(null, true, new Settings(), out string reason2) == null && reason2 != null);
            Check(EventText.Line("Reroll a skill", true, null, out string reason3) == "Reroll a skill" && reason3 == "config invalida");
        });

        // Anti-regra: a troca global (proibida pelo cartao) quebraria estes casos.
        test("BP-EVENTO anti-regra da troca global", () =>
        {
            Check(EventText.Line("O Battle do campo", true, new Settings(), out _) == "O Battle do campo");
            Check(EventText.Line("Battle", true, new Settings(), out _) == "Batalha");
            Check(EventText.NodeLabel("Battle", true, new Settings(), out _) == "Batalhar");
        });
    }
}
