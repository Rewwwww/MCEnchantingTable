using HarmonyLib;
using MCEnchantingTable.MCEnchantingTableCode.Rules;
using MCEnchantingTable.MCEnchantingTableCode.Config;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Runs;

namespace MCEnchantingTable.MCEnchantingTableCode.Patches;

[HarmonyPatch]
internal static class BookRulesMultiplayerPatch
{
    [HarmonyPrefix]
    [HarmonyPatch(typeof(StartRunLobby), "BeginRunForAllPlayers")]
    private static void CaptureHostSettings(StartRunLobby __instance)
    {
        if (__instance.NetService.Type.IsMultiplayer()) return;
        GameplaySettings.ClearActiveSession();
        BookRulesSession.PendingNewRunSnapshot = BookRulesSnapshot.FromGlobalSettings();
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(RunState), nameof(RunState.CreateForNewRun))]
    private static void ClearPendingSnapshot()
    {
        BookRulesSession.Clear();
    }
}
