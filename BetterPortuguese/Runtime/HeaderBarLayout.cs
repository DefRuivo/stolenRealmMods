using System;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace BetterPortuguese
{
    /// <summary>
    /// SR-QA-01: o botao nativo "+ CODIGO" usa placa de 62x16 e X fixo (CharacterMenusManager.LayoutHeader,
    /// BuildCodeButtonPosition). O texto localizado "+ CODIGO" mede ~96 px e vaza sobre o "P" de Personagem;
    /// a baseline do botao fica ~10 px acima da baseline das abas.
    ///
    /// Este postfix NAO muda o texto nem o clique: depois do layout nativo, mede o texto do proprio botao e
    /// (a) alarga a placa somente quando o texto nao cabe, (b) posiciona o botao com o mesmo gap das abas e
    /// na mesma linha de base da aba Personagem. Em idiomas com texto curto (EN "+ CODE") nada e alargado.
    ///
    /// Medicoes que justificam os numeros (capturas 1920x1080 e 1280x720, build 1.4.11 / 27153428):
    /// gaps nativos entre abas 57-60 px (mediana 58); texto do botao 405->500 = 96 px contra placa de 62;
    /// baseline do botao y=45 contra y=55 das abas.
    /// </summary>
    internal static class HeaderBarLayout
    {
        private const float PaddingLocal = 8f;   // folga interna, em unidades LOCAIS da placa
        // Alvo: vao VISIVEL de 56 px entre rotulos, igual ao das abas nativas. A celula da aba tem
        // padding interno (~17 px) que nao aparece na medicao, e a conversao px->mundo passa por
        // lossyScale 1.8; calibrado em jogo (73 -> 48 px visiveis, 1 px de vao = 2 unidades).
        private const float GapPx = 89f;
        private const float TransbordoLocal = 4f;

        private static FieldInfo plateField;
        private static FieldInfo rectField;
        private static FieldInfo labelField;
        private static bool diag;
        private static Action<string> warn;

        internal static void Install(Harmony harmony, Action<string> log)
        {
            try
            {
                MethodInfo target = AccessTools.Method(typeof(CharacterMenusManager), "LayoutHeader");
                if (target == null) { log("HeaderBarLayout: alvo LayoutHeader ausente; barra intacta."); return; }
                plateField = AccessTools.Field(typeof(CharacterMenusManager), "buildCodeButton");
                if (plateField == null) { log("HeaderBarLayout: campo buildCodeButton ausente; barra intacta."); return; }
                rectField = AccessTools.Field(plateField.FieldType, "Rect");
                labelField = AccessTools.Field(plateField.FieldType, "Label");
                if (rectField == null || labelField == null) { log("HeaderBarLayout: HeaderPlate sem Rect/Label; barra intacta."); return; }
                harmony.Patch(target, postfix: new HarmonyMethod(
                    typeof(HeaderBarLayout).GetMethod(nameof(Postfix), BindingFlags.Static | BindingFlags.NonPublic)));
                int own = 0;
                var info = Harmony.GetPatchInfo(target);
                foreach (var p in info.Postfixes) if (p.owner == harmony.Id) own++;
                warn = log;
                log("HeaderBarLayout: patch registrado (owner=" + harmony.Id + ", postfixes proprios=" + own + ").");
            }
            catch (Exception ex)
            {
                log("HeaderBarLayout: nao aplicado: " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        private static void Postfix(CharacterMenusManager __instance)
        {
            try
            {
                if (__instance == null) return;
                object plate = plateField.GetValue(__instance);
                if (plate == null) return;
                var rect = (RectTransform)rectField.GetValue(plate);
                var label = (TextMeshProUGUI)labelField.GetValue(plate);
                if (rect == null || label == null || !rect.gameObject.activeInHierarchy) return;
                MenuTab tab = __instance.TabCharacter;
                TextMeshProUGUI tabText = tab != null ? tab.TextMeshProUGUI : null;
                if (tabText == null || !tabText.gameObject.activeInHierarchy) return;

                RectTransform tabRect = tabText.rectTransform;
                float escala = rect.lossyScale.x;
                if (escala <= 0.0001f) escala = 1f;

                // ---- 1. largura, em unidades LOCAIS ----
                float larguraLocal = rect.sizeDelta.x;
                label.ForceMeshUpdate();
                float textoLocal = label.GetPreferredValues(label.text, 0f, 0f).x;
                if (textoLocal > larguraLocal - TransbordoLocal)
                {
                    larguraLocal = Mathf.Ceil(textoLocal + 2f * PaddingLocal);
                    rect.sizeDelta = new Vector2(larguraLocal, rect.sizeDelta.y);
                    label.rectTransform.offsetMin = Vector2.zero;
                    label.rectTransform.offsetMax = Vector2.zero;
                }

                // ---- 2. posicao, em coordenadas de MUNDO ----
                float larguraMundo = larguraLocal * escala;
                float gapMundo = GapPx / escala;         // px de tela -> mundo
                float leftTabMundo = tabRect.TransformPoint(new Vector3(
                    -tabRect.rect.width * tabRect.pivot.x, 0f, 0f)).x;
                float centroY = tabRect.TransformPoint(new Vector3(
                    (0.5f - tabRect.pivot.x) * tabRect.rect.width,
                    (0.5f - tabRect.pivot.y) * tabRect.rect.height, 0f)).y;

                float direitaDesejada = leftTabMundo - gapMundo;
                // Medido em jogo: a placa ficava 3 px acima da baseline das abas; desce esse tanto
                // (em mundo) para a linha de base coincidir.
                const float AjusteBaselinePx = 3f;
                rect.position = new Vector3(
                    direitaDesejada - larguraMundo * (1f - rect.pivot.x),
                    centroY - AjusteBaselinePx / escala,
                    rect.position.z);

                if (!diag)
                {
                    diag = true;
                    if (warn != null)
                        warn("HeaderBarLayout: placa " + larguraLocal.ToString("0.#") + " locais ("
                            + larguraMundo.ToString("0.#") + " px) | texto " + textoLocal.ToString("0.#")
                            + " locais | escala " + escala.ToString("0.###")
                            + " | leftTab " + leftTabMundo.ToString("0.#")
                            + " | direita " + direitaDesejada.ToString("0.#")
                            + " | gap " + GapPx.ToString("0.#") + " px");
                }
            }
            catch (Exception ex)
            {
                if (!diag && warn != null)
                {
                    diag = true;
                    warn("HeaderBarLayout: inerte nesta tela: " + ex.GetType().Name + ": " + ex.Message);
                }
            }
        }
    }
}
