using System.Runtime.CompilerServices;
using System.Text.Json;
using BaseLib.Abstracts;
using Godot;
using MCEnchantingTable.MCEnchantingTableCode.Ancient;
using MCEnchantingTable.MCEnchantingTableCode.Compatibility;
using MCEnchantingTable.MCEnchantingTableCode.Enchanting;
using MCEnchantingTable.MCEnchantingTableCode.RestSite;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace MCEnchantingTable.MCEnchantingTableCode.Networking;

internal enum EnchantPacketKind { Request, Offer, Confirm, Apply, Receipt, Finish, Cancel }

internal sealed record EnchantPacket(EnchantPacketKind Kind, ulong Owner, string Encounter, bool Ancient,
    uint Request, uint Revision = 0, int Index = -1, string? Deck = null,
    EnchantOfferItem[]? Items = null, EnchantApplicationReceipt? Receipt = null, bool Success = false);

internal sealed class EnchantRunMessage : ICustomMessage
{
    internal EnchantPacket? Packet { get; set; }
    public bool ShouldBroadcast => false;
    public bool ShouldBuffer => false;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.VeryDebug;

    public void HandleMessage(ulong senderId)
    {
        if (Packet is { } packet)
        {
            var run = RunManager.Instance.DebugOnlyGetState();
            Callable.From(() =>
            {
                if (run == RunManager.Instance.DebugOnlyGetState())
                    _ = TaskHelper.RunSafely(EnchantRunNetwork.Receive(senderId, packet));
            }).CallDeferred();
        }
    }

    public void Serialize(PacketWriter writer)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(Packet);
        if (bytes.Length > 4096) throw new InvalidDataException("Enchant payload exceeds limit.");
        writer.WriteInt(-LobbyRuleOffer.CurrentVersion);
        writer.WriteInt(bytes.Length);
        writer.WriteBytes(bytes, bytes.Length);
    }

    public void Deserialize(PacketReader reader)
    {
        Packet = null;
        try
        {
            if (reader.ReadInt() != -LobbyRuleOffer.CurrentVersion) return;
            int length = reader.ReadInt();
            if (length is <= 0 or > 4096) return;
            var bytes = new byte[length];
            reader.ReadBytes(bytes, length);
            Packet = JsonSerializer.Deserialize<EnchantPacket>(bytes);
        }
        catch (Exception e) when (e is JsonException or ArgumentException or IndexOutOfRangeException or OverflowException)
        {
            MainFile.Logger.Warn($"[Enchant MP] Ignored malformed enchant payload: {e.Message}");
        }
    }
}

internal sealed class EnchantRunNetwork
{
    private sealed record ActiveCommit(EnchantPacket Message, EnchantReceiptSet Receipts);

    private sealed class RunNetwork
    {
        internal uint NextRequest;
        internal bool Failed;
        internal readonly Dictionary<(ulong, string, bool), EnchantRunNetwork> Opportunities = [];
    }

    private static readonly ConditionalWeakTable<RunState, RunNetwork> Runs = new();
    internal static bool HasUnconfirmedApplication(RunState? run) =>
        run is not null && Runs.TryGetValue(run, out var network) &&
        (network.Failed || network.Opportunities.Values.Any(opportunity => opportunity._pending is not null));
    private readonly RunState _run;
    private readonly RunNetwork _network;
    private readonly Player _owner;
    private readonly string _encounter;
    private readonly bool _ancient;
    private readonly HostEnchantOffer _offer;
    private ActiveCommit? _pending;
    private bool _applied;
    private bool _restActive;
    private readonly TaskCompletionSource<bool> _committed = new();
    private uint _lastRequest;
    private uint _waitingRequest;
    private TaskCompletionSource<EnchantPacket>? _waiting;
    private MCEnchantmentCandidate[] _presented = [];
    private CardModel? _presentedCard;
    private uint _revision;
    private readonly EnchantSession _session = new();

    private EnchantRunNetwork(RunState run, RunNetwork network, Player owner, string encounter, bool ancient)
    {
        _run = run;
        _network = network;
        _owner = owner;
        _encounter = encounter;
        _ancient = ancient;
        _session.Configure(owner, encounter);
        EnchantRunSave.Attach(owner, encounter, _session);
        _offer = new(owner, _session, CanUse);
    }

    internal static EnchantRunNetwork? Current(Player player, bool ancient)
    {
        if (!UsesAuthority(player) || player.RunState is not RunState run ||
            !ReferenceEquals(run, RunManager.Instance.DebugOnlyGetState())) return null;
        var network = Runs.GetOrCreateValue(run);
        string encounter;
        if (ancient)
        {
            if (run.CurrentRoom is not EventRoom room || FindAncient(player) is not { } model ||
                room.CanonicalEvent.Id != model.Id ||
                !AncientEnchantController.TryCreateEncounterKey(model, out encounter)) return null;
        }
        else if (run.CurrentRoom is not RestSiteRoom ||
            !RestSiteEnchantController.TryCreateEncounterKey(player, out encounter)) return null;
        var key = (player.NetId, encounter, ancient);
        if (!network.Opportunities.TryGetValue(key, out var opportunity))
            network.Opportunities.Add(key, opportunity = new(run, network, player, encounter, ancient));
        return opportunity;
    }

