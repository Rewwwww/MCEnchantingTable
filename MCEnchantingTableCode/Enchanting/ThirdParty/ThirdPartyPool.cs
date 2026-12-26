using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;

namespace MCEnchantingTable.MCEnchantingTableCode.Enchanting.ThirdParty;

// This development snapshot is supplied explicitly to one isolated session.
internal sealed record ThirdPartySettings(bool Enabled = true, double PerBook = 0.04, int Cap = 15,
    double Decay = 0.5, int Slots = 7, Dictionary<string, bool>? Sources = null,
    Dictionary<string, int>? Models = null)
{
    [JsonInclude]
    internal Dictionary<string, bool>? EnabledModels { get; init; }
    [JsonInclude]
    internal bool ResolvedModelStates { get; init; }
    internal static string Key(ModelIdentity identity) => $"{identity.ModId!.Length}:{identity.ModId}{identity.Id}";

    internal bool Allows(ModelIdentity identity, int slot, bool defaultEnabled = true) =>
        (Slots & (1 << slot)) != 0 &&
        (Sources?.GetValueOrDefault(identity.ModId!, true) ?? true) &&
        (EnabledModels?.GetValueOrDefault(Key(identity), ResolvedModelStates || defaultEnabled) ??
            (ResolvedModelStates || defaultEnabled)) &&
        ((Models?.GetValueOrDefault(Key(identity), Models.GetValueOrDefault(identity.Id, 7)) ?? 7) & (1 << slot)) != 0;
}

internal enum CallContractStatus { Eligible, EligibleWithDiagnostics, CardIneligible, EvidenceMissing, Unsupported }

internal static class AutomaticContract
{
    internal static CallContractStatus Status(CatalogEntry entry, EnchantmentModel canonical, ParameterRule rule,
        CardModel? card = null)
    {
        if (entry.Evidence.Admission == ModelAdmission.Unsupported) return CallContractStatus.Unsupported;
        if (Reject(entry, canonical, rule) is not null) return CallContractStatus.EvidenceMissing;
        if (card is not null && ThirdPartyCandidate.CheckStandardCard(canonical, card, isolate: entry.Evidence.Behavior.HasFlag(ModelBehavior.EligibilityStateWrite)) is not null)
            return CallContractStatus.CardIneligible;
        return entry.Evidence.Behavior.HasFlag(ModelBehavior.ExternalBehavior) ||
            (entry.Evidence.Behavior.HasFlag(ModelBehavior.SavedState) && !entry.Evidence.Behavior.HasFlag(ModelBehavior.StandardScalarSave)) || !entry.Evidence.AnalysisComplete
            ? CallContractStatus.EligibleWithDiagnostics : CallContractStatus.Eligible;
    }

    internal static string? Reject(CatalogEntry entry, EnchantmentModel canonical, ParameterRule rule) =>
        Rejections(entry, canonical, rule).FirstOrDefault();

    internal static IEnumerable<string> Rejections(CatalogEntry entry, EnchantmentModel canonical, ParameterRule rule)
    {
        if (canonical.IsMutable || canonical.Id.ToString() != entry.Identity.Id)
            yield return "ModelIdentityOrOriginUnsupported";
        foreach (var reason in Rejections(entry, canonical.GetType(), rule))
            yield return reason;
    }

#if ENCHANT_TESTS
    internal static IEnumerable<string> Rejections(CatalogEntry entry, Type type, ParameterRule rule, bool isolatedParameterTrial = false)
#else
    private static IEnumerable<string> Rejections(CatalogEntry entry, Type type, ParameterRule rule)
#endif
    {
        if (type.FullName != entry.Identity.TypeName || type.Assembly.FullName != entry.Identity.AssemblyIdentity ||
            type.Module.ModuleVersionId != entry.Identity.ModuleVersionId ||
            entry.Identity.Origin != ModelOrigin.ThirdParty || string.IsNullOrWhiteSpace(entry.Identity.ModId) ||
            entry.Evidence.Admission == ModelAdmission.Unsupported)
            yield return "ModelIdentityOrOriginUnsupported";
        if (!entry.Identity.SourceReady) yield return "SourceInitializationUnverified";
        bool reviewedInput = entry.ApplicableReview?.Covers(rule) == true &&
            entry.Evidence.Rules.All(r => r.Kind is ParameterKind.Unknown or ParameterKind.FixedEffectProvisional);
        if (!reviewedInput && !entry.Evidence.Rules.Contains(rule)) yield return "RuleNotInModelEvidence";
        if (rule.Confidence == ParameterConfidence.Ambiguous) yield return "AmbiguousParameters";
        if (entry.Evidence.Behavior.HasFlag(ModelBehavior.EligibilitySideEffect))
            yield return "EligibilityWritesState";
        // An opaque effect/helper or a native clone override is diagnostic, not a
        // demonstrated failure of standard application. Native eligibility is checked
        // for the actual card; identity, source readiness, inputs and save protection remain.
#if ENCHANT_TESTS
        if (isolatedParameterTrial) yield break;
#endif
        if (!reviewedInput && RejectParameter(entry, rule) is { } parameterReason)
            yield return parameterReason;
    }

