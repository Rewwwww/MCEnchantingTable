using MegaCrit.Sts2.Core.Models;
using MCEnchantingTable.MCEnchantingTableCode.Enchanting.ThirdParty;
using MegaCrit.Sts2.Core.Random;
using MCEnchantingTable.MCEnchantingTableCode.Enchanting.Compatibility;

namespace MCEnchantingTable.MCEnchantingTableCode.Enchanting;

internal sealed class EnchantCandidateGenerator
{
    internal static bool HasCandidate(CardModel card, int bookCount, ThirdPartyPool? pool)
        => HasCandidateWithRules(card, bookCount, pool, MCEnchantmentConfig.Current);

    internal static bool HasCandidateWithRules(CardModel card, int bookCount, ThirdPartyPool? pool,
        MCEnchantmentConfig.RuntimeConfig config)
    {
        var slots = config.GetBand(Math.Max(0, bookCount)).Slots;
        for (int slot = 0; slot < slots.Count; slot++)
        {
            if (slots[slot].LevelWeights.Keys.Any(level => config.Entries.Any(entry =>
                    IsLegalVanilla(entry, card, level, config.RepeatWeights.FirstOccurrence))) ||
                pool is { Count: > 0 } && pool.HasCandidate(card, bookCount, slot, null))
                return true;
        }
        return false;
    }

    public IReadOnlyList<MCEnchantmentCandidate> Generate(
        CardModel card,
        int bookCount,
        Rng rng,
        ThirdPartyPool? thirdPartyPool = null)
        => GenerateWithRules(card, bookCount, rng, thirdPartyPool, MCEnchantmentConfig.Current);

    internal IReadOnlyList<MCEnchantmentCandidate> GenerateWithRules(CardModel card, int bookCount, Rng rng,
        ThirdPartyPool? thirdPartyPool, MCEnchantmentConfig.RuntimeConfig config)
    {
        IReadOnlyList<MCEnchantmentLevel> levels = RollSlotLevels(bookCount, rng, config);
        List<MCEnchantmentCandidate> results = new(levels.Count);
        Dictionary<ModelId, int> selectedNameCounts = [];

        if (thirdPartyPool is { Count: 0 }) thirdPartyPool = null;
        int successes = 0;
        HashSet<string> selectedIds = new(StringComparer.Ordinal);
        for (int slot = 0; slot < levels.Count; slot++)
        {
            MCEnchantmentLevel level = levels[slot];
            var legalEntries = config.Entries
                .Where(entry =>
                    IsLegalVanilla(entry, card, level, GetRepeatMultiplier(
                        selectedNameCounts.GetValueOrDefault(entry.ModelId), config.RepeatWeights)) &&
                    results.All(candidate =>
                        candidate.EnchantmentModelId != entry.ModelId ||
                        candidate.Level != level))
                .OrderBy(entry => entry.ModelId.Entry, StringComparer.Ordinal)
                .ToList();

            if (thirdPartyPool?.TryRoll(card, bookCount, slot, successes, selectedIds, rng,
                    hasVanilla: legalEntries.Count > 0) is { } thirdParty)
            {
                results.Add(new(thirdParty.ModelId, default, thirdParty.InputAmount, "", "", "")
                    { ThirdParty = thirdParty, Slot = slot });
                selectedIds.Add(thirdParty.Identity.Id);
                successes++;
                continue;
            }
            if (legalEntries.Count == 0)
            {
                continue;
            }

            MCEnchantmentConfig.Entry? selected = rng.WeightedNextItem(
                legalEntries,
                entry => GetWeight(entry!, selectedNameCounts, config.RepeatWeights));
            if (selected is null || !selected.TryGetAmount(level, out int amount))
            {
                continue;
            }

            selectedNameCounts[selected.ModelId] =
                selectedNameCounts.GetValueOrDefault(selected.ModelId) + 1;
            string keyBase = selected.ModelId.Entry;
            results.Add(new MCEnchantmentCandidate(
                selected.ModelId,
                level,
                amount,
                $"{keyBase}.title",
                $"{keyBase}.description",
                selected.IconPath) { Slot = slot });
            if (thirdPartyPool is not null) selectedIds.Add(selected.ModelId.ToString());
        }

        return results;
    }

    private static bool IsLegalVanilla(MCEnchantmentConfig.Entry entry, CardModel card,
        MCEnchantmentLevel level, float repeatMultiplier) =>
        entry.TryGetAmount(level, out _) && entry.BaseWeight * repeatMultiplier > 0 &&
        ThirdPartyCandidate.CheckStandardCard(entry.CanonicalModel, card) is null &&
        MCEnchantCompatibility.CanEnchantSafely(entry, card);

    internal static IReadOnlyList<MCEnchantmentLevel> RollSlotLevels(
        int bookCount,
        Rng rng,
        MCEnchantmentConfig.RuntimeConfig? config = null)
    {
        MCEnchantmentConfig.RuntimeConfig current = config ?? MCEnchantmentConfig.Current;
        MCEnchantmentConfig.BookCountBand band = current.GetBand(Math.Max(0, bookCount));
        return band.Slots.Select(slot => rng.WeightedNextItem(
                slot.LevelWeights.Keys.OrderBy(level => level),
                level => slot.LevelWeights[level]))
            .ToArray();
    }

    private static float GetWeight(
        MCEnchantmentConfig.Entry entry,
        IReadOnlyDictionary<ModelId, int> selectedNameCounts,
        MCEnchantmentConfig.RepeatWeights repeatWeights)
    {
        return entry.BaseWeight * GetRepeatMultiplier(
            selectedNameCounts.GetValueOrDefault(entry.ModelId), repeatWeights);
    }

    private static float GetRepeatMultiplier(int previousSelections, MCEnchantmentConfig.RepeatWeights repeatWeights) =>
        previousSelections switch
        {
            0 => repeatWeights.FirstOccurrence,
            1 => repeatWeights.SecondOccurrence,
            _ => repeatWeights.ThirdAndLaterOccurrence,
        };
}
