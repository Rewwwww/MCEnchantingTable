using MegaCrit.Sts2.Core.Entities.Cards;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace MCEnchantingTable.MCEnchantingTableCode.Enchanting.ThirdParty;

internal sealed record AnalysisBudget(int Methods = 15000, int IlBytes = 1500000, int MethodStates = 512, int Depth = 4, int Models = 2048);
internal sealed record AssemblyEvidence(bool Complete, Dictionary<string, ModelEvidence> Models);

internal sealed partial class ModelAnalyzer(AnalysisBudget budget)
{
    private const string Enchantment = "MegaCrit.Sts2.Core.Models.EnchantmentModel";
    private const string CardCmd = "MegaCrit.Sts2.Core.Commands.CardCmd";
    private sealed record MethodFacts(TypeDefinitionHandle Owner, string Name, Instruction[] Il, int[] ExceptionEntries)
    {
        internal bool HasHandlers => ExceptionEntries.Length != 0;
    }

    internal AssemblyEvidence Analyze(Stream assembly, IReadOnlyCollection<string> models, Guid? loadedMvid = null, bool localOnly = false)
    {
        try
        {
            using var pe = new PEReader(assembly, PEStreamOptions.LeaveOpen);
            MetadataReader md = pe.GetMetadataReader();
            if (loadedMvid is Guid expected && expected != md.GetGuid(md.GetModuleDefinition().Mvid))
                return Incomplete(models, "AssemblyOnDiskDoesNotMatchLoadedModule");

            if (localOnly || models.Count > budget.Models)
                return ScanDefaults(pe, md, models, localOnly ? "FingerprintBudgetExceeded" : "AssemblyModelBudgetExceeded");
            var facts = new Dictionary<MethodDefinitionHandle, MethodFacts>();
            var native = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);
            var ranges = new Dictionary<string, HashSet<(int Min, int Max)>>(StringComparer.Ordinal);
            var conditional = new HashSet<string>(StringComparer.Ordinal);
            var names = models.ToHashSet(StringComparer.Ordinal);
            int bytes = 0;
            foreach (MethodDefinitionHandle handle in md.MethodDefinitions)
            {
                var method = md.GetMethodDefinition(handle);
                if (method.RelativeVirtualAddress == 0) continue;
                if (facts.Count >= budget.Methods) return ScanDefaults(pe, md, models, "AssemblyMethodBudgetExceeded");
                var body = pe.GetMethodBody(method.RelativeVirtualAddress);
                byte[] il = body.GetILBytes() ?? [];
                if (il.Length > budget.IlBytes - bytes) return ScanDefaults(pe, md, models, "AssemblyIlBudgetExceeded");
                bytes += il.Length;
                var info = new MethodFacts(method.GetDeclaringType(), md.GetString(method.Name),
                    InstructionReader.Read(il), body.ExceptionRegions.SelectMany(region => region.Kind == ExceptionRegionKind.Filter
                        ? new[] { region.TryOffset, region.HandlerOffset, region.FilterOffset }
                        : new[] { region.TryOffset, region.HandlerOffset }).ToArray());
                facts.Add(handle, info);
                CollectNative(md, info, names, native, ranges, conditional);
                CollectPool(md, info, names, native);
            }

            var definitions = md.TypeDefinitions.ToDictionary(handle => TypeName(md, handle), StringComparer.Ordinal);
            var proven = CollectClosedGenericNative(md, facts, definitions, names);
            CollectTypedOptionNative(md, facts, definitions, names, proven);
            var poolParameters = CollectModelPoolParameters(md, facts, definitions, names);
            var zeroModels = NativeZeroModels(md, facts);
            var results = new Dictionary<string, ModelEvidence>(StringComparer.Ordinal);
            foreach (string model in names.Order(StringComparer.Ordinal))
                results.Add(model, definitions.TryGetValue(model, out var type)
                    ? Describe(md, type, facts, native.GetValueOrDefault(model), ranges.GetValueOrDefault(model), proven.GetValueOrDefault(model), zeroModels.Contains(model))
                    : Unknown("RegisteredTypeMissingFromMetadata"));
            foreach (var model in names)
            {
                var old = results[model];
                if (conditional.Contains(model))
                {
                    results[model] = old with
                    {
                        Rules = old.Rules.Select(r => r.Kind switch
                        {
                            ParameterKind.NativeRange or ParameterKind.NativeFixed when r.Confidence == ParameterConfidence.Partial =>
                                r with { Condition = new("Unresolved acquisition branch") },
                            ParameterKind.FixedEffectProvisional => ParameterRule.Unknown,
                            _ => r
                        }).ToArray(),
                        Diagnostics = old.Diagnostics.Append("ConditionalNativeInput").ToArray()
                    };
                }
                else if (old.Rules is [{ Kind: ParameterKind.NativeRange, Confidence: ParameterConfidence.Partial } range])
                    results[model] = old with { Rules = [range with { Confidence = ParameterConfidence.Observed }] };
            }
            foreach (var (model, rule) in poolParameters)
            {
                var old = results[model];
                if (old.Rules.All(r => r.Kind is ParameterKind.Unknown or ParameterKind.FixedEffectProvisional))
                    results[model] = old with { Rules = [rule], Diagnostics = old.Diagnostics.Append("NativeModelPoolParameterForwarding").ToArray() };
            }
            return new(true, results);
        }
        catch (Exception e) when (e is IOException or BadImageFormatException or InvalidOperationException
            or ArgumentException or OverflowException or KeyNotFoundException)
        {
            return Incomplete(models, "UnreadableAssemblyMetadata");
        }
    }

    // Do not infer a fixed effect or a unique acquisition value from a truncated source scan.
    // A directly declared default is independent of the number of unrelated helper methods.
    private AssemblyEvidence ScanDefaults(PEReader pe, MetadataReader md, IReadOnlyCollection<string> models, string reason)
    {
        var result = Incomplete(models, reason);
        int remaining = budget.IlBytes, methods = budget.Methods;
        foreach (var h in md.TypeDefinitions)
        {
            if (methods <= 0 || remaining <= 0) break;
            var type = md.GetTypeDefinition(h);
            string name = TypeName(md, h);
            if (!result.Models.ContainsKey(name)) continue;
            var local = new Dictionary<MethodDefinitionHandle, MethodFacts>();
            bool skipped = false;
            for (var current = h; !current.IsNil;)
            {
                var definition = md.GetTypeDefinition(current);
                foreach (var method in definition.GetMethods())
                {
                    if (--methods < 0) { skipped = true; break; }
                    var def = md.GetMethodDefinition(method);
                    if (def.RelativeVirtualAddress == 0) continue;
                    var body = pe.GetMethodBody(def.RelativeVirtualAddress);
                    int length = body.GetILContent().Length;
                    if (length > remaining || local.Count >= budget.MethodStates) { skipped = true; break; }
                    remaining -= length;
                    local.Add(method, new(current, md.GetString(def.Name), InstructionReader.Read(body.GetILBytes() ?? []),
                        body.ExceptionRegions.Select(r => r.HandlerOffset).ToArray()));
                }
                if (skipped || definition.BaseType.Kind != HandleKind.TypeDefinition) break;
                current = (TypeDefinitionHandle)definition.BaseType;
            }
            if (skipped) continue;
            var model = Describe(md, h, local, null, null, null, false);
            var defaults = model.Rules.Where(r => r.Kind == ParameterKind.ModelDefault).ToArray();
            result.Models[name] = model with { AnalysisComplete = false, Rules = defaults.Length == 0 ? [ParameterRule.Unknown] : defaults,
                Diagnostics = model.Diagnostics.Append(reason).ToArray() };
        }
        return result;
    }

    private ModelEvidence Describe(MetadataReader md, TypeDefinitionHandle type,
        Dictionary<MethodDefinitionHandle, MethodFacts> facts, HashSet<int>? native, HashSet<(int Min, int Max)>? ranges,
        HashSet<int>? proven, bool nativeZeroAcquisition)
    {
        var flags = ModelBehavior.ConditionsUnknown;
        var diagnostics = new SortedSet<string>(StringComparer.Ordinal)
        {
            "CardEligibilityRequiresRuntimeCheck", "GlobalPatchEffectsNotInspected"
        };
        var rules = new List<ParameterRule>();
        if (proven?.Count > 0 && (native is null || native.IsSubsetOf(proven)) && ranges?.Count is not > 0)
        {
            rules.Add(new(proven.Count == 1 ? ParameterKind.NativeFixed : ParameterKind.NativeDiscrete,
                ParameterConfidence.Observed, proven.Order().Select(value => new ParameterChoice(value, value)).ToArray()));
            diagnostics.Add("NativeStandardApplicationCallsite");
        }
        else if (native?.Count > 0 || proven?.Count > 0)
        {
            native = (native ?? []).Concat(proven ?? []).ToHashSet();
            rules.Add(new(native.Count == 1 ? ParameterKind.NativeFixed : ParameterKind.NativeDiscrete,
                native.Count == 1 && ranges?.Count is not > 0 ? ParameterConfidence.Partial : ParameterConfidence.Ambiguous,
                native.Order().Select(value => new ParameterChoice(value, null)).ToArray()));
            diagnostics.Add("NativeCallsiteConditionsAndCompletenessUnknown");
        }

        if (ranges?.Count > 0)
        {
            foreach (var (min, max) in ranges.OrderBy(range => range.Min).ThenBy(range => range.Max))
                rules.Add(new(ParameterKind.NativeRange, ranges.Count > 1 || native?.Count > 0
                    ? ParameterConfidence.Ambiguous : ParameterConfidence.Partial, [], min, max, Uniform: true));
            diagnostics.Add("NativeRangeCallsiteConditionsAndCompletenessUnknown");
        }

        var work = new Queue<(MethodDefinitionHandle Handle, bool Indirect, int Depth)>();
        var lifecycle = new Queue<(MethodDefinitionHandle Handle, bool Indirect, int Depth)>();
        var lifecycleRoots = new HashSet<string>(StringComparer.Ordinal);
        var hierarchy = new HashSet<TypeDefinitionHandle>();
        var current = type;
        bool extraAmountWrite = false;
        MethodFacts? projectedInitializer = null;
        CardKeyword? addedKeyword = null;
        CardKeyword? removedKeyword = null;
        int? energyCostDelta = null;
        var savedInputs = new HashSet<int>();
        MethodFacts? initializer = null;
        bool effectiveOnEnchantSeen = false;
        bool canEnchantSeen = false;
        bool forbidden = false;
        bool mock = false;
        bool incomplete = false;
        bool standardScalarSave = true;
        while (!current.IsNil && hierarchy.Add(current))
        {
            var definition = md.GetTypeDefinition(current);
            foreach (var method in definition.GetMethods())
            {
                if (!facts.TryGetValue(method, out var body)) continue;
                MethodAttributes attributes = md.GetMethodDefinition(method).Attributes;
                bool overrides = (attributes & (MethodAttributes.Virtual | MethodAttributes.NewSlot)) == MethodAttributes.Virtual;
                if (overrides || body.Name is ".ctor" or ".cctor" ||
                    (attributes & MethodAttributes.MemberAccessMask) == MethodAttributes.Public)
                    work.Enqueue((method, current != type, 0));
                bool presentation = overrides && body.Name is
                    ("get_ShowAmount" or "get_DisplayAmount" or "get_DynamicDescription" or "get_ExtraHoverTips" or "get_IconPath" or "get_Title" or "get_CanonicalVars");
                if (presentation) flags |= ModelBehavior.CustomPresentation;
                // The catalog observes an already constructed canonical model.
                if (body.Name == ".ctor" ||
                    overrides && !presentation && !IsCombatHook(body.Name) && !IsVerifiedBattleOverride(md, method, body.Name) &&
                    lifecycleRoots.Add(body.Name))
                    lifecycle.Enqueue((method, current != type, 0));
                if (!effectiveOnEnchantSeen && overrides && body.Name == "OnEnchant" && IsParameterlessVoid(md, method))
                {
                    effectiveOnEnchantSeen = true;
                    initializer = body;
                    bool hasDefault = TryDefault(md, body, out int amount, out bool pure);
                    if (TryKeywordChange(md, body, hasDefault ? 7 : 0, "AddKeyword", out var keyword))
                    {
                        addedKeyword = keyword;
                        projectedInitializer = body;
                        pure = true;
                    }
#if ENCHANT_TESTS
                    if (TryKeywordChange(md, body, hasDefault ? 7 : 0, "RemoveKeyword", out var removal))
                        removedKeyword = removal;
#endif
                    if (TryEnergyCostProjection(md, body, hasDefault ? 7 : 0, out int delta))
                        energyCostDelta = delta;
                    if (hasDefault)
                    {
                        rules.Add(new(ParameterKind.ModelDefault, pure ? ParameterConfidence.Observed : ParameterConfidence.Partial, [new(0, amount)],
                            Condition: new("OnEnchant replaces nonpositive Amount")));
                        flags |= pure ? ModelBehavior.DefaultOnly : ModelBehavior.SpecialInitialization;
                        if (!pure) diagnostics.Add("ModelDefaultTailUnverified");
                    }
                    else if (body.Il.Length > 1 && projectedInitializer is null)
                    {
                        flags |= ModelBehavior.SpecialInitialization;
                        diagnostics.Add("OnEnchantEffectNotResolved");
                    }
                }
                if (current == type && overrides && body.Name == "get_IsMock" && !body.HasHandlers &&
                    body.Il is [var one, var ret] && one.Constant == 1 && ret.Op == OpCodes.Ret)
                    mock = true;
                if (!canEnchantSeen && overrides && body.Name == "CanEnchant")
                {
                    canEnchantSeen = true;
                    forbidden = IsAlwaysFalse(body);
                }
                if (overrides && body.Name is ("CanEnchant" or "CanEnchantCardType"))
                {
                    bool stateWrite = false;
                    if (!IsReadOnlyEligibility(md, method, facts, new(), 0, ref stateWrite))
                        flags |= ModelBehavior.EligibilityUnverified;
                    if (stateWrite) flags |= ModelBehavior.EligibilityStateWrite;
                    if (HasEligibilityMutation(md, method, facts, new(), 0))
                    {
                        flags |= ModelBehavior.EligibilitySideEffect;
                        diagnostics.Add("EligibilityMutatesSharedState");
                    }
                }
            }
            foreach (var property in definition.GetProperties())
                if (HasSavedProperty(md, md.GetPropertyDefinition(property).GetCustomAttributes()))
                {
                    flags |= ModelBehavior.SavedState;
                    if (!IsStandardScalarSave(md, property, facts))
                    {
                        standardScalarSave = false;
                        var getter = md.GetPropertyDefinition(property).GetAccessors().Getter;
                        if (!getter.IsNil) savedInputs.Add(MetadataTokens.GetToken(getter));
                    }
                }
            foreach (var field in definition.GetFields())
                if (HasSavedProperty(md, md.GetFieldDefinition(field).GetCustomAttributes()))
                {
                    flags |= ModelBehavior.SavedState;
                    savedInputs.Add(MetadataTokens.GetToken(field));
                    standardScalarSave = false;
                }

            foreach (var nested in definition.GetNestedTypes())
                AddNested(md, nested, work, 1, ref incomplete);
            if (definition.BaseType.Kind != HandleKind.TypeDefinition)
            {
                if (!IsHostType(md, definition.BaseType, Enchantment))
                {
                    flags |= ModelBehavior.ExternalBehavior | ModelBehavior.UnresolvedLifecycle;
                    diagnostics.Add("UnresolvedLifecycle:ExternalBase:" + TypeName(md, definition.BaseType));
                }
                break;
            }
            current = (TypeDefinitionHandle)definition.BaseType;
        }

        Scan(work, critical: false);
        Scan(lifecycle, critical: true);

        void Scan(Queue<(MethodDefinitionHandle Handle, bool Indirect, int Depth)> pending, bool critical)
        {
            var visited = new HashSet<(MethodDefinitionHandle, bool)>();
            while (pending.TryDequeue(out var item))
            {
                if (!facts.TryGetValue(item.Handle, out var body)) continue;
                if (visited.Contains((item.Handle, item.Indirect))) continue;
                if (item.Depth > budget.Depth || visited.Count >= budget.MethodStates)
                {
                    if (critical)
                        flags |= ModelBehavior.LifecycleBudgetExceeded;
                    else
                        incomplete = true;
                    continue;
                }
                visited.Add((item.Handle, item.Indirect));
                bool verifiedKeywordChange = ReferenceEquals(body, projectedInitializer) ||
                    addedKeyword is { } expected && body.Name == "OnRemove" && IsParameterlessVoid(md, item.Handle) &&
                    TryKeywordChange(md, body, 0, "RemoveKeyword", out var removed) && removed == expected;
                for (int instructionIndex = 0; instructionIndex < body.Il.Length; instructionIndex++)
                {
                    Instruction instruction = body.Il[instructionIndex];
                    if (instruction.Op == OpCodes.Stsfld || instruction.Op == OpCodes.Calli)
                        Unresolved("OpaqueStateOrDispatch:" + body.Name + ">" + instruction.Op.Name);
                    if (!IsCall(instruction) && instruction.Op != OpCodes.Newobj &&
                        instruction.Op != OpCodes.Ldftn && instruction.Op != OpCodes.Ldvirtftn) continue;
                    EntityHandle target = MetadataTokens.EntityHandle(instruction.Operand);
                    var (owner, name) = Member(md, target);
                    // The entire initializer was checked, including the receiver and argument.
                    if (verifiedKeywordChange && instructionIndex == body.Il.Length - 2)
                        continue;
                    if (critical && IsHostType(md, owner, Enchantment) && name == "set_Amount" &&
                        !(instructionIndex == 6 && body.Name == "OnEnchant" && TryDefault(md, body, out _, out _)))
                        extraAmountWrite = true;
                    if (IsHostType(md, owner, Enchantment) && name == "get_Amount")
                    {
                        if (body.Name == "OnEnchant" && body.Il.Length >= 8 &&
                            instruction.Offset == body.Il[1].Offset && TryDefault(md, body, out _, out _))
                            continue;
                        flags |= body.Name is "get_ShowAmount" or "get_DisplayAmount" or "get_DynamicDescription" or "ToSerializable"
                            ? ModelBehavior.DisplayOrRecordAmount
                            : item.Indirect ? ModelBehavior.IndirectAmount : ModelBehavior.DirectAmount;
                    }
                    if (name is "get_DynamicVars" or "get_CanonicalVars" ||
                        TypeName(md, owner).Contains(".DynamicVars.", StringComparison.Ordinal))
                    {
                        flags |= ModelBehavior.DynamicVariables;
                        if (critical) flags |= ModelBehavior.LifecycleDynamicVariables;
                    }
                    if (target.Kind == HandleKind.MethodDefinition)
                    {
                        var method = (MethodDefinitionHandle)target;
                        bool selfGetter = IsSimpleSelfGetter(md, body, instructionIndex, method, hierarchy);
                        if (!facts.ContainsKey(method) && !selfGetter)
                        {
                            Unresolved("NoMethodBody:" + body.Name + ">" + TypeName(md, owner) + "." + name);
                            continue;
                        }
                        if (instruction.Op == OpCodes.Call ||
                            (md.GetMethodDefinition(method).Attributes & (MethodAttributes.Virtual | MethodAttributes.Final)) != MethodAttributes.Virtual ||
                            selfGetter)
                            pending.Enqueue((method, true, item.Depth + 1));
                        else
                            Unresolved("VirtualDispatch:" + body.Name + ">" + TypeName(md, owner) + "." + name);
                    }
                    else if (critical && name is not null &&
                        (IsHostType(md, owner, Enchantment) || IsHostType(md, owner, "MegaCrit.Sts2.Core.Models.AbstractModel")) &&
                        (IsCombatHook(name) || BattleSignature(name) is not null))
                        Unresolved("LifecycleCallsCombatHook:" + body.Name + ">" + name);
                    else if (!critical && instruction.Op == OpCodes.Newobj &&
                        IsHostValueConstructor(md, target, owner))
                        continue;
                    else if (!critical && (IsNonGenericAsyncInfrastructure(md, target, owner, name, facts.Keys) ||
                        IsHostBattleResourceCall(md, target, owner, name)))
                        continue;
                    else if (!IsHostType(md, owner, Enchantment) && !IsFrameworkNumericCall(md, owner, name) &&
                        !(name == "IsPoweredAttack" && IsHostType(md, owner, "MegaCrit.Sts2.Core.ValueProps.ValuePropExtensions")) &&
                            !(critical && IsStandardCardInitialization(md, owner, name)) &&
                            !IsEligibilityRead(md, owner, name) && !IsPresentationCall(md, owner, name, body.Name, facts))
                    {
                        // Successful canonical construction is runtime evidence of constructibility.
                        // Opaque constructor helpers remain diagnostics; nested instance binding
                        // and actual application lifecycle edges retain their independent checks.
                        if (critical && body.Name == ".ctor" &&
                            !TypeName(md, owner).Contains(".DynamicVars.", StringComparison.Ordinal))
                            diagnostics.Add("ConstructorCallDiagnostic:" + TypeName(md, owner) + "." + name);
                        else
                            Unresolved("UnresolvedCall:" + body.Name + ">" + TypeName(md, owner) + "." + name);
                    }
                }
            }
            void Unresolved(string reason)
            {
                flags |= critical ? ModelBehavior.UnresolvedLifecycle : ModelBehavior.ExternalBehavior;
                diagnostics.Add(critical ? "UnresolvedLifecycle:" + reason : reason);
            }
        }

        if (rules.Count == 0 && nativeZeroAcquisition &&
            (flags & (ModelBehavior.DirectAmount | ModelBehavior.IndirectAmount)) != 0)
        {
            rules.Add(new(ParameterKind.NativeFixed, ParameterConfidence.Observed, [new(0, 0)]));
            diagnostics.Add("SourceNativeZeroAcquisitionContract");
        }

        if ((flags & (ModelBehavior.DirectAmount | ModelBehavior.IndirectAmount)) == 0 && !incomplete)
        {
            flags |= ModelBehavior.NoEffectReadObserved;
            // Absence of Amount reads does not supply an independent payload that
            // initialization obtains from a serialized member. Explicit inputs are unaffected.
            if (rules.Count == 0 && initializer is not null && initializer.Il.Any(i =>
                    (IsCall(i) || i.Op == OpCodes.Ldfld) && savedInputs.Contains(i.Operand)))
                diagnostics.Add("SavedInitializationInputRequired");
            else if (rules.Count == 0)
                rules.Add(new(ParameterKind.FixedEffectProvisional, ParameterConfidence.Partial, [new(1, 1)]));
        }

        if (!extraAmountWrite && (flags & (ModelBehavior.UnresolvedLifecycle | ModelBehavior.LifecycleBudgetExceeded)) == 0)
        {
            for (int i = 0; i < rules.Count; i++)
            {
                if (rules[i] is { Kind: ParameterKind.ModelDefault, Confidence: ParameterConfidence.Partial })
                {
                    rules[i] = rules[i] with { Confidence = ParameterConfidence.Observed };
                    flags |= ModelBehavior.DefaultOnly;
                    diagnostics.Remove("ModelDefaultTailUnverified");
                }
            }
        }
        // A proven nonpositive-input branch establishes the input even if the tail recomputes Amount.
        for (int i = 0; i < rules.Count; i++)
            if (rules[i] is { Kind: ParameterKind.ModelDefault, Confidence: ParameterConfidence.Partial })
            {
                flags |= ModelBehavior.DefaultOnly;
                rules[i] = rules[i] with { Confidence = ParameterConfidence.Observed, DynamicResult = true };
                diagnostics.Add("DefaultWithNativeResult");
            }
        if (incomplete) diagnostics.Add("ModelTraversalBudgetExceeded");
        if (flags.HasFlag(ModelBehavior.LifecycleBudgetExceeded)) diagnostics.Add("LifecycleTraversalBudgetExceeded");
        if ((flags & ModelBehavior.ExternalBehavior) != 0) diagnostics.Add("ExternalOrUnresolvedDispatch");
        if (flags.HasFlag(ModelBehavior.SavedState))
        {
            if (standardScalarSave) flags |= ModelBehavior.StandardScalarSave;
            diagnostics.Add(standardScalarSave ? "HostSerializedScalarProperties" : "SavedPropertyLifecycleUnverified");
        }
        if ((flags & ModelBehavior.SpecialInitialization) != 0) diagnostics.Add("AdditionalInitializationUnverified");
        if (forbidden) diagnostics.Add("CanEnchantAlwaysFalse");
        if (mock) diagnostics.Add("MockModel");
        if (rules.Count == 0) rules.Add(ParameterRule.Unknown);
        return new(rules.ToArray(), flags, mock ? ModelAdmission.Unsupported : ModelAdmission.AwaitingValidation,
            diagnostics.ToArray(), !incomplete, addedKeyword, energyCostDelta, RemovedKeywords: removedKeyword is {} removed ? [removed] : null);
    }

    // Host effect entry points execute after attachment. If preview, construction or a
    // condition actually calls one, the separate lifecycle walk still follows that edge.
    private static bool IsCombatHook(string name) =>
        ((name.StartsWith("Before", StringComparison.Ordinal) || name.StartsWith("After", StringComparison.Ordinal)) &&
         typeof(MegaCrit.Sts2.Core.Models.AbstractModel).GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
             .Any(method => method.IsVirtual && method.Name == name)) || name is "OnPlay" or
        "EnchantBlockAdditive" or "EnchantBlockMultiplicative" or "EnchantDamageAdditive" or
        "EnchantDamageMultiplicative" or "EnchantPlayCount" or
        "BeforeDamageReceived" or "AfterDamageReceived" or "AfterDamageGiven" or "AfterPlayerTurnStart";

    // The corresponding AbstractModel signatures and Hook dispatch were checked in
    // Stable 0.111.1 and Beta 0.114.0. This only changes root selection, never edges.
    private const string ChoiceContext = "MegaCrit.Sts2.Core.GameActions.Multiplayer.PlayerChoiceContext";
    private const string Card = "MegaCrit.Sts2.Core.Models.CardModel";
    private const string Creature = "MegaCrit.Sts2.Core.Entities.Creatures.Creature";
    private const string TaskType = "System.Threading.Tasks.Task";
    private const string CardLocationType = "MegaCrit.Sts2.Core.Entities.Cards.CardLocation";

    private static string[]? BattleSignature(string name) => name switch
    {
        "ModifyCardPlayResultLocation" => [CardLocationType, Card, "bool", "MegaCrit.Sts2.Core.Entities.Cards.ResourceInfo", CardLocationType],
        "AfterCardExhausted" or "AfterCardDrawn" => [TaskType, ChoiceContext, Card, "bool"],
        "AfterCardEnteredCombat" or "AfterModifyingCardPlayCount" => [TaskType, Card],
        "AfterCardPlayedLate" => [TaskType, ChoiceContext, "MegaCrit.Sts2.Core.Entities.Cards.CardPlay"],
        "AfterSideTurnEnd" => [TaskType, ChoiceContext, "MegaCrit.Sts2.Core.Combat.CombatSide", "IEnumerable<" + Creature + ">"],
        "AfterCardChangedPiles" => [TaskType, Card, "MegaCrit.Sts2.Core.Entities.Cards.PileType", "MegaCrit.Sts2.Core.Models.AbstractModel"],
        "ModifyHpLostBeforeOsty" => ["System.Decimal", Creature, "System.Decimal", "MegaCrit.Sts2.Core.ValueProps.ValueProp", Creature, Card],
        "TryModifyEnergyCostInCombat" => ["bool", Card, "System.Decimal", "&System.Decimal"],
        _ => null
    };

    private static bool IsVerifiedBattleOverride(MetadataReader md, MethodDefinitionHandle method, string name)
    {
        var expected = BattleSignature(name);
        if (expected is null) return false;
        var definition = md.GetMethodDefinition(method);
        if ((definition.Attributes & (MethodAttributes.Virtual | MethodAttributes.NewSlot)) != MethodAttributes.Virtual)
            return false;
        var signature = md.GetBlobReader(definition.Signature);
        var header = signature.ReadSignatureHeader();
        if (!header.IsInstance || header.IsGeneric || signature.ReadCompressedInteger() != expected.Length - 1) return false;
        foreach (string type in expected)
            if (!MatchesBattleType(md, ref signature, type)) return false;
        return signature.RemainingBytes == 0;
    }

    private static bool MatchesBattleType(MetadataReader md, ref BlobReader signature, string expected)
    {
        var code = signature.ReadSignatureTypeCode();
        if (expected == "bool") return code == SignatureTypeCode.Boolean;
        if (expected.StartsWith('&')) return code == SignatureTypeCode.ByReference &&
            MatchesBattleType(md, ref signature, expected[1..]);
        if (expected.StartsWith("IEnumerable<", StringComparison.Ordinal))
        {
            if (code != SignatureTypeCode.GenericTypeInstance || signature.ReadSignatureTypeCode() != SignatureTypeCode.TypeHandle ||
                !IsBattleFrameworkType(md, signature.ReadTypeHandle(), "System.Collections.Generic.IEnumerable`1") ||
                signature.ReadCompressedInteger() != 1) return false;
            return MatchesBattleType(md, ref signature, expected[12..^1]);
        }
        if (code != SignatureTypeCode.TypeHandle) return false;
        var handle = signature.ReadTypeHandle();
        return expected.StartsWith("System.", StringComparison.Ordinal)
            ? IsBattleFrameworkType(md, handle, expected)
            : IsHostType(md, handle, expected);
    }

    private static bool IsBattleFrameworkType(MetadataReader md, EntityHandle handle, string name)
    {
        if (handle.Kind != HandleKind.TypeReference || TypeName(md, handle) != name) return false;
        var scope = md.GetTypeReference((TypeReferenceHandle)handle).ResolutionScope;
        return scope.Kind == HandleKind.AssemblyReference &&
            md.GetString(md.GetAssemblyReference((AssemblyReferenceHandle)scope).Name) is
                "System.Runtime" or "System.Private.CoreLib" or "System.Collections" or "mscorlib";
    }

    private static bool IsSimpleSelfGetter(MetadataReader md, MethodFacts caller, int index,
        MethodDefinitionHandle target, HashSet<TypeDefinitionHandle> hierarchy)
    {
        // Enqueue the base getter and analyze every override in the known concrete hierarchy.
        // Later branches must never enter the invocation with a different receiver.
        var method = md.GetMethodDefinition(target);
        return hierarchy.Contains(caller.Owner) &&
            hierarchy.Contains(method.GetDeclaringType()) && md.GetString(method.Name).StartsWith("get_", StringComparison.Ordinal) &&
            !caller.HasHandlers && index == 1 && caller.Il[0].Op == OpCodes.Ldarg_0 &&
            caller.Il.All(i => i.Op.FlowControl is not (FlowControl.Branch or FlowControl.Cond_Branch) ||
                (long)i.End + i.Operand > caller.Il[index].Offset);
    }

    private static bool IsStandardScalarSave(MetadataReader md, PropertyDefinitionHandle property,
        Dictionary<MethodDefinitionHandle, MethodFacts> facts)
    {
        var accessors = md.GetPropertyDefinition(property).GetAccessors();
        if (!facts.TryGetValue(accessors.Getter, out var getter) || !facts.TryGetValue(accessors.Setter, out var setter) ||
            getter.HasHandlers || setter.HasHandlers ||
            getter.Il is not [var gThis, var read, var gRet] || setter.Il is not [var sThis, var arg, var write, ..] ||
            gThis.Op != OpCodes.Ldarg_0 || sThis.Op != OpCodes.Ldarg_0 || arg.Op != OpCodes.Ldarg_1 ||
            read.Op != OpCodes.Ldfld || write.Op != OpCodes.Stfld || read.Operand != write.Operand ||
            gRet.Op != OpCodes.Ret || setter.Il[^1].Op != OpCodes.Ret) return false;
        var field = MetadataTokens.EntityHandle(read.Operand);
        if (field.Kind != HandleKind.FieldDefinition) return false;
        var definition = md.GetFieldDefinition((FieldDefinitionHandle)field);
        var signature = md.GetBlobReader(definition.Signature);
        if (definition.GetDeclaringType() != getter.Owner ||
            (definition.Attributes & FieldAttributes.FieldAccessMask) != FieldAttributes.Private ||
            signature.ReadSignatureHeader().Kind != SignatureKind.Field ||
            signature.ReadSignatureTypeCode() is not (SignatureTypeCode.Boolean or SignatureTypeCode.Int32))
            return false;

        // The host restores a supported scalar through the original setter. A
        // native display refresh after the backing-field assignment is not missing
        // acquisition state. External writers still require separate initialization.
        int setterToken = MetadataTokens.GetToken(accessors.Setter);
        return facts.Values.All(body => IsWithin(md, body.Owner, getter.Owner) || !body.Il.Any(i =>
            (IsCall(i) || i.Op == OpCodes.Ldftn || i.Op == OpCodes.Ldvirtftn) && i.Operand == setterToken ||
            (i.Op == OpCodes.Stfld || i.Op == OpCodes.Ldflda) && i.Operand == read.Operand));
    }

    private static bool IsWithin(MetadataReader md, TypeDefinitionHandle owner, TypeDefinitionHandle ancestor)
    {
        for (; !owner.IsNil; owner = md.GetTypeDefinition(owner).GetDeclaringType())
            if (owner == ancestor) return true;
        return false;
    }

    private static bool IsPresentationCall(MetadataReader md, EntityHandle owner, string? name, string caller,
        Dictionary<MethodDefinitionHandle, MethodFacts> facts)
    {
        if (caller is not ("get_CanonicalVars" or "get_ExtraHoverTips")) return false;
        if (name == ".ctor" && (IsHostType(md, owner, "MegaCrit.Sts2.Core.Localization.DynamicVars.IntVar") ||
            IsHostType(md, owner, "MegaCrit.Sts2.Core.Localization.DynamicVars.CardsVar")) ||
            name == "get_Item" && IsHostType(md, owner, "MegaCrit.Sts2.Core.Localization.DynamicVars.DynamicVarSet") ||
            name == "Static" && IsHostType(md, owner, "MegaCrit.Sts2.Core.HoverTips.HoverTipFactory"))
            return true;
        if (name != ".ctor" || !TryGenericType(md, owner, out var generic, out _) ||
            generic.Kind != HandleKind.TypeDefinition) return false;
        var type = md.GetTypeDefinition((TypeDefinitionHandle)generic);
        if ((type.Attributes & TypeAttributes.Sealed) == 0) return false;
        var constructors = type.GetMethods().Where(m => md.GetString(md.GetMethodDefinition(m).Name) == ".ctor").ToArray();
        if (constructors is not [var constructor] || !facts.TryGetValue(constructor, out var factsForCtor) ||
            factsForCtor.HasHandlers || factsForCtor.Il is not [var self, var call, var receiver, var value, var store, var ret])
            return false;
        var (baseType, baseName) = Member(md, MetadataTokens.EntityHandle(call.Operand));
        return self.Op == OpCodes.Ldarg_0 && call.Op == OpCodes.Call && baseName == ".ctor" &&
            TypeName(md, baseType) == "System.Object" && receiver.Op == OpCodes.Ldarg_0 &&
            value.Op == OpCodes.Ldarg_1 && store.Op == OpCodes.Stfld && ret.Op == OpCodes.Ret;
    }

    private static bool TryGenericType(MetadataReader md, EntityHandle type, out EntityHandle generic, out BlobReader arguments)
    {
        generic = default;
        arguments = default;
        if (type.Kind != HandleKind.TypeSpecification) return false;
        var signature = md.GetBlobReader(md.GetTypeSpecification((TypeSpecificationHandle)type).Signature);
        if (signature.ReadSignatureTypeCode() != SignatureTypeCode.GenericTypeInstance ||
            signature.ReadSignatureTypeCode() != SignatureTypeCode.TypeHandle) return false;
        generic = signature.ReadTypeHandle();
        if (signature.ReadCompressedInteger() != 1) return false;
        arguments = signature;
        return true;
    }

    private static bool IsReadOnlyEligibility(MetadataReader md, MethodDefinitionHandle method,
        Dictionary<MethodDefinitionHandle, MethodFacts> facts, HashSet<MethodDefinitionHandle> visiting, int depth)
    {
        bool stateWrite = false;
        return IsReadOnlyEligibility(md, method, facts, visiting, depth, ref stateWrite);
    }

    private static bool IsReadOnlyEligibility(MetadataReader md, MethodDefinitionHandle method,
        Dictionary<MethodDefinitionHandle, MethodFacts> facts, HashSet<MethodDefinitionHandle> visiting, int depth, ref bool stateWrite)
    {
        if (depth > 4 || !visiting.Add(method) || !facts.TryGetValue(method, out var body) || body.HasHandlers)
            return false;
        // Preserve the existing mutable-instance counter protection, without
        // confusing stores into freshly allocated predicate closures with model state.
        stateWrite |= body.Il.Any(i => i.Op == OpCodes.Stfld &&
            MetadataTokens.EntityHandle(i.Operand) is { Kind: HandleKind.FieldDefinition } field &&
            md.GetFieldDefinition((FieldDefinitionHandle)field).GetDeclaringType() == md.GetMethodDefinition(method).GetDeclaringType());
        foreach (var instruction in body.Il)
        {
            if (instruction.Op == OpCodes.Ldsfld && IsPrivateReadOnlyStrings(md, instruction)) continue;
            if (instruction.Op.OperandType == OperandType.InlineField ||
                instruction.Op is var op && (op == OpCodes.Newobj || op == OpCodes.Calli || op == OpCodes.Stobj ||
                    op == OpCodes.Cpobj || op == OpCodes.Ldftn || op == OpCodes.Ldvirtftn ||
                    op.Name?.StartsWith("stind.", StringComparison.Ordinal) == true ||
                    op.Name?.StartsWith("stelem", StringComparison.Ordinal) == true))
                return false;
            if (!IsCall(instruction)) continue;
            var target = MetadataTokens.EntityHandle(instruction.Operand);
            var (owner, name) = Member(md, target);
            if (IsEligibilityRead(md, owner, name) ||
                IsHostType(md, owner, Enchantment) && name is "CanEnchant" or "CanEnchantCardType") continue;
            if (target.Kind != HandleKind.MethodDefinition || instruction.Op != OpCodes.Call ||
                !IsReadOnlyEligibility(md, (MethodDefinitionHandle)target, facts, visiting, depth + 1, ref stateWrite)) return false;
        }
        visiting.Remove(method);
        return true;
    }

    private static bool IsPrivateReadOnlyStrings(MetadataReader md, Instruction instruction)
    {
        var handle = MetadataTokens.EntityHandle(instruction.Operand);
        if (handle.Kind != HandleKind.FieldDefinition) return false;
        var field = md.GetFieldDefinition((FieldDefinitionHandle)handle);
        var sig = md.GetBlobReader(field.Signature);
        return (field.Attributes & (FieldAttributes.FieldAccessMask | FieldAttributes.Static | FieldAttributes.InitOnly)) ==
            (FieldAttributes.Private | FieldAttributes.Static | FieldAttributes.InitOnly) &&
            sig.ReadSignatureHeader().Kind == SignatureKind.Field &&
            sig.ReadSignatureTypeCode() == SignatureTypeCode.SZArray && sig.ReadSignatureTypeCode() == SignatureTypeCode.String;
    }

    // The host owns these card changes and reapplies them through its normal
    // attachment lifecycle. Preview does not execute these methods.
    private static bool IsStandardCardInitialization(MetadataReader md, EntityHandle owner, string? name) =>
        (name is "AddKeyword" or "RemoveKeyword" or "InvokeEnergyCostChanged") &&
            IsHostType(md, owner, "MegaCrit.Sts2.Core.Models.CardModel") ||
        (name is "GetWithModifiers" or "UpgradeBy" or "AddThisCombat") &&
            IsHostType(md, owner, "MegaCrit.Sts2.Core.Entities.Cards.CardEnergyCost");

    private static bool IsEligibilityRead(MetadataReader md, EntityHandle owner, string? name)
    {
        if (IsHostType(md, owner, "MegaCrit.Sts2.Core.Models.CardModel"))
            return name is "get_Type" or "get_Pile" or "get_Keywords" or "get_Enchantment" or "get_TargetType" or
                "get_DynamicVars" or "get_EnergyCost" or "GetEnchantedReplayCount";
        if (IsHostType(md, owner, "MegaCrit.Sts2.Core.Entities.Cards.CardEnergyCost")) return name == "get_CostsX";
        if (IsHostType(md, owner, "MegaCrit.Sts2.Core.Localization.DynamicVars.DynamicVarSet")) return name == "ContainsKey";
        if (IsHostType(md, owner, "MegaCrit.Sts2.Core.Entities.Cards.CardPile")) return name == "get_Type";
        if (name != "Contains" || owner.Kind != HandleKind.TypeSpecification) return false;
        var sig = md.GetBlobReader(md.GetTypeSpecification((TypeSpecificationHandle)owner).Signature);
        if (sig.ReadSignatureTypeCode() != SignatureTypeCode.GenericTypeInstance ||
            sig.ReadSignatureTypeCode() != SignatureTypeCode.TypeHandle) return false;
        var generic = sig.ReadTypeHandle();
        if (generic.Kind != HandleKind.TypeReference || TypeName(md, generic) != "System.Collections.Generic.IReadOnlySet`1" ||
            sig.ReadCompressedInteger() != 1 || sig.ReadSignatureTypeCode() != SignatureTypeCode.TypeHandle)
            return false;
        var scope = md.GetTypeReference((TypeReferenceHandle)generic).ResolutionScope;
        return scope.Kind == HandleKind.AssemblyReference &&
            md.GetString(md.GetAssemblyReference((AssemblyReferenceHandle)scope).Name) is "System.Runtime" or "System.Collections" &&
            IsHostType(md, sig.ReadTypeHandle(), "MegaCrit.Sts2.Core.Entities.Cards.CardKeyword");
    }

    // These host calls only locate the battle participants or apply a resource
    // change from explicit arguments. Check their static surface separately
    // from arbitrary helpers and leave critical lifecycle edges untouched.
    private static bool IsHostBattleResourceCall(MetadataReader md, EntityHandle target, EntityHandle owner, string? name)
    {
        if (target.Kind != HandleKind.MemberReference) return false;
        var signature = md.GetBlobReader(md.GetMemberReference((MemberReferenceHandle)target).Signature);
        var header = signature.ReadSignatureHeader();
        if (header.IsGeneric) return false;
        int parameters = signature.ReadCompressedInteger();
        if (header.IsInstance)
        {
            string? result = name switch
            {
                "get_Owner" when IsHostType(md, owner, "MegaCrit.Sts2.Core.Models.CardModel") =>
                    "MegaCrit.Sts2.Core.Entities.Players.Player",
                "get_Creature" when IsHostType(md, owner, "MegaCrit.Sts2.Core.Entities.Players.Player") =>
                    "MegaCrit.Sts2.Core.Entities.Creatures.Creature",
                _ => null
            };
            return result is not null && parameters == 0 &&
                signature.ReadSignatureTypeCode() == SignatureTypeCode.TypeHandle &&
                IsHostType(md, signature.ReadTypeHandle(), result);
        }
        bool gainEnergy = name == "GainEnergy" && IsHostType(md, owner, "MegaCrit.Sts2.Core.Commands.PlayerCmd") &&
            parameters == 2;
        bool loseMaxHp = name == "LoseMaxHp" && IsHostType(md, owner, "MegaCrit.Sts2.Core.Commands.CreatureCmd") &&
            parameters == 4;
        if ((!gainEnergy && !loseMaxHp) || signature.ReadSignatureTypeCode() != SignatureTypeCode.TypeHandle ||
            signature.ReadTypeHandle() is not { Kind: HandleKind.TypeReference } task ||
            !IsRuntimeType(md, (TypeReferenceHandle)task, "System.Threading.Tasks.Task"))
            return false;
        if (loseMaxHp &&
            (signature.ReadSignatureTypeCode() != SignatureTypeCode.TypeHandle ||
             !IsHostType(md, signature.ReadTypeHandle(), "MegaCrit.Sts2.Core.GameActions.Multiplayer.PlayerChoiceContext") ||
             signature.ReadSignatureTypeCode() != SignatureTypeCode.TypeHandle ||
             !IsHostType(md, signature.ReadTypeHandle(), "MegaCrit.Sts2.Core.Entities.Creatures.Creature")))
            return false;
        if (signature.ReadSignatureTypeCode() != SignatureTypeCode.TypeHandle ||
            signature.ReadTypeHandle() is not { Kind: HandleKind.TypeReference } amount ||
            !IsRuntimeType(md, (TypeReferenceHandle)amount, "System.Decimal"))
            return false;
        return gainEnergy
            ? signature.ReadSignatureTypeCode() == SignatureTypeCode.TypeHandle &&
              IsHostType(md, signature.ReadTypeHandle(), "MegaCrit.Sts2.Core.Entities.Players.Player")
            : signature.ReadSignatureTypeCode() == SignatureTypeCode.Boolean;
    }

    private static bool IsNonGenericAsyncInfrastructure(MetadataReader md, EntityHandle target, EntityHandle owner,
        string? name, IEnumerable<MethodDefinitionHandle> indexedMethods)
    {
        if (IsTaskAwaiterAcquisition(md, target, owner, name)) return true;
        if (owner.Kind != HandleKind.TypeReference) return false;
        var type = (TypeReferenceHandle)owner;
        if (IsRuntimeType(md, type, "System.Runtime.CompilerServices.TaskAwaiter"))
            return name is "GetResult" or "get_IsCompleted";
        if (!IsRuntimeType(md, type, "System.Runtime.CompilerServices.AsyncTaskMethodBuilder"))
            return false;
        if (name is "Create" or "get_Task" or "SetException" or "SetResult" or "SetStateMachine")
            return true;
        if (target.Kind != HandleKind.MethodSpecification || name is not ("Start" or "AwaitUnsafeOnCompleted"))
            return false;

        // The builder can invoke MoveNext. Require a concrete local state machine
        // whose implementation is already indexed for ordinary IL traversal.
        var signature = md.GetBlobReader(md.GetMethodSpecification((MethodSpecificationHandle)target).Signature);
        signature.ReadSignatureHeader();
        int count = signature.ReadCompressedInteger();
        if (count != (name == "Start" ? 1 : 2)) return false;
        if (name == "AwaitUnsafeOnCompleted")
        {
            if (signature.ReadSignatureTypeCode() != SignatureTypeCode.TypeHandle ||
                signature.ReadTypeHandle() is not { Kind: HandleKind.TypeReference } awaiter ||
                !IsRuntimeType(md, (TypeReferenceHandle)awaiter, "System.Runtime.CompilerServices.TaskAwaiter"))
                return false;
        }
        if (signature.ReadSignatureTypeCode() != SignatureTypeCode.TypeHandle ||
            signature.ReadTypeHandle() is not { Kind: HandleKind.TypeDefinition } stateMachine)
            return false;
        return indexedMethods.Any(handle =>
        {
            var method = md.GetMethodDefinition(handle);
            return method.GetDeclaringType() == (TypeDefinitionHandle)stateMachine && md.GetString(method.Name) == "MoveNext";
        });
    }

    // Obtaining the non-generic Task awaiter does not execute the task's producer
    // or return a value that can influence the inferred Amount.
    private static bool IsTaskAwaiterAcquisition(MetadataReader md, EntityHandle target, EntityHandle owner, string? name)
    {
        if (name != "GetAwaiter" || target.Kind != HandleKind.MemberReference || owner.Kind != HandleKind.TypeReference ||
            !IsRuntimeType(md, (TypeReferenceHandle)owner, "System.Threading.Tasks.Task"))
            return false;
        var signature = md.GetBlobReader(md.GetMemberReference((MemberReferenceHandle)target).Signature);
        var header = signature.ReadSignatureHeader();
        return header.IsInstance && !header.IsGeneric && signature.ReadCompressedInteger() == 0 &&
            signature.ReadSignatureTypeCode() == SignatureTypeCode.TypeHandle &&
            signature.ReadTypeHandle() is { Kind: HandleKind.TypeReference } result &&
            IsRuntimeType(md, (TypeReferenceHandle)result, "System.Runtime.CompilerServices.TaskAwaiter");
    }

    private static bool IsRuntimeType(MetadataReader md, TypeReferenceHandle type, string fullName)
    {
        var scope = md.GetTypeReference(type).ResolutionScope;
        return TypeName(md, type) == fullName && scope.Kind == HandleKind.AssemblyReference &&
            md.GetString(md.GetAssemblyReference((AssemblyReferenceHandle)scope).Name) is
                "System.Runtime" or "System.Threading.Tasks" or "System.Private.CoreLib" or "mscorlib";
    }

    private static bool IsFrameworkNumericCall(MetadataReader md, EntityHandle owner, string? name)
    {
        if (owner.Kind != HandleKind.TypeReference ||
            TypeName(md, owner) != "System.Decimal" ||
            name is not (".ctor" or "op_Implicit" or "op_Explicit" or "op_Addition" or "op_Subtraction" or
                "op_Multiply" or "op_Division" or "op_GreaterThan" or "op_LessThan" or "op_Equality" or "op_Inequality"))
            return false;
        var scope = md.GetTypeReference((TypeReferenceHandle)owner).ResolutionScope;
        return scope.Kind == HandleKind.AssemblyReference &&
            md.GetString(md.GetAssemblyReference((AssemblyReferenceHandle)scope).Name) is
                "System.Runtime" or "System.Private.CoreLib" or "mscorlib";
    }

    private void AddNested(MetadataReader md, TypeDefinitionHandle type,
        Queue<(MethodDefinitionHandle Handle, bool Indirect, int Depth)> work, int depth, ref bool incomplete)
    {
        if (depth > budget.Depth) { incomplete = true; return; }
        var definition = md.GetTypeDefinition(type);
        foreach (var method in definition.GetMethods()) work.Enqueue((method, true, depth));
        foreach (var nested in definition.GetNestedTypes()) AddNested(md, nested, work, depth + 1, ref incomplete);
    }

    private static bool IsParameterlessVoid(MetadataReader md, MethodDefinitionHandle method)
    {
        var signature = md.GetBlobReader(md.GetMethodDefinition(method).Signature);
        return !signature.ReadSignatureHeader().IsGeneric && signature.ReadCompressedInteger() == 0 &&
            signature.ReadSignatureTypeCode() == SignatureTypeCode.Void;
    }

    // Follow direct local calls only. An instance cache is handled on a detached enchantment.
    // Commands, game state setters and RNG draws cannot be isolated by cloning the enchantment.
    private static bool HasEligibilityMutation(MetadataReader md, MethodDefinitionHandle handle,
        Dictionary<MethodDefinitionHandle, MethodFacts> facts, HashSet<MethodDefinitionHandle> seen, int depth)
    {
        if (depth > 4 || !seen.Add(handle) || !facts.TryGetValue(handle, out var body)) return false;
        foreach (var i in body.Il)
        {
            // A private discovery cache is not by itself evidence of a game-state write.
            // Cross-object game setters, commands and RNG are checked independently below.
            if (i.Op == OpCodes.Stsfld && MetadataTokens.EntityHandle(i.Operand) is { Kind: HandleKind.FieldDefinition } field)
            {
                var definition = md.GetFieldDefinition((FieldDefinitionHandle)field);
                if ((definition.Attributes & FieldAttributes.FieldAccessMask) != FieldAttributes.Private &&
                    !md.GetString(definition.Name).StartsWith("<", StringComparison.Ordinal)) return true;
            }
            if (!IsCall(i) && i.Op != OpCodes.Stfld) continue;
            var target = MetadataTokens.EntityHandle(i.Operand);
            var (type, method) = Member(md, target);
            string owner = TypeName(md, type);
            if (owner.StartsWith("MegaCrit.Sts2.Core.", StringComparison.Ordinal) &&
                (i.Op == OpCodes.Stfld || method?.StartsWith("set_", StringComparison.Ordinal) == true ||
                 owner.StartsWith("MegaCrit.Sts2.Core.Commands.", StringComparison.Ordinal) ||
                 owner == "MegaCrit.Sts2.Core.Random.Rng" && method?.StartsWith("get_", StringComparison.Ordinal) != true))
                return true;
            if (target.Kind == HandleKind.MethodDefinition &&
                HasEligibilityMutation(md, (MethodDefinitionHandle)target, facts, seen, depth + 1)) return true;
        }
        return false;
    }

    private static bool IsAlwaysFalse(MethodFacts method) => !method.HasHandlers && method.Il is [var zero, var ret] &&
        zero.Constant == 0 && ret.Op == OpCodes.Ret;

    private static bool TryEnergyCostProjection(MetadataReader md, MethodFacts body, int start, out int delta)
    {
        delta = 0;
        var il = body.Il;
        // Read only an unconditional, complete host cost mutation. Never run the
        // initializer, a getter on a third-party instance, or a temporary Run.
        if (body.HasHandlers || il.Length != start + 6 ||
            il[start].Op != OpCodes.Ldarg_0 || !CallsHost(md, il[start + 1], Enchantment, "get_Card") ||
            !CallsHost(md, il[start + 2], Card, "get_EnergyCost") || il[start + 3].Constant is not int value ||
            !CallsHost(md, il[start + 4], "MegaCrit.Sts2.Core.Entities.Cards.CardEnergyCost", "UpgradeBy") ||
            il[start + 5].Op != OpCodes.Ret || !HasUnambiguousSlice(body, start, start + 5)) return false;
        delta = value;
        return true;
    }
    private static bool TryKeywordChange(MetadataReader md, MethodFacts body, int start, string method,
        out CardKeyword keyword)
    {
        keyword = default;
        var il = body.Il;
        if (body.HasHandlers || il.Length < start + 5 ||
            il[start].Op != OpCodes.Ldarg_0 ||
            !CallsHost(md, il[start + 1], Enchantment, "get_Card"))
            return false;

        int argument = start + 2;
        if (method == "RemoveKeyword" && il.Length == start + 9 &&
            il[argument].Op == OpCodes.Dup &&
            (il[argument + 1].Op == OpCodes.Brtrue_S || il[argument + 1].Op == OpCodes.Brtrue) &&
            (long)il[argument + 1].End + il[argument + 1].Operand == il[argument + 4].Offset &&
            il[argument + 2].Op == OpCodes.Pop && il[argument + 3].Op == OpCodes.Ret)
            argument += 4;

        if (il.Length != argument + 3 || il[argument].Constant is not int value ||
            !CallsHost(md, il[argument + 1], "MegaCrit.Sts2.Core.Models.CardModel", method) ||
            il[argument + 2].Op != OpCodes.Ret)
            return false;

        var call = MetadataTokens.EntityHandle(il[argument + 1].Operand);
        if (call.Kind != HandleKind.MemberReference) return false;
        var signature = md.GetBlobReader(md.GetMemberReference((MemberReferenceHandle)call).Signature);
        var header = signature.ReadSignatureHeader();
        if (header.Kind != SignatureKind.Method || !header.IsInstance || header.IsGeneric ||
            signature.ReadCompressedInteger() != 1 || signature.ReadSignatureTypeCode() != SignatureTypeCode.Void ||
            signature.ReadSignatureTypeCode() != SignatureTypeCode.TypeHandle ||
            !IsHostType(md, signature.ReadTypeHandle(), "MegaCrit.Sts2.Core.Entities.Cards.CardKeyword"))
            return false;

        keyword = (CardKeyword)value;
        return keyword != default && Enum.IsDefined(keyword);
    }

    private static bool TryDefault(MetadataReader md, MethodFacts body, out int amount, out bool pure)
    {
        amount = 0;
        pure = false;
        var il = body.Il;
        if (body.HasHandlers || il.Length < 8 || il[0].Op != OpCodes.Ldarg_0 || il[4].Op != OpCodes.Ldarg_0 ||
            !CallsHost(md, il[1], Enchantment, "get_Amount") || il[2].Constant != 0 ||
            (il[3].Op != OpCodes.Bgt_S && il[3].Op != OpCodes.Bgt) ||
            (long)il[3].End + il[3].Operand != il[7].Offset || il[5].Constant is not int positive || positive <= 0 ||
            !CallsHost(md, il[6], Enchantment, "set_Amount"))
            return false;
        pure = il.Length == 8 && il[7].Op == OpCodes.Ret;
        // Later instructions may overwrite Amount or call code with side effects.
        amount = positive;
        return true;
    }

    private static void CollectNative(MetadataReader md, MethodFacts body, HashSet<string> models,
        Dictionary<string, HashSet<int>> native, Dictionary<string, HashSet<(int Min, int Max)>> ranges, HashSet<string> conditional)
    {
        var il = body.Il;
        for (int i = 1; i < il.Length; i++)
        {
            if (il[i].Op != OpCodes.Call) continue;
            // A sealed, typed template can survive an async selection in a closure
            // field. Its native clone/application retains that exact model identity.
            if (i >= 6 && CallsHost(md, il[i], CardCmd, "Enchant") &&
                il[i - 1].Op == OpCodes.Ldsfld &&
                Member(md, MetadataTokens.EntityHandle(il[i - 1].Operand)) is var literal &&
                IsBattleFrameworkType(md, literal.Item1, "System.Decimal") && literal.Item2 is "One" or "Zero" &&
                LocalIndex(il[i - 2], load: true) >= 0 && il[i - 3].Op == OpCodes.Castclass &&
                IsHostType(md, MetadataTokens.EntityHandle(il[i - 3].Operand), Enchantment) &&
                CallsHost(md, il[i - 4], "MegaCrit.Sts2.Core.Models.AbstractModel", "MutableClone") &&
                il[i - 5].Op == OpCodes.Ldfld &&
                MetadataTokens.EntityHandle(il[i - 5].Operand) is { Kind: HandleKind.FieldDefinition } typedField &&
                HasUnambiguousSlice(body, i - 5, i))
            {
                var fieldSig = md.GetBlobReader(md.GetFieldDefinition((FieldDefinitionHandle)typedField).Signature);
                if (fieldSig.ReadSignatureHeader().Kind == SignatureKind.Field &&
                    fieldSig.ReadSignatureTypeCode() == SignatureTypeCode.TypeHandle &&
                    fieldSig.ReadTypeHandle() is { Kind: HandleKind.TypeDefinition } concrete &&
                    (md.GetTypeDefinition((TypeDefinitionHandle)concrete).Attributes & TypeAttributes.Sealed) != 0 &&
                    models.Contains(TypeName(md, concrete)))
                {
                    string exactModel = TypeName(md, concrete);
                    if (!native.TryGetValue(exactModel, out var inputs)) native.Add(exactModel, inputs = []);
                    inputs.Add(literal.Item2 == "One" ? 1 : 0);
                }
            }
            var handle = MetadataTokens.EntityHandle(il[i].Operand);
            if (handle.Kind != HandleKind.MethodSpecification) continue;
            var spec = md.GetMethodSpecification((MethodSpecificationHandle)handle);
            var (owner, name) = Member(md, spec.Method);
            if (name != "Enchant" || !IsHostType(md, owner, CardCmd)) continue;
            var signature = md.GetBlobReader(spec.Signature);
            if (signature.ReadByte() != 0x0a || signature.ReadCompressedInteger() != 1 || signature.ReadByte() != 0x12)
                continue;
            string model = TypeName(md, signature.ReadTypeHandle());
            if (!models.Contains(model)) continue;

            // A branch that selects a card or cancels acquisition need not select the input.
            // A fixed literal must still feed this call directly, with no alternative incoming edge.
            int? amount = null;
            int first = i - 1;
            var (amountOwner, amountName) = il[first].Op == OpCodes.Ldsfld || IsCall(il[first]) || il[first].Op == OpCodes.Newobj
                ? Member(md, MetadataTokens.EntityHandle(il[first].Operand)) : default;
            if (TypeName(md, amountOwner) == "System.Decimal")
            {
                if (il[first].Op == OpCodes.Ldsfld)
                    amount = amountName switch { "Zero" => 0, "One" => 1, _ => null };
                else if (first > 0 && (amountName == "op_Implicit" || amountName == ".ctor") &&
                    IsSingleInt32Parameter(md, MetadataTokens.EntityHandle(il[first].Operand)))
                    amount = il[--first].Constant;
            }
            if (amount is null && i >= 5 && amountName == "op_Implicit" &&
                TypeName(md, amountOwner) == "System.Decimal" &&
                IsSingleInt32Parameter(md, MetadataTokens.EntityHandle(il[i - 1].Operand)) &&
                CallsHost(md, il[i - 2], "MegaCrit.Sts2.Core.Random.Rng", "NextInt") &&
                il[i - 4].Constant is int min && min >= 0 &&
                il[i - 3].Constant is int maxExclusive && maxExclusive > min &&
                HasUnambiguousSlice(body, i - 4, i))
            {
                if (body.HasHandlers || il.Take(i).Any(x => x.Op.FlowControl == FlowControl.Cond_Branch))
                    conditional.Add(model);
                if (!ranges.TryGetValue(model, out var intervals)) ranges.Add(model, intervals = []);
                intervals.Add((min, maxExclusive - 1));
                continue;
            }
            if (amount is null or < 0 || !HasUnambiguousSlice(body, first, i))
            {
                conditional.Add(model);
                continue;
            }
            if (!native.TryGetValue(model, out var amounts)) native.Add(model, amounts = []);
            amounts.Add(amount.Value);
        }
    }

    private static void CollectPool(MetadataReader md, MethodFacts body, HashSet<string> models,
        Dictionary<string, HashSet<int>> native)
    {
        var il = body.Il;
        if (body.HasHandlers || il.Length < 11 || il[0].Constant is not int count || count <= 0 ||
            il[1].Op != OpCodes.Newarr || il[^1].Op != OpCodes.Ret) return;

        var element = MetadataTokens.EntityHandle(il[1].Operand);
        var records = new List<(string Model, int Amount)>();
        int i = 2;
        for (int row = 0; row < count; row++)
        {
            if (i + 7 >= il.Length || il[i].Op != OpCodes.Dup || il[i + 1].Constant != row ||
                !IsCall(il[i + 2]) || il[i + 3].Constant is not int amount || amount < 0 ||
                il[i + 4].Constant is null)
                return;
            var handle = MetadataTokens.EntityHandle(il[i + 2].Operand);
            if (handle.Kind != HandleKind.MethodSpecification) return;
            var generic = md.GetMethodSpecification((MethodSpecificationHandle)handle);
            var (owner, name) = Member(md, generic.Method);
            if (name != "Enchantment" || !IsHostType(md, owner, "MegaCrit.Sts2.Core.Models.ModelDb")) return;
            var signature = md.GetBlobReader(generic.Signature);
            if (signature.ReadByte() != 0x0a || signature.ReadCompressedInteger() != 1 || signature.ReadByte() != 0x12)
                return;
            string model = TypeName(md, signature.ReadTypeHandle());

            int filter = i + 5;
            int ctor = filter + 1;
            if (il[filter].Op != OpCodes.Ldnull)
            {
                // Cached delegate creation is recorded as an unresolved pool condition.
                if (filter + 9 >= il.Length || il[filter].Op != OpCodes.Ldsfld ||
                    il[filter + 1].Op != OpCodes.Dup || il[filter + 2].Op != OpCodes.Brtrue_S ||
                    il[filter + 3].Op != OpCodes.Pop || il[filter + 4].Op != OpCodes.Ldsfld ||
                    il[filter + 5].Op != OpCodes.Ldftn || il[filter + 6].Op != OpCodes.Newobj ||
                    il[filter + 7].Op != OpCodes.Dup || il[filter + 8].Op != OpCodes.Stsfld ||
                    il[filter].Operand != il[filter + 8].Operand) return;
                ctor = filter + 9;
                if (il[filter + 2].End + il[filter + 2].Operand != il[ctor].Offset) return;
            }
            if (ctor + 1 >= il.Length || il[ctor].Op != OpCodes.Newobj ||
                il[ctor + 1].Op != OpCodes.Stelem_Ref ||
                !IsPoolEntry(md, MetadataTokens.EntityHandle(il[ctor].Operand), element)) return;
            records.Add((model, amount));
            i = ctor + 2;
        }
        if (i != il.Length - 1) return;
        foreach (var (model, amount) in records)
        {
            if (!models.Contains(model)) continue;
            if (!native.TryGetValue(model, out var amounts)) native.Add(model, amounts = []);
            amounts.Add(amount);
        }
    }

    private static bool IsPoolEntry(MetadataReader md, EntityHandle handle, EntityHandle expectedOwner)
    {
        if (handle.Kind != HandleKind.MethodDefinition) return false;
        var ctor = md.GetMethodDefinition((MethodDefinitionHandle)handle);
        if (ctor.GetDeclaringType() != expectedOwner || md.GetString(ctor.Name) != ".ctor") return false;
        var sig = md.GetBlobReader(ctor.Signature);
        return !sig.ReadSignatureHeader().IsGeneric && sig.ReadCompressedInteger() == 4 &&
            sig.ReadSignatureTypeCode() == SignatureTypeCode.Void && sig.ReadSignatureTypeCode() == SignatureTypeCode.TypeHandle &&
            IsHostType(md, sig.ReadTypeHandle(), Enchantment) && sig.ReadSignatureTypeCode() == SignatureTypeCode.Int32 &&
            ctor.GetParameters().Select(md.GetParameter).Any(parameter => parameter.SequenceNumber == 2 &&
                md.GetString(parameter.Name).Equals("amount", StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsSingleInt32Parameter(MetadataReader md, EntityHandle handle)
    {
        if (handle.Kind != HandleKind.MemberReference) return false;
        var signature = md.GetBlobReader(md.GetMemberReference((MemberReferenceHandle)handle).Signature);
        if (signature.ReadSignatureHeader().IsGeneric || signature.ReadCompressedInteger() != 1) return false;
        var returnCode = signature.ReadSignatureTypeCode();
        if (returnCode == SignatureTypeCode.TypeHandle) _ = signature.ReadTypeHandle();
        return signature.RemainingBytes == 1 && signature.ReadSignatureTypeCode() == SignatureTypeCode.Int32;
    }

    private static bool HasUnambiguousSlice(MethodFacts body, int start, int end)
    {
        // A single producer within the same basic block is sufficient for this narrow pattern.
        // Reject incoming branch/switch targets and exception entries inside it.
        int low = body.Il[start].Offset;
        int high = body.Il[end].Offset;
        if (body.ExceptionEntries.Any(entry => entry > low && entry <= high)) return false;
        foreach (var instruction in body.Il)
        {
            if (instruction.Op.OperandType == OperandType.InlineSwitch)
            {
                if (instruction.SwitchTargets is null || instruction.SwitchTargets.Any(target => target > low && target <= high)) return false;
                continue;
            }
            if (instruction.Op.OperandType is not (OperandType.ShortInlineBrTarget or OperandType.InlineBrTarget)) continue;
            long target = (long)instruction.End + instruction.Operand;
            if (target > low && target <= high) return false;
        }
        return true;
    }

    private static bool HasSavedProperty(MetadataReader md, CustomAttributeHandleCollection attributes) =>
        attributes.Any(handle =>
        {
            var (owner, _) = Member(md, md.GetCustomAttribute(handle).Constructor);
            return TypeName(md, owner).EndsWith(".SavedPropertyAttribute", StringComparison.Ordinal);
        });

    private static bool IsCall(Instruction i) => i.Op == OpCodes.Call || i.Op == OpCodes.Callvirt;

    private static bool CallsHost(MetadataReader md, Instruction ins, string type, string method)
    {
        if (!IsCall(ins)) return false;
        var (owner, name) = Member(md, MetadataTokens.EntityHandle(ins.Operand));
        return name == method && IsHostType(md, owner, type);
    }

    private static bool IsHostType(MetadataReader md, EntityHandle handle, string name)
    {
        if (handle.Kind != HandleKind.TypeReference || TypeName(md, handle) != name) return false;
        var scope = md.GetTypeReference((TypeReferenceHandle)handle).ResolutionScope;
        return scope.Kind == HandleKind.AssemblyReference &&
            md.GetString(md.GetAssemblyReference((AssemblyReferenceHandle)scope).Name) == "sts2";
    }

    private static (EntityHandle Owner, string? Name) Member(MetadataReader md, EntityHandle member)
    {
        if (member.Kind == HandleKind.MethodSpecification)
            member = md.GetMethodSpecification((MethodSpecificationHandle)member).Method;
        if (member.Kind == HandleKind.MemberReference)
        {
            var reference = md.GetMemberReference((MemberReferenceHandle)member);
            return (reference.Parent, md.GetString(reference.Name));
        }
        if (member.Kind == HandleKind.MethodDefinition)
        {
            var method = md.GetMethodDefinition((MethodDefinitionHandle)member);
            return (method.GetDeclaringType(), md.GetString(method.Name));
        }
        return default;
    }

    private static string TypeName(MetadataReader md, EntityHandle handle)
    {
        if (handle.IsNil) return string.Empty;
        if (handle.Kind == HandleKind.TypeReference)
        {
            var type = md.GetTypeReference((TypeReferenceHandle)handle);
            return Join(md.GetString(type.Namespace), md.GetString(type.Name));
        }
        if (handle.Kind == HandleKind.TypeDefinition)
        {
            var type = md.GetTypeDefinition((TypeDefinitionHandle)handle);
            var parent = type.GetDeclaringType();
            return parent.IsNil ? Join(md.GetString(type.Namespace), md.GetString(type.Name))
                : TypeName(md, parent) + "+" + md.GetString(type.Name);
        }
        return string.Empty;
    }

    private static string Join(string space, string name) => space.Length == 0 ? name : space + "." + name;

    internal static ModelEvidence Unknown(string diagnostic) =>
        new([ParameterRule.Unknown], ModelBehavior.ConditionsUnknown, ModelAdmission.AwaitingValidation, [diagnostic], AnalysisComplete: false);

    private static AssemblyEvidence Incomplete(IEnumerable<string> models, string reason) =>
        new(false, models.ToDictionary(model => model, _ => Unknown(reason), StringComparer.Ordinal));
}





