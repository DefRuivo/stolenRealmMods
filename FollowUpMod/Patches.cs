using System.Collections.Generic;
using System;
using HarmonyLib;

namespace FollowUpMod
{
    /// <summary>
    /// Adequa o nivel ANTES do toggle nativo comparar os niveis. Nao bloqueia nada: a
    /// aceitacao/recusa continua sendo a regra do jogo original (MaxLevelVariance).
    /// Atributo explicito (tipo + nome + assinatura): com apenas o tipo, o processor do
    /// Harmony nao encontra o alvo e "patch aplicado" passa a mentir.
    /// </summary>
    [HarmonyPatch(typeof(CharacterChoiceManager), "ToggleSelectedCharacter", new[] { typeof(int) })]
    internal static class SelectionGatePatch
    {
        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        private static void Prefix(CharacterChoiceManager __instance, out Character __state)
        {
            __state = null!;
            try
            {
                if (__instance == null || __instance.selectedCharacterChoiceItem == null) return;
                var tileCharacter = __instance.selectedCharacterChoiceItem.Character;
                if (tileCharacter == null) return;
                __state = tileCharacter;
                SelectionGate.Prepare(__instance, tileCharacter);
            }
            catch (Exception ex) { Diag.Write("pré-seleção indisponível: " + ex.GetType().Name); }
        }

        [HarmonyPostfix]
        private static void Postfix(Character __state)
        {
            try
            {
                SessionGuard.RestoreIfUnselected(__state); // o jogo pode ter trocado/limpado o tile
                if (NetworkingManager.Instance != null && NetworkingManager.Instance.IsServer) HostAnnouncer.Publish();
            }
            catch (Exception ex) { Diag.Write("pos-gate falhou: " + ex.GetType().Name); }
        }

        [HarmonyFinalizer]
        private static void Finalizer(Character __state, Exception __exception)
        {
            if (__exception == null) return;
            try { SessionGuard.Restore(__state, unselect: true); }
            catch (Exception ex) { Diag.Write("FU: finalizador nao restaurou: " + ex.GetType().Name); }
        }
    }

