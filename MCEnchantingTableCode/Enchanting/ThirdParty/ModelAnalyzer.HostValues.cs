using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using MegaCrit.Sts2.Core.Models;

namespace MCEnchantingTable.MCEnchantingTableCode.Enchanting.ThirdParty;

internal sealed partial class ModelAnalyzer
{
    // Resolve against the actual game assembly. Reading IL does not run a constructor.
    private static bool IsHostValueConstructor(MetadataReader md, EntityHandle target, EntityHandle owner)
    {
        string name = TypeName(md, owner);
        if (target.Kind != HandleKind.MemberReference || !IsHostType(md, owner, name))
            return false;
        var reference = md.GetMemberReference((MemberReferenceHandle)target);
        if (md.GetString(reference.Name) != ".ctor") return false;
        var host = typeof(EnchantmentModel).Assembly;
        var scope = md.GetTypeReference((TypeReferenceHandle)owner).ResolutionScope;
        var assembly = md.GetAssemblyReference((AssemblyReferenceHandle)scope);
        var hostIdentity = host.GetName();
        // Game distributions and reference builds can use different assembly versions.
        // The signature and IL below must match the host that actually supplies the type.
        if (!assembly.Culture.IsNil ||
            !md.GetBlobBytes(assembly.PublicKeyOrToken).SequenceEqual(hostIdentity.GetPublicKeyToken() ?? []))
            return false;
        var type = host.GetType(name, throwOnError: false);
        if (type is not { IsValueType: true, IsEnum: false, ContainsGenericParameters: false } ||
            type.TypeInitializer is not null)
            return false;

        return type.GetConstructors().Any(ctor => MatchesConstructor(md, reference, ctor) &&
            CopiesArgumentsToOwnFields(ctor, type));
    }

    private static bool MatchesConstructor(MetadataReader md, MemberReference reference, ConstructorInfo ctor)
    {
        var parameters = ctor.GetParameters();
        var signature = md.GetBlobReader(reference.Signature);
        var header = signature.ReadSignatureHeader();
        if (!header.IsInstance || header.IsGeneric || header.CallingConvention != SignatureCallingConvention.Default ||
            signature.ReadCompressedInteger() != parameters.Length ||
            signature.ReadSignatureTypeCode() != SignatureTypeCode.Void)
            return false;
        foreach (var parameter in parameters)
        {
            if (parameter.ParameterType.FullName is not string name ||
                !MatchesBattleType(md, ref signature, name == "System.Boolean" ? "bool" : name))
                return false;
        }
        return signature.RemainingBytes == 0;
    }

    private static bool CopiesArgumentsToOwnFields(ConstructorInfo ctor, Type owner)
    {
        var body = ctor.GetMethodBody();
        if (body is null || body.ExceptionHandlingClauses.Count != 0 || body.GetILAsByteArray() is not { Length: <= 96 } bytes)
            return false;
        var il = InstructionReader.Read(bytes).Where(i => i.Op != OpCodes.Nop).ToArray();
        var parameters = ctor.GetParameters();
        if (il.Length != 3 * parameters.Length + 1 || il[^1].Op != OpCodes.Ret)
            return false;
        var fields = new HashSet<int>();
        var arguments = new HashSet<int>();
        for (int i = 0; i < il.Length - 1; i += 3)
        {
            var store = il[i + 2];
            int arg = ArgumentIndex(il[i + 1]);
            if (ArgumentIndex(il[i]) != 0 || arg < 1 || arg > parameters.Length ||
                store.Op != OpCodes.Stfld || !fields.Add(store.Operand) || !arguments.Add(arg) ||
                ctor.Module.ResolveField(store.Operand) is not { IsStatic: false } field ||
                field.DeclaringType != owner || field.FieldType != parameters[arg - 1].ParameterType)
                return false;
        }
        return true;
    }

    private static int ArgumentIndex(Instruction instruction) => instruction.Op.Value switch
    {
        >= 0x02 and <= 0x05 => instruction.Op.Value - 0x02,
        0x0e or unchecked((short)0xfe09) => instruction.Operand,
        _ => -1
    };
}
