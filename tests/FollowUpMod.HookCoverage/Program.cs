using System.Reflection;
using System.Runtime.Loader;

Console.OutputEncoding = System.Text.Encoding.UTF8;

if (args.Length < 1) { Console.Error.WriteLine("uso: FollowUpMod.HookCoverage <FollowUpMod.dll> [dir de dependencias...]"); return 2; }

// A DLL do mod referencia BepInEx/Harmony/Assembly-CSharp. Para inspecionar ATRIBUTOS
// (e nao executar o plugin), resolvemos as dependencias a partir de lib/ e da pasta
// Managed do jogo -- sem copiar assembly do jogo para o repositorio.
var searchDirs = args.Skip(1).Where(Directory.Exists).ToArray();
AssemblyLoadContext.Default.Resolving += (context, name) =>
{
    var file = name.Name + ".dll";
    foreach (var dir in searchDirs)
    {
        var candidate = Path.Combine(dir, file);
        if (File.Exists(candidate)) return context.LoadFromAssemblyPath(Path.GetFullPath(candidate));
    }
    return null;
};

var asm = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(args[0]));

const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
var types = asm.GetTypes();

var patchClasses = types
    .Where(t => t.GetCustomAttributes().Any(a => a.GetType().Name == "HarmonyPatch"))
    .Select(t => t.FullName).OrderBy(n => n).ToArray();

var hooks = types
    .SelectMany(t => t.GetMethods(All))
    .Where(m => m.GetCustomAttributes().Any(a => a.GetType().Name is "HarmonyPrefix" or "HarmonyPostfix" or "HarmonyTranspiler" or "HarmonyFinalizer"))
    .Select(m => m.DeclaringType!.Name + "." + m.Name).OrderBy(n => n).ToArray();

var targets = types.SelectMany(t => t.GetMethods(All))
    .Count(m => m.GetCustomAttributes().Any(a => a.GetType().Name == "HarmonyTargetMethods"));

Console.WriteLine("PATCH_CLASSES=" + patchClasses.Length + " HOOK_METHODS=" + hooks.Length + " TARGET_METHODS=" + targets);
foreach (var c in patchClasses) Console.WriteLine("  class " + c);
foreach (var h in hooks) Console.WriteLine("  hook  " + h);

// Contrato do plugin: os alvos e parâmetros são resolvidos na DLL de referência,
// não apenas contados pelos atributos de Harmony. Nenhum código Unity é executado.
var none = Type.EmptyTypes;
var b = new[] { typeof(bool) };
var i = new[] { typeof(int) };
(string Patch, string Declaring, string Method, Type[] Parameters, string[] Hooks)[] targetsExpected =
{
    ("ArrivalRewardsPatch", "RoguelikeManager", "Update", none, new[] { "Postfix" }),
    ("CancelDifficultyPatch", "DifficultySettingManager", "CloseSelectDifficultyWindow", none, new[] { "Prefix" }),
    ("CancelGuestWaitPatch", "CharacterChoiceManager", "CancelOutOfExecuteAcceptCharacterChoicesCoroutine", none, new[] { "Prefix", "Postfix" }),
    ("DiagProbePatch", "Character", "get_Level", none, new[] { "Postfix" }),
    ("HostAnnouncePatch", "Root", "set_PlayingMultiplayer", b, new[] { "Postfix" }),
    ("LevelUpFlowPatch", "RoguelikeManager", "ConfirmLevelUpSelection", none, new[] { "Prefix" }),
    ("LevelUpOrderPatch", "RoguelikeManager", "Start", none, new[] { "Postfix" }),
    ("NativeAcceptancePatch", "GameLogic", "AcceptCharacterChoicesHelper", new[] { typeof(bool), typeof(bool) }, new[] { "Prefix" }),
    ("SaveGuardPatch", "Character", "Save", b, new[] { "Prefix" }),
    ("SelectionGatePatch", "CharacterChoiceManager", "ToggleSelectedCharacter", i, new[] { "Prefix", "Postfix", "Finalizer" }),
    ("SelectionLostPatch", "Character", "SelectedForBattleDidSet", b, new[] { "Postfix" }),
    ("SessionEndPatch", "NetworkingManager", "ExitToMainMenu", new[] { typeof(string), typeof(bool) }, new[] { "Prefix" }),
    ("SessionStartPatch", "NetworkingManager", "NoteSessionStarted", none, new[] { "Prefix" }),
    ("TileClickPatch", "CharacterChoiceItem", "MouseDown", i, new[] { "Postfix" }),
};
var expectedHooks = targetsExpected.SelectMany(t => t.Hooks.Select(h => t.Patch + "." + h)).OrderBy(n => n);
var expectedClasses = targetsExpected.Select(t => "FollowUpMod." + t.Patch).OrderBy(n => n);
if (!hooks.SequenceEqual(expectedHooks) || !patchClasses.SequenceEqual(expectedClasses) || targets != 0)
{
    Console.WriteLine("FAIL cobertura de patches diferente do contrato");
    return 1;
}

