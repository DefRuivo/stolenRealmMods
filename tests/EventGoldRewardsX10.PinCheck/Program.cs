using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Offline guard/binding check for EventGoldRewardsX10.
// Usage: PinCheck <EventGoldRewardsX10.dll> <Assembly-CSharp.dll>
// Exit 0 only when every check passes.
internal static class Program
{
    private static int failures;

    private static void Check(string name, Func<string?> body)
    {
        try
        {
            string? error = body();
            if (error == null) Console.WriteLine("PASS " + name);
            else { failures++; Console.WriteLine("FAIL " + name + ": " + error); }
        }
        catch (Exception ex) { failures++; Console.WriteLine("FAIL " + name + ": " + ex.GetType().Name + ": " + ex.Message); }
    }

    private static TypeDefinition Type(AssemblyDefinition asm, string name) =>
        asm.MainModule.Types.FirstOrDefault(t => t.Name == name)
        ?? throw new InvalidOperationException("type not found: " + name);

    private static MethodDefinition Method(TypeDefinition type, string name, params string[] parameters)
    {
        var found = type.Methods.Where(m => m.Name == name && m.Parameters.Count == parameters.Length &&
            m.Parameters.Select(p => Describe(p.ParameterType)).SequenceEqual(parameters)).ToList();
        if (found.Count == 1) return found[0];
        throw new InvalidOperationException($"method {type.Name}.{name}({string.Join(", ", parameters)}) matched {found.Count}");
    }

    private static string Describe(TypeReference type) => type switch
    {
        GenericInstanceType generic => Strip(generic.ElementType.Name) + "<" + string.Join(",", generic.GenericArguments.Select(Describe)) + ">",
        ArrayType array => Describe(array.ElementType) + "[]",
        _ => type.Name,
    };

    private static string Strip(string name)
    {
        int tick = name.IndexOf('`');
        return tick < 0 ? name : name.Substring(0, tick);
    }

    private static string? Expect(string actual, string expected, string what) =>
        actual == expected ? null : $"{what}: expected {expected}, got {actual}";

    private static string? NoHandler(MethodDefinition method) =>
        method.HasBody && method.Body.ExceptionHandlers.Count == 0 ? null
            : method.HasBody ? "exception handlers present: " + method.Body.ExceptionHandlers.Count : "no body";

    private static int Main(string[] args)
    {
        if (args.Length != 2) { Console.WriteLine("usage: PinCheck <mod.dll> <Assembly-CSharp.dll>"); return 2; }
        try { return Run(args); }
        catch (Exception ex) { Console.WriteLine("ERROR " + ex.GetType().Name + ": " + ex.Message); return 2; }
    }

