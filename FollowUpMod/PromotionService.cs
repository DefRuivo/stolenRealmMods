using System.Linq;

namespace FollowUpMod
{
    internal static class PromotionService
    {
        internal static void Promote(Character character, PromotionDecision decision,
            NetworkingManager session, Root root, byte connection)
        {
            if (!SessionGuard.TrySetProvisionalLevel(character, session, root, connection, decision.TargetLevel)) return;
            FollowUpModPlugin.Log.LogInfo("FU: promoção provisória para nível " + character.Level
                + " (" + decision.LevelsToGrant + " níveis" + (decision.CeilingLimited ? "; teto" : "") + ")");
            // Não enfileirar nada ainda: o Update da UI nativa consome a fila mesmo no seletor.
        }

        internal static bool IsLocalRosterCharacter(Character c) => c != null && c.Owned
            && c.IsRoguelikeCharacter && !c.IsLocalOnlyCharacter && !c.IsDeleted && !c.HardcoreDeath
            && !string.IsNullOrEmpty(c.Guid)
            && GameLogic.instance != null && GameLogic.instance.AllMyCharacters != null
            && GameLogic.instance.AllMyCharacters.Any(local => ReferenceEquals(local, c));

        internal static void AcceptNativeParty(bool loadingFromSave, bool hasCharactersInPartyDueToDiconnection)
        {
            if (!FollowUpModPlugin.AdmissionHooksReady || loadingFromSave || hasCharactersInPartyDueToDiconnection) return;
            var session = NetworkingManager.Instance;
            if (session == null) return;
            var net = session.NetworkManager;
            var root = net?.Root;
            if (net == null || root == null || !root.PlayingMultiplayer || !root.PlayingRoguelike) return;
            byte connection = net.NetworkId;
            if (!root.AcceptedPartyByConnection.TryGetValue(connection, out var accepted) || !accepted) return;

            foreach (var c in root.MyPartyCharacters.ToArray())
            {
                if (!SessionGuard.ShouldBlockSave(c) || !IsLocalRosterCharacter(c) || !c.IsNetworkLoaded
                    || !c.SelectedForBattle || !SessionGuard.Confirm(c, session, root, connection)) continue;

                // A partir daqui Character.Save é nativo. A UI espera a preparação do mundo.
                FollowUpModPlugin.Log.LogInfo("FU-CICLO: entrada nativa confirmada; save liberado no nível " + c.Level);
            }
        }
    }
}