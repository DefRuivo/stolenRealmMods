using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using RoguelikeBetterTreasure.Core;

internal static class Program
{
    private sealed record Gear(string Id, string Type, Rank? Quality, int AssetMin = 1, bool NativeEligible = true);
    private static readonly Gear Common = new("common", "Weapon", Rank.Common);
    private static readonly Gear Uncommon = new("uncommon", "Weapon", Rank.Uncommon);
    private static readonly Gear Rare = new("rare", "Weapon", Rank.Rare);
    private static readonly Gear Legendary = new("legend", "Weapon", Rank.Legendary);
    private static readonly Gear Mythic = new("mythic", "Weapon", Rank.Mythic);
    private static readonly Gear Material = new("material", "Material", null);

    private static void Require(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }

    private static Gear? Select(Gear gear, Rank minimum) => gear.Type == "Weapon"
        ? (minimum == Rank.Legendary ? Legendary : Rare) : null;

    private static Gear[]? Improve(Gear[] source, Func<Gear, Rank, Gear?>? picker = null)
    {
        Require(TreasureRules.TryImprove(source, g => g.Quality, picker ?? Select, out var result), "plan not possible");
        return result;
    }

    private static Gear[] Pool(Gear[] items, int level, Rank minimum) => TreasureRules.Pool(
        items, level, 3, minimum, g => g.Quality!.Value, g => g.AssetMin, g => g.NativeEligible);

    private static MetadataReader ReadAssembly(PEReader pe, string name)
    {
        try
        {
            Require(pe.HasMetadata, $"DLL {name} nao tem metadados .NET");
            var metadata = pe.GetMetadataReader();
            Require(metadata.IsAssembly && metadata.StringComparer.Equals(metadata.GetAssemblyDefinition().Name, name),
                $"DLL nao e o assembly esperado: {name}");
            return metadata;
        }
        catch (BadImageFormatException ex)
        {
            throw new InvalidDataException($"DLL .NET invalida para {name}", ex);
        }
    }

    // Compara o operando efetivo de Awake com o modulo de referencia, sem carregar as DLLs.
    private static void PinMatchesTarget(string targetDll, string pluginDll)
    {
        Require(File.Exists(targetDll), "assembly de referencia nao encontrado: " + targetDll);
        Require(File.Exists(pluginDll), "DLL do plugin nao encontrada: " + pluginDll);
        using var targetStream = File.OpenRead(targetDll);
        using var targetPe = new PEReader(targetStream);
        var target = ReadAssembly(targetPe, "Assembly-CSharp");
        var mvid = target.GetGuid(target.GetModuleDefinition().Mvid);
        using var pluginStream = File.OpenRead(pluginDll);
        using var pluginPe = new PEReader(pluginStream);
        var pin = AwakePin.Read(pluginPe, ReadAssembly(pluginPe, "RoguelikeBetterTreasure"));
        Require(pin == mvid, $"pin ativo {pin:D} != Assembly-CSharp {mvid:D}");
        Console.WriteLine($"PIN Plugin.Awake {pin:D} == Assembly-CSharp {mvid:D}");
    }

