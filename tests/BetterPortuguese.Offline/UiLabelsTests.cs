using System;
using System.Collections.Generic;
using System.Linq;
using BetterPortuguese.Core;
using BetterPortuguese.Runtime;

// BP1411-08 - rotulos de interface: rodape "Select Tree" (addEntry) e controles Party/Grupo.
// O caminho real e FooterHoverControl.OnPointerEnter -> ControlFooter.AddControlFooterInfo(needLocalizedLabel:true)
// -> OptionsManager.Localize("Select Tree"); o jogo busca a chave exata sem genero e hoje nao a possui no PT-BR.
internal static class UiLabelsTests
{
    private const string SelectTree = "Select Tree";
    private const string SelectTreePt = "Selecionar Árvore";
    private const string Party = "Party";
    private const string InParty = "In Party";
    private const string PirateScene = "You shake your head, clearing the phantom sounds from your mind.\n\n\"No,\" you say, \"this isn't my party.\"";
    private const string PirateTavern = "Your second swig finds you less resistant. Your head spins more, and you can almost hear the raucous laughter of the pirates growing louder. You sway, mimicking their endless party. ";

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public static void Run(Action<string, Action> test, Catalog real)
    {
        var overlay = new Overlay<LocalizationEntry>(real, Bindings.Equal, Bindings.Clone, new OnceLog(_ => { }));
        var active = new Settings();

        test("Rodape PT-BR chave exata: Select Tree", () =>
        {
            Check(real.Original.Records.ContainsKey(SelectTree), "registro editorial ausente no Original");
            var baseline = real.Original.Records[SelectTree];
            Check(!baseline.PresentInSource && baseline.Entries == null, "chave nao ausente/vazia no PT-BR nativo");
            var corrected = real.Corrected.Records[SelectTree];
            Check(corrected.Id == baseline.Id && corrected.PresentInSource == baseline.PresentInSource, "identidade editorial divergente");
            Check(corrected.Entries.Count == 1, "addEntry deve ter uma unica entrada");
            var entry = corrected.Entries[0];
            Check(entry.Value == SelectTreePt, $"Esperado [{SelectTreePt}], obtido [{entry.Value}]");
            Check(entry.Key == SelectTree && entry.TranslatorKey == null && entry.Feminine == null && entry.Masculine == null && entry.Neutral == null
                  && entry.LanguageGender == 0 && !entry.CanBeGendered && !entry.NeedsGenderInfo, "metadados neutros esperados");
            Check(TokenGuard.Inventory(SelectTree).SequenceEqual(TokenGuard.Inventory(SelectTreePt)), "tokens da chave alterados");
            var output = overlay.Resolve(SelectTree, true, true, active, null);
            Check(output != null && output.Count == 1 && Bindings.Equal(output[0], entry), "overlay nao devolveu o addEntry");
        });

        test("Rodape respeita EN, Original, desligado, outro idioma e lista divergente", () =>
        {
            Check(overlay.Resolve(SelectTree, true, true, new Settings(variant: Conjunto.Original), null) == null, "Original nao deveria traduzir");
            Check(overlay.Resolve(SelectTree, true, true, new Settings(active: false), null) == null, "desligado nao deveria traduzir");
            Check(overlay.Resolve(SelectTree, false, true, active, null) == null, "pedido EN nao deveria traduzir");
            Check(overlay.Resolve(SelectTree, true, false, active, null) == null, "idioma efetivo EN nao deveria traduzir");
            var native = new List<LocalizationEntry> { new LocalizationEntry { Key = SelectTree, Value = "cenario divergente" } };
            Check(ReferenceEquals(overlay.Resolve(SelectTree, true, true, active, native), native), "baseline divergente deveria preservar a lista do jogo");
        });

        test("Rodape nao sequestra chave vizinha nem rotulo interno de UI-02", () =>
        {
            // MouseLeftButton (ActionName do mesmo FooterHoverControl) tem correcao propria e nao herda o rotulo.
            var glyph = new List<LocalizationEntry> { new LocalizationEntry { Key = "MouseLeftButton", Value = "BotãoEsquerdoDoMouse" } };
            var glyphOut = overlay.Resolve("MouseLeftButton", true, true, active, glyph);
            Check(glyphOut.Count == 1 && glyphOut[0].Value == "Botão esquerdo do mouse", "chave vizinha deve manter a correcao propria");
            Check(!real.Original.Records.ContainsKey("Walkable"), "controle negativo deveria estar fora do catalogo");
            Check(overlay.Resolve("Walkable", true, true, active, null) == null, "chave fora do catalogo foi capturada");
            Check(!real.Original.Records.ContainsKey("Turn Start Health") && !real.Changed.ContainsKey("Turn Start Health"),
                "UI-02 deve seguir sem entrada: a chave espacada so existe no AutomaticLocalization (nao carregado em runtime)");
        });

        test("Controle UI-03: Party/Grupo no painel e festa preservada na cena", () =>
        {
            var partyIn = new List<LocalizationEntry> { new LocalizationEntry { Key = Party, Value = "Festa" } };
            var partyOut = overlay.Resolve(Party, true, true, active, partyIn);
            Check(partyOut.Count == 1 && partyOut[0].Value == "Grupo", "Party deveria resolver para Grupo");
            var inPartyIn = new List<LocalizationEntry> { new LocalizationEntry { Key = InParty, Value = "Na Festa" } };
            var inPartyOut = overlay.Resolve(InParty, true, true, active, inPartyIn);
            Check(inPartyOut.Count == 1 && inPartyOut[0].Value == "No grupo", "In Party deveria resolver para No grupo");
            foreach (var key in new[] { PirateScene, PirateTavern })
            {
                Check(!real.Changed.ContainsKey(key), "fala de cena nao deveria ser editada: " + key);
                var row = real.Original.Records[key].Entries;
                Check(row != null && row.Count == 1 && row[0].Value.Contains("festa"), "texto nativo da cena sem 'festa'");
                var native = new List<LocalizationEntry> { new LocalizationEntry { Key = key, Value = row[0].Value } };
                Check(ReferenceEquals(overlay.Resolve(key, true, true, active, native), native), "cena deveria passar intacta");
            }
        });
    }
}