    /// <summary>O save nativo só é bloqueado enquanto existir uma promoção provisória.</summary>
    [HarmonyPatch(typeof(Character), "Save", new[] { typeof(bool) })]
    internal static class SaveGuardPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Character __instance, bool force)
        {
            // Gancho mais critico do mod: excecao aqui descartaria o save em silencio.
            // Fail-open quando nao ha promocao provisoria; fail-closed quando ha.
            try { return SessionGuard.AllowSave(__instance, force); }
            catch (Exception ex)
            {
                Diag.Write("FU: guarda de save indisponivel: " + ex.GetType().Name + ": " + ex.Message);
                FollowUpModPlugin.Log.LogWarning("FU: guarda de save indisponivel, decisao de emergencia: " + ex.GetType().Name);
                try { return !SessionGuard.ShouldBlockSave(__instance); }
                catch { return true; }
            }
        }
    }

    // A coroutine nativa já esperou AcceptedPartyByConnection[local] e MyPartyCharacters.
    // O helper enfileira o primeiro save, por isso a liberação precisa ocorrer antes de seu corpo.
    [HarmonyPatch(typeof(GameLogic), "AcceptCharacterChoicesHelper", new[] { typeof(bool), typeof(bool) })]
    internal static class NativeAcceptancePatch
    {
        [HarmonyPrefix]
        private static void Prefix(bool loadingFromSave, bool hasCharactersInPartyDueToDiconnection)
        {
            try { PromotionService.AcceptNativeParty(loadingFromSave, hasCharactersInPartyDueToDiconnection); }
            catch (Exception ex) { Diag.Write("FU-CICLO: aceite não observado: " + ex.GetType().Name); }
        }
    }

    // O Update nativo existente é também o consumidor da fila. Enfileirar no postfix
    // não abre a janela nesta chamada, e o fallback só atua após a chegada estável.
    [HarmonyPatch(typeof(RoguelikeManager), "Update", new Type[0])]
    internal static class ArrivalRewardsPatch
    {
        [HarmonyPostfix]
        private static void Postfix(RoguelikeManager __instance)
        {
            try { SessionGuard.QueueMissingRewardsAfterArrival(__instance); }
            catch (Exception ex) { Diag.Write("FU-CICLO: verificação da chegada indisponível: " + ex.GetType().Name); }
        }
    }

    [HarmonyPatch(typeof(Character), nameof(Character.SelectedForBattleDidSet), new[] { typeof(bool) })]
    internal static class SelectionLostPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Character __instance, bool val)
        {
            if (val) return;
            try { SessionGuard.RestoreIfUnselected(__instance); }
            catch (Exception ex) { Diag.Write("FU-CICLO: retirada não observada: " + ex.GetType().Name); }
        }
    }

    [HarmonyPatch(typeof(CharacterChoiceManager), nameof(CharacterChoiceManager.CancelOutOfExecuteAcceptCharacterChoicesCoroutine), new Type[0])]
    internal static class CancelGuestWaitPatch
    {
        [HarmonyPrefix]
        private static void Prefix(UnityEngine.Coroutine ___waitForHostToAcceptPartyCoroutine, out bool __state)
            => __state = ___waitForHostToAcceptPartyCoroutine != null;

        [HarmonyPostfix]
        private static void Postfix(UnityEngine.Coroutine ___waitForHostToAcceptPartyCoroutine, bool __state)
        {
            if (__state && ___waitForHostToAcceptPartyCoroutine == null)
                PendingCleanup.Run(unselect: true, currentSessionOnly: true);
        }
    }

    [HarmonyPatch(typeof(DifficultySettingManager), "CloseSelectDifficultyWindow", new Type[0])]
    internal static class CancelDifficultyPatch
    {
        [HarmonyPrefix]
        private static void Prefix(bool ___needsPartyAccept)
        {
            // SelectDifficulty zera o campo antes de chamar AcceptCharacterChoices/CloseWindow.
            if (___needsPartyAccept) PendingCleanup.Run(unselect: true, currentSessionOnly: true);
        }
    }

    /// <summary>Sessao de rede iniciada: reanuncia o minimo do grupo vigente.</summary>
    [HarmonyPatch(typeof(Root), "set_PlayingMultiplayer", new[] { typeof(bool) })]
    internal static class HostAnnouncePatch
    {
        [HarmonyPostfix]
        private static void Postfix(bool value)
        {
            if (!value) return;
            try { HostAnnouncer.Publish(); }
            catch (Exception ex) { Diag.Write("FU: anuncio indisponivel: " + ex.GetType().Name); }
        }
    }

    // Método síncrono antes do teardown; não o factory de IEnumerator do menu.
    [HarmonyPatch(typeof(NetworkingManager), nameof(NetworkingManager.ExitToMainMenu), new[] { typeof(string), typeof(bool) })]
    internal static class SessionEndPatch
    {
        [HarmonyPrefix]
        private static void Prefix() => PendingCleanup.Run(unselect: false, currentSessionOnly: false);
    }

    [HarmonyPatch(typeof(NetworkingManager), nameof(NetworkingManager.NoteSessionStarted), new Type[0])]
    internal static class SessionStartPatch
    {
        [HarmonyPrefix]
        private static void Prefix() => PendingCleanup.Run(unselect: false, currentSessionOnly: false);
    }

    internal static class PendingCleanup
    {
        internal static void Run(bool unselect, bool currentSessionOnly)
        {
            try { SessionGuard.RestorePending(unselect, currentSessionOnly); }
            catch (Exception ex) { Diag.Write("FU-CICLO: limpeza provisória incompleta: " + ex.GetType().Name); }
        }
    }

    /// <summary>
    /// Fixa a ordem das etapas de subida de nivel: Skills -> Items -> Attributes -> Currency.
    /// `RoguelikeManager.LevelUpSequenceOrder` e campo serializado do prefab (:31) e a UI obedece
    /// a ele ao avancar (ConfirmLevelUpSelection, :427) e ao decidir o rotulo "Aceitar" (:138).
    /// Escrever aqui, no Start, garante a ordem antes de qualquer janela abrir (:351).
    /// </summary>
    [HarmonyPatch(typeof(RoguelikeManager), "Start", new System.Type[0])]
    internal static class LevelUpOrderPatch
    {
        [HarmonyPostfix]
        private static void Postfix(RoguelikeManager __instance)
        {
            try
            {
                var antes = __instance != null ? __instance.LevelUpSequenceOrder : null;
                string descricaoAntes = antes == null || antes.Length == 0 ? "null" : string.Join(">", antes);
                if (__instance == null) return;
                // Preserva a presenca de Currency: o prefab desta build tem 3 etapas
                // (Skills>Items>Attributes), sem etapa de moeda. Forcar Currency criaria um
                // passo vazio por nivel (CurrencyEarned=0 na promocao).
                bool temMoeda = false;
                if (antes != null)
                    foreach (var etapa in antes) if (etapa == LevelUpStage.Currency) temMoeda = true;
                var desejada = new List<LevelUpStage>
                {
                    LevelUpStage.Skills,
                    LevelUpStage.Items,
                    LevelUpStage.Attributes
                };
                if (temMoeda) desejada.Add(LevelUpStage.Currency);
                __instance.LevelUpSequenceOrder = desejada.ToArray();
                Diag.Write("ordem de subida: " + descricaoAntes + " -> " + string.Join(">", __instance.LevelUpSequenceOrder));
                FollowUpModPlugin.Log.LogInfo("FU: ordem das etapas de nivel " + descricaoAntes
                    + " -> " + string.Join(">", __instance.LevelUpSequenceOrder));
            }
            catch (Exception ex)
            {
                Diag.Write("ordem de subida falhou: " + ex.GetType().Name);
            }
        }
    }

    /// <summary>
    /// Substitui a confirmacao nativa da subida de nivel para resolver a fila por ETAPA
    /// (todas as skills, depois todos os itens, depois um bloco de atributos). Em caso de
    /// falha, devolve true e o metodo nativo assume - a UI nunca fica travada.
    /// </summary>
    [HarmonyPatch(typeof(RoguelikeManager), "ConfirmLevelUpSelection", new System.Type[0])]
    internal static class LevelUpFlowPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(RoguelikeManager __instance)
        {
            // Em qualquer falha devolve false: o nativo assume e a UI nunca fica travada.
            try { return !LevelUpFlow.Handle(__instance); }
            catch (Exception ex)
            {
                Diag.Write("FU: fluxo de nivel indisponivel: " + ex.GetType().Name + ": " + ex.Message);
                FollowUpModPlugin.Log.LogWarning("FU: fluxo de nivel indisponivel, nativo assume: " + ex.GetType().Name);
                return false;
            }
        }
    }

    /// <summary>
    /// Instrumento de diagnostico: registra TODO clique em tile de personagem, inclusive os que
    /// o jogo ignora antes de chamar ToggleSelectedCharacter. Sem isso, "nao consegui adicionar"
    /// nao distingue recusa de nivel (nativa) de clique engolido pela guarda de roster.
    /// </summary>
    [HarmonyPatch(typeof(CharacterChoiceItem), "MouseDown", new[] { typeof(int) })]
    internal static class TileClickPatch
    {
        [HarmonyPostfix]
        private static void Postfix(CharacterChoiceItem __instance)
        {
            try
            {
                var c = __instance != null ? __instance.Character : null;
                bool noRoster = c == null
                    || (GameLogic.instance != null && GameLogic.instance.AllMyCharacters.Contains(c));
                int naParty = NetworkingManager.Instance != null ? NetworkingManager.Instance.PartyCharacters.Count : -1;
                string linha = "clique tile=" + (c == null ? "null" : c.CharacterName + "/nivel " + c.Level)
                    + " roster=" + noRoster + " party=" + naParty
                    + " jaSel=" + (c != null && c.SelectedForBattle);
                Diag.Write(linha);
                FollowUpModPlugin.Log.LogInfo("FU: " + linha);
            }
            catch (Exception ex)
            {
                Diag.Write("clique ilegivel: " + ex.GetType().Name);
            }
        }
    }
}