    private static int Main(string[] args)
    {
        if (args.Length != 0 && args.Length != 2)
        {
            Console.Error.WriteLine("Uso: sem argumentos (suite pura) ou <Assembly-CSharp.dll> <RoguelikeBetterTreasure.dll Release> (inclui teste do pin).");
            return 2;
        }

        var tests = new Dictionary<string, Action>
        {
            ["selected-treasure-in-roguelike"] = () =>
                Require(TreasureRules.InScope(true, true, true, false), "main Treasure must match"),
            ["campaign-other-path-minor-and-already-initialized-are-excluded"] = () =>
                Require(!TreasureRules.InScope(false, true, true, false) && !TreasureRules.InScope(true, false, true, false) &&
                    !TreasureRules.InScope(true, true, false, false) && !TreasureRules.InScope(true, true, true, true), "scope leaks"),
            ["single-rare-is-promoted-to-premium"] = () =>
                Require(Improve(new[] { Rare })?.Single() == Legendary, "one equipment must be legendary or mythic"),
            ["mythic-is-a-valid-guarantee"] = () =>
                Require(Improve(new[] { Uncommon }, (_, _) => Mythic)?.Single() == Mythic, "mythic counts"),
            ["removes-all-low-gear-without-changing-count-or-material"] = () =>
            {
                Gear[] source = { Material, Common, Uncommon, Rare };
                var result = Improve(source);
                Require(result != null && result.Length == 4 && ReferenceEquals(result[0], Material) &&
                        result[1] == Legendary && result[2] == Rare && ReferenceEquals(result[3], Rare), "premium + rare floor only");
                Require(source[1] == Common && source[2] == Uncommon, "source mutated");
            },
            ["existing-premium-kept-low-gear-raised"] = () =>
                Require(Improve(new[] { Mythic, Common }, (g, min) => min == Rank.Rare ? Rare : throw new Exception("already premium"))
                    ?.SequenceEqual(new[] { Mythic, Rare }) == true, "already premium item must remain"),
            ["non-equipment-and-valid-gear-never-redrawn"] = () =>
            {
                Gear? Bad(Gear _, Rank __) => throw new Exception("unexpected draw");
                Require(Improve(new[] { Material }, Bad) == null && Improve(Array.Empty<Gear>(), Bad) == null &&
                        Improve(new[] { Mythic, Rare, Material }, Bad) == null, "unchanged lists not rewritten" );
            },
            ["alternate-slot-when-only-one-can-roll-premium"] = () =>
            {
                var head = new Gear("head", "Head", Rank.Common);
                var rareHead = head with { Id = "rare-head", Quality = Rank.Rare };
                var result = Improve(new[] { head, Rare }, (g, min) => g.Type == "Head" ? (min == Rank.Rare ? rareHead : null) : Select(g, min));
                Require(result?.SequenceEqual(new[] { rareHead, Legendary }) == true, "skip unavailable premium slot, preserve type");
            },
            ["impossible-plan-does-not-partially-publish"] = () =>
            {
                var head = new Gear("head", "Head", Rank.Uncommon);
                var source = new[] { Rare, head };
                Require(!TreasureRules.TryImprove(source, g => g.Quality, Select, out var result) && result == null &&
                        source[0] == Rare && source[1] == head, "never publish an incomplete plan");
            },
            ["candidate-below-requested-floor-is-rejected"] = () =>
                Require(!TreasureRules.TryImprove(new[] { Common }, g => g.Quality, (_, _) => Rare, out var result) && result == null,
                    "rare is not the premium guarantee"),
            ["early-premium-exception-does-not-bypass-authored-item-level"] = () =>
            {
                var earlyLegendary = Legendary with { NativeEligible = false };
                var highLevelLegendary = Legendary with { Id = "high", NativeEligible = false, AssetMin = 12 };
                var earlyMythic = Mythic with { NativeEligible = false };
                Require(Pool(new[] { Rare, earlyMythic, highLevelLegendary, earlyLegendary }, 1, Rank.Legendary)
                    .SequenceEqual(new[] { earlyLegendary }), "only the global legendary unlock may be bypassed");
            },
            ["native-pool-keeps-rare-and-premium-but-not-low-rarities"] = () =>
                Require(Pool(new[] { Common, Uncommon, Rare, Legendary, Mythic }, 5, Rank.Rare)
                    .SequenceEqual(new[] { Rare, Legendary, Mythic }), "floor must also filter the replacement pool"),
            ["mythic-unlock-remains-native"] = () =>
                Require(Pool(new[] { Legendary, Mythic with { NativeEligible = false } }, 3, Rank.Legendary)
                    .SequenceEqual(new[] { Legendary }), "ordinary legendary without early mythic"),
            ["no-legendary-fallback-at-normal-levels"] = () =>
                Require(Pool(new[] { Legendary with { NativeEligible = false } }, 5, Rank.Legendary).Length == 0,
                    "do not override other eligibility at normal levels"),
        };
        if (args.Length == 2)
            tests["plugin-mvid-matches-target"] = () => PinMatchesTarget(args[0], args[1]);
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