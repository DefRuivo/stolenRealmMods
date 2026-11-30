using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using Burst2Flame;
using HarmonyLib;

namespace BetterRiskRewardLoot.Runtime;

internal static class NativePatches
{
    private static readonly System.Guid SupportedMvid = new System.Guid("f22b3897-820d-40a9-947c-d30f21940690");
    // Avoid binding System.Reflection.Emit.Label from the game's mscorlib at compile time.
    private static readonly FieldInfo InstructionLabels = typeof(CodeInstruction).GetField("labels");
    private static readonly Type[] ChoiceArgs = { typeof(int), typeof(Character), typeof(CharacterInfo) };
    private static readonly MethodInfo NativeChoices = Target(typeof(RoguelikeManager), nameof(RoguelikeManager.GetItemChoices), ChoiceArgs);
    private static readonly MethodInfo NativeWeighted = typeof(Game).GetMethods(BindingFlags.Public | BindingFlags.Static)
        .Where(method => method.Name == nameof(Game.RandomBasedOnWeight) && method.IsGenericMethodDefinition && method.GetGenericArguments().Length == 1)
        .Select(method => method.MakeGenericMethod(typeof(ChanceByQuality)))
        .Single(method => method.GetParameters().Select(p => p.ParameterType).SequenceEqual(new[] {
            typeof(List<ChanceByQuality>), typeof(Func<ChanceByQuality, float>), typeof(Random) }));
    private static int populatedRewrites, fallbackRewrites;

    private sealed class Entry
    {
        internal readonly MethodInfo Original, Prefix, Postfix, Transpiler, Finalizer;
        internal Entry(MethodInfo method, MethodInfo prefix = null, MethodInfo postfix = null, MethodInfo transpiler = null, MethodInfo finalizer = null)
        { Original = method; Prefix = prefix; Postfix = postfix; Transpiler = transpiler; Finalizer = finalizer; }
    }