    private static int Run(string[] args)
    {
        var mod = AssemblyDefinition.ReadAssembly(args[0]);
        var target = AssemblyDefinition.ReadAssembly(args[1], new ReaderParameters { InMemory = true });
        Guid mvid = target.MainModule.Mvid;
        Console.WriteLine("target assembly: " + args[1]);
        Console.WriteLine("target MVID: " + mvid);

        var plugin = mod.MainModule.Types.FirstOrDefault(t => t.FullName == "EventGoldRewardsX10.Plugin")
            ?? throw new InvalidOperationException("Plugin type missing from mod assembly");
        var awake = Method(plugin, "Awake");

        var pins = awake.Body.Instructions
            .Where(i => i.OpCode == OpCodes.Ldstr)
            .Select(i => (string)i.Operand)
            .Where(s => Guid.TryParse(s, out _))
            .ToList();
        var pinned = pins.Select(Guid.Parse).ToList();
        Console.WriteLine("mod pin(s): " + string.Join(", ", pins));

        Check("pin-count", () => pins.Count == 1 ? null : "expected exactly one Guid literal in Awake, got " + pins.Count);
        Check("pin-matches-target", () => pinned.Count == 1 && pinned[0] == mvid ? null
            : $"mod pins {string.Join(",", pinned)} but target is {mvid}");

        var eventWindow = Type(target, "EventWindow");
        var character = Type(target, "Character");
        var eventAction = Type(target, "EventAction");
        var eventActionEffects = Type(target, "EventActionEffects");
        var eventOption = Type(target, "EventOption");
        var partyEvent = Type(target, "PartyEvent");
        var gameLogic = Type(target, "GameLogic");

        var execute = Method(eventWindow, "ExecuteActivateEvent", "ObservableRoomData", "PartyEvent", "EventOption", "EventAction", "List<Character>", "Single");
        Check("target-ExecuteActivateEvent", () =>
            Expect(Describe(execute.ReturnType), "IEnumerator", "return") ?? NoHandler(execute));

        var giveGold = Method(character, "GiveGold", "Single", "Boolean", "Boolean");
        Check("target-GiveGold", () =>
            Expect(Describe(giveGold.ReturnType), "Void", "return") ?? NoHandler(giveGold));

        var tailor = Method(eventWindow, "TailorEventText", "TextMeshProUGUI", "String", "PartyEvent", "Character");
        Check("target-TailorEventText", () =>
            Expect(Describe(tailor.ReturnType), "String", "return") ?? Expect(tailor.Parameters[1].Name, "original", "parameter 1 name") ?? NoHandler(tailor));

        Check("target-MatchesEventActionTargetType", () =>
            Expect(Describe(Method(eventWindow, "MatchesEventActionTargetType", "Character", "List<Character>", "EventActionEffectTargetType").ReturnType), "Boolean", "return"));

        Check("target-ApplyGoldModifiers", () =>
            Expect(Describe(Method(gameLogic, "ApplyGoldModifiers", "Single").ReturnType), "Single", "return"));

        Check("target-GetEventActionEffects", () =>
            Expect(Describe(Method(eventAction, "GetEventActionEffects").ReturnType), "List<EventActionEffects>", "return"));

        Check("target-effect-fields", () =>
        {
            string[] expected = { "giveGold", "takeGold", "overrideGiveGold", "modifyGoldAmount" };
            var fields = eventActionEffects.Fields.Where(f => expected.Contains(f.Name)).ToList();
            if (fields.Count != 4) return "missing fields: " + string.Join(",", expected.Except(fields.Select(f => f.Name)));
            string? error = Expect(Describe(eventActionEffects.Fields.First(f => f.Name == "modifyGoldAmount").FieldType), "Single", "modifyGoldAmount");
            return error ?? (fields.Where(f => f.FieldType.Name != "Boolean" && f.Name != "modifyGoldAmount").Any()
                ? "unexpected flag types" : null);
        });

        Check("target-event-shape", () =>
            Expect(Describe(partyEvent.Fields.First(f => f.Name == "eventOptions").FieldType), "EventOption[]", "PartyEvent.eventOptions") ??
            Expect(Describe(eventOption.Fields.First(f => f.Name == "eventActions").FieldType), "EventAction[]", "EventOption.eventActions") ??
            Expect(Describe(eventAction.Fields.First(f => f.Name == "EventActionEffects").FieldType), "List<EventActionEffects>", "EventAction.EventActionEffects"));

        // The native funnel the mod depends on: ApplyGoldModifiers -> GiveGold(showMessage: true)
        // inside the event coroutine, in the give branch only, with takeGold kept on SpendGoldAsParty.
        // ExecuteActivateEvent is a C# iterator, so the payouts live in the generated MoveNext.
        Check("funnel-give-branch", () =>
        {
            var stateMachine = execute.DeclaringType.NestedTypes
                .FirstOrDefault(n => n.Name.StartsWith("<" + execute.Name + ">d__"));
            if (stateMachine == null) return "iterator state machine not found";
            var moveNext = stateMachine.Methods.FirstOrDefault(m => m.Name == "MoveNext");
            if (moveNext?.Body == null) return "MoveNext body not found";
            var calls = moveNext.Body.Instructions.Where(i => i.OpCode == OpCodes.Call || i.OpCode == OpCodes.Callvirt).ToList();
            bool applies = calls.Any(i => i.Operand is MethodReference m && m.DeclaringType.Name == "GameLogic" && m.Name == "ApplyGoldModifiers");
            var give = calls.Where(i => i.Operand is MethodReference m && m.DeclaringType.Name == "Character" && m.Name == "GiveGold").ToList();
            bool spends = calls.Any(i => i.Operand is MethodReference m && m.DeclaringType.Name == "ShopMenusManager" && m.Name == "SpendGoldAsParty");
            if (!applies) return "no ApplyGoldModifiers call";
            if (give.Count != 1) return "expected 1 GiveGold call, got " + give.Count;
            if (!spends) return "no SpendGoldAsParty call (takeGold branch changed)";
            var instructions = moveNext.Body.Instructions;
            int index = instructions.IndexOf(give[0]);
            var pushes = instructions.Skip(Math.Max(0, index - 4)).Take(4).Select(i => i.OpCode.Name).ToList();
            return pushes.Contains("ldc.i4.0") ? "GiveGold is called with a false push in range" : null;
        });

        Check("givegold-ceil", () =>
            giveGold.Body.Instructions.Any(i => i.Operand is MethodReference m && m.DeclaringType.Name == "Mathf" && m.Name == "Ceil")
                ? null : "GiveGold no longer rounds upward with Mathf.Ceil");

        Console.WriteLine(failures == 0 ? "RESULT PASS" : "RESULT FAIL " + failures);
        return failures == 0 ? 0 : 1;
    }
}
