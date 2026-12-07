using System;
using HarmonyLib;
using TMPro;
using BepInEx.Logging;
using BetterPortuguese.Core;

namespace BetterPortuguese.Runtime
{
    /// <summary>
    /// Tradução das LINHAS DE EFEITO dos eventos (o "★ Reroll a skill" embaixo de cada opção)
    /// e do rótulo de nó de votação.
    ///
    /// Por que existe: essas linhas não passam por `OptionsManager.Localize`. O texto vem do
    /// próprio asset do evento (`EventAction.manualEffectText`, enum de dificuldade) e é escrito
    /// direto no TMP por `EventOptionSelectionItem.PopulateResultEffects` e
    /// `EventResultEffect.SetEventAction`; o nó de votação passa por Localize, mas quando o funil
    /// devolve a fonte em inglês o display continua em inglês.
    ///
    /// DIN-01: nenhum postfix decide sozinho. Cada chamada consulta o MESMO estado das outras
    /// camadas (`Core.EventText` → `Composition.Enabled`): Original, Ativo=false, config
    /// inválida/não pronta e idioma diferente de pt-BR devolvem o texto NATIVO intacto.
    ///
    /// DIN-02: a decisão é pura (`Core.EventText`) e só troca o segmento manual conhecido ou o
    /// enum de dificuldade; tags/link, números, ouro, resultado, voto e ação não são tocados.
    /// String desconhecida não é inventada: fica como veio e é registrada uma vez (com
    /// Diagnostico=true) por um log LIMITADO (OnceLog, teto de 128).
    /// </summary>
    internal static class EventEffectText
    {
        private static Func<Settings> _state;
        private static OnceLog _limited;

        public static void Install(Harmony harmony, Func<Settings> current, OnceLog limited, Action<string> info)
        {
            _state = current;
            _limited = limited;
            try
            {
                harmony.Patch(
                    AccessTools.Method(typeof(EventOptionSelectionItem), nameof(EventOptionSelectionItem.PopulateResultEffects)),
                    postfix: new HarmonyMethod(AccessTools.Method(typeof(EventEffectText), nameof(AfterPopulate))));
                // Alguns ações são preenchidas fora do Populate; o setter é o segundo caminho.
                harmony.Patch(
                    AccessTools.Method(typeof(EventResultEffect), nameof(EventResultEffect.SetEventAction)),
                    postfix: new HarmonyMethod(AccessTools.Method(typeof(EventEffectText), nameof(AfterSetAction))));
                harmony.Patch(
                    AccessTools.Method(typeof(NavNodeVotingButton), "set_NodeType"),
                    postfix: new HarmonyMethod(AccessTools.Method(typeof(EventEffectText), nameof(AfterNodeType))));
                info?.Invoke("BetterPortuguese: traducao das linhas de efeito de evento registrada (2 regras manuais + enum de dificuldade + 3 rotulos de no; guarda de estado por chamada).");
            }
            catch (Exception ex)
            {
                _limited?.Write("BetterPortuguese: linhas de efeito de evento NAO traduzidas: " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        private static bool Portuguese => OptionsManager.CurrentLanguage == LanguageChoice.PortugueseBrazil;

        private static bool Diagnostic => _state?.Invoke()?.Diagnostic == true;

        private static void AfterPopulate(EventOptionSelectionItem __instance)
        {
            if (__instance == null) return;
            Apply(__instance.SingleActionEffectText);
            Apply(__instance.SuccessEffectText);
            Apply(__instance.FailureEffectText);
        }

        private static void AfterSetAction(EventResultEffect __instance) => Apply(__instance);

        private static void AfterNodeType(NavNodeVotingButton __instance)
        {
            try
            {
                if (__instance == null || __instance.NodeTypeText == null) return;
                string atual = __instance.NodeTypeText.text;
                if (string.IsNullOrEmpty(atual)) return;
                string result = EventText.NodeLabel(atual, Portuguese, _state?.Invoke(), out string reason);
                if (result != atual) { __instance.NodeTypeText.text = result; return; }
                if (reason == EventText.Unknown && Diagnostic)
                    _limited?.Write("BP-TEXTO: rotulo de no sem traducao: '" + Shape(atual) + "'");
            }
            catch (Exception ex) { _limited?.Write("BetterPortuguese: rotulo de no preservado: " + ex.GetType().Name); }
        }

        private static void Apply(EventResultEffect effect)
        {
            // Um postfix que lança no Apply de um dos três campos derrubaria os outros; cada campo
            // é isolado e o texto nativo do jogo é sempre o fallback.
            try
            {
                TMP_Text text = effect != null ? effect.EffectText : null;
                if (text == null || string.IsNullOrEmpty(text.text)) return;
                string atual = text.text;
                string result = EventText.Line(atual, Portuguese, _state?.Invoke(), out string reason);
                if (result != atual) { text.text = result; return; }
                if (reason == EventText.Unknown && Diagnostic)
                    _limited?.Write("BP-EVENTO: linha sem traducao: '" + Shape(atual) + "'");
            }
            catch (Exception ex) { _limited?.Write("BetterPortuguese: efeito de evento preservado: " + ex.GetType().Name); }
        }

        // Log limitado: nunca despeja a linha inteira nem por frame; teto de 160 caracteres.
        private static string Shape(string text)
            => text.Length <= 160 ? text : text.Substring(0, 160) + "…";
    }
}
