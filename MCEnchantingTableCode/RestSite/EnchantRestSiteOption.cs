using MCEnchantingTable.MCEnchantingTableCode.Assets;
using MCEnchantingTable.MCEnchantingTableCode.Compatibility;
using MCEnchantingTable.MCEnchantingTableCode.Enchanting;
using MCEnchantingTable.MCEnchantingTableCode.Networking;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MCEnchantingTable.MCEnchantingTableCode.UI.Enchant;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;

namespace MCEnchantingTable.MCEnchantingTableCode.RestSite;

public sealed class EnchantRestSiteOption : RestSiteOption
{
    public const string Id = "MCENCHANTINGTABLE_ENCHANT";
    private readonly EnchantSession _session = new();

    public override string OptionId => Id;

    internal EnchantButtonState State => RestSiteEnchantController.IsOpportunityUsed(Owner)
        ? EnchantButtonState.AlreadyUsed
        : RestSiteEnchantController.CanEnchant(Owner) &&
          Owner.Deck.Cards.Any(card => EnchantRunNetwork.Current(Owner, false)?.HasCandidate(card) ??
              _session.HasCandidate(Owner, card))
            ? EnchantButtonState.Available
            : EnchantButtonState.NoValidCard;

    public override bool IsEnabled => State == EnchantButtonState.Available;

    public override LocString Description
    {
        get
        {
            if (!IsEnabled) return new LocString("rest_site_ui", $"OPTION_{OptionId}.descriptionDisabled");
            var percent = EnchantEntranceAdapter.CampfireHealPercent(Owner);
            if (percent <= 0) return new LocString("rest_site_ui", $"OPTION_{OptionId}.descriptionNoHeal");
            var description = new LocString("rest_site_ui", $"OPTION_{OptionId}.description");
            description.Add("HealPercent", percent.ToString("0.############################", System.Globalization.CultureInfo.CurrentCulture));
            return description;
        }
    }

    public override IEnumerable<string> AssetPaths =>
        new[]
        {
            MCEnchantingTableAssets.RestSiteAssets.EnchantButtonPath,
            MCEnchantingTableAssets.RestSiteAssets.EnchantButtonDisabledPath,
        }
            .Concat(NCardEnchantVfx.AssetPaths);

    public EnchantRestSiteOption(Player owner)
        : base(owner)
    {
    }

#if ENCHANT_TESTS
    internal bool EnableIsolatedThirdPartyFromLocal()
    {
        if (!RestSiteEnchantController.TryCreateEncounterKey(Owner, out string encounterKey)) return false;
        _session.Configure(Owner, encounterKey);
        _session.EnableIsolatedThirdPartyFromLocal();
        return true;
    }
#endif
    public override async Task<bool> OnSelect()
    {
        if (!RestSiteEnchantController.TryCreateEncounterKey(Owner, out string encounterKey))
        {
            return false;
        }

        _session.Configure(Owner, encounterKey);
        if (!RunManager.Instance.NetService.Type.IsMultiplayer())
        {
            if (!await EnchantScreen.Show(
                    Owner,
                    _session,
                    () => RestSiteEnchantController.CanEnchant(Owner),
                    () => RestSiteEnchantController.CommitEnchant(Owner),
                    HealAfterEnchant))
                return false;

            _session.Clear();
            return true;
        }

        var authority = EnchantRunNetwork.Current(Owner, false);
        if (authority is null && EnchantRunNetwork.UsesAuthority(Owner)) return false;
        uint choiceId = RunManager.Instance.PlayerChoiceSynchronizer.ReserveChoiceId(Owner);
        if (authority is { } network)
        {
            network.BeginRest();
            try
            {
                if (!RestSiteEnchantMultiplayer.IsLocalChooser(Owner))
                    return (await RunManager.Instance.PlayerChoiceSynchronizer.WaitForRemoteChoice(Owner, choiceId)).AsIndex() == 1
                        && await network.WaitForCommit();
                var result = await EnchantScreen.ShowChoice(Owner, _session, network: network);
                if (RunManager.Instance.NetService.IsConnected)
                    RunManager.Instance.PlayerChoiceSynchronizer.SyncLocalChoice(Owner, choiceId,
                        PlayerChoiceResult.FromIndex(result.Success ? 1 : 0));
                return result.Success;
            }
            finally { network.EndRest(); }
        }
        RestSiteEnchantMultiplayer.Begin(Owner, encounterKey, choiceId);
        if (RestSiteEnchantMultiplayer.IsLocalChooser(Owner))
        {
            EnchantChoiceResult localResult = await EnchantScreen.ShowChoice(
                Owner,
                _session,
                () => RestSiteEnchantController.CanEnchant(Owner),
                () => RestSiteEnchantController.CommitEnchant(Owner),
                HealAfterEnchant);
            RestSiteEnchantMultiplayer.Broadcast(Owner, encounterKey, choiceId, localResult);
            RunManager.Instance.PlayerChoiceSynchronizer.SyncLocalChoice(
                Owner,
                choiceId,
                PlayerChoiceResult.FromIndex(localResult.Success ? 1 : 0));
            if (localResult.Success) _session.Clear();
            MainFile.Logger.Info($"[Enchant MP] Player={Owner.NetId} Owner={Owner.NetId} " +
                $"choiceId={choiceId} branch=LocalChooser restSiteOptionCompleted={localResult.Success}.");
            return localResult.Success;
        }

        int outcome = (await RunManager.Instance.PlayerChoiceSynchronizer
            .WaitForRemoteChoice(Owner, choiceId)).AsIndex();
        if (outcome == 0)
        {
            MainFile.Logger.Info($"[Enchant MP] Player={Owner.NetId} Owner={Owner.NetId} " +
                $"choiceId={choiceId} branch=RemoteWaiter cancelled restSiteOptionCompleted=False.");
            return false;
        }
        EnchantChoiceResult remoteResult = await RestSiteEnchantMultiplayer.WaitForRemote(
            Owner, encounterKey, choiceId);
        if (!remoteResult.Success) return false;
        bool applied = await ApplySynchronizedResult(remoteResult);
        if (applied) _session.Clear();
        return applied;
    }

    private async Task<bool> ApplySynchronizedResult(EnchantChoiceResult result)
    {
        if (result.DeckIndex >= Owner.Deck.Cards.Count)
        {
            MainFile.Logger.Error($"[Enchant MP] Invalid deck index {result.DeckIndex} for owner {Owner.NetId}.");
            return false;
        }

        CardModel card = Owner.Deck.Cards[(int)result.DeckIndex];
        MCEnchantmentCandidate candidate = new(
            result.EnchantmentModelId!,
            result.Level,
            result.Amount,
            string.Empty,
            string.Empty,
            string.Empty);
        bool applied = await EnchantController.TryApplyCardEnchant(
            card,
            candidate,
            () => RestSiteEnchantController.CanEnchant(Owner),
            () => RestSiteEnchantController.CommitEnchant(Owner),
            HealAfterEnchant,
            playLocalFeedback: false);
        MainFile.Logger.Info($"[Enchant MP] Owner={Owner.NetId} branch=RemoteWaiter " +
            $"commit={applied} heal={applied} restSiteOptionCompleted={applied}.");
        return applied;
    }

    private Task HealAfterEnchant()
    {
        return EnchantEntranceAdapter.ApplyCampfireEnchantSuccess(Owner);
    }
}
