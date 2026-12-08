using System;

namespace FollowUpMod
{
    /// <summary>
    /// Prepara a entrada do personagem no grupo de co-op. Roda no PREFIXO do toggle nativo:
    /// promove ANTES de o jogo comparar os niveis (promover depois seria tarde), e nao decide
    /// aceitacao - quem aceita ou recusa continua sendo o jogo, com a regra original.
    /// </summary>
    internal static class SelectionGate
    {
        internal static void Prepare(CharacterChoiceManager manager, Character candidate)
        {
            try
            {
                if (!FollowUpModPlugin.AdmissionHooksReady)
                {
                    Diag.Write("inerte: hooks_incompletos");
                    FollowUpModPlugin.Log.LogInfo("FU: inerte (hooks_incompletos)");
                    return;
                }
                if (manager == null)
                {
                    Diag.Write("inerte: manager_nulo");
                    FollowUpModPlugin.Log.LogInfo("FU: inerte (manager_nulo)");
                    return;
                }
                if (candidate == null)
                {
                    Diag.Write("inerte: candidato_nulo");
                    FollowUpModPlugin.Log.LogInfo("FU: inerte (candidato_nulo)");
                    return;
                }
                if (candidate.SelectedForBattle)
                {
                    Diag.Write("inerte: ja_selecionado");
                    FollowUpModPlugin.Log.LogInfo("FU: inerte (ja_selecionado)");
                    return;
                }
                var session = NetworkingManager.Instance;
                if (session == null)
                {
                    Diag.Write("inerte: sessao_nula");
                    FollowUpModPlugin.Log.LogInfo("FU: inerte (sessao_nula)");
                    return;
                }
                var net = session.NetworkManager;
                var root = net?.Root;
                if (net == null)
                {
                    Diag.Write("inerte: net_nula");
                    FollowUpModPlugin.Log.LogInfo("FU: inerte (net_nula)");
                    return;
                }
                if (root == null)
                {
                    Diag.Write("inerte: root_nulo");
                    FollowUpModPlugin.Log.LogInfo("FU: inerte (root_nulo)");
                    return;
                }
                if (!root.PlayingMultiplayer)
                {
                    Diag.Write("inerte: nao_multiplayer");
                    FollowUpModPlugin.Log.LogInfo("FU: inerte (nao_multiplayer)");
                    return;
                }
                if (!root.PlayingRoguelike)
                {
                    Diag.Write("inerte: nao_roguelike");
                    FollowUpModPlugin.Log.LogInfo("FU: inerte (nao_roguelike)");
                    return;
                }
                if (Burst2Flame.Game.Instance == null || !Burst2Flame.Game.Instance.RoguelikeModeActive)
                {
                    Diag.Write("inerte: modo_roguelike_inativo");
                    FollowUpModPlugin.Log.LogInfo("FU: inerte (modo_roguelike_inativo)");
                    return;
                }
                if (!PromotionService.IsLocalRosterCharacter(candidate))
                {
                    Diag.Write("inerte: fora_do_roster_local");
                    FollowUpModPlugin.Log.LogInfo("FU: inerte (fora_do_roster_local)");
                    return;
                }
                if (!manager.CanAddCharacter)
                {
                    Diag.Write("inerte: nao_pode_adicionar");
                    FollowUpModPlugin.Log.LogInfo("FU: inerte (nao_pode_adicionar)");
                    return;
                }
                byte connection = net.NetworkId;
                if (root.AcceptedPartyByConnection.TryGetValue(connection, out var accepted) && accepted)
                {
                    Diag.Write("inerte: conexao_ja_aceita");
                    FollowUpModPlugin.Log.LogInfo("FU: inerte (conexao_ja_aceita)");
                    return;
                }

                var snapshot = GroupAnchors.Read(candidate);
                Diag.Write("snapshot ancora=" + snapshot.AnchorLevel + " motivo=" + snapshot.Reason);
                if (snapshot.AnchorLevel <= 0)
                {
                    FollowUpModPlugin.Log.LogInfo("FU: sem ancora de grupo (" + snapshot.Reason + "); nada a adequar");
                    return;
                }

                int ceiling = (int)candidate.MaxLevel;
                var decision = CoopLevelPolicy.DecidePromotion((int)candidate.Level, snapshot.AnchorLevel, ceiling);
                FollowUpModPlugin.Log.LogInfo("FU: gate nivel=" + candidate.Level + " ancora=" + snapshot.AnchorLevel
                    + " minimo=" + CoopLevelPolicy.GroupMinimum(snapshot.OtherCharacterLevels)
                    + " promove=" + decision.Promote + " delta=" + decision.LevelsToGrant
                    + (decision.CeilingLimited ? " ceiling_limited" : ""));

                if (decision.Promote)
                    PromotionService.Promote(candidate, decision, session, root, connection);
            }
            catch (Exception ex)
            {
                SessionGuard.Restore(candidate, unselect: false);
                Diag.Write("EXCECAO no gate: " + ex.GetType().Name + ": " + ex.Message + " | " + ex.StackTrace);
                FollowUpModPlugin.Log.LogWarning("FU: gate indisponivel, vanilla: " + ex.GetType().Name + ": " + ex.Message);
            }
        }
    }
}
