using BaseLib.Abstracts;
using MCEnchantingTable.MCEnchantingTableCode.Enchanting;
using MCEnchantingTable.MCEnchantingTableCode.Networking;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;

namespace MCEnchantingTable.MCEnchantingTableCode.RestSite;

/// <summary>Coordinates the local chooser and remote waiters for one Rest Site option execution.</summary>
internal static class RestSiteEnchantMultiplayer
{
    private static readonly Dictionary<string, TaskCompletionSource<EnchantChoiceResult>> Waiters = [];
    private static readonly Dictionary<string, EnchantChoiceResult> Buffered = [];

    internal static bool IsLocalChooser(Player player) =>
        LocalContext.IsMe(player) && RunManager.Instance.NetService.Type != NetGameType.Replay;

    internal static void Begin(Player player, string encounterKey, uint choiceId)
    {
        string key = Key(player.NetId, encounterKey, choiceId);
        Waiters.Remove(key);
        Buffered.Remove(key);
    }

    internal static Task<EnchantChoiceResult> WaitForRemote(Player player, string encounterKey, uint choiceId)
    {
        string key = Key(player.NetId, encounterKey, choiceId);
        if (Buffered.Remove(key, out EnchantChoiceResult buffered))
        {
            return Task.FromResult(buffered);
        }
        TaskCompletionSource<EnchantChoiceResult> waiter = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        Waiters[key] = waiter;
        MainFile.Logger.Info($"[Enchant MP] Owner={player.NetId} branch=RemoteWaiter " +
            $"choiceId={choiceId} encounter={encounterKey}.");
        return waiter.Task;
    }

    internal static void Broadcast(Player player, string encounterKey, uint choiceId, EnchantChoiceResult result)
    {
        MainFile.Logger.Info($"[Enchant MP] Owner={player.NetId} branch=LocalChooser " +
            $"choiceId={choiceId} success={result.Success} deckIndex={result.DeckIndex} enchantment={result.EnchantmentModelId} " +
            $"level={result.Level} amount={result.Amount}.");
        if (result.Success)
            MainFile.Logger.Info($"[Enchant Amount MP] ProtocolVersion={EnchantmentAmountProtocol.Version} " +
                $"player={player.NetId} deckIndex={result.DeckIndex} enchantment={result.EnchantmentModelId} " +
                $"amountBeforeChoiceSerialize={result.Amount}.");
        CustomTargetedMessageWrapper.Send(new RestSiteEnchantChoiceMessage
        {
            EncounterKey = encounterKey,
            ChoiceId = choiceId,
            Success = result.Success,
            DeckIndex = result.DeckIndex,
            EnchantmentCategory = result.Success ? result.EnchantmentModelId!.Category : string.Empty,
            EnchantmentEntry = result.Success ? result.EnchantmentModelId!.Entry : string.Empty,
            Level = (int)result.Level,
            Amount = result.Amount,
            LocationValue = player.RunState.RunLocation,
        });
    }

    internal static void Receive(ulong senderId, string encounterKey, uint choiceId, EnchantChoiceResult result)
    {
        string key = Key(senderId, encounterKey, choiceId);
        MainFile.Logger.Info($"[Enchant MP] Owner={senderId} received success={result.Success} " +
            $"choiceId={choiceId} deckIndex={result.DeckIndex} enchantment={result.EnchantmentModelId} " +
            $"level={result.Level} amount={result.Amount}.");
        if (result.Success)
            MainFile.Logger.Info($"[Enchant Amount MP] ProtocolVersion={EnchantmentAmountProtocol.Version} " +
                $"player={senderId} deckIndex={result.DeckIndex} enchantment={result.EnchantmentModelId} " +
                $"amountAfterChoiceDeserialize={result.Amount}.");
        if (Waiters.Remove(key, out TaskCompletionSource<EnchantChoiceResult>? waiter))
        {
            waiter.TrySetResult(result);
        }
        else
            Buffered[key] = result;
    }

    private static string Key(ulong playerId, string encounterKey, uint choiceId) =>
        $"{playerId}:{encounterKey}:{choiceId}";
}
