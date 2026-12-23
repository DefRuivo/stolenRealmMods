using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

internal static class AwakePin
{
    private readonly record struct Instruction(int Offset, OpCode Code, int Operand)
    {
        public bool IsBranch => Code.OperandType is OperandType.ShortInlineBrTarget or OperandType.InlineBrTarget;
        public bool FallsThrough => Code != OpCodes.Jmp &&
            Code.FlowControl is not (FlowControl.Branch or FlowControl.Return or FlowControl.Throw);
    }

    private static readonly Dictionary<short, OpCode> Opcodes = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(f => f.FieldType == typeof(OpCode)).Select(f => (OpCode)f.GetValue(null)!).ToDictionary(op => op.Value);

    public static Guid Read(PEReader pe, MetadataReader metadata)
    {
        bool Is(StringHandle handle, string value) => metadata.StringComparer.Equals(handle, value);
        bool IsType(int token, string assembly, string ns, string name) => IsTypeRef(MetadataTokens.EntityHandle(token), assembly, ns, name);
        bool IsTypeRef(EntityHandle handle, string assembly, string ns, string name)
        {
            if (handle.Kind != HandleKind.TypeReference) return false;
            var type = metadata.GetTypeReference((TypeReferenceHandle)handle);
            return Is(type.Name, name) && Is(type.Namespace, ns) && type.ResolutionScope.Kind == HandleKind.AssemblyReference &&
                Is(metadata.GetAssemblyReference((AssemblyReferenceHandle)type.ResolutionScope).Name, assembly);
        }
        bool IsMember(Instruction inst, OpCode op, string assembly, string ns, string type, string name)
        {
            if (inst.Code != op) return false;
            var handle = MetadataTokens.EntityHandle(inst.Operand);
            if (handle.Kind != HandleKind.MemberReference) return false;
            var member = metadata.GetMemberReference((MemberReferenceHandle)handle);
            if (member.GetKind() != MemberReferenceKind.Method || !Is(member.Name, name) ||
                !IsTypeRef(member.Parent, assembly, ns, type)) return false;
            if (name != ".ctor") return true;
            var sig = metadata.GetBlobReader(member.Signature);
            return sig.ReadSignatureHeader().RawValue == 0x20 && sig.ReadCompressedInteger() == 1 &&
                sig.ReadSignatureTypeCode() == SignatureTypeCode.Void && sig.ReadSignatureTypeCode() == SignatureTypeCode.String &&
                sig.RemainingBytes == 0;
        }
        bool IsAwake(MethodDefinition method)
        {
            if (!Is(method.Name, "Awake") || (method.Attributes & MethodAttributes.Static) != 0 || method.RelativeVirtualAddress == 0)
                return false;
            var sig = metadata.GetBlobReader(method.Signature);
            return sig.ReadSignatureHeader().RawValue == 0x20 && sig.ReadCompressedInteger() == 0 &&
                sig.ReadSignatureTypeCode() == SignatureTypeCode.Void && sig.RemainingBytes == 0;
        }

        var awake = metadata.TypeDefinitions.Select(metadata.GetTypeDefinition)
            .Where(t => Is(t.Namespace, "RoguelikeBetterTreasure") && Is(t.Name, "Plugin") &&
                IsTypeRef(t.BaseType, "BepInEx", "BepInEx", "BaseUnityPlugin"))
            .SelectMany(t => t.GetMethods().Select(metadata.GetMethodDefinition)).Where(IsAwake).ToArray();
        if (awake.Length != 1) throw new InvalidDataException("Plugin.Awake de instancia, void e sem argumentos nao identificado");
        var body = pe.GetMethodBody(awake[0].RelativeVirtualAddress);
        var il = Decode(body.GetILReader());
        var offsets = Enumerable.Range(0, il.Count).ToDictionary(i => il[i].Offset);
        if (il.Any(inst => inst.IsBranch && !offsets.ContainsKey(inst.Operand)))
            throw new InvalidDataException("salto CIL invalido em Plugin.Awake");
        var patches = Enumerable.Range(0, il.Count).Where(i =>
            IsMember(il[i], OpCodes.Callvirt, "0Harmony", "HarmonyLib", "Harmony", "Patch") ||
            IsMember(il[i], OpCodes.Call, "0Harmony", "HarmonyLib", "Harmony", "Patch")).ToArray();
        if (patches.Length != 1) throw new InvalidDataException("Plugin.Awake nao tem uma chamada unica a Harmony.Patch");
        int patch = patches[0];
        if (!ReachesPatch(il, offsets, patch)) throw new InvalidDataException("Harmony.Patch inalcancavel em Plugin.Awake");

        // So reconhece a forma Release desta guarda. Nao procura uma constante solta: segue
        // PartyEvent.Module.ModuleVersionId ate o comparador e seus destinos de recusa/patch.
        var pins = new List<Guid>();
        for (int i = 0; i + 12 < patch; i++)
        {
            var branch = il[i + 7];
            if (il[i].Code != OpCodes.Ldtoken || !IsType(il[i].Operand, "Assembly-CSharp", "", "PartyEvent") ||
                !IsMember(il[i + 1], OpCodes.Call, "netstandard", "System", "Type", "GetTypeFromHandle") ||
                !IsMember(il[i + 2], OpCodes.Callvirt, "netstandard", "System", "Type", "get_Module") ||
                !IsMember(il[i + 3], OpCodes.Callvirt, "netstandard", "System.Reflection", "Module", "get_ModuleVersionId") ||
                il[i + 4].Code != OpCodes.Ldstr || !IsMember(il[i + 5], OpCodes.Newobj, "netstandard", "System", "Guid", ".ctor") ||
                !IsMember(il[i + 6], OpCodes.Call, "netstandard", "System", "Guid", "op_Inequality") ||
                (branch.Code != OpCodes.Brfalse && branch.Code != OpCodes.Brfalse_S) || branch.Operand != il[i + 11].Offset ||
                il[i + 8].Code != OpCodes.Ldstr || !IsMember(il[i + 9], OpCodes.Newobj, "netstandard", "System", "NotSupportedException", ".ctor") ||
                il[i + 10].Code != OpCodes.Throw || il[i + 11].Code != OpCodes.Ldstr ||
                !IsMember(il[i + 12], OpCodes.Newobj, "0Harmony", "HarmonyLib", "Harmony", ".ctor"))
                continue;

            int start = il[i].Offset, reject = il[i + 8].Offset, end = il[patch].Offset;
            // Guardas anteriores podem apontar para a recusa comum, nunca para o meio da
            // comparacao ou para o caminho de aceite. O trecho de aceite ate Patch e linear.
            bool Bypasses(int destination) => destination > start && destination <= end && destination != reject;
            if (il.Any(inst => inst.IsBranch && inst.Offset != branch.Offset && Bypasses(inst.Operand)) ||
                body.ExceptionRegions.Any(r => Bypasses(r.HandlerOffset) || (r.Kind == ExceptionRegionKind.Filter && Bypasses(r.FilterOffset))) ||
                Enumerable.Range(i + 11, patch - (i + 11)).Any(j => il[j].IsBranch || !il[j].FallsThrough))
                continue;
            var literalHandle = MetadataTokens.Handle(il[i + 4].Operand);
            if (literalHandle.Kind != HandleKind.UserString) throw new InvalidDataException("token de string CIL invalido em Plugin.Awake");
            string literal = metadata.GetUserString((UserStringHandle)literalHandle);
            if (!Guid.TryParseExact(literal, "D", out Guid pin) || pin == Guid.Empty)
                throw new InvalidDataException("GUID invalido na guarda de Plugin.Awake");
            pins.Add(pin);
        }
        if (pins.Count != 1) throw new InvalidDataException("guarda CIL ativa de MVID em Plugin.Awake nao identificada");
        return pins[0];
    }