    private static string? RejectParameter(CatalogEntry entry, ParameterRule rule)
    {
        if (rule.Kind == ParameterKind.ModelDefault)
            return entry.Evidence.Behavior.HasFlag(ModelBehavior.DefaultOnly) &&
                rule.Choices is [var choice] && choice.ExpectedEffective is int effective &&
                ThirdPartyCandidate.Matches(rule, choice.Input, effective) ? null : "DefaultInitializationUnverified";
        if (rule.Condition is not null) return "UnresolvedParameterCondition";
        if (rule.Kind is ParameterKind.NativeFixed or ParameterKind.NativeDiscrete or ParameterKind.NativeRange)
        {
            if (rule.Confidence != ParameterConfidence.Observed &&
                !(rule.Kind == ParameterKind.NativeFixed && rule.Confidence == ParameterConfidence.Partial &&
                  rule.Choices is [{ Input: >= 0 }] && rule.Minimum is null && rule.Maximum is null))
                return "PartialNativeEvidence";
            if (rule.Choices.Any(c => c.Input == 0) && entry.Evidence.Rules.Any(r =>
                r.Kind == ParameterKind.ModelDefault && r.Choices.Any(c => c.Input == 0 && c.ExpectedEffective > 0)))
                return "NativeInputRequiresEffectiveAmountMapping";
            // A verified nonpositive default cannot replace a strictly positive native input.
            if (entry.Evidence.Behavior.HasFlag(ModelBehavior.DefaultOnly) &&
                (rule.Kind == ParameterKind.NativeRange ? rule.Minimum is not > 0 : rule.Choices.Any(c => c.Input <= 0)))
                return "EffectiveAmountUnresolved";
            return rule.Kind == ParameterKind.NativeRange
                ? rule is { Minimum: >= 0, Maximum: int max, Uniform: true } && max >= rule.Minimum ? null : "InvalidRange"
                : rule.Choices.Length > 0 && rule.Choices.All(c => c.Weight is null or > 0 &&
                    (c.ExpectedEffective is null || c.ExpectedEffective == c.Input) &&
                    ThirdPartyCandidate.Matches(rule, c.Input, c.Input)) &&
                    rule.Choices.Select(c => c.Input).Distinct().Count() == rule.Choices.Length ? null : "InvalidChoices";
        }
        // Unlike documented parameters, inference requires a completed Amount scan.
        // Opacity in ordinary effects is diagnostic once the fixed call shape is proven.
        if (rule.Kind == ParameterKind.FixedEffectProvisional && entry.Evidence.AnalysisComplete &&
            entry.Evidence.Rules.All(r => r.Kind is ParameterKind.FixedEffectProvisional or ParameterKind.Unknown) &&
            (entry.Evidence.Behavior & (ModelBehavior.NoEffectReadObserved | ModelBehavior.DirectAmount |
                ModelBehavior.IndirectAmount | ModelBehavior.LifecycleDynamicVariables)) ==
                ModelBehavior.NoEffectReadObserved &&
            rule.Choices is [{ Input: 1, ExpectedEffective: 1 }])
            return null;
        return "ParameterEvidenceInsufficient";
    }
}

internal sealed class ThirdPartyPool
{
    private sealed record EligibleModel(CatalogEntry Entry, EnchantmentModel Canonical, ParameterRule Rule);
    private readonly EligibleModel[] _models;
    private readonly ThirdPartySettings _settings;

    internal ThirdPartyPool(IEnumerable<CatalogEntry> entries, ThirdPartySettings settings)
        : this(entries, settings, null) { }

