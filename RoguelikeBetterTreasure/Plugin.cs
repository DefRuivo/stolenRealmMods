using System;

using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using MapNodeSystem;

namespace RoguelikeBetterTreasure;

[BepInPlugin(Id, DisplayName, Version)]
public sealed class Plugin : BaseUnityPlugin
{
    public const string Id = "com.gumatos.roguelikebettertreasure";
    public const string DisplayName = "Roguelike Better Treasure";
    public const string Version = "0.1.0";
    // MVID da Assembly-CSharp do alvo verificado (Stolen Realm 1.4.11 / Steam public 27153428).
    // Alem da assinatura do metodo patchado, o plugin confere a identidade do assembly carregado.
    internal const string TargetMvid = "f3daa3e8-863e-423f-8196-8ae6fb199fcc";
    private static bool ready;
    private static ConfigEntry<bool>? enabledSetting;
    private static ConfigEntry<bool>? verbose;
    private static ManualLogSource? log;

    internal static bool Active => ready && enabledSetting?.Value == true;
    internal static void Detail(string message) { if (verbose?.Value == true) log?.LogInfo("RBT: " + message); }
    internal static void Warn(string message) => log?.LogWarning("RBT: " + message);

    private void Awake()
    {
        log = Logger;
        enabledSetting = Config.Bind("General", "Enabled", true, "Upgrade equipment rewards from Roguelike Treasure events.");
        verbose = Config.Bind("General", "Verbose", false, "Log upgraded Treasure rewards.");
        try
        {
            var target = AccessTools.DeclaredMethod(typeof(PartyEvent), nameof(PartyEvent.InitAllActions), new[]
            {
                typeof(ObservableRoomData), typeof(PartyEvent), typeof(int), typeof(Random), typeof(NodeType), typeof(bool)
            });
            if (target == null || target.ReturnType != typeof(void) || !target.IsStatic ||
                target.GetMethodBody()?.ExceptionHandlingClauses.Count != 0 ||
                typeof(ItemQuality).Assembly != target.Module.Assembly ||
                typeof(PartyEvent).Module.ModuleVersionId != new Guid(TargetMvid))
                throw new NotSupportedException("unsupported Stolen Realm build or event initializer");

            var harmony = new Harmony(Id);
            harmony.Patch(target, prefix: Hook(nameof(TreasureEvents.Prefix)),
                postfix: Hook(nameof(TreasureEvents.Postfix)), ilmanipulator: null);
            var hooks = Harmony.GetPatchInfo(target);
            ready = hooks != null && HasOwner(hooks.Prefixes) && HasOwner(hooks.Postfixes);
            if (!ready) throw new InvalidOperationException("event patch not attached");
            Logger.LogInfo($"{DisplayName} {Version} carregado. RBT: 1/1 alvos.");
        }
        catch (Exception ex)
        {
            ready = false;
            Warn("inactive; vanilla Treasure is unchanged: " + ex.Message);
        }
    }

    private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(TreasureEvents), name);

    private static bool HasOwner(System.Collections.Generic.IEnumerable<Patch> patches)
    {
        foreach (var patch in patches) if (patch.owner == Id) return true;
        return false;
    }
}