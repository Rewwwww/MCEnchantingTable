using MegaCrit.Sts2.Core.Models;
using MCEnchantingTable.MCEnchantingTableCode.Enchanting.ThirdParty;

namespace MCEnchantingTable.MCEnchantingTableCode.Enchanting;

/// <summary>
/// Immutable UI-facing result of one candidate roll. It does not mutate or
/// attach an enchantment to a card.
/// </summary>
internal sealed record MCEnchantmentCandidate(
    ModelId EnchantmentModelId,
    MCEnchantmentLevel Level,
    int Amount,
    string NameKey,
    string DescriptionKey,
    string IconPath)
{
    internal ThirdPartyCandidate? ThirdParty { get; init; }
    internal int Slot { get; init; }

    public EnchantmentModel CreateDisplayModel()
    {
        EnchantmentModel canonical = ModelDb.GetById<EnchantmentModel>(EnchantmentModelId);
        if (ThirdParty is not null) return ThirdParty.CreateDisplayModel(canonical);
        EnchantmentModel model = canonical.ToMutable();
        model.Amount = Amount;
        model.RecalculateValues();
        return model;
    }
}
