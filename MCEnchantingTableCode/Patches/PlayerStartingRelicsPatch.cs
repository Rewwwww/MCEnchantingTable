using HarmonyLib;
using MCEnchantingTable.MCEnchantingTableCode.Models;
using MCEnchantingTable.MCEnchantingTableCode.Rules;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Models;
using MCEnchantingTable.MCEnchantingTableCode.Config;

namespace MCEnchantingTable.MCEnchantingTableCode.Patches;

/// <summary>
/// Adds one independent StrangeBook instance to every newly-created player.
/// Player.FromSerializable uses a separate load path, so loading a save does not add a duplicate.
/// </summary>
[HarmonyPatch(typeof(RunState), nameof(RunState.CreateForNewRun))]
internal static class PlayerStartingRelicsPatch
{
    [HarmonyPostfix]
    private static void AddStrangeBook(RunState __result)
    {
        Enchanting.RunEnchantmentRules.OnNewRun(__result);
        var modes = GameplaySettings.Current.Modes;
        bool? enabled = __result.GameMode switch
        {
            GameMode.Standard => modes.Standard,
            GameMode.Daily => modes.Daily,
#if STS2_BETA
            GameMode.Blitz => modes.Blitz,
            GameMode.Dread => modes.Dread,
#else
            GameMode.Custom => modes.Custom,
#endif
            _ => null
        };
#if STS2_BETA
        if (enabled.HasValue && __result.IsCustomGame) enabled |= modes.Custom;
#endif
        if (enabled != true) return;

        foreach (var player in __result.Players)
        {
            if (player.Relics.OfType<StrangeBook>().Any()) continue;
            StrangeBook strangeBook = (StrangeBook)ModelDb.Relic<StrangeBook>().ToMutable();
            strangeBook.ApplyRulesSnapshot(BookRulesSnapshot.FromGlobalSettings());
            strangeBook.ApplyGameplayConfigSnapshot(GameplaySettings.SerializeGameplaySettings());
            player.AddRelicInternal(strangeBook);
        }
    }
}
