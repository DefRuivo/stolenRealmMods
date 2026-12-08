using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace FollowUpMod
{
    [BepInPlugin(Guid, "FollowUpMod", Version)]
    public sealed class FollowUpModPlugin : BaseUnityPlugin
    {
        public const string Guid = "com.gumatos.followupmod";
        public const string Version = "0.1.1";

        internal static ManualLogSource Log = null!;
        internal static Harmony HarmonyInstance = null!;
        internal static bool AdmissionHooksReady { get; private set; }

        private void Awake()
        {
            Log = Logger;
            AdmissionHooksReady = false;
            Diag.Write("Awake " + Version + " obj=" + (gameObject != null ? gameObject.name : "null"));
            UnityEngine.Object.DontDestroyOnLoad(gameObject);
            Diag.ReportAssemblies();
            HarmonyInstance = new Harmony(Guid);

            int ok = 0;
            var failed = new List<string>();

            // Patch manual (HarmonyInstance.Patch + HarmonyMethod). O PatchClassProcessor
            // registrava os patches ("metodos patcheados=5") sem que nenhum hook rodasse em
            // jogo - inclusive com o mod SOZINHO no plugins/. Patch manual devolve o metodo
            // gerado, entao da para provar a anexacao e nao apenas acreditar nela.
            bool Manual(string label, Type target, string methodName, Type[] args, Type patchClass)
            {
                try
                {
                    var alvo = AccessTools.Method(target, methodName, args);
                    if (alvo == null)
                    {
                        failed.Add(label + ":alvo-ausente");
                        Diag.Write("ALVO AUSENTE " + label + " (" + target.Name + "." + methodName + ")");
                        return false;
                    }
                    var pre = AccessTools.Method(patchClass, "Prefix");
                    var post = AccessTools.Method(patchClass, "Postfix");
                    var fin = AccessTools.Method(patchClass, "Finalizer");
                    if (pre == null && post == null && fin == null) throw new MissingMethodException(patchClass.FullName);
                    var gerado = HarmonyInstance.Patch(alvo,
                        pre == null ? null : new HarmonyMethod(pre),
                        post == null ? null : new HarmonyMethod(post),
                        finalizer: fin == null ? null : new HarmonyMethod(fin));
                    var owned = Harmony.GetPatchInfo(alvo);
                    bool Has(System.Collections.Generic.IEnumerable<Patch> patches, System.Reflection.MethodInfo hook)
                    {
                        if (hook == null) return true;
                        foreach (var patch in patches)
                            if (patch.owner == Guid && patch.PatchMethod == hook) return true;
                        return false;
                    }
                    if (gerado == null || owned == null || !Has(owned.Prefixes, pre)
                        || !Has(owned.Postfixes, post) || !Has(owned.Finalizers, fin))
                        throw new InvalidOperationException("hook não registrado por FollowUpMod");
                    ok++;
                    Diag.Write("patch " + label + " pre=" + (pre != null) + " post=" + (post != null)
                        + " fin=" + (fin != null) + " ret=" + gerado.Name);
                    Log.LogInfo("FU: patch aplicado " + label);
                    return true;
                }
                catch (Exception ex)
                {
                    failed.Add(label + ":" + ex.GetType().Name);
                    Diag.Write("FALHOU " + label + " " + ex.GetType().Name + ": " + ex.Message);
                    Log.LogError("FU: patch falhou " + label + ": " + ex);
                    return false;
                }
            }

            bool admission = Manual("SaveGuard", typeof(Character), "Save", new[] { typeof(bool) }, typeof(SaveGuardPatch));
            admission &= Manual("AceiteNativo", typeof(GameLogic), "AcceptCharacterChoicesHelper", new[] { typeof(bool), typeof(bool) }, typeof(NativeAcceptancePatch));
            admission &= Manual("FilaNaChegada", typeof(RoguelikeManager), "Update", Type.EmptyTypes, typeof(ArrivalRewardsPatch));
            admission &= Manual("Retirada", typeof(Character), nameof(Character.SelectedForBattleDidSet), new[] { typeof(bool) }, typeof(SelectionLostPatch));
            admission &= Manual("CancelarEspera", typeof(CharacterChoiceManager), nameof(CharacterChoiceManager.CancelOutOfExecuteAcceptCharacterChoicesCoroutine), Type.EmptyTypes, typeof(CancelGuestWaitPatch));
            admission &= Manual("CancelarDificuldade", typeof(DifficultySettingManager), "CloseSelectDifficultyWindow", Type.EmptyTypes, typeof(CancelDifficultyPatch));
            admission &= Manual("SessionEnd", typeof(NetworkingManager), nameof(NetworkingManager.ExitToMainMenu), new[] { typeof(string), typeof(bool) }, typeof(SessionEndPatch));
            admission &= Manual("SessionStart", typeof(NetworkingManager), nameof(NetworkingManager.NoteSessionStarted), Type.EmptyTypes, typeof(SessionStartPatch));
            Manual("HostAnnounce", typeof(Root), "set_PlayingMultiplayer", new[] { typeof(bool) }, typeof(HostAnnouncePatch));
            Manual("Sonda", typeof(Character), "get_Level", Type.EmptyTypes, typeof(DiagProbePatch));
            Manual("CliqueTile", typeof(CharacterChoiceItem), "MouseDown", new[] { typeof(int) }, typeof(TileClickPatch));
            admission &= Manual("OrdemNivel", typeof(RoguelikeManager), "Start", Type.EmptyTypes, typeof(LevelUpOrderPatch));
            admission &= Manual("FluxoNivel", typeof(RoguelikeManager), "ConfirmLevelUpSelection", Type.EmptyTypes, typeof(LevelUpFlowPatch));
            admission &= Manual("SelectionGate", typeof(CharacterChoiceManager), "ToggleSelectedCharacter", new[] { typeof(int) }, typeof(SelectionGatePatch));
            AdmissionHooksReady = admission;
            if (!admission) Log.LogWarning("FU-CICLO: promoção desativada; conjunto obrigatório de hooks incompleto");

            // Registro efetivamente visivel para o Harmony deste processo.
            int hookTypes = 0;
            var alvos = new List<string>();
            try
            {
                foreach (var method in HarmonyInstance.GetPatchedMethods())
                {
                    var info = Harmony.GetPatchInfo(method);
                    if (info == null) continue;
                    bool ours = false;
                    foreach (var p in info.Prefixes) if (p.owner == Guid) ours = true;
                    foreach (var p in info.Postfixes) if (p.owner == Guid) ours = true;
                    foreach (var p in info.Finalizers) if (p.owner == Guid) ours = true;
                    if (!ours) continue;
                    hookTypes++;
                    alvos.Add(method.DeclaringType != null ? method.DeclaringType.Name + "." + method.Name : method.Name);
                }
            }
            catch (Exception ex) { Log.LogWarning("FU: contagem de patches falhou: " + ex.GetType().Name); }

            Log.LogInfo("FollowUpMod " + Version + " carregado. " + ok + "/" + (ok + failed.Count) + " patches; metodos patcheados=" + hookTypes
                + " [" + string.Join(", ", alvos) + "]"
                + (failed.Count == 0 ? "" : " falhas=" + string.Join(",", failed)));
        }

        private void Start()
        {
            Diag.Write("Start vivo; activeInHierarchy=" + gameObject.activeInHierarchy + " obj=" + gameObject.name);
        }

        private float _relogio;

        // Diagnostico: o Harmony diz "patcheado" no Awake; aqui provamos o estado DEPOIS do
        // jogo carregar, porque outro mod pode recompor o metodo e derrubar o nosso prefixo.
        private void Update()
        {
            _relogio += UnityEngine.Time.unscaledDeltaTime;
            if (_relogio < 20f) return;
            _relogio = -1000f;
            try
            {
                foreach (var nome in new[] { "ToggleSelectedCharacter", "get_Level" })
                {
                    var tipo = typeof(CharacterChoiceManager);
                    if (nome == "get_Level") tipo = null;
                    var mi = nome == "get_Level"
                        ? AccessTools.Method(typeof(Character), "get_Level")
                        : AccessTools.Method(typeof(CharacterChoiceManager), "ToggleSelectedCharacter", new[] { typeof(int) });
                    if (mi == null) { Diag.Write("estado " + nome + ": metodo nulo"); continue; }
                    var info = Harmony.GetPatchInfo(mi);
                    var donos = new List<string>();
                    if (info != null)
                        foreach (var p in info.Prefixes) donos.Add("pre:" + p.owner + "@" + p.priority);
                    Diag.Write("estado " + nome + ": hooks=" + (info == null ? 0 : info.Prefixes.Count + info.Postfixes.Count)
                        + " donos=[" + string.Join(" | ", donos) + "]");
                }
            }
            catch (Exception ex) { Diag.Write("estado falhou: " + ex.GetType().Name); }
        }

        private void OnDestroy()
        {
            // NAO despatchear aqui: se o objeto for destruido/reconstruido no carregamento, o
            // UnpatchSelf derrubava todos os ganchos silenciosamente (sintoma: Awake logado e
            // nenhum hook rodando depois).
            Diag.Write("OnDestroy chamado; patches mantidos");
        }
    }
}
