using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MCEnchantingTable.MCEnchantingTableCode.Enchanting;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Localization;

namespace MCEnchantingTable.MCEnchantingTableCode.Networking;

[HarmonyPatch]
internal static class EnchantResumePreflight
{
    [HarmonyPrefix]
    [HarmonyPatch(typeof(NMainMenu), "OnContinueButtonPressed")]
    private static bool BeforeSingleplayerContinue(ReadSaveResult<SerializableRun>? ____readRunSaveResult)
    {
        if (____readRunSaveResult is not { Success: true, SaveData: { } save }) return true;
        try { EnchantRunSave.ValidateRestoreCheckpoint(save); return true; }
        catch (InvalidDataException error)
        {
            MainFile.Logger.Warn($"Singleplayer continue refused before loading: {error.Message}");
            var body = new LocString("settings_ui", "MCENCHANTINGTABLE-V2.restoreRiskBody");
            body.Add("Source", $"{error.Data["Source"]} {error.Data["Version"]}");
            var popup = NErrorPopup.Create(new LocString("settings_ui", "MCENCHANTINGTABLE-V2.restoreRiskTitle"),
                body, null, showReportBugButton: false);
            if (popup is not null)
            {
                NModalContainer.Instance?.Add(popup);
                NModalContainer.Instance?.ShowBackstop();
            }
            return false;
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(LoadRunLobby), nameof(LoadRunLobby.SetReady))]
    private static bool BeforeReady(LoadRunLobby __instance, bool ready) => !ready || Validate(__instance);

    [HarmonyPrefix]
    [HarmonyPatch(typeof(LoadRunLobby), "TryBeginRunForAllPlayers")]
    private static bool BeforeHostBegin(LoadRunLobby __instance, ref Task __result)
    {
        if (Validate(__instance)) return true;
        __result = Task.CompletedTask;
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(LoadRunLobby), "HandleLobbyBeginRunMessage")]
    private static bool BeforeClientBegin(LoadRunLobby __instance) => Validate(__instance);

    [HarmonyPrefix]
    [HarmonyPatch(typeof(RunLobby), "HandleClientRejoinRequestMessage")]
    private static bool BeforeLiveRejoin(INetGameService ____netService, ulong senderId)
    {
        if (____netService is not INetHostGameService host ||
            !EnchantRunNetwork.HasUnconfirmedApplication(RunManager.Instance.DebugOnlyGetState()))
            return true;
        MainFile.Logger.Warn($"[7D] Rejoin refused for {senderId}: an enchant transaction has no confirmed outcome.");
        Callable.From(() => host.DisconnectClient(senderId, NetError.ModMismatch)).CallDeferred();
        return false;
    }

    private static bool Validate(LoadRunLobby lobby)
    {
        try
        {
            EnchantRunSave.ValidateMultiplayerCheckpoint(lobby.Run);
            return true;
        }
        catch (Exception error)
        {
            MainFile.Logger.Error($"[7D] Multiplayer continue refused: {error.Message}");
            Callable.From(() =>
            {
                if (lobby.NetService.IsConnected) lobby.NetService.Disconnect(NetError.ModMismatch);
            }).CallDeferred();
            return false;
        }
    }
}