    // Only the settings page requests diagnostics. Never re-run model checks for a tooltip.
    internal ThirdPartyPool(IEnumerable<CatalogEntry> entries, ThirdPartySettings settings,
        Dictionary<ModelIdentity, string>? rejected)
    {
        _settings = settings with
        {
            Sources = settings.Sources is null ? null : new(settings.Sources, StringComparer.Ordinal),
            Models = settings.Models is null ? null : new(settings.Models, StringComparer.Ordinal),
            EnabledModels = settings.EnabledModels is null ? null : new(settings.EnabledModels, StringComparer.Ordinal)
        };
        // Keep the frozen header for saves and peers without touching the model registry.
        if (!settings.Enabled)
        {
            _models = [];
            return;
        }
        var registered = Unique(ModelDb.All.OfType<EnchantmentModel>(), model => model.Id.ToString())
            .ToDictionary(model => model.Id.ToString(), StringComparer.Ordinal);
        var result = new List<EligibleModel>();
        foreach (var entry in Unique(ModelOrigins.Order(entries), e => e.Identity.Id))
        {
            if (entry.Identity.Origin != ModelOrigin.ThirdParty || !registered.TryGetValue(entry.Identity.Id, out var canonical))
                continue;
            try
            {
                if (canonical.IsMock)
                {
                    rejected?.TryAdd(entry.Identity, "MockModel");
                    continue;
                }
            }
            catch (Exception e) { MainFile.Logger.Warn($"Cannot classify {entry.Identity.Id}: {e.Message}"); continue; }
            var native = entry.Evidence.Rules.Where(r => r.Kind is ParameterKind.NativeFixed or ParameterKind.NativeDiscrete or ParameterKind.NativeRange).ToArray();
            var defaults = entry.Evidence.Rules.Where(r => r.Kind == ParameterKind.ModelDefault &&
                AutomaticContract.Reject(entry, canonical, r) is null).ToArray();
            var rules = defaults.Length != 0 ? defaults : native.Length != 0 ? native : entry.CandidateRules;
            // Deduplicate equivalent observations only. A discrete set must come from one proven distribution.
            var distinct = rules.DistinctBy(r => JsonSerializer.Serialize(r)).Take(2).ToArray();
            if (distinct is not [var rule])
            {
                rejected?.TryAdd(entry.Identity, distinct.Length == 0 ? "MissingRule" : "AmbiguousParameters");
                continue;
            }
            var reason = AutomaticContract.Reject(entry, canonical, rule);
            if (reason is null)
                result.Add(new(entry, canonical, rule with { Choices = rule.Choices.OrderBy(choice => choice.Input).ToArray() }));
            else rejected?.TryAdd(entry.Identity, reason);
        }
        _models = result.ToArray();
    }

    internal static IEnumerable<T> Unique<T>(IEnumerable<T> source, Func<T, string> key)
    {
        foreach (var group in source.GroupBy(key, StringComparer.Ordinal))
            if (group.Count() == 1) yield return group.First();
            else MainFile.Logger.Warn($"Ambiguous enchantment identity {group.Key} excluded.");
    }

