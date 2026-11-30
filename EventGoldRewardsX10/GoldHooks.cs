using System;
using System.Collections;
using System.Collections.Generic;
using EventGoldRewardsX10.Core;

namespace EventGoldRewardsX10;

internal static class GoldHooks
{
    internal sealed class Payout
    {
        internal readonly EventAction Action;
        internal readonly List<Character> Recipients;
        internal bool GrantInProgress;
        internal Payout(EventAction action, List<Character> recipients) { Action = action; Recipients = recipients; }
    }

    internal static void EventSequence(PartyEvent partyEvent, EventAction eventAction, List<Character> effectedCharacters,
        bool __runOriginal, ref IEnumerator __result)
    {
        if (!__runOriginal || __result == null || partyEvent == null || eventAction == null || effectedCharacters == null) return;
        try
        {
            if (Plugin.Active) __result = new ScopedEnumerator<Payout>(__result, new Payout(eventAction, effectedCharacters));
        }
        catch (Exception ex) { Plugin.Warn("event remains native: " + ex.Message); }
    }

    internal static void BeforeGiveGold(Character __instance, ref float goldValue, bool showMessage, bool addToStats,
        out Payout? __state)
    {
        __state = null;
        try
        {
            var scope = ScopedEnumerator<Payout>.Active;
            if (scope == null || scope.GrantInProgress || !Plugin.Active || !showMessage || !addToStats || !(goldValue > 0f)) return;
            var game = GameLogic.instance;
            if (game == null) return;
            foreach (var effect in scope.Action.GetEventActionEffects())
            {
                if (!IsReward(effect) || !EventWindow.MatchesEventActionTargetType(__instance, scope.Recipients, effect.EventActionEffectTargetType))
                    continue;
                // Match the value the event just calculated; a shop deduction, other gold source,
                // unrelated recipient or nested grant does not acquire an event bonus.
                if (!GoldPolicy.TryScaleMatched(goldValue, game.ApplyGoldModifiers(effect.modifyGoldAmount), out float scaled)) continue;
                scope.GrantInProgress = true;
                __state = scope;
                goldValue = scaled;
                Plugin.Detail("event gold -> " + scaled.ToString("0"));
                return;
            }
            Plugin.Detail("in-scope gold grant matched no reward effect of this event: " + goldValue.ToString("0.##"));
        }
        catch (Exception ex) { Plugin.Warn("award lookup failed: " + ex.Message); }
    }

    internal static Exception? AfterGiveGold(Exception? __exception, Payout? __state)
    {
        if (__state != null) __state.GrantInProgress = false;
        return __exception;
    }

    internal static void BeforePreview(ref string original, PartyEvent partyEvent)
    {
        try
        {
            if (!Plugin.Active || string.IsNullOrEmpty(original) || partyEvent == null || GameLogic.instance == null ||
                (original.IndexOf("_gold]", StringComparison.Ordinal) < 0 && original.IndexOf("_Gold]", StringComparison.Ordinal) < 0)) return;
            // Rewrite the reward tokens only, before the native formatter resolves the remaining
            // substitutions. Do not edit shared EventActionEffects or replace arbitrary numerals.
            original = GoldPolicy.RewritePreview(original, (o, a, e) => Preview(partyEvent, o, a, e), word => OptionsManager.Localize(word));
        }
        catch (Exception ex) { Plugin.Warn("preview remains native: " + ex.Message); }
    }

    private static bool IsReward(EventActionEffects? effect) => effect != null &&
        GoldPolicy.IsPositiveReward(effect.modifyGoldAmount, effect.giveGold, effect.overrideGiveGold, effect.takeGold);

    private static float? Preview(PartyEvent partyEvent, int optionIndex, int actionIndex, int effectIndex)
    {
        var options = partyEvent.eventOptions;
        if (options == null || optionIndex > options.Length) return null;
        var actions = options[optionIndex - 1]?.eventActions;
        if (actions == null || actionIndex > actions.Length) return null;
        var effects = actions[actionIndex - 1]?.GetEventActionEffects();
        if (effects == null || effectIndex > effects.Count) return null;
        var effect = effects[effectIndex - 1];
        // Both flags at once is still a payment (native pays the give branch first); the token
        // must show the same boosted amount the grant will pay.
        if (!IsReward(effect)) return null;
        float native = GameLogic.instance.ApplyGoldModifiers(effect.modifyGoldAmount);
        return GoldPolicy.TryScaleFinal(native, out float scaled) ? scaled : null;
    }
}