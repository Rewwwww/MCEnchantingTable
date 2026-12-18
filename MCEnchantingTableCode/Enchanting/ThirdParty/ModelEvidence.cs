namespace MCEnchantingTable.MCEnchantingTableCode.Enchanting.ThirdParty;

internal enum ModelOrigin { VanillaPool, OtherVanilla, ThirdParty, Unknown }
internal enum ParameterKind { Unknown, NativeFixed, NativeDiscrete, NativeRange, ModelDefault, FixedEffectProvisional, ReviewedFixed }
internal enum ParameterConfidence { Unknown, Partial, Ambiguous, Observed }
internal enum ModelAdmission { AwaitingValidation, Unsupported, VerifiedContract }

[Flags]
internal enum ModelBehavior
{
    None = 0,
    DirectAmount = 1,
    IndirectAmount = 2,
    DisplayOrRecordAmount = 4,
    DynamicVariables = 8,
    NoEffectReadObserved = 16,
    DefaultOnly = 32,
    SpecialInitialization = 64,
    SavedState = 128,
    ExternalBehavior = 256,
    ConditionsUnknown = 512,
    EligibilityUnverified = 1024,
    UnresolvedLifecycle = 2048,
    LifecycleBudgetExceeded = 4096,
    StandardScalarSave = 8192,
    LifecycleDynamicVariables = 16384,
    CustomPresentation = 32768,
    EligibilityStateWrite = 65536,
    EligibilitySideEffect = 131072
}

internal sealed record ParameterCondition(string Description);
internal sealed record ParameterChoice(int Input, int? ExpectedEffective, int? Weight = null);

internal sealed record ParameterRule(
    ParameterKind Kind,
    ParameterConfidence Confidence,
    ParameterChoice[] Choices,
    int? Minimum = null,
    int? Maximum = null,
    bool Uniform = false,
    ParameterCondition? Condition = null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool DynamicResult { get; init; }
    internal bool RequiresExactResult => !DynamicResult && Kind is ParameterKind.ModelDefault or ParameterKind.ReviewedFixed;
    internal const int PacketMax = ushort.MaxValue;
    internal static bool FitsPacket(int value) => value is >= 0 and <= PacketMax;
    internal bool NetworkRepresentable() => Kind == ParameterKind.NativeRange
        ? Minimum is >= 0 && Maximum is <= PacketMax && Maximum >= Minimum
        : Choices.Length != 0 && Choices.All(c => FitsPacket(c.Input) && FitsPacket(c.ExpectedEffective ?? c.Input));

    internal static ParameterRule Unknown => new(ParameterKind.Unknown, ParameterConfidence.Unknown, []);
}

internal sealed record ModelEvidence(
    ParameterRule[] Rules, ModelBehavior Behavior, ModelAdmission Admission, string[] Diagnostics, bool AnalysisComplete = true,
    MegaCrit.Sts2.Core.Entities.Cards.CardKeyword? AddedKeyword = null, int? EnergyCostDelta = null,
    MegaCrit.Sts2.Core.Entities.Cards.CardKeyword[]? AddedKeywords = null,
    MegaCrit.Sts2.Core.Entities.Cards.CardKeyword[]? RemovedKeywords = null);

internal sealed record ModelIdentity(
    string Id, string TypeName, ModelOrigin Origin, string? ModId, string? ModVersion, string AssemblyIdentity,
    ulong? WorkshopItemId = null, bool SourceReady = false, Guid ModuleVersionId = default);

internal sealed record CatalogEntry(ModelIdentity Identity, ModelEvidence Evidence)
{
    // Reviewed evidence is supplied by trusted code, never restored from the scanner cache.
    internal ReviewedBehavior? Reviewed { get; init; }
    internal string? LoadedEnvironment { get; init; }
    internal ReviewedBehavior? ApplicableReview => Reviewed is { } review &&
        review.AppliesTo(Identity, LoadedEnvironment) ? review : null;
    internal bool DefaultEnabled => ApplicableReview?.Supplement is null && !KnownRuntimeIssues.RequiresOptIn(Identity);
    internal IReadOnlyList<ParameterRule> CandidateRules => ApplicableReview is { } review &&
        Evidence.Rules.All(rule => rule.Kind is ParameterKind.Unknown or ParameterKind.FixedEffectProvisional)
        ? [review.Rule] : Evidence.Rules;
}

internal static class ModelOrigins
{
    internal static ModelOrigin Classify(bool baseGame, bool vanillaPool, string? associatedMod) =>
        baseGame ? vanillaPool ? ModelOrigin.VanillaPool : ModelOrigin.OtherVanilla
            : string.IsNullOrWhiteSpace(associatedMod) ? ModelOrigin.Unknown : ModelOrigin.ThirdParty;

    internal static CatalogEntry[] Order(IEnumerable<CatalogEntry> entries) => entries
        .OrderBy(entry => entry.Identity.Id, StringComparer.Ordinal)
        .ThenBy(entry => entry.Identity.ModId, StringComparer.Ordinal)
        .ThenBy(entry => entry.Identity.TypeName, StringComparer.Ordinal)
        .ToArray();
}


