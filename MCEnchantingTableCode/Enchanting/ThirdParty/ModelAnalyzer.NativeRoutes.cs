using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

namespace MCEnchantingTable.MCEnchantingTableCode.Enchanting.ThirdParty;

internal sealed partial class ModelAnalyzer
{
    // A complete, pure amount producer plus a native call forwarding the *same*
    // selected model. No acquisition method, RNG or third-party getter is executed.
    private static Dictionary<string, ParameterRule> CollectModelPoolParameters(MetadataReader md,
        Dictionary<MethodDefinitionHandle, MethodFacts> facts, Dictionary<string, TypeDefinitionHandle> definitions,
        HashSet<string> models)
    {
        var result = new Dictionary<string, ParameterRule>(StringComparer.Ordinal);
        var conflicting = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (sampler, body) in facts)
        {
            var signature=md.GetBlobReader(md.GetMethodDefinition(sampler).Signature);
            var header=signature.ReadSignatureHeader();
            if(header.IsInstance || header.IsGeneric || signature.ReadCompressedInteger()!=2 ||
                signature.ReadSignatureTypeCode()!=SignatureTypeCode.TypeHandle ||
                !IsBattleFrameworkType(md,signature.ReadTypeHandle(),"System.Decimal") ||
                signature.ReadSignatureTypeCode()!=SignatureTypeCode.TypeHandle ||
                !IsHostType(md,signature.ReadTypeHandle(),"MegaCrit.Sts2.Core.Random.Rng") ||
                signature.ReadSignatureTypeCode()!=SignatureTypeCode.TypeHandle ||
                !IsHostType(md,signature.ReadTypeHandle(),Enchantment) || signature.RemainingBytes!=0)continue;
            var x = body.Il;
            if (body.HasHandlers || x.Length != 11 || x[0].Op != OpCodes.Ldarg_1 ||
                !CallsHost(md, x[1], Enchantment, "get_ShowAmount") || x[2].Op != OpCodes.Brfalse_S ||
                x[2].End + x[2].Operand != x[9].Offset || x[3].Op != OpCodes.Ldarg_0 ||
                x[4].Constant is not int min || min < 0 || x[5].Constant is not int end || end <= min ||
                !CallsHost(md, x[6], "MegaCrit.Sts2.Core.Random.Rng", "NextInt") || !IsIntToDecimal(md, x[7]) ||
                x[8].Op != OpCodes.Ret || x[9].Op != OpCodes.Ldsfld || x[10].Op != OpCodes.Ret) continue;
            var fallback=Member(md, MetadataTokens.EntityHandle(x[9].Operand));
            if(!IsBattleFrameworkType(md, fallback.Item1, "System.Decimal") || fallback.Item2 is not ("One" or "Zero"))continue;
            int fixedInput = fallback.Item2 == "One" ? 1 : 0;
            // Require the standard call to forward the clone and this producer's
            // amount, rather than merely coexisting somewhere in the assembly.
            bool forwarded = facts.Values.Where(f => f.Owner == body.Owner).Any(f =>
            {
                var il = f.Il;
                for (int i = 9; i < il.Length; i++)
                    if (CallsHost(md, il[i], CardCmd, "Enchant") &&
                        LocalIndex(il[i-1], true) is int amountLocal && amountLocal >= 0 &&
                        LocalIndex(il[i-3], false) == amountLocal && il[i-4].Op == OpCodes.Call &&
                        il[i-4].Operand == MetadataTokens.GetToken(sampler) &&
                        LocalIndex(il[i-5], true) is int selected && selected >= 0 &&
                        LocalIndex(il[i-9], true) == selected &&
                        CallsHost(md, il[i-8], "MegaCrit.Sts2.Core.Models.AbstractModel", "MutableClone") &&
                        il[i-7].Op == OpCodes.Castclass && IsHostType(md, MetadataTokens.EntityHandle(il[i-7].Operand), Enchantment) &&
                        HasUnambiguousSlice(f, i-9, i)) return true;
                return false;
            });
            if (!forwarded) continue;
            // The source explicitly enumerates the host model pool. Record the
            // model types its first predicate excludes, including event-only types.
            var providers = facts.Values.Where(f => f.Owner == body.Owner &&
                f.Il.Any(i => CallsHost(md, i, "MegaCrit.Sts2.Core.Models.ModelDb", "get_DebugEnchantments"))).ToArray();
            if (providers.Length == 0) continue;
            var excluded = new HashSet<string>(StringComparer.Ordinal);
            bool predicateSeen = false;
            foreach (var provider in providers)
                foreach (var pointer in provider.Il.Where(i => i.Op == OpCodes.Ldftn))
                {
                    var h = MetadataTokens.EntityHandle(pointer.Operand);
                    if (h.Kind != HandleKind.MethodDefinition || !facts.TryGetValue((MethodDefinitionHandle)h, out var predicate) ||
                        predicate.Owner != body.Owner || predicate.Il.Length < 5) continue;
                    var p = predicate.Il;
                    int n = 0;
                    while (n+2 < p.Length && p[n].Op == OpCodes.Ldarg_0 && p[n+1].Op == OpCodes.Isinst &&
                        p[n+2].Op == OpCodes.Brtrue_S && p[n+2].End+p[n+2].Operand == p[^2].Offset &&
                        p[^2].Constant == 0 && p[^1].Op == OpCodes.Ret)
                    { excluded.Add(TypeName(md, MetadataTokens.EntityHandle(p[n+1].Operand))); n+=3; }
                    predicateSeen |= n > 0;
                }
            if (!predicateSeen) continue;
            foreach (string model in models)
            {
                if(conflicting.Contains(model))continue;
                if (!definitions.TryGetValue(model, out var type)) continue;
                bool omit = false, reachesHost = false; bool? show = null;
                for (var current=type; !current.IsNil;)
                {
                    var t=md.GetTypeDefinition(current);
                    omit |= excluded.Contains(TypeName(md,current)) || t.GetInterfaceImplementations().Any(h =>
                        excluded.Contains(TypeName(md,md.GetInterfaceImplementation(h).Interface)));
                    foreach(var m in t.GetMethods())
                        if(show is null && md.GetString(md.GetMethodDefinition(m).Name)=="get_ShowAmount" &&
                            (md.GetMethodDefinition(m).Attributes & (MethodAttributes.Virtual|MethodAttributes.NewSlot))==MethodAttributes.Virtual && facts.TryGetValue(m,out var getter))
                        {
                            if(getter.HasHandlers || getter.Il is not [var value,var ret] || value.Constant is not (0 or 1) || ret.Op!=OpCodes.Ret){omit=true;break;}
                            show=value.Constant==1;
                        }
                    if(t.BaseType.Kind!=HandleKind.TypeDefinition){reachesHost=IsHostType(md,t.BaseType,Enchantment);break;}
                    current=(TypeDefinitionHandle)t.BaseType;
                }
                if(omit)continue;
                if(show is null)
                {
                    if(!reachesHost)continue; // An unresolved external base may override the host default.
                    var hostGetter=typeof(MegaCrit.Sts2.Core.Models.EnchantmentModel).GetProperty("ShowAmount")!.GetMethod!;
                    var hostIl=InstructionReader.Read(hostGetter.GetMethodBody()!.GetILAsByteArray()!);
                    if(hostIl is not [var value,var ret] || value.Constant is not (0 or 1) || ret.Op!=OpCodes.Ret)continue;
                    show=value.Constant==1;
                }
                var rule=show.Value ? new ParameterRule(ParameterKind.NativeRange,ParameterConfidence.Observed,[],min,end-1,Uniform:true)
                    : new ParameterRule(ParameterKind.NativeFixed,ParameterConfidence.Observed,[new(fixedInput,fixedInput)]);
                if(result.TryGetValue(model,out var prior) &&
                    (prior.Kind!=rule.Kind || prior.Minimum!=rule.Minimum || prior.Maximum!=rule.Maximum ||
                     !prior.Choices.SequenceEqual(rule.Choices))){result.Remove(model);conflicting.Add(model);continue;}
                result[model]=rule;
            }
        }
        return result;
    }

    private static Dictionary<string, HashSet<int>> CollectClosedGenericNative(MetadataReader md,
        Dictionary<MethodDefinitionHandle, MethodFacts> facts, Dictionary<string, TypeDefinitionHandle> definitions,
        HashSet<string> models)
    {
        var result = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);
        foreach (var body in facts.Values)
        {
            var il = body.Il;
            for (int i = 7; i < il.Length; i++)
            {
                if (!CallsHost(md, il[i], CardCmd, "Enchant") ||
                    !CallsHost(md, il[i - 5], Enchantment, "ToMutable") ||
                    il[i - 6].Op != OpCodes.Ldfld || il[i - 7].Op != OpCodes.Ldarg_0 ||
                    il[i - 2].Op != OpCodes.Callvirt || il[i - 1].Op != OpCodes.Call ||
                    !HasUnambiguousSlice(body, i - 7, i))
                    continue;
                var (decimalType, conversion) = Member(md, MetadataTokens.EntityHandle(il[i - 1].Operand));
                if (conversion != "op_Implicit" || !IsFrameworkNumericCall(md, decimalType, conversion) ||
                    !IsSingleInt32Parameter(md, MetadataTokens.EntityHandle(il[i - 1].Operand))) continue;
                var (getterType, getter) = Member(md, MetadataTokens.EntityHandle(il[i - 2].Operand));
                if (!TryGenericType(md, getterType, out var genericBase, out var baseArgs) ||
                    genericBase.Kind != HandleKind.TypeDefinition ||
                    baseArgs.ReadSignatureTypeCode() != SignatureTypeCode.GenericTypeParameter ||
                    baseArgs.ReadCompressedInteger() != 0 || md.GetTypeDefinition(body.Owner).GetDeclaringType() != genericBase)
                    continue;

                int field = il[i - 6].Operand;
                int[] writes = Enumerable.Range(0, il.Length).Where(j => il[j].Op == OpCodes.Stfld && il[j].Operand == field &&
                    (j == 0 || il[j - 1].Op != OpCodes.Ldnull)).ToArray();
                if (writes is not [var write] || write < 3 || il[write - 1].Op != OpCodes.Box ||
                    il[write - 3].Op != OpCodes.Ldarg_0 ||
                    !CallsHost(md, il[write - 2], "MegaCrit.Sts2.Core.Models.ModelDb", "Enchantment") ||
                    !HasUnambiguousSlice(body, write - 3, write)) continue;
                var factoryToken = MetadataTokens.EntityHandle(il[write - 2].Operand);
                if (factoryToken.Kind != HandleKind.MethodSpecification) continue;
                var factory = md.GetBlobReader(md.GetMethodSpecification((MethodSpecificationHandle)factoryToken).Signature);
                if (factory.ReadByte() != 0x0a || factory.ReadCompressedInteger() != 1 ||
                    factory.ReadSignatureTypeCode() != SignatureTypeCode.GenericTypeParameter || factory.ReadCompressedInteger() != 0)
                    continue;
                int receiver = LocalIndex(il[i - 3], load: true);
                int[] stores = Enumerable.Range(0, il.Length).Where(j => LocalIndex(il[j], load: false) == receiver).ToArray();
                if (receiver < 0 || stores is not [var store] || store < 2 ||
                    il[store - 2].Op != OpCodes.Ldarg_0 || il[store - 1].Op != OpCodes.Ldfld) continue;
                var receiverField = MetadataTokens.EntityHandle(il[store - 1].Operand);
                if (receiverField.Kind != HandleKind.MemberReference) continue;
                var receiverSignature = md.GetBlobReader(md.GetMemberReference((MemberReferenceHandle)receiverField).Signature);
                if (receiverSignature.ReadSignatureHeader().Kind != SignatureKind.Field ||
                    receiverSignature.ReadSignatureTypeCode() != SignatureTypeCode.GenericTypeInstance ||
                    receiverSignature.ReadSignatureTypeCode() != SignatureTypeCode.TypeHandle ||
                    receiverSignature.ReadTypeHandle() != genericBase ||
                    receiverSignature.ReadCompressedInteger() != 1 ||
                    receiverSignature.ReadSignatureTypeCode() != SignatureTypeCode.GenericTypeParameter ||
                    receiverSignature.ReadCompressedInteger() != 0) continue;

                foreach (var child in definitions.Values)
                {
                    var type = md.GetTypeDefinition(child);
                    if ((type.Attributes & TypeAttributes.Sealed) == 0 ||
                        !TryGenericType(md, type.BaseType, out var childBase, out var childArgs) || childBase != genericBase ||
                        childArgs.ReadSignatureTypeCode() != SignatureTypeCode.TypeHandle) continue;
                    string model = TypeName(md, childArgs.ReadTypeHandle());
                    if (!models.Contains(model)) continue;
                    var methods = type.GetMethods().Where(m => md.GetString(md.GetMethodDefinition(m).Name) == getter).ToArray();
                    if (methods.Length == 0)
                        methods = md.GetTypeDefinition((TypeDefinitionHandle)genericBase).GetMethods()
                            .Where(m => md.GetString(md.GetMethodDefinition(m).Name) == getter).ToArray();
                    if (methods is not [var method] || !facts.TryGetValue(method, out var bodyForGetter) ||
                        bodyForGetter.HasHandlers || bodyForGetter.Il is not [var constant, var ret] ||
                        constant.Constant is not int value || value < 0 || ret.Op != OpCodes.Ret) continue;
                    var attributes = md.GetMethodDefinition(method).Attributes;
                    if ((attributes & MethodAttributes.Virtual) == 0 ||
                        bodyForGetter.Owner == child && (attributes & MethodAttributes.NewSlot) != 0) continue;
                    if (!result.TryGetValue(model, out var amounts)) result.Add(model, amounts = []);
                    amounts.Add(value);
                }
            }
        }
        return result;
    }

    // A source-local acquisition API can define one shared input contract for its
    // registered models. Require the exact standard parameter types, unchanged
    // forwarding into both native attachment paths, and actual constant call sites.
    // This is not a fallback value for assemblies without that contract.
    private static HashSet<string> NativeZeroModels(MetadataReader md,
        Dictionary<MethodDefinitionHandle, MethodFacts> facts)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (handle, body) in facts)
        {
            var method = md.GetMethodDefinition(handle);
            var sig = md.GetBlobReader(method.Signature);
            var header = sig.ReadSignatureHeader();
            if (header.IsInstance || header.IsGeneric || sig.ReadCompressedInteger() != 3 ||
                sig.ReadSignatureTypeCode() != SignatureTypeCode.TypeHandle ||
                !IsHostType(md, sig.ReadTypeHandle(), Enchantment) ||
                sig.ReadSignatureTypeCode() != SignatureTypeCode.TypeHandle ||
                !IsHostType(md, sig.ReadTypeHandle(), Card) ||
                sig.ReadSignatureTypeCode() != SignatureTypeCode.TypeHandle ||
                !IsHostType(md, sig.ReadTypeHandle(), Enchantment) ||
                sig.ReadSignatureTypeCode() != SignatureTypeCode.TypeHandle ||
                !IsBattleFrameworkType(md, sig.ReadTypeHandle(), "System.Decimal")) continue;
            var il = body.Il;
            if (il.Count(i => i.Op == OpCodes.Ldarg_2) != 2 ||
                il.Any(i => (i.Op == OpCodes.Starg || i.Op == OpCodes.Starg_S ||
                    i.Op == OpCodes.Ldarga || i.Op == OpCodes.Ldarga_S) && i.Operand == 2)) continue;
            bool attach = false, apply = false;
            for (int i = 1; i < il.Length; i++)
            {
                if (il[i - 1].Op != OpCodes.Ldarg_2) continue;
                attach |= CallsHost(md, il[i], Card, "EnchantInternal");
                apply |= CallsHost(md, il[i], Enchantment, "ApplyInternal");
            }
            if (!attach || !apply) continue;
            var calls = facts.Values.SelectMany(f => f.Il.Select((instruction, index) => (f, instruction, index)))
                .Where(x => x.instruction.Op == OpCodes.Call && x.instruction.Operand == MetadataTokens.GetToken(handle)).ToArray();
            if (calls.Length == 0) continue;
            if (calls.All(x => x.index > 0 && x.f.Il[x.index - 1].Op == OpCodes.Ldsfld &&
                Member(md, MetadataTokens.EntityHandle(x.f.Il[x.index - 1].Operand)) is var member &&
                member.Item2 == "Zero" && IsBattleFrameworkType(md, member.Item1, "System.Decimal") &&
                HasUnambiguousSlice(x.f, x.index - 1, x.index)) &&
                il.Length >= 4 && il[2].Op == OpCodes.Call && il[3].Op.FlowControl == FlowControl.Cond_Branch)
            {
                // The zero wrapper and the registry selector must share the same card/model predicate.
                // Bind only literals in the actual selected Type[] field, never all types in this module.
                var gates = facts.Where(pair => pair.Value.Il.Any(i => i.Op == OpCodes.Call &&
                    i.Operand == il[2].Operand)).Select(pair => MetadataTokens.GetToken(pair.Key)).ToHashSet();
                foreach (var picker in facts.Values.Where(f => f.Il.Any(i => i.Op == OpCodes.Ldftn && gates.Contains(i.Operand)) &&
                    f.Il.Any(i => CallsHost(md, i, "MegaCrit.Sts2.Core.Random.Rng", "NextInt"))))
                {
                    var fields = picker.Il.Where(i => i.Op == OpCodes.Ldsfld &&
                        MetadataTokens.EntityHandle(i.Operand) is { Kind: HandleKind.FieldDefinition } field &&
                        md.GetFieldDefinition((FieldDefinitionHandle)field).GetDeclaringType() == picker.Owner)
                        .Select(i => i.Operand).Distinct().ToArray();
                    if (fields is not [var selected]) continue;
                    foreach (var init in facts.Values.Where(f => f.Owner == picker.Owner && f.Name == ".cctor"))
                    {
                        var x = init.Il;
                        for (int j = 1; j < x.Length; j++)
                        {
                            if (x[j].Op != OpCodes.Newarr || x[j-1].Constant is not int n || n <= 0 ||
                                n > (x.Length-j-2)/5 || x[j+1+n*5].Op != OpCodes.Stsfld || x[j+1+n*5].Operand != selected) continue;
                            var names = new List<string>();
                            for (int k=0; k<n; k++)
                            {
                                int t=j+1+k*5;
                                if (x[t].Op != OpCodes.Dup || x[t+1].Constant != k || x[t+2].Op != OpCodes.Ldtoken ||
                                    !IsFrameworkCall(md,x[t+3],"System.Type","GetTypeFromHandle") || x[t+4].Op != OpCodes.Stelem_Ref) break;
                                names.Add(TypeName(md, MetadataTokens.EntityHandle(x[t+2].Operand)));
                            }
                            if (names.Count == n) result.UnionWith(names);
                        }
                    }
                }
            }
        }
        return result;
    }

    private static int LocalIndex(Instruction instruction, bool load)
    {
        if (instruction.Op == (load ? OpCodes.Ldloc : OpCodes.Stloc) ||
            instruction.Op == (load ? OpCodes.Ldloc_S : OpCodes.Stloc_S)) return instruction.Operand;
        int index = instruction.Op.Value - (load ? OpCodes.Ldloc_0.Value : OpCodes.Stloc_0.Value);
        return index is >= 0 and <= 3 ? index : -1;
    }

    // Recognize a typed, immutable option whose type, amount and card predicate can all
    // be traced to the standard application route. Unknown option shapes remain evidence gaps.
    private static void CollectTypedOptionNative(MetadataReader md, Dictionary<MethodDefinitionHandle, MethodFacts> facts,
        Dictionary<string, TypeDefinitionHandle> definitions, HashSet<string> models, Dictionary<string, HashSet<int>> result)
    {
        foreach (var (wrapperHandle, wrapper) in facts)
        {
            var w = wrapper.Il;
            if (w.Length < 7 || w[0].Op != OpCodes.Ldarg_1 || w[1].Op != OpCodes.Call ||
                !CallsHost(md, w[2], Enchantment, "ToMutable") || w[3].Op != OpCodes.Ldarg_0 ||
                w[4].Op != OpCodes.Ldarg_2 || !IsIntToDecimal(md, w[5]) || !CallsHost(md, w[6], CardCmd, "Enchant") ||
                !HasUnambiguousSlice(wrapper, 0, 6)) continue;
            var lookup = MetadataTokens.EntityHandle(w[1].Operand);
            if (lookup.Kind != HandleKind.MethodDefinition || !facts.TryGetValue((MethodDefinitionHandle)lookup, out var lookupBody) ||
                !IsModelLookup(md, lookupBody)) continue;

            foreach (var reader in facts.Values.Where(f => IsWithin(md, f.Owner, wrapper.Owner)))
            {
                var r = reader.Il;
                for (int i = 8; i < r.Length; i++)
                {
                    if (r[i].Op != OpCodes.Call || r[i].Operand != MetadataTokens.GetToken(wrapperHandle) ||
                        !HasUnambiguousSlice(reader, i - 8, i) ||
                        r[i - 8].Op != OpCodes.Ldarg_0 || r[i - 4].Op != OpCodes.Ldarg_0 ||
                        r[i - 7].Op != OpCodes.Ldfld || r[i - 3].Op != OpCodes.Ldfld || r[i - 7].Operand != r[i - 3].Operand ||
                        r[i - 6].Op != OpCodes.Ldfld || r[i - 2].Op != OpCodes.Ldfld || r[i - 6].Operand != r[i - 2].Operand ||
                        !TryReadOptionGetter(r[i - 5], out var typeGetter, out int typeField) ||
                        !TryReadOptionGetter(r[i - 1], out var amountGetter, out int amountField) ||
                        typeGetter.Owner != amountGetter.Owner) continue;

                    foreach (var initializer in facts.Values.Where(f => f.Owner == wrapper.Owner && f.Name == ".cctor"))
                    {
                        var x = initializer.Il;
                        for (int j = 2; j + 14 < x.Length; j++)
                        {
                            if (x[j].Op != OpCodes.Ldtoken || x[j - 2].Op != OpCodes.Dup ||
                                x[j - 1].Constant is null || !IsFrameworkCall(md, x[j + 1], "System.Type", "GetTypeFromHandle") ||
                                x[j + 2].Constant is null ||
                                x[j + 3].Op != OpCodes.Ldstr || x[j + 4].Op != OpCodes.Ldstr || x[j + 5].Op != OpCodes.Ldstr ||
                                x[j + 6].Op != OpCodes.Ldsfld || x[j + 7].Op != OpCodes.Ldftn || x[j + 8].Op != OpCodes.Newobj ||
                                x[j + 9].Op != OpCodes.Ldsfld || x[j + 10].Op != OpCodes.Ldftn || x[j + 11].Op != OpCodes.Newobj ||
                                x[j + 12].Constant is not int value || value < 0 ||
                                x[j + 13].Op != OpCodes.Newobj || x[j + 14].Op != OpCodes.Stelem_Ref ||
                                !HasUnambiguousSlice(initializer, j - 2, j + 14)) continue;
                            var constructor = MetadataTokens.EntityHandle(x[j + 13].Operand);
                            if (constructor.Kind != HandleKind.MethodDefinition ||
                                !facts.TryGetValue((MethodDefinitionHandle)constructor, out var ctor) || ctor.Owner != typeGetter.Owner ||
                                !StoresArgument(ctor, typeField, 1) || !StoresArgument(ctor, amountField, 8)) continue;
                            string model = TypeName(md, MetadataTokens.EntityHandle(x[j].Operand));
                            if (!models.Contains(model) || !definitions.TryGetValue(model, out var modelType) ||
                                !OptionFilterMatchesEligibility(modelType, x[j + 10].Operand)) continue;
                            if (!result.TryGetValue(model, out var amounts)) result.Add(model, amounts = []);
                            amounts.Add(value);
                        }
                    }
                }
            }
        }

        bool TryReadOptionGetter(Instruction ins, out MethodFacts getter, out int field)
        {
            getter = null!; field = 0;
            if (!IsCall(ins)) return false;
            var handle = MetadataTokens.EntityHandle(ins.Operand);
            if (handle.Kind != HandleKind.MethodDefinition ||
                !facts.TryGetValue((MethodDefinitionHandle)handle, out var method) || method.HasHandlers ||
                method.Il is not [var self, var read, var ret] || self.Op != OpCodes.Ldarg_0 ||
                read.Op != OpCodes.Ldfld || ret.Op != OpCodes.Ret) return false;
            var fieldHandle = MetadataTokens.EntityHandle(read.Operand);
            if (fieldHandle.Kind != HandleKind.FieldDefinition) return false;
            var definition = md.GetFieldDefinition((FieldDefinitionHandle)fieldHandle);
            if (definition.GetDeclaringType() != method.Owner ||
                (definition.Attributes & (FieldAttributes.FieldAccessMask | FieldAttributes.InitOnly | FieldAttributes.Static)) !=
                (FieldAttributes.Private | FieldAttributes.InitOnly)) return false;
            getter = method; field = read.Operand; return true;
        }

        bool OptionFilterMatchesEligibility(TypeDefinitionHandle model, int token)
        {
            var h = MetadataTokens.EntityHandle(token);
            if (h.Kind != HandleKind.MethodDefinition || !facts.TryGetValue((MethodDefinitionHandle)h, out var filter) || filter.HasHandlers)
                return false;
            if (filter.Il is [var yes, var done] && yes.Constant == 1 && done.Op == OpCodes.Ret) return true;
            if (filter.Il is not [var card, var predicate, var ret] ||
                card.Op != OpCodes.Ldarg_1 || predicate.Op != OpCodes.Call || ret.Op != OpCodes.Ret) return false;
            return md.GetTypeDefinition(model).GetMethods().Any(m => facts.TryGetValue(m, out var f) &&
                f.Name == "CanEnchant" && IsReadOnlyEligibility(md, m, facts, new(), 0) &&
                f.Il.Length == 9 && f.Il[0].Op == OpCodes.Ldarg_0 && f.Il[1].Op == OpCodes.Ldarg_1 &&
                CallsHost(md, f.Il[2], Enchantment, "CanEnchant") &&
                MatchesGuardedPredicate(f.Il, predicate.Operand));
        }

        // Both layouts implement base.CanEnchant(card) && predicate(card).
        static bool MatchesGuardedPredicate(Instruction[] il, int predicateToken)
        {
            var branch = il[3];
            bool jumpOnSuccess = branch.Op == OpCodes.Brtrue || branch.Op == OpCodes.Brtrue_S;
            if (!jumpOnSuccess && branch.Op != OpCodes.Brfalse && branch.Op != OpCodes.Brfalse_S)
                return false;
            int success = jumpOnSuccess ? 6 : 4;
            int failure = jumpOnSuccess ? 4 : 7;
            return branch.End + branch.Operand == il[jumpOnSuccess ? success : failure].Offset &&
                il[failure].Constant == 0 && il[failure + 1].Op == OpCodes.Ret &&
                il[success].Op == OpCodes.Ldarg_1 && il[success + 1].Op == OpCodes.Call &&
                il[success + 1].Operand == predicateToken && il[success + 2].Op == OpCodes.Ret;
        }
    }

    private static bool StoresArgument(MethodFacts constructor, int field, int argument)
    {
        var il = constructor.Il;
        return il.Length >= 3 && !constructor.HasHandlers && il.Count(i => i.Op == OpCodes.Stfld && i.Operand == field) == 1 &&
            Enumerable.Range(2, il.Length - 2).Any(i => il[i].Op == OpCodes.Stfld && il[i].Operand == field &&
                il[i - 2].Op == OpCodes.Ldarg_0 && (argument == 1 ? il[i - 1].Op == OpCodes.Ldarg_1 :
                    (il[i - 1].Op == OpCodes.Ldarg_S || il[i - 1].Op == OpCodes.Ldarg) && il[i - 1].Operand == argument));
    }

    private static bool IsModelLookup(MetadataReader md, MethodFacts body)
    {
        var il = body.Il;
        return !body.HasHandlers && il.Length == 35 && il[0].Op == OpCodes.Ldtoken &&
            IsHostType(md, MetadataTokens.EntityHandle(il[0].Operand), "MegaCrit.Sts2.Core.Models.ModelDb") &&
            IsFrameworkCall(md, il[1], "System.Type", "GetTypeFromHandle") && il[2].Op == OpCodes.Ldstr &&
            md.GetUserString(MetadataTokens.UserStringHandle(il[2].Operand & 0x00ffffff)) == "Enchantment" &&
            IsFrameworkCall(md, il[3], "System.Type", "GetMethod") &&
            il[4].Op == OpCodes.Dup && BranchTo(5, 9, OpCodes.Brtrue_S) &&
            il[6].Op == OpCodes.Pop && il[7].Op == OpCodes.Ldnull && BranchTo(8, 16, OpCodes.Br_S) &&
            il[9].Constant == 1 && il[10].Op == OpCodes.Newarr && il[11].Op == OpCodes.Dup &&
            il[12].Constant == 0 && il[13].Op == OpCodes.Ldarg_0 && il[14].Op == OpCodes.Stelem_Ref &&
            IsFrameworkCall(md, il[15], "System.Reflection.MethodInfo", "MakeGenericMethod") &&
            il[16].Op == OpCodes.Dup && BranchTo(17, 21, OpCodes.Brtrue_S) &&
            il[18].Op == OpCodes.Pop && il[19].Op == OpCodes.Ldnull && BranchTo(20, 24, OpCodes.Br_S) &&
            il[21].Op == OpCodes.Ldnull && il[22].Op == OpCodes.Ldnull &&
            IsFrameworkCall(md, il[23], "System.Reflection.MethodBase", "Invoke") &&
            il[24].Op == OpCodes.Isinst && IsHostType(md, MetadataTokens.EntityHandle(il[24].Operand), Enchantment) &&
            il[25].Op == OpCodes.Dup && BranchTo(26, 34, OpCodes.Brtrue_S) && il[33].Op == OpCodes.Throw &&
            il[34].Op == OpCodes.Ret;

        bool BranchTo(int from, int to, OpCode operation) =>
            il[from].Op == operation && il[from].End + il[from].Operand == il[to].Offset;
    }

    private static bool IsIntToDecimal(MetadataReader md, Instruction ins) =>
        IsFrameworkCall(md, ins, "System.Decimal", "op_Implicit") &&
        IsSingleInt32Parameter(md, MetadataTokens.EntityHandle(ins.Operand));

    private static bool IsFrameworkCall(MetadataReader md, Instruction ins, string type, string name)
    {
        if (!IsCall(ins)) return false;
        var (owner, member) = Member(md, MetadataTokens.EntityHandle(ins.Operand));
        if (member != name || owner.Kind != HandleKind.TypeReference || TypeName(md, owner) != type) return false;
        var scope = md.GetTypeReference((TypeReferenceHandle)owner).ResolutionScope;
        return scope.Kind == HandleKind.AssemblyReference &&
            md.GetString(md.GetAssemblyReference((AssemblyReferenceHandle)scope).Name) is
                "System.Runtime" or "System.Private.CoreLib" or "mscorlib" or "System.Reflection";
    }
}
