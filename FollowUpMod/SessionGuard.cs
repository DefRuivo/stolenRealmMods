using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace FollowUpMod
{
    /// <summary>Um registro por objeto local, somente entre o boost e o aceite nativo.</summary>
    internal static class SessionGuard
    {
        private sealed class Pending
        {
            internal readonly NetworkingManager Session;
            internal readonly Root Root;
            internal readonly int Generation;
            internal readonly byte Connection;
            internal readonly string Guid;
            internal readonly int Slot;
            internal readonly float OriginalLevel;
            internal bool Cancelled;
            internal bool Restoring;
            internal bool WritingExperience;
            internal bool SaveRequested;
            internal bool SaveRequestedWithForce;

            internal Pending(Character character, NetworkingManager session, Root root, byte connection)
            {
                Session = session;
                Root = root;
                Generation = session.SessionGeneration;
                Connection = connection;
                Guid = character.Guid;
                Slot = character.SaveIndex;
                OriginalLevel = character.ExperienceLevel;
            }

            internal bool SameCharacter(Character c) => Guid == c.Guid && Slot == c.SaveIndex;

            internal bool SameSession(NetworkingManager session, Root root, byte connection) =>
                ReferenceEquals(Session, session) && ReferenceEquals(Root, root)
                && Generation == session.SessionGeneration && Connection == connection;
        }

        private static readonly ConditionalWeakTable<Character, Pending> Marks = new();
        // Esta lista nunca bloqueia saves nem participa do rollback: só acompanha a chegada.
        private static readonly List<(Character Character, Pending Admission)> Arrivals = new();

        internal static bool TrySetProvisionalLevel(Character c, NetworkingManager session, Root root,
            byte connection, float targetLevel)
        {
            if (Marks.TryGetValue(c, out _)) return false; // não troca o nível original numa segunda seleção
            var mark = new Pending(c, session, root, connection) { WritingExperience = true };
            Marks.Add(c, mark);
            // ExperienceLevel contém o nível; o setter chama Save de forma síncrona, já com a marca.
            try { c.ExperienceLevel = targetLevel; }
            finally { mark.WritingExperience = false; }
            // O setter pode ser interceptado por outro mod ou clampado pelo jogo: ler de volta
            // em vez de confiar no alvo pedido.
            if (c.ExperienceLevel != targetLevel)
            {
                Marks.Remove(c);
                Diag.Write("nivel: setter divergiu alvo=" + targetLevel + " lido=" + c.ExperienceLevel
                    + " original=" + mark.OriginalLevel);
                FollowUpModPlugin.Log.LogWarning("FU: nível provisório não aplicado (alvo " + targetLevel
                    + ", lido " + c.ExperienceLevel + "); promoção abortada");
                return false;
            }
            return true;
        }

        // A marca só protege enquanto a promoção está de fato aplicada (nível diferente do
        // original). Fora disso ela suprimiria saves legítimos para sempre.
        private static bool StillApplied(Pending mark, Character c) =>
            !mark.WritingExperience && !mark.Restoring && mark.SameCharacter(c)
            && c.ExperienceLevel != mark.OriginalLevel;

        internal static bool ShouldBlockSave(Character c)
        {
            if (c == null || !Marks.TryGetValue(c, out var mark)) return false;
            if (mark.WritingExperience || mark.Restoring) return true; // escrita em curso
            if (!mark.SameCharacter(c)) return true; // objeto reaproveitado: marca continua protegendo
            if (StillApplied(mark, c)) return true;
            Marks.Remove(c);
            Diag.Write("FU: marca órfã removida (nível já no original)");
            return false;
        }

        internal static bool AllowSave(Character c, bool force)
        {
            if (c == null || !Marks.TryGetValue(c, out var mark)) return true;
            if (!mark.WritingExperience && !mark.Restoring && mark.SameCharacter(c) && !StillApplied(mark, c))
            {
                Marks.Remove(c);
                Diag.Write("FU: save liberado; nível já no original (marca órfã removida)");
                return true;
            }
            // Não mudar ExperienceLevel dentro de Save. Ignorar as tentativas causadas por nosso
            // próprio boost/rollback, mas lembrar das outras (p.ex. edição de nome no seletor).
            if (!mark.WritingExperience && !mark.Restoring && mark.SameCharacter(c))
            {
                mark.SaveRequested = true;
                mark.SaveRequestedWithForce |= force;
            }
            return false;
        }

        internal static bool Confirm(Character c, NetworkingManager session, Root root, byte connection)
        {
            if (!Marks.TryGetValue(c, out var mark) || mark.Cancelled || mark.Restoring || mark.WritingExperience
                || !mark.SameCharacter(c) || !mark.SameSession(session, root, connection)
                || !Marks.Remove(c)) return false;
            Arrivals.Add((c, mark));
            return true;
        }

        internal static void QueueMissingRewardsAfterArrival(RoguelikeManager manager)
        {
            if (Arrivals.Count == 0 || manager == null || manager != RoguelikeManager.Instance) return;
            var session = NetworkingManager.Instance;
            var net = session?.NetworkManager;
            var root = net?.Root;
            if (net == null || root == null || !root.PlayingMultiplayer || !root.PlayingRoguelike)
            {
                int descartadas = Arrivals.Count;
                Arrivals.Clear();
                Diag.Write("FU-CICLO: sessão encerrada fora do menu; " + descartadas
                    + " chegada(s) descartada(s) sem fila de recompensa");
                return;
            }
            byte connection = net.NetworkId;
            Arrivals.RemoveAll(entry => !entry.Admission.SameSession(session!, root, connection));
            if (Arrivals.Count == 0 || !ArrivalReady()) return;

            // PortalManager já chama a checagem de níveis na geração de ilha nova. Só completar
            // o que faltar depois da chegada (p.ex. ilha reutilizada ou cidade). Tentar uma vez.
            var arrivals = Arrivals.ToArray();
            Arrivals.Clear();
            if (!root.AcceptedPartyByConnection.TryGetValue(connection, out var accepted) || !accepted) return;
            var party = root.MyPartyCharacters.ToArray();
            foreach (var (c, mark) in arrivals)
            {
                if (!mark.SameCharacter(c) || !PromotionService.IsLocalRosterCharacter(c) || !c.IsNetworkLoaded
                    || !c.SelectedForBattle || !party.Any(member => ReferenceEquals(member, c))) continue;
                try
                {
                    if (manager.GetRoguelikeLevelsNeededCount(c) > 0)
                        manager.AddToSkillSelectionQueue(c, isReroll: false, currencyEarned: 0);
                }
                catch (Exception ex)
                {
                    FollowUpModPlugin.Log.LogWarning("FU-CICLO: fila de chegada indisponível: " + ex.GetType().Name);
                }
            }
        }

        private static bool ArrivalReady()
        {
            var loading = LoadingScreen.Instance;
            var gui = GUIManager.instance;
            if (loading == null || loading.IsLoading || loading.MainFadeActive || gui == null
                || CharacterChoiceManager.IsNotNullAndIsActive) return false;
            if (gui.CurrentGuiState == GUIState.InTown)
            {
                var town = TownManager.Instance;
                return town != null && town.CurrentTownInfo != null;
            }
            if (gui.CurrentGuiState != GUIState.InWorldMap && gui.CurrentGuiState != GUIState.InBattle) return false;
            var portal = PortalManager.Instance;
            return portal != null && portal.CurrentIsland != null && portal.CompletedIslandGeneration
                && !portal.OpeningIsland && !portal.IslandGenerationInProgress;
        }

        internal static void RestoreIfUnselected(Character c)
        {
            if (c != null && ShouldBlockSave(c) && !c.SelectedForBattle) Restore(c, unselect: false);
        }

        internal static void Restore(Character c, bool unselect)
        {
            if (c == null || !Marks.TryGetValue(c, out var mark) || mark.Restoring) return;
            mark.Cancelled = true;
            mark.Restoring = true;
            try
            {
                // Em caso de reuso/rebind do objeto, não escrever o nível de outro personagem.
                // A marca fica: o save provisório continua protegido (teste dedicado). A válvula
                // de StillApplied em ShouldBlockSave/AllowSave cobre o caso de nível já restaurado.
                if (!mark.SameCharacter(c)) return;
                if (unselect && c.SelectedForBattle) c.SelectedForBattle = false;
                if (c.ExperienceLevel != mark.OriginalLevel) c.ExperienceLevel = mark.OriginalLevel;
                // Mesmo se o setter recuperar de uma exceção ou for interceptado, só liberar o
                // save após ler o valor de volta. O save síncrono do rollback ainda foi interceptado.
                if (!mark.SameCharacter(c) || c.ExperienceLevel != mark.OriginalLevel || (unselect && c.SelectedForBattle)
                    || !Marks.Remove(c)) return;
            }
            catch (Exception ex)
            {
                FollowUpModPlugin.Log.LogWarning("FU: rollback não concluído; save provisório ainda protegido: " + ex.GetType().Name);
                return;
            }
            finally { mark.Restoring = false; }

            Diag.Write("FU-CICLO: seleção provisória revertida");
            if (!mark.SaveRequested) return;
            try
            {
                if (mark.SameCharacter(c) && PromotionService.IsLocalRosterCharacter(c))
                {
                    c.Save(force: mark.SaveRequestedWithForce); // uma vez, com todas as edições e sem subir o nível
                    Diag.Write("FU-CICLO: save adiado reenviado em nível restaurado");
                }
            }
            catch (Exception ex)
            {
                FollowUpModPlugin.Log.LogWarning("FU-CICLO: save adiado não concluído: " + ex.GetType().Name);
            }
        }

        internal static void RestorePending(bool unselect, bool currentSessionOnly)
        {
            // Confirmados já saíram da tabela; o fim da sessão só descarta seus tickets de fila.
            if (!currentSessionOnly) Arrivals.Clear();
            var pending = new List<Character>();
            foreach (var pair in Marks)
                if (!currentSessionOnly || IsCurrent(pair.Value))
                    pending.Add(pair.Key);
            foreach (var character in pending) Restore(character, unselect);
        }

        private static bool IsCurrent(Pending mark)
        {
            var session = NetworkingManager.Instance;
            if (session == null) return false;
            var net = session.NetworkManager;
            return net != null && mark.SameSession(session, net.Root, net.NetworkId);
        }
    }
}