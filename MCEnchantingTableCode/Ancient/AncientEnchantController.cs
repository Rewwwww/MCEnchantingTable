using System.Globalization;
using MCEnchantingTable.MCEnchantingTableCode.Compatibility;
using BaseLib.Abstracts;
using MCEnchantingTable.MCEnchantingTableCode.Models;
using MCEnchantingTable.MCEnchantingTableCode.Networking;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MCEnchantingTable.MCEnchantingTableCode.Enchanting;

namespace MCEnchantingTable.MCEnchantingTableCode.Ancient;

internal static class AncientEnchantController
{
    public static Task<bool> CommitEnchant(AncientEventModel ancient)
    {
        Player? player = ancient.Owner;
        if (player is null || !TryCreateEncounterKey(ancient, out string encounterKey))
        {
            return Task.FromResult(false);
        }

        if (!TryApplyUse(player, encounterKey))
        {
            MainFile.Logger.Error($"Ancient enchant opportunity commit failed: encounter={encounterKey}.");
            return Task.FromResult(false);
        }

        return Task.FromResult(true);
    }

    internal static void BroadcastResult(AncientEventModel ancient, EnchantChoiceResult result)
    {
        if (!result.Success || ancient.Owner is not { } player ||
            !RunManager.Instance.NetService.Type.IsMultiplayer() ||
            !TryCreateEncounterKey(ancient, out string encounterKey)) return;
        CustomTargetedMessageWrapper.Send(new AncientEnchantOpportunityUsedMessage
        {
            EncounterKey = encounterKey,
            AncientId = ancient.Id.ToString(),
            DeckIndex = result.DeckIndex,
            EnchantmentCategory = result.EnchantmentModelId!.Category,
            EnchantmentEntry = result.EnchantmentModelId.Entry,
            Level = (int)result.Level,
            Amount = result.Amount,
            LocationValue = player.RunState.RunLocation,
        });
        MainFile.Logger.Info($"[Enchant Amount MP] ProtocolVersion={EnchantmentAmountProtocol.Version} " +
            $"player={player.NetId} deckIndex={result.DeckIndex} enchantment={result.EnchantmentModelId} " +
            $"amountBeforeChoiceSerialize={result.Amount} entrance=Ancient.");
    }

    public static bool CanEnchant(AncientEventModel ancient)
    {
        Player? player = ancient.Owner;
        if (player is null || !EnchantEntranceAdapter.CanShowAncientEnchant(player) ||
            !TryCreateEncounterKey(ancient, out string encounterKey))
        {
            return false;
        }

        return !EnchantRunSave.IsBlocked(player, encounterKey) &&
            FindStrangeBook(player)?.HasAncientEnchantOpportunity(encounterKey) == true;
    }

    public static bool IsOpportunityUsed(AncientEventModel ancient)
    {
        Player? player = ancient.Owner;
        if (player is null || !TryCreateEncounterKey(ancient, out string encounterKey))
        {
            return false;
        }

        StrangeBook? book = FindStrangeBook(player);
        return book is not null && !book.HasAncientEnchantOpportunity(encounterKey);
    }

    internal static async Task ApplyRemoteResult(
        ulong senderId, string ancientId, string encounterKey, uint deckIndex,
        ModelId enchantmentId, MCEnchantmentLevel level, int amount)
    {
        AncientEventModel? ancient = RunManager.Instance.EventSynchronizer.Events
            .OfType<AncientEventModel>()
            .FirstOrDefault(candidate => candidate.Owner?.NetId == senderId &&
                string.Equals(candidate.Id.ToString(), ancientId, StringComparison.Ordinal));
        if (ancient?.Owner is not { } player ||
            RunEnchantmentRules.For(player.RunState) is not null ||
            !TryCreateEncounterKey(ancient, out string expectedKey) ||
            !string.Equals(expectedKey, encounterKey, StringComparison.Ordinal) ||
            deckIndex >= player.Deck.Cards.Count)
        {
            MainFile.Logger.Error($"[Enchant MP] Ancient remote result rejected: owner={senderId} encounter={encounterKey}.");
            return;
        }

        CardModel card = player.Deck.Cards[(int)deckIndex];
        MCEnchantmentCandidate candidate = new(enchantmentId, level, amount, string.Empty, string.Empty, string.Empty);
        MainFile.Logger.Info($"[Enchant Amount MP] ProtocolVersion={EnchantmentAmountProtocol.Version} " +
            $"player={senderId} deckIndex={deckIndex} enchantment={enchantmentId} " +
            $"amountAfterChoiceDeserialize={amount} entrance=Ancient.");
        bool applied = await EnchantController.TryApplyCardEnchant(
            card, candidate,
            () => CanEnchant(ancient),
            () => CommitEnchant(ancient),
            () => EnchantEntranceAdapter.ApplyAncientEnchantSuccess(player),
            playLocalFeedback: false);
        MainFile.Logger.Info($"[Enchant MP] Ancient owner={senderId} commit={applied} heal={applied}.");
    }

    internal static bool TryCreateEncounterKey(AncientEventModel ancient, out string encounterKey)
    {
        encounterKey = string.Empty;
        if (ancient.Owner?.RunState is not RunState runState)
        {
            return false;
        }

        int column = runState.CurrentMapCoord?.col ?? -1;
        int row = runState.CurrentMapCoord?.row ?? -1;
        encounterKey = string.Create(
            CultureInfo.InvariantCulture,
            $"{runState.CurrentActIndex}:{column}:{row}:{ancient.Id}");
        return true;
    }

    private static bool TryApplyUse(Player player, string encounterKey)
    {
        StrangeBook? strangeBook = FindStrangeBook(player);
        if (strangeBook?.TryUseAncientEnchantOpportunity(encounterKey) != true)
        {
            return false;
        }

        return true;
    }

    private static StrangeBook? FindStrangeBook(Player player) =>
        player.Relics.OfType<StrangeBook>().SingleOrDefault();
}
