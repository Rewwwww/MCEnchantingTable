using MCEnchantingTable.MCEnchantingTableCode.Enchanting;
using MCEnchantingTable.MCEnchantingTableCode.Config;
using MCEnchantingTable.MCEnchantingTableCode.RestSite;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;

namespace MCEnchantingTable.MCEnchantingTableCode.Compatibility;

/// <summary>The audited RestSiteOption and CreatureCmd signatures match in both hosts.</summary>
internal static class EnchantEntranceAdapter
{
    internal static bool CanShowCampfireEnchant(Player player) => GameVersionCompatibility.IsSupported &&
        (RunEnchantmentRules.For(player.RunState)?.CampfireEnabled ?? GameplaySettings.Current.Campfire.Enabled);
    internal static bool CanShowAncientEnchant(Player player) => GameVersionCompatibility.IsSupported &&
        (RunEnchantmentRules.For(player.RunState)?.AncientEnabled ?? GameplaySettings.Current.Ancient.Enabled);
    internal static RestSiteOption CreateCampfireEnchantOption(Player owner) => new EnchantRestSiteOption(owner);
    internal static decimal CampfireHealPercent(Player owner) => RunEnchantmentRules.For(owner.RunState)?.CampfireHealPercent ?? GameplaySettings.Current.Campfire.HealPercent;
    internal static Task ApplyCampfireEnchantSuccess(Player owner) => Heal(owner, CampfireHealPercent(owner));
    internal static Task ApplyAncientEnchantSuccess(Player owner) => Heal(owner, RunEnchantmentRules.For(owner.RunState)?.AncientHealPercent ?? GameplaySettings.Current.Ancient.HealPercent);

    private static Task Heal(Player owner, decimal percent) => percent <= 0
        ? Task.CompletedTask
        : CreatureCmd.Heal(owner.Creature, owner.Creature.MaxHp * percent / 100m);
}
