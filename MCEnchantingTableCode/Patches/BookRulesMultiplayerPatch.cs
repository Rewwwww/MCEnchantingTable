using HarmonyLib;
using MCEnchantingTable.MCEnchantingTableCode.Rules;
using MCEnchantingTable.MCEnchantingTableCode.Config;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Runs;

namespace MCEnchantingTable.MCEnchantingTableCode.Patches;

[HarmonyPatch]
internal static class BookRulesMultiplayerPatch
{
    [HarmonyPrefix]
    [HarmonyPatch(typeof(StartRunLobby), "BeginRunForAllPlayers")]
    private static void CaptureHostSettings(StartRunLobby __instance)
    {
        if (__instance.NetService.Type.IsMultiplayer())
            GameplaySettings.ActivateSessionFromLocal("Host");
        else
            GameplaySettings.ClearActiveSession();
        BookRulesSession.PendingNewRunSnapshot = BookRulesSnapshot.FromGlobalSettings();
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(LobbyBeginRunMessage), nameof(LobbyBeginRunMessage.Serialize))]
    private static void WriteHostSettings(PacketWriter writer)
    {
        BookRulesSnapshot snapshot = BookRulesSession.PendingNewRunSnapshot
            ?? BookRulesSnapshot.FromGlobalSettings();
        BookRulesSession.PendingNewRunSnapshot = snapshot;
        snapshot.Write(writer);
        string configJson = GameplaySettings.SerializeGameplaySettings();
        writer.WriteString(configJson);
        string fingerprint = GameplaySettings.GetGameplayConfigFingerprint();
        writer.WriteString(fingerprint);
        MainFile.Logger.Info($"[Config MP] Host fingerprint={fingerprint}.");
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(LobbyBeginRunMessage), nameof(LobbyBeginRunMessage.Deserialize))]
    private static void ReadHostSettings(PacketReader reader)
    {
        BookRulesSession.PendingNewRunSnapshot = BookRulesSnapshot.Read(reader);
        string configJson = reader.ReadString();
        string hostFingerprint = reader.ReadString();
        GameplaySettings.ActivateSession(configJson, "HostSync");
        string clientFingerprint = GameplaySettings.GetGameplayConfigFingerprint();
        if (!string.Equals(hostFingerprint, clientFingerprint, StringComparison.Ordinal))
            MainFile.Logger.Error($"[Config MP] Fingerprint mismatch host={hostFingerprint} client={clientFingerprint}.");
        else
            MainFile.Logger.Info($"[Config MP] Client fingerprint={clientFingerprint} matched Host.");
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(RunState), nameof(RunState.CreateForNewRun))]
    private static void ClearPendingSnapshot()
    {
        BookRulesSession.Clear();
    }
}
