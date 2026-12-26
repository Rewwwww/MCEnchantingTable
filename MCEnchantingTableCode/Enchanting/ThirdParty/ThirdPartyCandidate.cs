using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;

namespace MCEnchantingTable.MCEnchantingTableCode.Enchanting.ThirdParty;

internal enum ThirdPartyQualification
{
    Rejected,
#if ENCHANT_TESTS
    DevelopmentOnly, VerifiedContract,
#endif
    AutomaticContract = 3
}
internal enum ThirdPartyApplyStatus { Rejected, Applied, ResultMismatch, ApplicationFailed }
#if ENCHANT_TESTS
internal sealed record ThirdPartyDecision(ThirdPartyQualification Qualification, string Reason);
#endif
internal sealed record ThirdPartyApplyResult(ThirdPartyApplyStatus Status, string Reason, int? ActualEffectiveAmount = null);

#if ENCHANT_TESTS
// This receipt is supplied by a separate validator, never by the scanner or evidence cache.
// It is scoped to a loaded model type, rule and selected parameter pair.
internal sealed record ContractVerification(
    ModelIdentity Identity, Type ModelType, int RuleVersion, ParameterKind Kind,
    int InputAmount, int EffectiveAmount, bool ConditionsVerified, bool PreviewVerified,
    bool ApplicationAndRecoveryVerified, string VerifiedCardId);
#endif
internal sealed class ThirdPartyCandidate
{
    internal ModelIdentity Identity { get; }
    internal ModelId ModelId { get; }
    internal Type ModelType { get; }
    internal ParameterRule Rule { get; }
    internal ParameterKind Kind => Rule.Kind;
    internal int InputAmount { get; }
    // The wire value is a frozen display estimate. Native inputs do not imply a fixed output.
    internal int EffectiveAmount { get; }
    internal int? ExpectedEffectiveAmount => Rule.RequiresExactResult ? EffectiveAmount : null;
    internal int RuleVersion => EvidenceCache.RuleVersion;
    internal ParameterCondition? Condition => Rule.Condition;
    internal bool PreviewSupported => true;
    internal int? EnergyCostDelta { get; private init; }
    internal CardKeyword? AddedKeyword { get; private init; }
#if ENCHANT_TESTS
    internal IReadOnlyList<CardKeyword> AddedKeywords { get; private init; } = [];
    internal IReadOnlyList<CardKeyword> RemovedKeywords { get; private init; } = [];
    internal string? VerifiedCardId { get; private init; }
#endif
    private bool IsolateEligibility { get; init; }
    private CardContractScope? Scope { get; }
    internal ThirdPartyQualification Qualification { get; }

    private ThirdPartyCandidate(ModelIdentity identity, EnchantmentModel canonical, ParameterRule rule,
        int input, int effective, ThirdPartyQualification qualification,
        CardContractScope? scope = null)
    {
        Identity = identity;
        ModelType = canonical.GetType();
        ModelId = canonical.Id;
        Rule = rule;
        InputAmount = input;
        EffectiveAmount = effective;
        Qualification = qualification;
        Scope = scope;
    }

#if ENCHANT_TESTS
    internal static ThirdPartyDecision Classify(CatalogEntry entry, Type modelType, ParameterRule rule,
        int input, int effective, ContractVerification? verification)
    {
        if (AutomaticContract.Rejections(entry, modelType, rule, isolatedParameterTrial: true).FirstOrDefault() is { } reason)
            return new(ThirdPartyQualification.Rejected, reason);
        if (!Matches(rule, input, effective))
            return new(ThirdPartyQualification.Rejected, "ParameterEvidenceInsufficient");
        if (rule.Kind == ParameterKind.FixedEffectProvisional && entry.Evidence.Rules.Any(other =>
            other.Kind is ParameterKind.NativeFixed or ParameterKind.NativeDiscrete or ParameterKind.NativeRange or ParameterKind.ModelDefault))
            return new(ThirdPartyQualification.Rejected, "PreferNativeParameterEvidence");
        if (verification is null)
            return new(ThirdPartyQualification.DevelopmentOnly, "RuntimeContractUnverified");
        if (verification.Identity != entry.Identity || verification.ModelType != modelType ||
            verification.RuleVersion != EvidenceCache.RuleVersion || verification.Kind != rule.Kind ||
            verification.InputAmount != input || verification.EffectiveAmount != effective ||
            !verification.ConditionsVerified || !verification.PreviewVerified || !verification.ApplicationAndRecoveryVerified || string.IsNullOrWhiteSpace(verification.VerifiedCardId))
            return new(ThirdPartyQualification.Rejected, "VerificationDoesNotMatch");
        return new(ThirdPartyQualification.VerifiedContract, "VerifiedContract");
    }
#endif
    internal static bool Matches(ParameterRule rule, int input, int effective)
    {
        if (input < 0 || effective < 0 || rule.Confidence is ParameterConfidence.Ambiguous or ParameterConfidence.Unknown)
            return false;
        return rule.Kind switch
        {
            ParameterKind.ModelDefault => rule.Confidence == ParameterConfidence.Observed && input == 0 &&
                effective > 0 && rule.Choices.Any(choice => choice.Input == input && choice.ExpectedEffective == effective),
            ParameterKind.NativeRange => input == effective && input >= rule.Minimum && input <= rule.Maximum,
            ParameterKind.NativeFixed or ParameterKind.NativeDiscrete or ParameterKind.FixedEffectProvisional or ParameterKind.ReviewedFixed =>
                rule.Choices.Any(choice => choice.Input == input && (choice.ExpectedEffective ?? input) == effective),
            _ => false
        };
    }

#if ENCHANT_TESTS
    // Probe receipts are local test evidence. Production candidates come from the frozen pool.
    internal static ThirdPartyCandidate? Create(CatalogEntry entry, EnchantmentModel canonical, ParameterRule rule,
        int input, int effective, ContractVerification? verification, bool isolatedDevelopment)
    {
        if (!isolatedDevelopment || canonical.IsMutable || canonical.Id.ToString() != entry.Identity.Id) return null;
        var decision = Classify(entry, canonical.GetType(), rule, input, effective, verification);
        if (decision.Qualification == ThirdPartyQualification.Rejected) return null;
        return new(entry.Identity, canonical, rule, input, effective, decision.Qualification) { VerifiedCardId = verification?.VerifiedCardId };
    }
#endif
    internal static ThirdPartyCandidate FreezeAutomatic(CatalogEntry entry, EnchantmentModel canonical,
        ParameterRule rule, int input, int effective) =>
        new(entry.Identity, canonical, rule, input, effective, ThirdPartyQualification.AutomaticContract)
        {
            IsolateEligibility = entry.Evidence.Behavior.HasFlag(ModelBehavior.EligibilityStateWrite),
            AddedKeyword = entry.Evidence.AddedKeyword,
            EnergyCostDelta = entry.Evidence.EnergyCostDelta,
#if ENCHANT_TESTS
            AddedKeywords = (entry.Evidence.AddedKeywords ?? []).Concat(entry.Evidence.AddedKeyword is {} k ? new[]{k} : []).Distinct().ToArray(),
            RemovedKeywords = (entry.Evidence.RemovedKeywords ?? []).Distinct().ToArray()
#endif
        };

