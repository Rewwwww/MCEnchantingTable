using HarmonyLib;
using MCEnchantingTable.MCEnchantingTableCode.Config;
using MCEnchantingTable.MCEnchantingTableCode.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Nodes;

namespace MCEnchantingTable.MCEnchantingTableCode.Patches;

/// <summary>Restores the host gameplay snapshot when a multiplayer save is loaded or rejoined.</summary>
[HarmonyPatch(typeof(RunManager), nameof(RunManager.SetUpSavedMultiplayer))]
internal static class GameplayConfigLoadedRunPatch
{
    [HarmonyPrefix]
    internal static void Restore(RunState state)
    {
        string? json = Enchanting.RunEnchantmentRules.For(state)?.GameplayJson ?? state.Players
            .SelectMany(player => player.Relics.OfType<StrangeBook>())
            .Select(book => book.SessionGameplayConfigJson)
            .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
        if (json is null)
        {
            MainFile.Logger.Warn("[Config MP] Loaded run has no saved ActiveSessionConfig; using local configuration.");
            GameplaySettings.ClearActiveSession();
            return;
        }

        GameplaySettings.ActivateSession(json, "SavedRun");
    }
}

/// <summary>Restores the saved singleplayer gameplay snapshot.</summary>
[HarmonyPatch(typeof(RunManager), nameof(RunManager.SetUpSavedSingleplayer))]
internal static class GameplayConfigLoadedSingleplayerPatch
{
    [HarmonyPrefix]
    private static void RestoreSavedConfig(RunState state)
    {
        GameplayConfigLoadedRunPatch.Restore(state);
    }
}

[HarmonyPatch(typeof(NGame), nameof(NGame.StartNewSingleplayerRun))]
internal static class GameplayConfigNewSingleplayerPatch
{
    [HarmonyPrefix]
    private static void CaptureLocalConfiguration() =>
        GameplaySettings.ActivateSessionFromLocal("NewSingleplayerRun");
}
