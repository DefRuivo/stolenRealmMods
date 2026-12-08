using System.Reflection;
using FollowUpMod;

internal static class AdmissionTests
{
    private static MethodInfo? Find(string patch, string method) => typeof(CoopLevelPolicy).Assembly
        .GetType("FollowUpMod." + patch)?.GetMethod(method, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

    internal static object? Call(string patch, string hook, params object?[] args) => Find(patch, hook)?.Invoke(null, args);

    internal static bool AllowSave(Character character, bool force)
    {
        var prefix = Find("SaveGuardPatch", "Prefix")!;
        // Também roda contra a candidata rejeitada, cujo hook ainda não recebe `force`.
        var parameters = prefix.GetParameters().Length == 1 ? new object[] { character } : new object[] { character, force };
        return prefix.Invoke(null, parameters) is not false;
    }

    private sealed class Fixture
    {
        internal readonly Character Candidate = new() { SaveIndex = 1, CharacterName = "candidato" };
        internal readonly Character Anchor = new() { OwnerID = 0, SelectedForBattle = true };
        internal readonly Character Control = new() { SaveIndex = 2, CharacterName = "controle" };
        internal readonly CharacterChoiceManager Choice = new();
        internal readonly NetworkingManager Net = new();
        internal Root Party => Net.NetworkManager.Root;
        internal List<CharacterLevelUpInfo> Rewards => RoguelikeManager.Instance!.CharactersWaitingForLevelUp;

        internal Fixture()
        {
            GameLogic.instance = new GameLogic();
            NetworkingManager.Instance = Net;
            Burst2Flame.Game.Instance = new Burst2Flame.Game();
            SteamManager.instance = null; // convidado com host sem anúncio
            FollowUpModPlugin.AdmissionHooksReady = true;
            RoguelikeManager.Instance = new RoguelikeManager();
            CharacterChoiceManager.IsNotNullAndIsActive = true;
            GUIManager.instance = new GUIManager();
            LoadingScreen.Instance = new LoadingScreen { MainFadeActive = true };
            PortalManager.Instance = new PortalManager();
            TownManager.Instance = new TownManager();
            Anchor.ExperienceLevel = 18;
            Party.AllCharacters.Add(Anchor);
            Party.AcceptedPartyByConnection[0] = true;
            Party.AcceptedPartyByConnection[7] = false;
            GameLogic.instance.AllMyCharacters.AddRange(new[] { Candidate, Control });
        }

        internal object? Prepare(Character? character = null)
        {
            Choice.selectedCharacterChoiceItem = new CharacterChoiceItem { Character = character ?? Candidate };
            var method = Find("SelectionGatePatch", "Prefix")!;
            // Adapta a chamada da base publicada (sem __state) para o mesmo cenário RED.
            object?[] parameters = method.GetParameters().Length == 1 ? new object?[] { Choice } : new object?[] { Choice, null };
            method.Invoke(null, parameters);
            return parameters.Length == 1 ? Choice : parameters[1];
        }

        internal void Select(Character? character = null)
        {
            var c = character ?? Candidate;
            if (!Party.AllCharacters.Contains(c)) Party.AllCharacters.Add(c);
            c.SelectedForBattle = true;
            Choice.selectedCharacterChoiceItem = null; // o toggle nativo consome o tile
        }

        internal void Finish(object? state) => Call("SelectionGatePatch", "Postfix", state);

        internal void Accept(bool ack = true, bool loading = false, bool rebind = false)
        {
            Party.AcceptedPartyByConnection[Net.NetworkManager.NetworkId] = ack;
            Call("NativeAcceptancePatch", "Prefix", loading, rebind);
            if (ack) foreach (var c in Party.MyPartyCharacters) c.QueueCharacterSave();
        }

        internal void TickRewards() => Call("ArrivalRewardsPatch", "Postfix", RoguelikeManager.Instance);

        internal void RenameCandidate(string name)
        {
            // CharacterChoiceManager.AcceptCharacterRename atribui o nome e enfileira o save síncrono.
            Candidate.CharacterName = name;
            Candidate.QueueCharacterSave();
        }

        internal void CompleteIsland(bool nativeCheck = true)
        {
            // A geração nativa verifica níveis; quando a ilha já existe, pula essa checagem.
            if (nativeCheck) RoguelikeManager.Instance!.CheckIfMyCharactersNeedLevels();
            CharacterChoiceManager.IsNotNullAndIsActive = false;
            GUIManager.instance.CurrentGuiState = GUIState.InWorldMap;
            PortalManager.Instance.CurrentIsland = new object();
            PortalManager.Instance.CompletedIslandGeneration = true;
            PortalManager.Instance.IslandGenerationInProgress = false;
            PortalManager.Instance.OpeningIsland = false;
            LoadingScreen.Instance.MainFadeActive = false;
            TickRewards();
        }

        internal void Exit()
        {
            Call("SessionEndPatch", "Prefix");
            Call("SessionEndPatch", "Postfix"); // a base só tem postfix no factory da coroutine
        }
    }

    internal static void Run(Action<bool, string> check)
    {
        var f = new Fixture();
        var state = f.Prepare();
        check(f.Candidate.Level == 18 && f.Candidate.SaveAttempts > 0 && f.Candidate.Saves.Count == 0,
            "setter provisório tentou gravar de forma síncrona e foi bloqueado");
        f.Select(); f.Finish(state); f.Candidate.Save(force: true);
        f.Accept(ack: false);
        check(f.Candidate.Saves.Count == 0 && f.Rewards.Count == 0,
            "tile selecionado, aceite do host e save forçado não confirmam o convidado nem geram recompensa");
        f.Control.Save();
        check(f.Control.Saves.SequenceEqual(new[] { (1f, false) }), "save legítimo de outro personagem nunca é bloqueado");
        f.Accept();
        f.TickRewards();
        check(f.Rewards.Count == 0 && RoguelikeManager.Instance!.QueueCalls == 0,
            "ACK libera save mas loading ainda não pode abrir escolhas");
        check(f.Candidate.Saves.SequenceEqual(new[] { (18f, false) }), "ACK local e membro exato liberam o primeiro save nativo");
        f.CompleteIsland();
        check(f.Rewards.Count(x => ReferenceEquals(x.Character, f.Candidate)) == 17,
            "ilha nova deixa a verificação nativa gerar os 17 níveis de escolhas");
        f.Accept(); f.TickRewards();
        check(f.Rewards.Count == 17 && RoguelikeManager.Instance!.QueueCalls == 1, "callback repetido não duplica escolhas");
        f.Candidate.IsDeleted = true; f.Candidate.QueueCharacterSave();
        check(f.Candidate.Saves.LastOrDefault() == (18f, true), "a marca nativa de derrota chega ao save após o aceite");
        f.Exit();
        check(f.Candidate.Level == 18 && f.Candidate.IsDeleted, "saída não restaura nível nem muda derrota de quem já entrou");

        f = new Fixture();
        var mine = new CharacterLevelUpInfo { Character = f.Candidate, CurrencyEarned = 13 };
        var other = new CharacterLevelUpInfo { Character = f.Control };
        f.Rewards.AddRange(new[] { mine, other });
        state = f.Prepare();
        f.Choice.selectedCharacterChoiceItem = new CharacterChoiceItem { Character = f.Control };
        f.Finish(state);
        check(f.Candidate.Level == 1 && f.Control.Level == 1 && !f.Candidate.IsDeleted && f.Candidate.Saves.Count == 0,
            "recusa restaura o candidato capturado, mesmo com outro tile no pós-clique");
        check(f.Rewards.SequenceEqual(new[] { mine, other }), "recusa não consome pendências legítimas do mesmo personagem nem de outro");
        state = f.Prepare(); f.Select(); f.Finish(state);
        state = f.Prepare(); f.Candidate.SelectedForBattle = false;
        f.Choice.selectedCharacterChoiceItem = null; f.Finish(state);
        f.Candidate.Save();
        check(f.Candidate.Level == 1 && f.Candidate.Saves.LastOrDefault() == (1f, false) && f.Rewards.SequenceEqual(new[] { mine, other }),
            "retirada restaura o nível, preserva a fila e libera o save original");

        f = new Fixture(); state = f.Prepare(); f.Select(); f.Finish(state);
        var nativeError = new InvalidOperationException("erro do toggle nativo");
        var finalizer = Find("SelectionGatePatch", "Finalizer");
        var thrown = finalizer?.Invoke(null, new[] { state, nativeError });
        check(finalizer != null && (finalizer.ReturnType == typeof(void) || ReferenceEquals(thrown, nativeError))
              && f.Candidate.Level == 1 && !f.Candidate.SelectedForBattle && f.Rewards.Count == 0,
            "falha no toggle restaura sem suprimir a exceção nativa");

        f = new Fixture(); state = f.Prepare(); f.Select(); f.Finish(state);
        f.Select(f.Control);
        var cancelArgs = new object?[] { new UnityEngine.Coroutine(), null };
        Call("CancelGuestWaitPatch", "Prefix", cancelArgs);
        Call("CancelGuestWaitPatch", "Postfix", null, cancelArgs[1]);
        check(!f.Candidate.SelectedForBattle && f.Candidate.Level == 1 && f.Control.SelectedForBattle && f.Rewards.Count == 0,
            "Cancelar espera do host retira apenas o promovido e não limpa a party dos demais");
        state = f.Prepare(); f.Select(); f.Finish(state); f.Accept(); f.CompleteIsland();
        check(f.Candidate.Saves.LastOrDefault() == (18f, false) && f.Rewards.Count == 17,
            "re-seleção após Cancelar permite uma nova promoção confirmada");

        f = new Fixture(); state = f.Prepare(); f.Select(); f.Finish(state);
        Call("CancelDifficultyPatch", "Prefix", false);
        check(f.Candidate.SelectedForBattle && f.Candidate.Level == 18, "fechar dificuldade após iniciar a confirmação não cancela a seleção");
        Call("CancelDifficultyPatch", "Prefix", true);
        check(!f.Candidate.SelectedForBattle && f.Candidate.Level == 1, "cancelar dificuldade que ainda espera aceite restaura a seleção provisória");

        f = new Fixture(); state = f.Prepare(); f.Select(); f.Finish(state);
        f.Candidate.SelectedForBattle = false;
        Call("SelectionLostPatch", "Postfix", f.Candidate, false);
        check(f.Candidate.Level == 1 && !f.Candidate.IsDeleted, "ida ao menu que desseleciona pelo jogo também faz rollback");

        f = new Fixture(); state = f.Prepare(); f.Select(); f.Finish(state);
        f.Exit(); f.Candidate.Save();
        check(f.Candidate.Saves.SequenceEqual(new[] { (1f, false) }), "saída/queda antes do aceite só permite gravar o nível original");

        f = new Fixture(); state = f.Prepare(); f.Select(); f.Finish(state);
        f.Candidate.FailRestore = true; f.Exit(); f.Candidate.Save();
        check(f.Candidate.Level == 18 && f.Candidate.Saves.Count == 0, "falha de rollback não libera gravação de promoção provisória");
        f.Candidate.FailRestore = false; f.Exit(); f.Candidate.Save();
        check(f.Candidate.Saves.LastOrDefault() == (1f, false), "rollback pode completar depois de uma falha transitória");

        f = new Fixture(); state = f.Prepare(); f.Select(); f.Finish(state);
        f.Accept(loading: true); f.Accept(rebind: true);
        check(f.Candidate.Saves.Count == 0 && f.Rewards.Count == 0, "checkpoint/rebind não confirmam uma promoção de seleção pendente");
        Call("SessionStartPatch", "Prefix"); f.Net.NoteSessionStarted();
        check(f.Candidate.Level == 1 && f.Rewards.Count == 0, "nova geração descarta promoção provisória anterior");

        f = new Fixture(); state = f.Prepare(); f.Select(); f.Finish(state);
        f.Net.NoteSessionStarted(); // contraprova: perder o hook de início não faz ACK novo valer para promoção velha
        f.Accept();
        check(f.Candidate.Saves.Count == 0 && f.Rewards.Count == 0, "ACK de outra geração não abre o save pendente");

        f = new Fixture(); state = f.Prepare(); f.Select(); f.Finish(state);
        f.Net.NetworkManager.Root = new Root(); f.Select(); f.Accept();
        check(f.Candidate.Saves.Count == 0 && f.Rewards.Count == 0, "ACK de outra raiz não abre o save pendente mesmo com a mesma referência de personagem");

        f = new Fixture(); state = f.Prepare(); f.Select(); f.Finish(state);
        f.Net.NetworkManager.NetworkId = 8; f.Candidate.OwnerID = 8; f.Accept();
        check(f.Candidate.Saves.Count == 0 && f.Rewards.Count == 0, "ACK de outra conexão não confirma uma marca antiga na mesma raiz e geração");

        f = new Fixture(); state = f.Prepare(); f.Select(); f.Finish(state);
        f.Candidate.Guid = System.Guid.NewGuid().ToString();
        f.Accept(); f.Exit(); f.Candidate.Save();
        check(f.Candidate.Level == 18 && f.Candidate.Saves.Count == 0 && f.Rewards.Count == 0,
            "objeto reaproveitado com outro GUID não recebe rollback nem desbloqueia o save provisório");

        f = new Fixture(); state = f.Prepare(); f.Select(); f.Finish(state);
        f.Candidate.SelectedForBattle = false; f.Select(f.Control); f.Accept();
        check(f.Candidate.Saves.Count == 0 && f.Control.Saves.LastOrDefault() == (1f, false) && f.Rewards.Count == 0,
            "ACK local com outro participante não confirma o candidato ausente da party");

        f = new Fixture(); state = f.Prepare(); f.Select(); f.Finish(state);
        f.Party.PendingLocalReplication.Add(f.Candidate); f.Select(f.Control); f.Accept(); f.Candidate.Save();
        check(f.Candidate.Saves.Count == 0 && f.Candidate.SelectedForBattle && f.Rewards.Count == 0,
            "flag local e ACK não substituem a presença do candidato na party confirmada");

        f = new Fixture(); state = f.Prepare(); f.Select(); f.Finish(state);
        f.Candidate.OwnerID = 4; f.Select(f.Control); f.Accept(); f.Candidate.Save();
        check(f.Candidate.Saves.Count == 0 && f.Rewards.Count == 0, "personagem que mudou de dono não é confirmado pelo ACK local");

        f = new Fixture(); state = f.Prepare(); f.Select(); f.Finish(state);
        GameLogic.instance.AllMyCharacters.Remove(f.Candidate); f.Accept();
        GameLogic.instance.AllMyCharacters.Add(f.Candidate); f.Candidate.Save();
        check(f.Candidate.Saves.Count == 0 && f.Rewards.Count == 0, "réplica sem presença no cadastro local não confirma a promoção");

        f = new Fixture(); f.Candidate.OwnerID = 0; state = f.Prepare(); f.Finish(state);
        check(f.Candidate.Level == 1 && f.Rewards.Count == 0, "candidato remoto não é alterado");
        f = new Fixture(); f.Candidate.IsLocalOnlyCharacter = true; state = f.Prepare(); f.Finish(state);
        check(f.Candidate.Level == 1 && f.Candidate.SaveAttempts == 0, "personagem de prévia não é promovido, nem provisoriamente");
        f = new Fixture(); f.Candidate.HardcoreDeath = true; state = f.Prepare(); f.Finish(state);
        check(f.Candidate.Level == 1 && f.Candidate.SaveAttempts == 0, "personagem morto recusado pelo vanilla não é promovido");
        f = new Fixture(); f.Choice.CanAddCharacter = false; state = f.Prepare(); f.Finish(state);
        check(f.Candidate.Level == 1 && f.Candidate.SaveAttempts == 0, "grupo cheio não dispara promoção nem tentativa síncrona de save");
        f = new Fixture(); FollowUpModPlugin.AdmissionHooksReady = false; state = f.Prepare(); f.Finish(state);
        check(f.Candidate.SaveAttempts == 0 && f.Candidate.Level == 1, "instalação parcial dos hooks não ativa o boost");

        f = new Fixture(); f.Party.PlayingMultiplayer = false; state = f.Prepare(); f.Finish(state);
        check(f.Candidate.SaveAttempts == 0 && f.Candidate.Level == 1, "single-player segue inerte");
        f = new Fixture(); f.Party.PlayingRoguelike = false; Burst2Flame.Game.Instance.RoguelikeModeActive = false; state = f.Prepare(); f.Finish(state);
        check(f.Candidate.SaveAttempts == 0 && f.Candidate.Level == 1, "campanha segue inerte");

        f = new Fixture(); f.Candidate.ExperienceLevel = 18; int writes = f.Candidate.SaveAttempts; state = f.Prepare(); f.Finish(state);
        check(f.Candidate.Level == 18 && f.Candidate.SaveAttempts == writes, "nível igual ao grupo não recebe escrita adicional");
        f.Candidate.ExperienceLevel = 19; writes = f.Candidate.SaveAttempts; state = f.Prepare(); f.Finish(state);
        check(f.Candidate.Level == 19 && f.Candidate.SaveAttempts == writes, "nível acima do grupo não é rebaixado");

        f = new Fixture(); state = f.Prepare(); f.Select(); f.Finish(state);
        RoguelikeManager.Instance!.FailQueue = true; f.Accept(); f.CompleteIsland(nativeCheck: false); f.TickRewards();
        check(f.Candidate.Saves.LastOrDefault() == (18f, false) && RoguelikeManager.Instance.QueueCalls == 1,
            "falha no fallback de fila não bloqueia save nem repete a intervenção");

        f = new Fixture();
        var legitimate = new CharacterLevelUpInfo { Character = f.Candidate, CurrencyEarned = 3 };
        f.Rewards.Add(legitimate);
        state = f.Prepare(); f.Select(); f.Finish(state); f.Accept(); f.CompleteIsland();
        check(f.Rewards.Count == 17 && ReferenceEquals(f.Rewards[0], legitimate) && f.Rewards[0].CurrencyEarned == 3,
            "aceite usa a fila nativa sem duplicar uma escolha legítima já pendente");

        f = new Fixture(); f.Net.NetworkManager.NetworkId = 0; f.Candidate.OwnerID = 0; f.Anchor.OwnerID = 4;
        f.Party.AcceptedPartyByConnection[0] = false; f.Party.AcceptedPartyByConnection[4] = true;
        state = f.Prepare(); f.Select(); f.Finish(state); f.Accept(); f.CompleteIsland();
        check(f.Candidate.Saves.LastOrDefault() == (18f, false) && f.Rewards.Count == 17,
            "o próprio host passa pelo mesmo aceite do seu personagem local");

        f = new Fixture(); state = f.Prepare(); f.Select(); f.Finish(state); f.Accept();
        f.Candidate.IsDeleted = true; f.Candidate.QueueCharacterSave();
        f.Candidate.IsDeleted = false; f.Candidate.ExperienceLevel = 1; // efeito do retry nativo, não chamada ao jogo
        f.Exit();
        check(f.Candidate.Saves.LastOrDefault() == (1f, false) && f.Candidate.Level == 1 && !f.Candidate.IsDeleted,
            "reinício pelo preset não recebe o boost antigo nem reintroduz a marca de derrota");

        f = new Fixture(); state = f.Prepare(); f.Select(); f.Finish(state); f.Accept();
        CharacterChoiceManager.IsNotNullAndIsActive = false;
        GUIManager.instance.CurrentGuiState = GUIState.InWorldMap;
        PortalManager.Instance.CurrentIsland = new object(); // a ilha já existia
        PortalManager.Instance.CompletedIslandGeneration = true;
        PortalManager.Instance.OpeningIsland = true;
        PortalManager.Instance.IslandGenerationInProgress = true;
        LoadingScreen.Instance.MainFadeActive = false;
        f.TickRewards();
        check(f.Rewards.Count == 0, "ilha antiga e fora do fade não significam que a chegada terminou");
        f.CompleteIsland(nativeCheck: false); f.TickRewards();
        check(f.Rewards.Count == 17 && RoguelikeManager.Instance!.QueueCalls == 1,
            "ilha reutilizada recebe fallback único só depois da chegada");

        f = new Fixture(); state = f.Prepare(); f.Select(); f.Finish(state); f.Accept();
        GUIManager.instance.CurrentGuiState = GUIState.InTown;
        TownManager.Instance.CurrentTownInfo = new object();
        f.TickRewards();
        check(f.Rewards.Count == 0, "cidade pronta não antecipa escolhas com seleção ou fade ainda aberto");
        CharacterChoiceManager.IsNotNullAndIsActive = false;
        LoadingScreen.Instance.MainFadeActive = false;
        f.TickRewards(); f.TickRewards();
        check(f.Rewards.Count == 17 && RoguelikeManager.Instance!.QueueCalls == 1,
            "cidade sem checagem nativa recebe fallback só após fechar seleção e fade");

        f = new Fixture(); state = f.Prepare(); f.Select(); f.Finish(state); f.Accept();
        f.Net.NoteSessionStarted(); // a geração precisa desarmar o fallback mesmo sem hook de limpeza
        f.CompleteIsland(nativeCheck: false);
        check(f.Candidate.Saves.LastOrDefault() == (18f, false) && f.Rewards.Count == 0,
            "aceite de outra geração não abre fila de uma promoção já confirmada");

        f = new Fixture(); state = f.Prepare(); f.Select(); f.Finish(state);
        f.RenameCandidate("primeiro"); f.RenameCandidate("renomeado");
        check(f.Candidate.Saves.Count == 0, "renomear na seleção não grava o nível provisório");
        f.Candidate.SelectedForBattle = false;
        Call("SelectionLostPatch", "Postfix", f.Candidate, false);
        f.Exit(); // não há outro save nativo que esconda a perda do nome
        check(f.Candidate.Saves.SequenceEqual(new[] { (1f, false) })
              && f.Candidate.SaveDetails.SequenceEqual(new[] { ("renomeado", false) }),
            "desfazer e sair grava a edição legítima uma vez no nível original");

        f = new Fixture(); state = f.Prepare(); f.Select(); f.Finish(state); f.Exit();
        check(f.Candidate.Saves.Count == 0, "só o setter do mod não cria save pendente a repetir na saída");

        f = new Fixture(); state = f.Prepare(); f.Select(); f.Finish(state);
        f.Candidate.IsNetworkLoaded = false;
        f.Candidate.Save(force: true);
        f.Exit();
        check(f.Candidate.Saves.SequenceEqual(new[] { (1f, false) })
              && f.Candidate.SaveDetails.SequenceEqual(new[] { ("candidato", true) }),
            "repetição preserva force original sem gravar o nível provisório");

        f = new Fixture(); state = f.Prepare(); f.Select(); f.Finish(state);
        f.RenameCandidate("mantido"); f.Candidate.FailRestore = true; f.Exit();
        check(f.Candidate.Saves.Count == 0 && f.Candidate.Level == 18,
            "edição pendente não grava enquanto a restauração falhar");
        f.Candidate.FailRestore = false; f.Exit(); f.Exit();
        check(f.Candidate.Saves.SequenceEqual(new[] { (1f, false) })
              && f.Candidate.SaveDetails.SequenceEqual(new[] { ("mantido", false) }),
            "edição pendente sobrevive à falha transitória e é gravada após restauração");

        f = new Fixture(); state = f.Prepare(); f.Select(); f.Finish(state);
        f.RenameCandidate("aceito"); f.Accept(); f.Exit();
        check(f.Candidate.Saves.SequenceEqual(new[] { (18f, false) })
              && f.Candidate.SaveDetails.SequenceEqual(new[] { ("aceito", false) }),
            "aceite deixa a edição legítima para o primeiro save nativo sem gravação adicional");
    }
}