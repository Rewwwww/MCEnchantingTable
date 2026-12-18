#if ENCHANT_TESTS
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace MCEnchantingTable.MCEnchantingTableCode.Enchanting.ThirdParty;

// Partial native rendering without executing any third-party enchantment method.
// A clone and a preview flag alone are NOT a sandbox for arbitrary callbacks.
internal static class NativeCardPreview
{
    internal static CardModel? CreatePartial(CardModel source, ThirdPartyCandidate candidate)
    {
        if (candidate.AddedKeywords.Count == 0 && candidate.RemovedKeywords.Count == 0 && candidate.EnergyCostDelta is null) return null;
        // Reject contradictory or malformed data before allocating a clone.
        if (candidate.AddedKeywords.Intersect(candidate.RemovedKeywords).Any() ||
            candidate.AddedKeywords.Concat(candidate.RemovedKeywords).Any(k => !Enum.IsDefined(k))) return null;
        var preview = DetachedCopy(source);
        if (preview is null) return null;
        bool projectCost = candidate.EnergyCostDelta is not null && !preview.EnergyCost.CostsX &&
            preview.EnergyCost.GetWithModifiers(CostModifiers.None) >= 0;
        if (!projectCost && candidate.AddedKeywords.Count == 0 && candidate.RemovedKeywords.Count == 0)
            return null;
        foreach (var keyword in candidate.RemovedKeywords) preview.RemoveKeyword(keyword);
        foreach (var keyword in candidate.AddedKeywords) preview.AddKeyword(keyword);
        if (projectCost && candidate.EnergyCostDelta is { } delta)
            preview.EnergyCost.UpgradeBy(delta);
        preview.FinalizeUpgradeInternal();
        return preview;
    }

    internal static CardModel? CreateVanilla(CardModel source, MCEnchantmentCandidate candidate)
    {
        var model = ModelDb.GetById<EnchantmentModel>(candidate.EnchantmentModelId);
        if (candidate.ThirdParty is not null || model.GetType().Assembly != typeof(CardModel).Assembly)
            return null;
        var preview = DetachedCopy(source);
        if (preview is null) return null;
        // Follow NEnchantPreview on detached, host-owned models only.
        var enchantment = model.ToMutable();
        preview.EnchantInternal(enchantment, candidate.Amount);
        enchantment.ModifyCard();
        preview.FinalizeUpgradeInternal();
        // The engine skips UpdateDynamicVarPreview on cards without a Run.
        // Only refresh the detached card's own values, never combat-wide hooks.
        foreach (var variable in preview.DynamicVars.Values)
        {
            if (variable is not (DamageVar or BlockVar)) continue;
            variable.UpdateCardPreview(preview, CardPreviewMode.Normal, null, runGlobalHooks: false);
            // Native description rendering clones the variables and resets PreviewValue.
            // Persist the projection only on this detached, display-only copy.
            variable.BaseValue = variable.PreviewValue;
        }
        return preview;
    }

    private static CardModel? DetachedCopy(CardModel source)
    {
        // Native cloning invokes virtual clone hooks and clones attached models.
        // Degrade before cloning when that would enter third-party code.
        var host = typeof(CardModel).Assembly;
        if (!source.IsMutable || source.GetType().Assembly != host ||
            source.Enchantment is not null || source.Affliction is not null ||
            source.DynamicVars.Values.Any(v => v.GetType().Assembly != host)) return null;

        var preview = (CardModel)source.ClonePreservingMutability();
        // Do not use CardScope.CloneCard: that registers the clone in the live Run.
        preview.Owner = null!;
        preview.IsEnchantmentPreview = true;
        return preview;
    }
}
#endif
