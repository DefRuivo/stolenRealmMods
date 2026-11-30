using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using TMPro;

namespace EventGoldRewardsX10;

[BepInPlugin(Id, DisplayName, Version)]
public sealed class Plugin : BaseUnityPlugin
{
    public const string Id = "com.gumatos.eventgoldrewardsx10";
    public const string DisplayName = "Event Gold Rewards x10";
    public const string Version = "0.1.0";
    private static bool ready;
    private static ConfigEntry<bool>? enabledSetting, verbose;
    private static ManualLogSource? log;
    internal static bool Active => ready && enabledSetting?.Value == true;
    internal static void Detail(string text) { if (verbose?.Value == true) log?.LogInfo("EGR: " + text); }
    internal static void Warn(string text) => log?.LogWarning("EGR: " + text);

    private void Awake()
    {
        log = Logger;
        enabledSetting = Config.Bind("General", "Enabled", true, "Multiply positive gold rewards from events by ten.");
        verbose = Config.Bind("General", "Verbose", false, "Log changes to event gold payouts.");
        try
        {
            if (typeof(EventWindow).Module.ModuleVersionId != new Guid("f22b3897-820d-40a9-947c-d30f21940690"))
                throw new NotSupportedException("unsupported Stolen Realm build");
            var sequence = Target(typeof(EventWindow), "ExecuteActivateEvent", typeof(IEnumerator), typeof(ObservableRoomData),
                typeof(PartyEvent), typeof(EventOption), typeof(EventAction), typeof(List<Character>), typeof(float));
            var give = Target(typeof(Character), nameof(Character.GiveGold), typeof(void), typeof(float), typeof(bool), typeof(bool));
            var preview = Target(typeof(EventWindow), nameof(EventWindow.TailorEventText), typeof(string), typeof(TextMeshProUGUI),
                typeof(string), typeof(PartyEvent), typeof(Character));
            var h = new Harmony(Id);
            h.Patch(sequence, postfix: Hook(nameof(GoldHooks.EventSequence)), ilmanipulator: null);
            h.Patch(give, prefix: Hook(nameof(GoldHooks.BeforeGiveGold)), finalizer: Hook(nameof(GoldHooks.AfterGiveGold)), ilmanipulator: null);
            h.Patch(preview, prefix: Hook(nameof(GoldHooks.BeforePreview)), ilmanipulator: null);
            ready = Own(Harmony.GetPatchInfo(sequence)?.Postfixes) && Own(Harmony.GetPatchInfo(give)?.Prefixes) &&
                Own(Harmony.GetPatchInfo(give)?.Finalizers) && Own(Harmony.GetPatchInfo(preview)?.Prefixes);
            if (!ready) throw new InvalidOperationException("one or more native hooks did not attach");
            Logger.LogInfo($"{DisplayName} {Version} carregado. EGR: 3/3 alvos.");
        }
        catch (Exception ex)
        {
            ready = false;
            Warn("inactive; native event gold is unchanged: " + ex.Message);
        }
    }

    private static MethodInfo Target(Type owner, string name, Type returns, params Type[] args)
    {
        var method = AccessTools.DeclaredMethod(owner, name, args);
        if (method == null || method.ReturnType != returns || method.GetMethodBody()?.ExceptionHandlingClauses.Count != 0)
            throw new NotSupportedException("unexpected native method: " + name);
        return method;
    }

    private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(GoldHooks), name);
    private static bool Own(IEnumerable<Patch>? patches) => patches?.Any(p => p.owner == Id) == true;
}