    internal static bool UsesAuthority(Player player) =>
        RunManager.Instance.NetService.Type.IsMultiplayer() && RunEnchantmentRules.For(player.RunState) is not null;

    private static AncientEventModel? FindAncient(Player player) => RunManager.Instance.EventSynchronizer.Events
        .OfType<AncientEventModel>().FirstOrDefault(model => ReferenceEquals(model.Owner, player) &&
            !model.IsFinished && model.CurrentOptions.Count > 0);

    private bool CanUse() => !_network.Failed &&
        (Current(_owner, _ancient) == this) && (_ancient
            ? FindAncient(_owner) is { } model && AncientEnchantController.CanEnchant(model)
            : RestSiteEnchantController.CanEnchant(_owner));

    internal bool HasCandidate(CardModel card) =>
        CanUse() && RunEnchantmentRules.For(_run) is { } rules &&
        EnchantCandidateGenerator.HasCandidateWithRules(card, EnchantSession.GetBookCount(_owner), rules.ThirdParty, rules.Vanilla);

    internal void BeginRest() => _restActive = true;
    internal void EndRest()
    {
        _restActive = false;
        _offer.InvalidateSelection();
    }

    internal void CancelSelection()
    {
        _presented = [];
        _presentedCard = null;
        var net = RunManager.Instance.NetService;
        if (!LocalContext.IsMe(_owner) || !net.IsConnected || !CanUse()) return;
        var cancel = new EnchantPacket(EnchantPacketKind.Cancel, _owner.NetId, _encounter, _ancient,
            checked(++_network.NextRequest));
        if (net.Type == NetGameType.Host)
            _ = TaskHelper.RunSafely(HandleHost(_owner.NetId, cancel));
        else
            CustomMessageWrapper.Send(new EnchantRunMessage { Packet = cancel });
    }

