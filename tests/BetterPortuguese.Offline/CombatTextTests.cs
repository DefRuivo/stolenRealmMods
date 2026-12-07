using System;
using System.Collections.Generic;
using System.Linq;
using BetterPortuguese.Core;
using BetterPortuguese.Runtime;

internal static class CombatTextTests
{
    // Textos nativos da build 27153428 (snapshot original).
    private const string MassHaste = "All allies gain an additional action this turn. Applies {STA=Exhaustion}.";
    private const string MassHasteNative = "Todos os aliados ganham uma ação adicional nesta rodada. Aplica {STA=Exhaustion}.";
    private const string Exhaustion = "Cannot receive additional actions points.  Caused by receiving additional action points this turn.";
    private const string ExhaustionNative = "Não pode receber pontos de ação adicionais. Causado por ter recebido pontos de ação adicionais nesta rodada.";
    private const string Rally = "Increases movement of all allies within 4 hexes by 3.";
    private const string RallyNative = "Aumenta o movimento de todos os aliados em até 4 hexágonos em 3.";
    private const string Taunt = "Taunt";
    private const string Provoke = "Provoke";
    private const string RoundText = "Breathing hard, you turn your attention back to the chest. You've won this round, but the Treasure of Moltendunn has already proved itself to be as treacherous as it is tempting. With newfound caution, you reach out to open the chest";

    private static List<LocalizationEntry> GameList(string k, string v) => new() { new LocalizationEntry { Key = k, Value = v } };
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    // Runtime (jogo, tela, combate) nao e exercitado aqui: so o catalogo e o overlay puro.
    public static void Run(Action<string, Action> test, Catalog real)
    {
        var overlay = new Overlay<LocalizationEntry>(real, Bindings.Equal, Bindings.Clone, new OnceLog(_ => { }));
        var on = new Settings();

        void Corrected(string label, string key, string native, Action<string> check)
        {
            test("Combate " + label, () => {
                var input = GameList(key, native);
                var output = overlay.Resolve(key, true, true, on, input);
                var result = output.Single().Value;
                check(result);
                Check(!ReferenceEquals(input, output) && input[0].Value == native, "A lista nativa deve ser preservada");
                Check(TokenGuard.Inventory(native).SequenceEqual(TokenGuard.Inventory(result)), "Tokens ou tags alterados");
                foreach (var mode in new[] { new Settings(active: false), new Settings(variant: Conjunto.Original) })
                    Check(ReferenceEquals(input, overlay.Resolve(key, true, true, mode, input)), "Guarda de configuracao");
                Check(ReferenceEquals(input, overlay.Resolve(key, true, false, on, input)) &&
                      ReferenceEquals(input, overlay.Resolve(key, false, true, on, input)), "Guarda de idioma");
            });
        }

        Corrected("Mass Haste fala do turno, nao da rodada", MassHaste, MassHasteNative,
            s => Check(s == "Todos os aliados ganham uma ação adicional neste turno. Aplica {STA=Exhaustion}.",
                "A acao extra e do turno do time (AP reinicia em ProcessAttributesOnNewTurn)"));
        Corrected("Exaustao fala do turno em que os PA foram recebidos", Exhaustion, ExhaustionNative,
            s => Check(s == "Não pode receber pontos de ação adicionais. Causado por ter recebido pontos de ação adicionais neste turno.",
                "RecentlyHasted bloqueia PA adicional; o texto deve citar o turno"));
        Corrected("Rally nomeia Pontos de Movimento, nao PA", Rally, RallyNative,
            s => Check(s == "Aumenta em 3 os Pontos de Movimento de todos os aliados em um raio de 4 hexágonos.",
                "TurnFreeMovementPoints:Base:3 confirma a unidade de movimento"));

        test("Combate nao troca rodada onde o ingles diz round", () => {
            var input = GameList(RoundText, RoundText);
            Check(!real.Changed.ContainsKey(RoundText) && ReferenceEquals(input, overlay.Resolve(RoundText, true, true, on, input)),
                "Texto de round nao pode ser reescrito como turno");
        });

        test("Combate mantem Taunt e Provoke como efeitos distintos", () => {
            foreach (var k in new[] { Taunt, Provoke, "Taunted", "Taunted.", "Taunts enemies within 3 hexes, reducing their damage by 20% and forcing them to attack you." })
                Check(!real.Changed.ContainsKey(k), "Nome/descricao de provocacao nao deve ser reescrito: " + k);
            Check(real.Corrected.Records[Taunt].Entries[0].Value == "Provocação", "Taunt = Provocação (controle)");
            Check(real.Corrected.Records[Provoke].Entries[0].Value == "Provocar", "Provoke = Provocar (controle)");
            Check(!real.Corrected.Records[Taunt].Entries[0].Value.Equals(real.Corrected.Records[Provoke].Entries[0].Value),
                "Os dois nomes nao podem coincidir");
        });

        test("Combate preserva o controle de Mass Haste sem Exaustao", () => {
            const string semExaustao = "All allies gain an additional action this turn.";
            var input = new List<LocalizationEntry>();
            var output = overlay.Resolve(semExaustao, true, true, on, input);
            Check(output.Single().Value == "Todos os aliados ganham uma ação adicional neste turno.", "Variante sem Exaustao segue neste turno");
        });
    }
}
