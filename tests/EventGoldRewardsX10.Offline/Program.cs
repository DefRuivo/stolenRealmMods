using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using EventGoldRewardsX10.Core;

internal static class Program
{
    private static void Need(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }

    private static IEnumerator Frames(object token, Action check)
    {
        Need(ReferenceEquals(ScopedEnumerator<object>.Active, token), "scope missing at first MoveNext");
        yield return 9;
        Need(ReferenceEquals(ScopedEnumerator<object>.Active, token), "scope missing on resume");
        check();
    }

    private static void Equal(float input, float expected) =>
        Need(GoldPolicy.TryScaleFinal(input, out float value) && value == expected, $"expected {input} -> {expected}, got {value}");

    private static int Main()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var tests = new Dictionary<string, Action>
        {
            ["adds-a-zero-to-positive-gold"] = () => Equal(2500, 25000),
            ["rounds-the-native-reward-before-multiplying"] = () => { Equal(42.01f, 430); Equal(0.01f, 10); },
            ["leaves-loss-zero-and-invalid-numbers-unmodified"] = () =>
            {
                foreach (float value in new[] { -2500f, 0f, float.NaN, float.PositiveInfinity, float.MaxValue })
                    Need(!GoldPolicy.TryScaleFinal(value, out float answer) && value.Equals(answer), "must not boost a loss or invalid result");
            },
            ["native-direct-gold-and-xp-converted-to-gold"] = () =>
                Need(GoldPolicy.IsPositiveReward(2500, true, false) && GoldPolicy.IsPositiveReward(10, false, true), "both native award flags qualify"),
            ["each-peer-scales-only-its-own-matching-grant-once"] = () =>
            {
                // One peer's event frame: the award arrives once (sometimes followed by a zero
                // grant), and any unrelated grant in the same frame keeps its native amount.
                foreach (var grants in new[] { new[] { 2500f, 0f }, new[] { 0f, 2500f }, new[] { 2500f } })
                {
                    float total = 0f;
                    int scaled = 0;
                    foreach (float grant in grants)
                        if (GoldPolicy.TryScaleMatched(grant, 2500f, out float paid)) { total += paid; scaled++; }
                        else total += grant;
                    Need(scaled == 1 && total == 25000f, $"peer must scale exactly one grant: scaled={scaled} total={total}");
                }
                float mixed = 0f;
                int boosted = 0;
                foreach (float grant in new[] { 2500f, 1200f })
                    if (GoldPolicy.TryScaleMatched(grant, 2500f, out float paid)) { mixed += paid; boosted++; } else mixed += grant;
                Need(boosted == 1 && mixed == 26200f, "a non-reward grant in the same frame must stay native");
            },
            ["grant-that-is-not-the-event-reward-is-left-native"] = () =>
            {
                Need(!GoldPolicy.TryScaleMatched(1200f, 2500f, out float other) && other == 1200f, "unrelated gold inside the frame");
                Need(!GoldPolicy.TryScaleMatched(2500.5f, 2500f, out float off) && off == 2500.5f, "off-by-half must not qualify");
                Need(!GoldPolicy.TryScaleMatched(-2500f, -2500f, out float loss) && loss == -2500f, "a loss never scales");
            },
            ["both-give-and-take-flags-is-a-payment-so-text-and-payout-agree"] = () =>
                Need(GoldPolicy.IsPositiveReward(500, true, false, true) && !GoldPolicy.IsPositiveReward(500, false, false, true),
                    "give+take must be boosted like any payment, take-only never"),
            ["pure-cost-no-reward-and-negative-flags"] = () =>
                Need(!GoldPolicy.IsPositiveReward(2500, false, false) && !GoldPolicy.IsPositiveReward(-3, true, false) &&
                    !GoldPolicy.IsPositiveReward(float.NaN, true, true), "non-awards must never qualify"),
            ["rewrites-only-exact-gold-tokens-and-keeps-costs-native"] = () =>
            {
                var s = GoldPolicy.RewritePreview("[o1a2_gold] [o1a2e2_Gold] [o1a2e3_Gold] [o9a9_Exp] 2500", (o, a, e) =>
                    (o, a, e) == (1, 2, 1) ? 25000f : (o, a, e) == (1, 2, 2) ? 430f : null, x => "local:" + x);
                Need(s == "25000 local:gold 430 local:Gold [o1a2e3_Gold] [o9a9_Exp] 2500", "exact tokens and effect indices only");
            },
            ["bad-indices-and-noncanonical-tokens-are-not-resolved"] = () =>
            {
                const string text = "[o0a1_Gold] [o01a1_Gold] [o1a2e0_gold] [o7777777777777777777777777a1_gold] [o1a1_GOLD]";
                Need(GoldPolicy.RewritePreview(text, (_, _, _) => throw new Exception("bad index passed"), x => x) == text, "unrecognized tags stay native");
            },
            ["scope-exists-only-during-the-native-iterator-step"] = () =>
            {
                var token = new object();
                using var seq = new ScopedEnumerator<object>(Frames(token, () => { }), token);
                Need(ScopedEnumerator<object>.Active == null && seq.MoveNext() && (int)seq.Current == 9, "yield or activation changed");
                Need(ScopedEnumerator<object>.Active == null && !seq.MoveNext() && ScopedEnumerator<object>.Active == null, "scope leaked across frames");
            },
            ["nested-events-restore-the-outer-scope"] = () =>
            {
                var primary = new object(); var nested = new object();
                using var seq = new ScopedEnumerator<object>(Frames(primary, () =>
                {
                    using var inner = new ScopedEnumerator<object>(Frames(nested, () => { }), nested);
                    Need(inner.MoveNext() && ReferenceEquals(ScopedEnumerator<object>.Active, primary), "outer scope not restored");
                    Need(!inner.MoveNext() && ReferenceEquals(ScopedEnumerator<object>.Active, primary), "wrong scope after nested completion");
                }), primary);
                Need(seq.MoveNext() && !seq.MoveNext() && ScopedEnumerator<object>.Active == null, "nested frame leaked");
            },
            ["exceptions-pass-through-and-clear-the-scope"] = () =>
            {
                var token = new object(); var error = new InvalidOperationException("native failure");
                using var seq = new ScopedEnumerator<object>(Frames(token, () => throw error), token);
                Need(seq.MoveNext(), "first step failed");
                try { seq.MoveNext(); throw new Exception("native error swallowed"); }
                catch (InvalidOperationException ex) { Need(ReferenceEquals(ex, error) && ScopedEnumerator<object>.Active == null, "exception or scope changed"); }
            },
        };
        int passed = 0;
        foreach (var test in tests)
        {
            try { test.Value(); passed++; Console.WriteLine("PASS " + test.Key); }
            catch (Exception ex) { Console.WriteLine("FAIL " + test.Key + ": " + ex.Message); }
        }
        Console.WriteLine($"RESULT {passed}/{tests.Count}");
        return passed == tests.Count ? 0 : 1;
    }
}