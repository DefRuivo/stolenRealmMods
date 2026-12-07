using System;
using System.Collections.Generic;
using System.Linq;
using BetterPortuguese.Core;
using BetterPortuguese.Runtime;

internal static class ForgeTests
{
    private const string Narrative = "What the forge joined, it can part again. [item name] is destroyed and the [count] rings it was forged from are returned.";
    private const string Preview = "Select a [item name] below to see the rings it returns.";
    private const string EmptyInventory = "You carry no [item name] to break down.";
    private const string Style = "No ore, no gem, no coin will light this forge. Only what the Chaos Touched leave in the dust when they fall.";
    private const string Fallback = "Select [count] rings below. They are destroyed; [item name] keeps their passives.";

    // Exact PT-BR inputs from build 27153428. The style key has no native list (not []).
    private static readonly (string Key, string Native, string Expected)[] Cases =
    {
        ("Break Down", "Quebrar", "Desmontar"),
        ("Breaking Down", "Desmoronando", "Desmontagem"),
        ("Ready to break down.", "Pronto para desmoronar.", "Pronto para desmontar."),
        ("Break Down [item name]", "Quebrar [item name]", "Desmontar [item name]"),
        ("Selected Amulet", "Amuleto Selecionado", "Amuleto selecionado"),
        (Preview, "Selecione um [item name] abaixo para ver os anéis que ele retorna.",
            "Selecione [item name] abaixo para ver quais anéis a desmontagem devolve."),
        (Narrative, "O que a forja uniu, ela pode separar novamente. [item name] é destruído e os [count] anéis dos quais foi forjado são devolvidos.",
            "O que a forja uniu, ela pode separar. Desmontar [item name] consome o amuleto e devolve [count] anéis. Confira as passivas na prévia."),
        (EmptyInventory, "Você não carrega nenhum [item name] para desmontar.", "Você não tem [item name] para desmontar."),
        (Style, null, "Esta forja não se acende com minério, gema ou moeda. Só com o que os Tocados pelo Caos deixam no pó ao cair.")
    };

    private static List<LocalizationEntry> GameList(string key, string value) =>
        value == null ? null : new List<LocalizationEntry> { new LocalizationEntry { Key = key, Value = value } };

    // Model only the default-gender getter order and the Forge's Replace order, not its UI.
    private static string Display(string key, List<LocalizationEntry> entries) =>
        entries?.Select(e => e.Value).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s))
        ?? entries?.Select(e => e.Feminine).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s))
        ?? entries?.Select(e => e.Masculine).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s))
        ?? entries?.Select(e => e.Neutral).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s)) ?? key;

    private static void Equal(string actual, string expected)
    {
        if (actual != expected) throw new InvalidOperationException($"Expected [{expected}], got [{actual}]");
    }

    private static void Same(List<LocalizationEntry> actual, List<LocalizationEntry> expected)
    {
        if (!ReferenceEquals(actual, expected)) throw new InvalidOperationException("Unexpected list replacement");
    }

    public static void Run(Action<string, Action> test, Catalog real)
    {
        var model = new Overlay<LocalizationEntry>(real, Bindings.Equal, Bindings.Clone, new OnceLog(_ => { }));
        var active = new Settings();
        string Resolve(string key)
        {
            var c = Cases.Single(x => x.Key == key);
            return Display(key, model.Resolve(key, true, true, active, GameList(key, c.Native)));
        }

        foreach (var c in Cases)
            test("Forge lookup " + (c.Key == Style ? "InstructionText (style)" : c.Key), () =>
            {
                var input = GameList(c.Key, c.Native);
                var output = model.Resolve(c.Key, true, true, active, input);
                Equal(Display(c.Key, output), c.Expected);
                Equal(Display(c.Key, input), c.Native ?? c.Key);
                if (!TokenGuard.Inventory(c.Native ?? c.Key).SequenceEqual(TokenGuard.Inventory(c.Expected)))
                    throw new InvalidOperationException("Forge tokens changed");
            });

        test("Forge filled templates do not agree with the injected name", () =>
        {
            string Fill(string key, string item, string count) => Resolve(key)
                .Replace("[count]", count).Replace("[item name]", item).Replace("[ring name]", "Laço do Caos");
            Equal(Fill(Narrative, "Caos Destilado", "3"), "O que a forja uniu, ela pode separar. Desmontar Caos Destilado consome o amuleto e devolve 3 anéis. Confira as passivas na prévia.");
            Equal(Fill(Narrative, "Insígnia de teste", "2"), "O que a forja uniu, ela pode separar. Desmontar Insígnia de teste consome o amuleto e devolve 2 anéis. Confira as passivas na prévia.");
            Equal(Fill("Break Down [item name]", "Insígnia de teste", "2"), "Desmontar Insígnia de teste");
            Equal(Fill(Preview, "Insígnia de teste", "2"), "Selecione Insígnia de teste abaixo para ver quais anéis a desmontagem devolve.");
            Equal(Fill(EmptyInventory, "Insígnia de teste", "2"), "Você não tem Insígnia de teste para desmontar.");
        });

        test("Forge control gates and unaffected neighboring keys", () =>
        {
            foreach (var c in Cases)
            {
                var input = GameList(c.Key, c.Native);
                Same(model.Resolve(c.Key, true, true, new Settings(variant: Conjunto.Original), input), input);
                Same(model.Resolve(c.Key, true, true, new Settings(active: false), input), input);
                Same(model.Resolve(c.Key, false, true, active, input), input);
                Same(model.Resolve(c.Key, true, false, active, input), input);
                Same(model.Resolve(c.Key + " ", true, true, active, input), input);
                var foreign = GameList(c.Key, "baseline externo");
                Same(model.Resolve(c.Key, true, true, active, foreign), foreign);
            }
            var empty = new List<LocalizationEntry>();
            Same(model.Resolve(Style, true, true, active, empty), empty);
            Same(model.Resolve("MouseLeftButton", true, true, active, null), null);
            foreach (var (key, native) in new[]{
                ("Forge", "Forjar"), ("Not Enough Gold", "Ouro Insuficiente"), ("Selected Rings", "Anéis selecionados"),
                ("Distilled Chaos", "Caos Destilado"), ("Chaos Loop", "Laço do Caos"),
                ("Select an amulet to break down.", "Selecione um amuleto para desmontar."),
                (Fallback, "Selecione [count] anéis abaixo. Eles são destruídos; [item name] mantém suas passivas.")})
            {
                var input = GameList(key, native);
                Same(model.Resolve(key, true, true, active, input), input);
            }
        });
    }
}
