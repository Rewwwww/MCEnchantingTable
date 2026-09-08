using MegaCrit.Sts2.Core.Models;

namespace MCEnchantingTable.MCEnchantingTableCode.Enchanting;

/// <summary>Pure-data result of one enchanting UI transaction.</summary>
internal readonly record struct EnchantChoiceResult(
    bool Success,
    uint DeckIndex,
    ModelId? EnchantmentModelId,
    MCEnchantmentLevel Level,
    int Amount)
{
    public static EnchantChoiceResult Cancelled => new(false, 0, null, default, 0);
}