    private static MethodInfo Target(Type type, string name, params Type[] arguments) =>
        AccessTools.DeclaredMethod(type, name, arguments) ?? throw new MissingMethodException(type.FullName, name);
    private static MethodInfo Hook(Type type, string name) =>
        type.GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic) ?? throw new MissingMethodException(type.FullName, name);
    private static HarmonyMethod Wrap(MethodInfo method) => method == null ? null : new HarmonyMethod(method);

    internal static int Install(Harmony harmony)
    {
        if (typeof(GameLogic).Module.ModuleVersionId != SupportedMvid)
            throw new NotSupportedException("Assembly-CSharp fora da build homologada");

        var battle = typeof(BattleHooks);
        var loot = typeof(RarityHooks);
        var own = typeof(NativePatches);
        var plan = new[] {
            new Entry(Target(typeof(GameLogic), nameof(GameLogic.InitBattleAndStart)),
                postfix: Hook(battle, nameof(BattleHooks.Started))),
            new Entry(Target(typeof(PostBattleManager), "ExecutePostBattleMenuSequence", typeof(bool), typeof(float), typeof(float),
                typeof(List<Item>), typeof(List<Character>), typeof(bool), typeof(float)), postfix: Hook(battle, nameof(BattleHooks.Result))),
            new Entry(Target(typeof(RoguelikeManager), nameof(RoguelikeManager.AddToSkillSelectionQueue), typeof(Character), typeof(bool),
                typeof(int), typeof(int), typeof(bool)), prefix: Hook(battle, nameof(BattleHooks.BeforeEnqueue)), postfix: Hook(battle, nameof(BattleHooks.AfterEnqueue))),
            new Entry(Target(typeof(RoguelikeManager), nameof(RoguelikeManager.OpenSkillSelectWindow), typeof(CharacterLevelUpInfo), typeof(bool)),
                prefix: Hook(battle, nameof(BattleHooks.BeforeWindow)), finalizer: Hook(battle, nameof(BattleHooks.AfterWindow))),
            new Entry(Target(typeof(RoguelikeManager), "PopulateItemChoices", ChoiceArgs), transpiler: Hook(own, nameof(PopulateCall))),
            new Entry(Target(typeof(LootTable), nameof(LootTable.GetGuaranteedWorldLoot), typeof(int), typeof(LootRestrictions), typeof(Random), typeof(List<ItemInfo>)),
                transpiler: Hook(own, nameof(FallbackCall))),
            new Entry(Target(typeof(PercentageRoller), nameof(PercentageRoller.GetRollResult), typeof(float), typeof(string)),
                prefix: Hook(loot, nameof(RarityHooks.WorldRoll))),
            new Entry(Target(typeof(PercentageRoller), nameof(PercentageRoller.GetRollResult), typeof(Random), typeof(float), typeof(string)),
                prefix: Hook(loot, nameof(RarityHooks.BeforePersonalRoll)), finalizer: Hook(loot, nameof(RarityHooks.AfterPersonalRoll))),
            new Entry(Target(typeof(ItemLootChance), nameof(ItemLootChance.ChanceAt), typeof(int)), postfix: Hook(loot, nameof(RarityHooks.PersonalChance)))
        };
        foreach (var entry in plan)
        {
            if (entry.Original.GetMethodBody()?.ExceptionHandlingClauses.Count != 0 ||
                entry.Original.GetCustomAttributesData().Any(attr => attr.AttributeType.Name == "NetworkMethodAttribute"))
                throw new NotSupportedException("alvo nativo inseguro: " + entry.Original);
        }
        populatedRewrites = fallbackRewrites = 0;
        foreach (var entry in plan)
        {
            harmony.Patch(entry.Original, Wrap(entry.Prefix), Wrap(entry.Postfix), Wrap(entry.Transpiler), Wrap(entry.Finalizer), ilmanipulator: null);
            var actual = Harmony.GetPatchInfo(entry.Original);
            if (actual == null || !Attached(actual.Prefixes, harmony.Id, entry.Prefix) ||
                !Attached(actual.Postfixes, harmony.Id, entry.Postfix) || !Attached(actual.Transpilers, harmony.Id, entry.Transpiler) ||
                !Attached(actual.Finalizers, harmony.Id, entry.Finalizer))
                throw new InvalidOperationException("gancho ausente: " + entry.Original);
        }
        if (populatedRewrites != 1 || fallbackRewrites != 1) throw new InvalidOperationException("chamadas de recompensa nao confirmadas");
        return plan.Length;
    }

    private static bool Attached(IEnumerable<Patch> patches, string owner, MethodInfo expected) =>
        expected == null || patches.Any(p => p.owner == owner && p.PatchMethod.Equals(expected));

    internal static IEnumerable<CodeInstruction> PopulateCall(IEnumerable<CodeInstruction> instructions) =>
        Replace(instructions, NativeChoices, Hook(typeof(RarityHooks), nameof(RarityHooks.ItemChoices)), out populatedRewrites);

    internal static IEnumerable<CodeInstruction> FallbackCall(IEnumerable<CodeInstruction> instructions) =>
        Replace(instructions, NativeWeighted, Hook(typeof(RarityHooks), nameof(RarityHooks.WeightedChance)), out fallbackRewrites);

    private static List<CodeInstruction> Replace(IEnumerable<CodeInstruction> instructions, MethodInfo from, MethodInfo to, out int count)
    {
        count = 0;
        var source = instructions.ToList();
        var calls = source.Where(i => (i.opcode == OpCodes.Call || i.opcode == OpCodes.Callvirt) && Equals(i.operand, from)).ToArray();
        var inTypes = from.GetParameters().Select(p => p.ParameterType);
        if (!from.IsStatic) inTypes = new[] { from.DeclaringType }.Concat(inTypes);
        if (calls.Length != 1 || calls[0].opcode != OpCodes.Call ||
            !(InstructionLabels?.GetValue(calls[0]) is IList labels) || labels.Count != 0 || calls[0].blocks.Count != 0 ||
            !to.IsStatic || !inTypes.SequenceEqual(to.GetParameters().Select(p => p.ParameterType)) || from.ReturnType != to.ReturnType)
            throw new NotSupportedException("forma da chamada mudou: " + from);
        calls[0].operand = to; // Same evaluation stack, no new branch or exception region.
        count = 1;
        return source;
    }
}
