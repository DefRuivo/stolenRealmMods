using System;
using System.Collections.Generic;
using System.Linq;
using BetterPortuguese.Core;
using BetterPortuguese.Runtime;

internal static class BardTextTests
{
    private const string Valor = "Play a song granting allies within 4 hexes <color=#CBB396>[0]</color> <b>Might</b>.\n\nEach consecutive turn the song is played you gain a stack of <color=#CBB396>Crescendo of Valor</color>, which increases the song's effect by <b>5</b> per stack. Each stack also increases the song's mana cost by <color=#CBB396>[#1]</color>.";
    private const string OldValor = "Play a song granting allies within 4 hexes <b>5</b> <b>Might</b>. While active, the song plays again at the start of your turn, each time granting a stack of {STA=Crescendo of Valor} that increases the <b>Might</b> granted by <b>5</b>. Stacks are lost when the song is deactivated.";
    private const string Lockout = "Cannot have Swan Song or Transcendence cast on you.";
    private const string Refrain = "Play a song making you and allies within 4 hexes explode with music whenever you act, dealing *0 physical damage within 3 hexes.\n\nEach consecutive turn the song is played you gain a stack of <color=#CBB396>Crescendo of Refrain</color>, which increases the song's effect by *1 per stack. Each stack also increases the song's mana cost by <color=#CBB396>[#1]</color>.";
    private const string Marker = "This song plays again at the start of your turn. Use the skill again to stop it.";
    private const string RefrainStatus = "Deals *0 physical damage in a 3 hex area whenever you act.";

    private static List<LocalizationEntry> GameList(string k, string v) => new() { new LocalizationEntry { Key = k, Value = v } };
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    // Availability of DLC, rendering and combat are not exercised here.
    public static void Run(Action<string, Action> test, Catalog real)
    {
        var overlay = new Overlay<LocalizationEntry>(real, Bindings.Equal, Bindings.Clone, new OnceLog(_ => { }));
        var on = new Settings();

        void Corrected(string label, string key, string native, Action<string> check)
        {
            test("Bardo " + label, () => {
                var input = GameList(key, native);
                var output = overlay.Resolve(key, true, true, on, input);
                var result = output.Single().Value;
                check(result);
                Check(!ReferenceEquals(input, output) && input[0].Value == native, "A lista nativa deve ser preservada");
                Check(TokenGuard.Inventory(native).SequenceEqual(TokenGuard.Inventory(result)), "Tokens ou tags alterados");
                foreach (var mode in new[] { new Settings(active: false), new Settings(variant: Conjunto.Original) })
                    Check(ReferenceEquals(input, overlay.Resolve(key, true, true, mode, input)), "Guarda de configuração");
                Check(ReferenceEquals(input, overlay.Resolve(key, true, false, on, input)) &&
                      ReferenceEquals(input, overlay.Resolve(key, false, true, on, input)), "Guarda de idioma");
                input[0].Feminine = "Valor feminino de outro catálogo";
                Check(ReferenceEquals(input, overlay.Resolve(key, true, true, on, input)), "Variante alheia alterada");
            });
        }

        Corrected("usa Força na variante dinâmica de Valor", Valor,
            "Toque uma música que concede aos aliados dentro de 4 hexágonos <color=#CBB396>[0]</color> de <b>Poder</b>.\n\nA cada turno consecutivo em que a música é tocada, você ganha um acúmulo de <color=#CBB396>Crescendo de Valor</color>, que aumenta o efeito da música em <b>5</b> por acúmulo. Cada acúmulo também aumenta o custo de mana da música em <color=#CBB396>[#1]</color>.",
            s => Check(s.Contains("<b>Força</b>") && !s.Contains("Poder") && s.Contains("início do seu turno"), "Termo da ficha e repetição automática"));
        Corrected("usa os dois nomes PT-BR no bloqueio", Lockout,
            "Não pode ter Swan Song ou Transcendence lançados em você.",
            s => Check(s == "Você não pode receber Canto do Cisne nem Transcendência.", "O bloqueio deve usar os nomes das habilidades"));
        Corrected("distingue a frequência das ondas do acúmulo de Refrão", Refrain,
            "Toque uma música que faz você e aliados dentro de 4 hexágonos explodirem com música sempre que agirem, causando *0 de dano físico dentro de 3 hexágonos.\n\nA cada turno consecutivo em que a música é tocada, você ganha um acúmulo de <color=#CBB396>Crescendo de Refrão</color>, que aumenta o efeito da música em *1 por acúmulo. Cada acúmulo também aumenta o custo de mana da música em <color=#CBB396>[#1]</color>.",
            s => Check(s.Contains("mesmo sem custo de PA") && s.Contains("até um acúmulo") && s.Contains("por turno") && s.Contains("de quem agiu"),
                "Não promover toda onda a um novo acúmulo ou centrado no Bardo"));
        Corrected("proteção do marcador não impede desligar a canção", Marker,
            "Esta música toca novamente no início do seu turno. Use a habilidade novamente para pará-la.",
            s => Check(s.Contains("início do seu turno") && s.Contains("interrompê-la") && s.Contains("não pode ser dissipado"),
                "O marcador tem as duas condições distintas"));
        Corrected("mesma descrição nos dois efeitos de Refrão", RefrainStatus,
            "Causa *0 de dano físico em uma área de 3 hexágonos sempre que você agir.",
            s => Check(s.Contains("inimigos a até 3 hexágonos de você") && s.Contains("não pode ser dissipado"), "Alcance tem origem no ator; sem dissipação comum"));

        test("Bardo não substitui variante legada, nome em outra chave ou tokens isolados", () => {
            foreach (var k in new[] { OldValor, "{STA=Crescendo of Valor}", "{STA=Crescendo}", "[0]", "[#1]", "[name]", Lockout + " ", Refrain.ToLowerInvariant() })
            {
                var input = GameList(k, k);
                Check(!real.Changed.ContainsKey(k) && ReferenceEquals(input, overlay.Resolve(k, true, true, on, input)), "Override indevido: " + k);
            }
            foreach (var (key, expected) in new[]{ ("Might", "Força"), ("Power", "Poder"), ("Swan Song", "Canto do Cisne"), ("Transcendence", "Transcendência") })
                Check(real.Corrected.Records[key].Entries[0].Value == expected, "Controle do glossário: " + key);
        });
    }
}