    internal string Digest => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
    {
        EvidenceCache.RuleVersion, HostModule = typeof(EnchantmentModel).Module.ModuleVersionId,
        _settings.Enabled, _settings.PerBook, _settings.Cap, _settings.Decay, _settings.Slots,
        Sources = _settings.Sources?.OrderBy(item => item.Key, StringComparer.Ordinal),
        Models = _settings.Models?.OrderBy(item => item.Key, StringComparer.Ordinal),
        EnabledModels = _settings.EnabledModels?.OrderBy(item => item.Key, StringComparer.Ordinal),
        Entries = _models.Select(m => new { m.Entry.Identity, m.Rule })
    })));
    // Keep the property order of schema 1. Its digest authenticates the saved bytes,
    // never the set of assemblies installed when the player chooses Continue.
    internal sealed record Member(string Id, string ModId, string TypeName, string AssemblyIdentity,
        Guid ModuleVersionId, int[] Slots, CardContractScope? Scope, string? ReviewEnvironment, ParameterRule Rule);
    internal sealed record DirectorySnapshot(int RuleVersion, Guid HostModule, bool Enabled, double PerBook,
        int Cap, double Decay, Member[] Entries);

    private DirectorySnapshot DirectoryData() => new(EvidenceCache.RuleVersion,
        typeof(EnchantmentModel).Module.ModuleVersionId, _settings.Enabled, _settings.PerBook, _settings.Cap,
        _settings.Decay, _models.Select(m => new Member(m.Entry.Identity.Id, m.Entry.Identity.ModId!,
            m.Entry.Identity.TypeName, m.Entry.Identity.AssemblyIdentity, m.Entry.Identity.ModuleVersionId,
            Enumerable.Range(0, 3).Where(i => _settings.Allows(m.Entry.Identity, i, m.Entry.DefaultEnabled)).ToArray(),
            null, m.Entry.ApplicableReview?.Environment, m.Rule))
            .Where(m => _settings.Enabled && m.Slots.Length != 0).ToArray());

    internal string EffectiveDirectory => JsonSerializer.Serialize(DirectoryData());
    internal static string HashDirectory(string json) =>
        Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(json)));
    internal string EffectiveDigest => HashDirectory(EffectiveDirectory);

    private ThirdPartyPool(ThirdPartyPool current, HashSet<string> allowed)
    {
        _settings = current._settings;
        _models = current._models.Where(m => allowed.Contains(m.Entry.Identity.Id)).ToArray();
    }

    // Do not clip a range or reweight a distribution to make it fit a packet.
    internal ThirdPartyPool ForNetwork() => new(this, _models.Where(m => m.Rule.NetworkRepresentable())
        .Select(m => m.Entry.Identity.Id).ToHashSet(StringComparer.Ordinal));

    internal ThirdPartyPool RestoreDirectory(string json, int version, bool multiplayer)
    {
        var saved = JsonSerializer.Deserialize<DirectorySnapshot>(json)
            ?? throw new InvalidDataException("Missing frozen directory.");
        var now = DirectoryData();
        if (saved.RuleVersion != version || saved.HostModule != now.HostModule ||
            saved.Enabled != now.Enabled || saved.PerBook != now.PerBook || saved.Cap != now.Cap ||
            saved.Decay != now.Decay || saved.Entries is null || (!saved.Enabled && saved.Entries.Length != 0))
            throw new InvalidDataException("Invalid frozen directory header.");
        var available = now.Entries.ToDictionary(e => e.Id, StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var retained = new HashSet<string>(StringComparer.Ordinal);
        foreach (var old in saved.Entries)
        {
            if (old is null || string.IsNullOrWhiteSpace(old.Id) || !seen.Add(old.Id) ||
                string.IsNullOrWhiteSpace(old.ModId) || old.Rule is null || old.Slots is not { Length: > 0 and <= 3 } ||
                old.Slots.Any(i => i is < 0 or > 2) || old.Slots.Distinct().Count() != old.Slots.Length)
                throw new InvalidDataException("Invalid frozen model.");
            // Bind only current, independently admitted contracts. Never deserialize a callable model from a save.
            if (available.TryGetValue(old.Id, out var live) && live.ModId == old.ModId &&
                live.TypeName == old.TypeName && live.AssemblyIdentity == old.AssemblyIdentity &&
                (!multiplayer || live.ModuleVersionId == old.ModuleVersionId) &&
                live.Scope == old.Scope && live.ReviewEnvironment == old.ReviewEnvironment &&
                live.Slots.SequenceEqual(old.Slots) && JsonSerializer.Serialize(live.Rule) == JsonSerializer.Serialize(old.Rule))
                retained.Add(live.Id);
            else if (multiplayer)
                throw new InvalidDataException($"Cannot agree on saved multiplayer contract {old.Id}.");
            else MainFile.Logger.Warn($"Pausing unavailable frozen enchantment {old.Id} for this run.");
        }
        return new ThirdPartyPool(this, retained);
    }

    internal ThirdPartySettings FrozenSettings => _settings;

    internal ParameterRule? RuleForDisplay(ModelIdentity identity) =>
        _models.FirstOrDefault(m => m.Entry.Identity == identity)?.Rule;

    internal int Count => _models.Length;
    internal bool Contains(ModelIdentity identity) => _models.Any(model => model.Entry.Identity == identity);

    internal ThirdPartyCandidate? ResolveFrozenCandidate(CardModel card, int books, int slot,
        string modelId, string source, int input, int effective)
    {
        if (Probability(_settings, books, 0) <= 0 || slot is < 0 or > 2) return null;
        var model = _models.FirstOrDefault(entry => entry.Entry.Identity.Id == modelId &&
            entry.Entry.Identity.ModId == source);
        if (model is null || !_settings.Allows(model.Entry.Identity, slot, model.Entry.DefaultEnabled) ||
            !ThirdPartyCandidate.Matches(model.Rule, input, effective) ||
            CheckCard(model, card) is not null ||
            (input <= 0 && AttachedEnchantments.RequiresPositiveInput(card))) return null;
        return Freeze(model, input, effective);
    }

    internal static double Probability(ThirdPartySettings settings, int books, int successes) =>
        settings.Enabled && double.IsFinite(settings.PerBook) && double.IsFinite(settings.Decay)
            ? Math.Clamp(Math.Min(Math.Max(0, books), Math.Max(0, settings.Cap)) * settings.PerBook, 0, 1) *
              Math.Pow(1 - Math.Clamp(settings.Decay, 0, 1), successes)
            : 0;

    internal bool HasCandidate(CardModel card, int books, int slot,
        Func<ThirdPartyCandidate, bool>? preview) =>
        Probability(_settings, books, 0) > 0 && slot is >= 0 and <= 2 &&
        LegalModels(card, slot, null, preview).Any();

    private IEnumerable<EligibleModel> LegalModels(CardModel card, int slot, ISet<string>? selected,
        Func<ThirdPartyCandidate, bool>? preview) =>
        _models.Where(model => selected?.Contains(model.Entry.Identity.Id) != true &&
            _settings.Allows(model.Entry.Identity, slot, model.Entry.DefaultEnabled) &&
            CheckCard(model, card) is null &&
            (!AttachedEnchantments.RequiresPositiveInput(card) ||
                (model.Rule.Kind == ParameterKind.NativeRange ? model.Rule.Maximum > 0 :
                    model.Rule.Choices.Any(choice => choice.Input > 0))) &&
            (preview is null || model.Rule.Kind == ParameterKind.NativeRange ||
                model.Rule.Choices.All(choice => preview(Freeze(model, choice.Input,
                    choice.ExpectedEffective ?? choice.Input)))));

    internal ThirdPartyCandidate? TryRoll(CardModel card, int books, int slot, int successes,
        ISet<string> selected, Rng rng, bool hasVanilla = true,
        Func<ThirdPartyCandidate, bool>? preview = null)
    {
        if (Probability(_settings, books, 0) <= 0 || slot is < 0 or > 2) return null;
        var legal = LegalModels(card, slot, selected, preview).ToArray();
        if (legal.Length == 0) return null;
        if (hasVanilla)
        {
            double probability = Probability(_settings, books, successes);
            if (probability <= 0 || rng.NextDouble() >= probability) return null;
        }
        var model = legal[rng.NextInt(legal.Length)];
        var (input, effective) = RollParameter(model.Rule, rng);
        // Preserve the original roll for mixed ranges. Never re-roll or rewrite an invalid input.
        if (input <= 0 && AttachedEnchantments.RequiresPositiveInput(card)) return null;
        var candidate = Freeze(model, input, effective);
        return model.Rule.Kind != ParameterKind.NativeRange || preview is null || preview(candidate) ? candidate : null;
    }

    private static ThirdPartyCandidate Freeze(EligibleModel model, int input, int effective) =>
        ThirdPartyCandidate.FreezeAutomatic(model.Entry, model.Canonical, model.Rule, input, effective);

    private static string? CheckCard(EligibleModel model, CardModel card) =>
        ThirdPartyCandidate.CheckStandardCard(model.Canonical, card, isolate: model.Entry.Evidence.Behavior.HasFlag(ModelBehavior.EligibilityStateWrite));

    private static (int Input, int Effective) RollParameter(ParameterRule rule, Rng rng)
    {
        if (rule.Kind == ParameterKind.NativeRange)
        {
            int value = (int)rng.NextUnsignedLong((ulong)rule.Minimum!.Value, (ulong)rule.Maximum!.Value + 1);
            return (value, value);
        }
        var choices = rule.Choices;
        if (choices.Length == 1) return (choices[0].Input, choices[0].ExpectedEffective ?? choices[0].Input);
        ulong roll = rng.NextUnsignedLong((ulong)choices.Sum(c => (long)(c.Weight ?? 1)));
        foreach (var choice in choices)
        {
            ulong weight = (ulong)(choice.Weight ?? 1);
            if (roll < weight) return (choice.Input, choice.ExpectedEffective ?? choice.Input);
            roll -= weight;
        }
        throw new InvalidOperationException("Third-party parameter distribution was invalid.");
    }
}