    private static bool ReachesPatch(List<Instruction> il, Dictionary<int, int> offsets, int patch)
    {
        var pending = new Stack<int>();
        var visited = new HashSet<int>();
        pending.Push(0);
        while (pending.TryPop(out int index))
        {
            if (!visited.Add(index)) continue;
            if (index == patch) return true;
            var inst = il[index];
            if (inst.IsBranch) pending.Push(offsets[inst.Operand]);
            if (inst.FallsThrough && index + 1 < il.Count) pending.Push(index + 1);
        }
        return false;
    }

    private static List<Instruction> Decode(BlobReader reader)
    {
        var il = new List<Instruction>();
        while (reader.RemainingBytes > 0)
        {
            int offset = reader.Offset;
            int first = reader.ReadByte();
            short code = unchecked((short)(first == 0xfe ? (first << 8) | reader.ReadByte() : first));
            if (!Opcodes.TryGetValue(code, out var op)) throw new InvalidDataException("opcode CIL desconhecido em Plugin.Awake");
            int operand = op.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineI or OperandType.ShortInlineVar => reader.ReadByte(),
                OperandType.InlineVar => reader.ReadUInt16(),
                OperandType.InlineMethod or OperandType.InlineString or OperandType.InlineTok or OperandType.InlineType or
                    OperandType.InlineSig or OperandType.InlineField or OperandType.InlineI or OperandType.ShortInlineR => reader.ReadInt32(),
                OperandType.InlineI8 or OperandType.InlineR => SkipEight(ref reader),
                OperandType.ShortInlineBrTarget => reader.ReadSByte() + reader.Offset,
                OperandType.InlineBrTarget => checked(reader.ReadInt32() + reader.Offset),
                _ => throw new InvalidDataException($"operando CIL nao suportado em Plugin.Awake: {op.OperandType}"),
            };
            il.Add(new Instruction(offset, op, operand));
        }
        return il;
    }

    private static int SkipEight(ref BlobReader reader)
    {
        reader.ReadInt64();
        return 0;
    }
}
