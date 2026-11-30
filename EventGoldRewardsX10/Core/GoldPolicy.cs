using System;
using System.Collections;
using System.Globalization;
using System.Text.RegularExpressions;

namespace EventGoldRewardsX10.Core;

internal static class GoldPolicy
{
    private static readonly Regex GoldToken = new Regex(
        @"\[o([1-9][0-9]*)a([1-9][0-9]*)(?:e([1-9][0-9]*))?_([Gg]old)\]", RegexOptions.CultureInvariant);

    // Native pays the give branch first and only falls back to takeGold in an else-if, so an
    // authored effect that flags both is a payment: boosting it and showing the boosted amount
    // keeps the button text and the paid amount identical. takeGold is accepted only to make
    // that decision explicit at the call sites and testable.
    internal static bool IsPositiveReward(float original, bool giveGold, bool converted, bool takeGold = false) =>
        (giveGold || converted) && original > 0f && !float.IsInfinity(original);

    internal static bool TryScaleFinal(float original, out float output)
    {
        output = original;
        if (!(original > 0f) || float.IsInfinity(original)) return false;
        // Character.GiveGold rounds upward immediately before awarding and recording the gold.
        double total = Math.Ceiling(original) * 10d;
        if (total > float.MaxValue) return false;
        output = (float)total;
        return true;
    }

    // The grant only qualifies when the amount being paid is the value the event itself computed
    // from an authored reward effect. A shop deduction, a quest/battle payout or another mod's
    // grant inside the same coroutine frame will not match, so it keeps its native amount.
    internal static bool TryScaleMatched(float paid, float expectedNative, out float output)
    {
        output = paid;
        if (!(paid > 0f) || float.IsInfinity(paid)) return false;
        // Written as a positive test so a NaN on either side rejects instead of falling through.
        // Absolute tolerance on bit-identical recomputations; at very large magnitudes the float
        // ULP is wider than 1e-4f, which only makes the comparison stricter, never a false boost.
        if (!(Math.Abs(paid - expectedNative) <= 1e-4f)) return false;
        return TryScaleFinal(paid, out output);
    }

    internal static string RewritePreview(string text, Func<int, int, int, float?> resolve, Func<string, string> localize)
    {
        return GoldToken.Replace(text, m =>
        {
            int effect = 1;
            static bool Parse(string s, out int index) => int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out index);
            if (!Parse(m.Groups[1].Value, out int option) || !Parse(m.Groups[2].Value, out int action) ||
                (m.Groups[3].Success && !Parse(m.Groups[3].Value, out effect))) return m.Value;
            float? amount = resolve(option, action, effect);
            return amount.HasValue ? amount.Value.ToString("0", CultureInfo.CurrentCulture) + " " + localize(m.Groups[4].Value) : m.Value;
        });
    }
}

internal sealed class ScopedEnumerator<T> : IEnumerator, IDisposable where T : class
{
    private readonly IEnumerator native;
    private readonly T scope;
    [ThreadStatic] private static T? active;
    internal ScopedEnumerator(IEnumerator native, T scope) { this.native = native; this.scope = scope; }
    internal static T? Active => active;
    public object Current => native.Current;
    public bool MoveNext()
    {
        T? previous = active;
        active = scope;
        try { return native.MoveNext(); }
        finally { active = previous; }
    }
    public void Reset() => native.Reset();
    public void Dispose() => (native as IDisposable)?.Dispose();
}