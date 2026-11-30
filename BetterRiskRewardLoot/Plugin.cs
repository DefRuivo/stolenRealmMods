using System;
using BepInEx;
using HarmonyLib;
using BetterRiskRewardLoot.Runtime;

namespace BetterRiskRewardLoot;

[BepInPlugin(Guid, "Better Risk Reward Loot", Version)]
public sealed class Plugin : BaseUnityPlugin
{
    public const string Guid = "com.gumatos.betterriskrewardloot";
    public const string Version = "0.1.0";

    private void Awake()
    {
        var enabled = Config.Bind("General", "Enabled", true, "Scale item rarity rolls for victories in solo Roguelike.");
        var details = Config.Bind("General", "Verbose", false, "Log eligible affix counts at victory and when generating the reward.");
        var log = Logger;
        RuntimeStatus.Enabled = () => enabled.Value;
        RuntimeStatus.Warn = message => log.LogWarning(message);
        RuntimeStatus.Detail = message => { if (details.Value) log.LogInfo(message); };
        var harmony = new Harmony(Guid);
        try
        {
            int targets = NativePatches.Install(harmony);
            RuntimeStatus.Ready = true;
            Logger.LogInfo($"Better Risk Reward Loot {Version} carregado. BRRL: {targets}/9 alvos, 2/2 chamadas; Roguelike solo e co-op.");
        }
        catch (Exception ex)
        {
            RuntimeStatus.Ready = false;
            Logger.LogWarning("BRRL: desativado; nenhum ajuste de recompensa: " + ex.GetType().Name + ": " + ex.Message);
            try { harmony.UnpatchSelf(); }
            catch (Exception rollback) { RuntimeStatus.Fault(rollback); }
        }
    }
}