    internal async Task<bool> WaitForCommit()
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        async Task Timeout() => await tree.ToSignal(tree.CreateTimer(15), SceneTreeTimer.SignalName.Timeout);
        if (await Task.WhenAny(_committed.Task, Timeout()) == _committed.Task) return await _committed.Task;
        Stop("Native rest-site success arrived without a committed Host result.");
        return false;
    }

    internal async Task<IReadOnlyList<MCEnchantmentCandidate>> Select(CardModel card)
    {
        _presented = [];
        _presentedCard = null;
        if (!LocalContext.IsMe(_owner) || !CanUse()) return [];
        var reply = await Ask(new(EnchantPacketKind.Request, _owner.NetId, _encounter, _ancient,
            checked(++_network.NextRequest), Index: (int)NetDeckCard.FromModel(card).DeckIndex,
            Deck: HostEnchantOffer.DigestDeck(_owner)), EnchantPacketKind.Offer);
        if (reply?.Items is not { Length: <= 3 } items ||
            reply.Deck != HostEnchantOffer.DigestDeck(_owner)) return [];
        // The client may not renumber a host revision. There is no per-peer offer negotiation.
        var choices = items.Select(item => item?.Resolve(_owner, card)).ToArray();
        if (choices.Any(item => item is null)) return [];
        _presented = choices.Select(item => item!).ToArray();
        _presentedCard = card;
        _revision = reply.Revision;
        return _presented;
    }

    internal async Task<bool> Confirm(CardModel card, MCEnchantmentCandidate candidate)
    {
        int index = Array.FindIndex(_presented, item => ReferenceEquals(item, candidate));
        if (!LocalContext.IsMe(_owner) || !ReferenceEquals(card, _presentedCard) || index < 0 || !CanUse()) return false;
        try
        {
            var reply = await Ask(new(EnchantPacketKind.Confirm, _owner.NetId, _encounter, _ancient,
                checked(++_network.NextRequest), _revision, index), EnchantPacketKind.Finish);
            if (reply is null) Stop("Confirmation outcome timed out.");
            return reply?.Success == true;
        }
        catch (Exception error)
        {
            Stop($"Confirmation outcome is unknown: {error}");
            return false;
        }
    }

    private async Task<EnchantPacket?> Ask(EnchantPacket packet, EnchantPacketKind expected)
    {
        if (_waiting is not null) return null;
        var completion = new TaskCompletionSource<EnchantPacket>();
        _waiting = completion;
        _waitingRequest = packet.Request;
        try
        {
            if (RunManager.Instance.NetService.Type == NetGameType.Host)
                _ = TaskHelper.RunSafely(HandleHost(_owner.NetId, packet));
            else
                CustomMessageWrapper.Send(new EnchantRunMessage { Packet = packet });
            var tree = (SceneTree)Engine.GetMainLoop();
            async Task Timeout() => await tree.ToSignal(tree.CreateTimer(15), SceneTreeTimer.SignalName.Timeout);
            if (await Task.WhenAny(completion.Task, Timeout()) != completion.Task) return null;
            var reply = await completion.Task;
            return reply.Kind == expected ? reply : null;
        }
        finally { _waiting = null; }
    }

    internal static async Task Receive(ulong sender, EnchantPacket packet)
    {
        var net = RunManager.Instance.NetService;
        if (net is NetClientGameService client && sender != client.HostNetId) return;
        if (RunManager.Instance.DebugOnlyGetState() is not { } run ||
            run.GetPlayer(packet.Owner) is not { } owner ||
            Current(owner, packet.Ancient) is not { } opportunity ||
            packet.Encounter != opportunity._encounter) return;
        try
        {
            if (net.Type == NetGameType.Host) await opportunity.HandleHost(sender, packet);
            else if (net is NetClientGameService) await opportunity.HandleClient(packet);
        }
        catch (Exception error)
        {
            opportunity.Stop($"Enchant message failed: {error}");
        }
    }

    private async Task HandleHost(ulong sender, EnchantPacket packet)
    {
        if (_network.Failed) return;
        if (packet.Kind == EnchantPacketKind.Receipt)
        {
            if (_pending?.Message is { } pending && packet.Request == pending.Request && packet.Revision == pending.Revision &&
                packet.Receipt is { } receipt) AcceptReceipt(sender, receipt);
            return;
        }
        if (sender != _owner.NetId || packet.Request <= _lastRequest ||
            packet.Kind is not (EnchantPacketKind.Request or EnchantPacketKind.Confirm or EnchantPacketKind.Cancel)) return;
        _lastRequest = packet.Request;
        if (packet.Kind == EnchantPacketKind.Cancel)
        {
            _offer.InvalidateSelection();
            return;
        }
        if (!_ancient && !_restActive)
        {
            Reply(packet with { Kind = packet.Kind == EnchantPacketKind.Request ? EnchantPacketKind.Offer : EnchantPacketKind.Finish,
                Items = [], Success = false });
            return;
        }
        if (packet.Kind == EnchantPacketKind.Request)
        {
            if (packet.Index >= 0 && packet.Index < _owner.Deck.Cards.Count && packet.Deck is { Length: 64 } digest &&
                _offer.TryOffer(sender, NetDeckCard.FromModel(_owner.Deck.Cards[packet.Index]), digest, out uint rev, out var items))
                Reply(packet with { Kind = EnchantPacketKind.Offer, Revision = rev, Items = items });
            else Reply(packet with { Kind = EnchantPacketKind.Offer, Items = [] });
            return;
        }
        var host = (NetHostGameService)RunManager.Instance.NetService;
        var peers = host.ConnectedPeers.Where(peer => peer.readyForBroadcasting).Select(peer => peer.peerId)
            .Append(host.NetId).ToArray();
        if (!peers.ToHashSet().SetEquals(_run.Players.Select(player => player.NetId)) ||
            !_offer.TryReserve(sender, packet.Revision, packet.Index, out var card, out var candidate) ||
            card is null || candidate is null)
        {
            Reply(packet with { Kind = EnchantPacketKind.Finish, Success = false });
            return;
        }
        var apply = packet with { Kind = EnchantPacketKind.Apply, Index = (int)NetDeckCard.FromModel(card).DeckIndex,
            Deck = HostEnchantOffer.DigestDeck(_owner), Items = [EnchantOfferItem.From(candidate)] };
        var transaction = new ActiveCommit(apply, new(peers));
        _pending = transaction;
        foreach (ulong peer in peers.Where(peer => peer != host.NetId))
            host.SendMessage(new CustomMessageWrapper { Message = new EnchantRunMessage { Packet = apply } }, peer);
        _ = TaskHelper.RunSafely(Expire(transaction));
        AcceptReceipt(host.NetId, await Apply(apply));
    }

    private async Task HandleClient(EnchantPacket packet)
    {
        if (_network.Failed) return;
        if (packet.Kind == EnchantPacketKind.Apply)
        {
            if (_applied) return;
            var receipt = await Apply(packet);
            CustomMessageWrapper.Send(new EnchantRunMessage { Packet = packet with
                { Kind = EnchantPacketKind.Receipt, Items = null, Receipt = receipt } });
            return;
        }
        if (packet.Kind == EnchantPacketKind.Finish && packet.Success && _applied)
        {
            _session.CompleteApplication();
            _committed.TrySetResult(true);
        }
        if (packet.Kind is EnchantPacketKind.Offer or EnchantPacketKind.Finish) Deliver(packet);
    }

    private async Task<EnchantApplicationReceipt> Apply(EnchantPacket message)
    {
        if (_applied) return new(false, null);
        _applied = true;
        EnchantApplicationReceipt Reject(string reason)
        {
            MainFile.Logger.Error($"[Enchant MP] Application refused for owner {_owner.NetId}: {reason}.");
            return new(false, null);
        }
        if ((!_ancient && !_restActive) || !CanUse() || RunEnchantmentRules.For(_run) is not { } rules)
            return Reject("opportunity is no longer available");
        if (message.Items is not [var item] || message.Index < 0 || message.Index >= _owner.Deck.Cards.Count)
            return Reject("invalid candidate or card index");
        if (message.Deck != HostEnchantOffer.DigestDeck(_owner))
            return Reject("pre-application deck digest differs");
        var card = _owner.Deck.Cards[message.Index];
        if (item.Resolve(_owner, card) is not { } candidate) return Reject("candidate no longer satisfies frozen rules");
        var ancient = _ancient ? FindAncient(_owner) : null;
        if (_ancient && ancient is null) return Reject("ancient event is no longer active");
        var before = new Enchanting.ThirdParty.AttachedEnchantments(card);
        bool success = await EnchantController.TryApplyCardEnchant(card, candidate, CanUse,
            () => ancient is null ? RestSiteEnchantController.CommitEnchant(_owner) : AncientEnchantController.CommitEnchant(ancient),
            () => ancient is null ? EnchantEntranceAdapter.ApplyCampfireEnchantSuccess(_owner) : EnchantEntranceAdapter.ApplyAncientEnchantSuccess(_owner),
            playLocalFeedback: LocalContext.IsMe(_owner), authorityRules: rules, transactionSession: _session);
        if (!success) return Reject("standard application or opportunity commit failed");
        return EnchantApplicationReceipt.Capture(_owner, card, item, before,
            candidate.ThirdParty is { } third ? third.ExpectedEffectiveAmount : item.EffectiveAmount);
    }

    private void AcceptReceipt(ulong sender, EnchantApplicationReceipt receipt)
    {
        if (_pending is not { } pending) return;
        switch (pending.Receipts.Accept(sender, receipt))
        {
            case EnchantReceiptStatus.Inconsistent:
                Stop($"Failed or inconsistent application receipt from player {sender}.");
                break;
            case EnchantReceiptStatus.Complete:
                _pending = null;
                _session.CompleteApplication();
                var done = pending.Message with { Kind = EnchantPacketKind.Finish, Success = true, Items = null };
                RunManager.Instance.NetService.SendMessage(new CustomMessageWrapper
                    { Message = new EnchantRunMessage { Packet = done } });
                _committed.TrySetResult(true);
                if (LocalContext.IsMe(_owner)) Deliver(done);
                break;
        }
    }

    private async Task Expire(ActiveCommit transaction)
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        await tree.ToSignal(tree.CreateTimer(10), SceneTreeTimer.SignalName.Timeout);
        if (ReferenceEquals(_pending, transaction) && RunManager.Instance.DebugOnlyGetState() == _run)
            Stop("Timed out waiting for application receipts.");
    }

    private void Reply(EnchantPacket packet)
    {
        var net = RunManager.Instance.NetService;
        if (_owner.NetId == net.NetId) Deliver(packet);
        else net.SendMessage(new CustomMessageWrapper { Message = new EnchantRunMessage { Packet = packet } }, _owner.NetId);
    }

    private void Deliver(EnchantPacket packet)
    {
        if (packet.Request == _waitingRequest) _waiting?.TrySetResult(packet);
    }

    private void Stop(string reason)
    {
        if (_network.Failed) return;
        _network.Failed = true;
        foreach (var opportunity in _network.Opportunities.Values)
        {
            if (opportunity._applied || opportunity._pending is not null)
                opportunity._session.StopAfterUncertainApplication();
            opportunity._committed.TrySetResult(false);
            opportunity._waiting?.TrySetResult(new(EnchantPacketKind.Finish, opportunity._owner.NetId,
                opportunity._encounter, opportunity._ancient, opportunity._waitingRequest));
        }
        MainFile.Logger.Error($"[Enchant MP] Stopping inconsistent run: {_encounter}, owner={_owner.NetId}. {reason}");
        var net = RunManager.Instance.NetService;
        Callable.From(() =>
        {
            if (RunManager.Instance.DebugOnlyGetState() == _run && net.IsConnected) net.Disconnect(NetError.ModMismatch);
        }).CallDeferred();
    }
}
