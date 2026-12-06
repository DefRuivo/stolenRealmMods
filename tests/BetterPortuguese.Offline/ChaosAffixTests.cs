using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using BetterPortuguese.Core;
using BetterPortuguese.Runtime;

internal static class ChaosAffixTests
{
    private const string Purge = "Dispels 1 random beneficial effect from each player and summon at the start of its turn.";
    private const string Summon = "Summons 2 random Champions every turn.";
    private const string LegacyPurge = "Dispels the players' beneficial effects at the start of its turn.";
    private const string Council = "No Conselho, só um conselheiro ativa este afixo por rodada.";
    private const string BossTurn = "No início do turno do chefe, ";

    // The input shape is the single native Odin entry in 27153428 for each key.
    // This suite runs the production overlay with stub LocalizationEntry objects, not game combat.
    private static readonly (string Key, string Native, string Corrected)[] Targets =
    {
        ("Summoning", "Invocador", "Invocação"),
        (Purge, "Remove 1 efeito benéfico aleatório de cada jogador e invocação no início de seu turno.",
            BossTurn + "cada adversário que possa ser alvo, incluindo as invocações dos jogadores, perde até 1 efeito visível, dissipável e não prejudicial, escolhido ao acaso. " + Council),
        (Summon, "Invoca 2 campeões aleatórios a cada turno.",
            BossTurn + "invoca até 2 campeões aleatórios em hexágonos livres. " + Council)
    };

    private static List<LocalizationEntry> GameList(string key, string value) =>
        new List<LocalizationEntry> { new LocalizationEntry { Key = key, Value = value } };

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static IEnumerable<string> Numbers(string text) => Regex.Matches(text, @"\d+").Select(x => x.Value);

    public static void Run(Action<string, Action> test, Catalog real)
    {
        var overlay = new Overlay<LocalizationEntry>(real, Bindings.Equal, Bindings.Clone, new OnceLog(_ => { }));
        var active = new Settings();
        foreach (var c in Targets)
            test("Caos PT-BR chave exata: " + c.Key, () =>
            {
                var input = GameList(c.Key, c.Native);
                var output = overlay.Resolve(c.Key, true, true, active, input);
                Check(output.Count == 1 && output[0].Value == c.Corrected, $"Esperado [{c.Corrected}], obtido [{output[0].Value}]");
                Check(!ReferenceEquals(input, output) && input[0].Value == c.Native, "Lista nativa não deve ser editada");
                var original = real.Original.Records[c.Key].Entries.Single();
                Check(Bindings.Equal(input[0], original), "Âncora nativa/variante divergente");
                Check(Bindings.Equal(output[0], real.Corrected.Records[c.Key].Entries.Single()), "Campos serializados divergentes");
                Check(Numbers(c.Native).SequenceEqual(Numbers(c.Corrected)), "Número da chave alterado");
                Check(TokenGuard.Inventory(c.Native).SequenceEqual(TokenGuard.Inventory(c.Corrected)), "Tokens da chave alterados");
            });

        test("Caos não afeta EN, BP Original/desligado ou lista divergente", () =>
        {
            foreach (var c in Targets)
            {
                var input = GameList(c.Key, c.Native);
                var en = GameList(c.Key, c.Key);
                var foreign = GameList(c.Key, "PT-BR de outra revisão");
                var empty = new List<LocalizationEntry>();
                Check(ReferenceEquals(en, overlay.Resolve(c.Key, false, false, active, en)), "EN foi substituído");
                Check(ReferenceEquals(input, overlay.Resolve(c.Key, false, true, active, input)), "Idioma pedido não é PT-BR");
                Check(ReferenceEquals(input, overlay.Resolve(c.Key, true, false, active, input)), "Idioma efetivo não é PT-BR");
                Check(ReferenceEquals(input, overlay.Resolve(c.Key, true, true, new Settings(active: false), input)), "BP desligado");
                Check(ReferenceEquals(input, overlay.Resolve(c.Key, true, true, new Settings(variant: Conjunto.Original), input)), "BP Original");
                Check(ReferenceEquals(foreign, overlay.Resolve(c.Key, true, true, active, foreign)), "Baseline divergente sobrescrito");
                Check(ReferenceEquals(empty, overlay.Resolve(c.Key, true, true, active, empty)), "Baseline vazio sobrescrito");
                Check(overlay.Resolve(c.Key, true, true, active, null) == null, "Âncora presente confundida com ausência");
            }
        });

        test("Caos controles: rótulos, habilidades, Conselho, item e descrição legada", () =>
        {
            foreach (var (key, native) in new[]
            {
                ("Purging", "Purgador"), ("Chaos Touched", "Tocado pelo Caos"), ("The Council", "O Conselho"),
                ("The Council's health pool is shared.", "A reserva de saúde do Conselho é compartilhada."),
                ("Nature Summoning I", "Invocação da Natureza I"), ("Monster Summoning IV", "Invocação de Monstros IV"),
                ("Scroll of Monster Summoning", "Pergaminho de Invocação de Monstros"), ("Chaos Loop", "Laço do Caos"),
                ("Distilled Chaos", "Caos Destilado"), (LegacyPurge, "Dissipa os efeitos benéficos dos jogadores no início do turno dele."),
                ("Summoning ", "Rótulo-isca com espaço"), ("summoning", "Rótulo-isca com caixa diferente")
            })
            {
                var input = GameList(key, native);
                Check(!real.Changed.ContainsKey(key), "Override indevido: " + key);
                Check(ReferenceEquals(input, overlay.Resolve(key, true, true, active, input)), "Controle substituído: " + key);
            }
        });
    }
}
