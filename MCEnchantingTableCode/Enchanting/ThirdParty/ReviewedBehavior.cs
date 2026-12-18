using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;

namespace MCEnchantingTable.MCEnchantingTableCode.Enchanting.ThirdParty;

[Flags]
internal enum BehaviorAssertions
{
    None = 0,
    StandardApplication = 1,
    Preview = 2,
    ActualEffect = 4,
    IndependentCopy = 8,
    CardRecovery = 16,
    PeerState = 32,
    WithoutSupplement = 64,
    WithSupplement = 128,
    WithNormallyProvidedDependency = 256,
    StandardContract = StandardApplication | Preview | ActualEffect | IndependentCopy | CardRecovery | PeerState
}

internal sealed record CardContractScope(CardType Type, bool CostsX, string? Target = null, string? ExactCard = null)
{
    internal bool Allows(CardModel card) => card.Type == Type && card.EnergyCost.CostsX == CostsX &&
        (Target is null || card.TargetType.ToString() == Target) &&
        (ExactCard is null || card.Id.ToString() == ExactCard);
}

// Environment is a fingerprint of the reviewed host, Content DLL, dependencies and patch set.
// An environment which could not be verified must be represented by null.
internal sealed record ReviewedBehavior(ModelIdentity Identity, int RuleVersion, string Environment,
    int Input, int Effective, CardContractScope Scope, BehaviorAssertions Assertions, string? Supplement = null,
    string? NormallyProvidedDependency = null)
{
    internal ParameterRule Rule => new(ParameterKind.ReviewedFixed, ParameterConfidence.Observed, [new(Input, Effective)]);

    internal bool AppliesTo(ModelIdentity identity, string? environment) =>
        environment is { Length: 64 } && Environment == environment && Identity == identity &&
        RuleVersion == EvidenceCache.RuleVersion && Input >= 0 && Effective >= 0 &&
        Assertions.HasFlag(BehaviorAssertions.StandardContract) &&
        Scope is { Type: CardType.Attack or CardType.Skill or CardType.Power } &&
        (NormallyProvidedDependency is null || !string.IsNullOrWhiteSpace(NormallyProvidedDependency) &&
            Assertions.HasFlag(BehaviorAssertions.WithNormallyProvidedDependency)) &&
        (Supplement is null || !string.IsNullOrWhiteSpace(Supplement) &&
            Assertions.HasFlag(BehaviorAssertions.WithoutSupplement | BehaviorAssertions.WithSupplement));

    internal bool Covers(ParameterRule rule) => rule.Kind == ParameterKind.ReviewedFixed &&
        rule is { Confidence: ParameterConfidence.Observed, Condition: null } &&
        rule.Choices is [var choice] && choice.Input == Input && choice.ExpectedEffective == Effective &&
        ThirdPartyCandidate.Matches(rule, Input, Effective);
}