int resolved = 0;
foreach (var spec in targetsExpected)
{
    var type = asm.GetType("FollowUpMod." + spec.Patch, throwOnError: true)!;
    var declaration = type.GetCustomAttributesData().SingleOrDefault(a => a.AttributeType.Name == "HarmonyPatch");
    var ctor = declaration?.ConstructorArguments;
    if (ctor == null || ctor.Count != 3 || ctor[0].Value is not Type declaring || declaring.Assembly.GetName().Name != "Assembly-CSharp"
        || declaring.FullName != spec.Declaring || ctor[1].Value as string != spec.Method
        || ctor[2].Value is not IReadOnlyList<CustomAttributeTypedArgument> arguments
        || !arguments.Select(a => a.Value as Type).SequenceEqual(spec.Parameters))
        return Fail(spec.Patch, "atributo HarmonyPatch não fixa o alvo e a assinatura esperados");

    var original = declaring.GetMethod(spec.Method, All | BindingFlags.DeclaredOnly, null, spec.Parameters, null);
    if (original == null) return Fail(spec.Patch, "alvo não resolvido no assembly de referência");
    var prefixState = type.GetMethod("Prefix", All)?.GetParameters().SingleOrDefault(p => p.Name == "__state");
    foreach (var name in spec.Hooks)
    {
        var hook = type.GetMethod(name, All);
        if (hook == null || !hook.IsStatic || !hook.GetCustomAttributesData().Any(a => a.AttributeType.Name == "Harmony" + name))
            return Fail(spec.Patch, "tipo de hook incorreto: " + name);
        foreach (var parameter in hook.GetParameters())
        {
            string p = parameter.Name!;
            Type? expected = p switch
            {
                "__instance" => declaring,
                "__state" => name == "Prefix" ? prefixState?.ParameterType : prefixState?.ParameterType.GetElementType(),
                "__exception" => typeof(Exception),
                _ when p.StartsWith("___", StringComparison.Ordinal) => declaring.GetField(p[3..], All)?.FieldType,
                _ when p.StartsWith("__", StringComparison.Ordinal) => null, // nunca ligar argumentos por índice
                _ => original.GetParameters().SingleOrDefault(a => a.Name == p)?.ParameterType,
            };
            if (expected != parameter.ParameterType || (p == "__state" && name == "Prefix" && !parameter.IsOut))
                return Fail(spec.Patch, $"injeção {name}.{p} não corresponde ao alvo ({expected} vs {parameter.ParameterType})");
        }
    }
    resolved++;
    Console.WriteLine($"  target {spec.Patch} -> {spec.Declaring}.{spec.Method}({string.Join(",", spec.Parameters.Select(t => t.Name))})");
}
Console.WriteLine("RESOLVED_NATIVE_TARGETS=" + resolved);
Console.WriteLine("HOOKS_OK");
return 0;

static int Fail(string patch, string reason)
{
    Console.WriteLine("FAIL " + patch + ": " + reason);
    return 1;
}
