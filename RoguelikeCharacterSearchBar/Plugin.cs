using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace RoguelikeCharacterSearchBar
{
    /// <summary>
    /// Busca incremental nas duas telas do Roguelike:
    ///  - criacao de personagem (cards de classe/preset);
    ///  - selecao de personagem (somente "Personagens Disponiveis").
    /// Nao altera save, preset, selecao nem regra de jogo: mexe apenas na visibilidade dos cards.
    /// </summary>
    [BepInPlugin(Guid, "Roguelike Character Search Bar", Version)]
    [BepInIncompatibility("com.gumatos.roguelikecharactersearch")]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.gumatos.roguelikecharactersearchbar";
        public const string Version = "0.1.0";

        internal static ManualLogSource Log { get; private set; }

        private void Awake()
        {
            Log = Logger;
            var harmony = new Harmony(Guid);
            int applied = 0;
            foreach (System.Type type in new[] { typeof(Patch_CreationWindow), typeof(Patch_PresetTiles), typeof(Patch_SelectionWindow) })
            {
                try
                {
                    harmony.CreateClassProcessor(type).Patch();
                    applied++;
                    Log.LogInfo("RCS: gancho " + type.Name + " aplicado.");
                }
                catch (System.Exception ex)
                {
                    Log.LogError("RCS: gancho " + type.Name + " FALHOU: " + ex);
                }
            }

            Log.LogInfo("Roguelike Character Search Bar " + Version + " carregado.");
            Log.LogInfo("RCS: " + applied + "/3 ganchos aplicados.");
        }
    }
}