    internal static string? CheckStandardCard(EnchantmentModel canonical, CardModel card, CardContractScope? scope = null, bool isolate = false)
    {
        try
        {
            if (!card.IsMutable || !(isolate ? canonical.ToMutable() : canonical).CanEnchant(card) ||
                !AttachedEnchantments.CanInspect(card, canonical))
                return "StandardCardEligibilityRejected";
            if (scope is not null && !scope.Allows(card)) return "CardOutsideVerifiedScope";
            return null;
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"Native enchantment eligibility failed: enchantment={canonical.Id}, card={card.Id}, exception={e.GetType().Name}: {e.Message}");
            return "CardEligibilityFailed: " + e.Message;
        }
    }

    internal EnchantmentModel CreateDisplayModel(EnchantmentModel canonical)
    {
        if (!MatchesCanonical(canonical)) throw new InvalidOperationException("Candidate model changed.");
        var display = canonical.ToMutable();
        display.Amount = EffectiveAmount;
        // No card is bound. RecalculateValues and OnEnchant are left to standard application.
        return display;
    }

#if ENCHANT_TESTS
    internal ThirdPartyApplyResult Apply(EnchantmentModel canonical, CardModel card, bool isolatedDevelopment)
        => ApplyChecked(canonical, card, isolatedDevelopment, multiplayer: false);

    internal ThirdPartyApplyResult ApplyChecked(EnchantmentModel canonical, CardModel card, bool multiplayer) =>
        ApplyChecked(canonical, card, false, multiplayer);

    internal ThirdPartyApplyResult ApplyChecked(EnchantmentModel canonical, CardModel card, bool isolatedDevelopment, bool multiplayer)
#else
    internal ThirdPartyApplyResult ApplyChecked(EnchantmentModel canonical, CardModel card, bool multiplayer)
#endif
    {
        if (!Matches(Rule, InputAmount, EffectiveAmount) ||
            multiplayer && (!ParameterRule.FitsPacket(InputAmount) || !ParameterRule.FitsPacket(EffectiveAmount)))
            return new(ThirdPartyApplyStatus.Rejected, "InvalidFrozenInput");
#if ENCHANT_TESTS
        if (Qualification != ThirdPartyQualification.AutomaticContract && !isolatedDevelopment)
#else
        if (Qualification != ThirdPartyQualification.AutomaticContract)
#endif
            return new(ThirdPartyApplyStatus.Rejected, "RuntimeContractUnverified");
        string? denial = GetCardRejection(canonical, card);
        if (denial is not null) return new(ThirdPartyApplyStatus.Rejected, denial);
        try
        {
            var before = new AttachedEnchantments(card);
            var returned = CardCmd.Enchant(canonical.ToMutable(), card, InputAmount);
            var applied = before.ChangeWithAmount(canonical.Id.ToString(), InputAmount, ExpectedEffectiveAmount, multiplayer, out int effective);
            if (applied is null || applied.GetType() != ModelType || returned is null ||
                (!ReferenceEquals(returned, applied) && !ReferenceEquals(returned, card.Enchantment)))
                return new(ThirdPartyApplyStatus.ResultMismatch, "UnexpectedAttachedModelOrEffectiveAmount; card may have changed");
            return new(ThirdPartyApplyStatus.Applied, "Applied", effective);
        }
        catch (Exception e)
        {
            return new(ThirdPartyApplyStatus.ApplicationFailed, "CardCmd.Enchant failed; card may have changed: " + e.Message);
        }
    }

    internal string? GetCardRejection(EnchantmentModel canonical, CardModel card)
    {
#if ENCHANT_TESTS
        if (VerifiedCardId is not null && card.Id.ToString() != VerifiedCardId)
            return "CardOutsideVerifiedScope";
#endif
        if (!MatchesCanonical(canonical)) return "ModelIdentityChanged";
        return CheckStandardCard(canonical, card, Scope, IsolateEligibility) ??
            (InputAmount <= 0 && AttachedEnchantments.RequiresPositiveInput(card) ? "AdditionalSlotChangesInput" : null);
    }

    private bool MatchesCanonical(EnchantmentModel canonical) =>
        !canonical.IsMutable && canonical.GetType() == ModelType && canonical.Id.ToString() == Identity.Id;
}

