using System.Text;
using System.Text.Json;
using BaseLib.Abstracts;
using Godot;
using HarmonyLib;
using MCEnchantingTable.MCEnchantingTableCode.Config;
using MCEnchantingTable.MCEnchantingTableCode.Enchanting;
using MCEnchantingTable.MCEnchantingTableCode.Enchanting.ThirdParty;
using MCEnchantingTable.MCEnchantingTableCode.Rules;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby;

namespace MCEnchantingTable.MCEnchantingTableCode.Networking;

[HarmonyPatch]
internal static class LobbyRulePreflight
{
    private sealed record Pending(uint Attempt, RunEnchantmentRules Rules, HashSet<ulong> Waiting,
        ulong[] Participants, string Seed, List<MegaCrit.Sts2.Core.Models.ModifierModel> Modifiers)
    {
        internal bool BeginSent { get; set; }
    }

    private static StartRunLobby? _lobby;
    private static Pending? _host;
    private static (uint Attempt, RunEnchantmentRules Rules)? _client;
    private static uint _attempt;
    private static uint _lastOffer;
    private static uint _receivedBegin;
    private static bool _committing;
    private static bool _rejected;
    private const string BeginPrefix = "begin:";
    internal static bool IsolateThirdParty { get; set; }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(StartRunLobby), nameof(StartRunLobby.SetReady))]
    private static void TrackReady(StartRunLobby __instance, bool ready)
    {
        Track(__instance);
        if (!ready) Cancel(__instance);
    }

    private static void Track(StartRunLobby lobby)
    {
        if (ReferenceEquals(lobby, _lobby) || !lobby.NetService.Type.IsMultiplayer()) return;
        _lobby = lobby;
        _host = null;
        _client = null;
        _lastOffer = 0;
        _receivedBegin = 0;
        _rejected = false;
        lobby.PlayerConnected += _ => Cancel(lobby);
        lobby.PlayerDisconnected += _ => Cancel(lobby);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(StartRunLobby), "HandlePlayerReadyMessage")]
    private static void CheckRemoteReady(StartRunLobby __instance, LobbyPlayerSetReadyMessage message)
    {
        if (!message.ready) Cancel(__instance);
    }

    private static void Cancel(StartRunLobby lobby)
    {
        if (!ReferenceEquals(_lobby, lobby) || _committing) return;
        _host = null;
        _client = null;
        _receivedBegin = 0;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(StartRunLobby), nameof(StartRunLobby.CleanUp))]
    private static void CleanUp(StartRunLobby __instance)
    {
        if (!ReferenceEquals(_lobby, __instance)) return;
        Cancel(__instance);
        _lobby = null;
        IsolateThirdParty = false;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(StartRunLobby), "BeginRunForAllPlayers")]
    private static bool BeforeHostBegin(StartRunLobby __instance, string seed,
        List<MegaCrit.Sts2.Core.Models.ModifierModel> modifiers)
    {
        if (__instance.NetService.Type != NetGameType.Host || _committing) return true;
        Track(__instance);
        if (_rejected || _host is not null || !__instance.IsAboutToBeginGame()) return false;
        try
        {
            bool enabled = GameplaySettings.LocalThirdParty.Enabled;
            if (enabled) RegisteredEnchantmentCatalog.Refresh();
            var preferences = LobbyRuleOffer.EffectivePreferences(enabled);
            var rules = RunEnchantmentRules.Build(GameplaySettings.SerializeLocalGameplaySettings(), preferences);
            var participants = __instance.Players.Select(p => p.id).Order().ToArray();
            var waiting = participants.Where(id => id != __instance.NetService.NetId).ToHashSet();
            if (waiting.Count == 0) return false;
            var offer = new LobbyRuleOffer(LobbyRuleOffer.CurrentVersion, EvidenceCache.RuleVersion,
                rules.GameplayJson, preferences, rules.Digest);
            var payload = JsonSerializer.Serialize(offer);
            if (Encoding.UTF8.GetByteCount(payload) > LobbyRuleMessage.MaxBytes) throw new InvalidDataException("Rule offer too large.");
            uint attempt = checked(++_attempt);
            _host = new(attempt, rules, waiting, participants, seed, modifiers.ToList());
            foreach (ulong peer in waiting)
                __instance.NetService.SendMessage(new CustomMessageWrapper
                    { Message = new LobbyRuleMessage { Attempt = attempt, Payload = payload } }, peer);
            TaskHelper.RunSafely(Expire(__instance, attempt));
        }
        catch (Exception e) { Reject(__instance, e.Message); }
        return false;
    }

    private static async Task Expire(StartRunLobby lobby, uint attempt)
    {
        if (Engine.GetMainLoop() is not SceneTree tree) return;
        await tree.ToSignal(tree.CreateTimer(12), SceneTreeTimer.SignalName.Timeout);
        if (ReferenceEquals(lobby, _lobby) && _host?.Attempt == attempt)
            Reject(lobby, "Timed out waiting for activity rule confirmations.");
    }

    internal static void Receive(LobbyRuleMessage message, ulong sender)
    {
        if (_rejected || _lobby is not { } lobby) return;
        if (message.IsAnswer && lobby.NetService.Type == NetGameType.Host)
        {
            if (_host is not { } pending || message.Attempt != pending.Attempt || !pending.Waiting.Contains(sender)) return;
            if (pending.BeginSent && !message.Malformed && message.Payload == pending.Rules.Digest) return;
            if (message.Malformed || message.Payload != (pending.BeginSent ? BeginPrefix : "") + pending.Rules.Digest)
            {
                Reject(lobby, $"Peer {sender} rejected the offer or built a different activity directory.");
                return;
            }
            pending.Waiting.Remove(sender);
            if (pending.Waiting.Count != 0) return;
            if (!lobby.IsAboutToBeginGame() || !pending.Participants.SequenceEqual(lobby.Players.Select(p => p.id).Order()))
            {
                Cancel(lobby);
                return;
            }

            if (!pending.BeginSent)
            {
                pending.BeginSent = true;
                pending.Waiting.UnionWith(pending.Participants.Where(id => id != lobby.NetService.NetId));
                foreach (ulong peer in pending.Waiting)
                    lobby.NetService.SendMessage(new CustomMessageWrapper { Message = new LobbyRuleMessage
                        { Attempt = pending.Attempt, Payload = BeginPrefix + pending.Rules.Digest } }, peer);
                return;
            }
            _committing = true;
            var previous = RunEnchantmentRules.ConfirmedLobbyRules.Value;
            try
            {
                GameplaySettings.ActivateSession(pending.Rules.GameplayJson, "ConfirmedHost");
                BookRulesSession.PendingNewRunSnapshot = BookRulesSnapshot.FromGlobalSettings();
                RunEnchantmentRules.ConfirmedLobbyRules.Value = pending.Rules;
                AccessTools.Method(typeof(StartRunLobby), "BeginRunForAllPlayers").Invoke(lobby, [pending.Seed, pending.Modifiers]);
            }
            catch (Exception e) { Reject(lobby, e.GetBaseException().Message); }
            finally
            {
                RunEnchantmentRules.ConfirmedLobbyRules.Value = previous;
                _committing = false;
                _host = null;
            }
        }
        else if (!message.IsAnswer && lobby.NetService is NetClientGameService client && sender == client.HostNetId)
        {
            // Bind native Run start to a confirmed attempt through our existing
            // reliable message. Never append bytes to another library's native tail.
            if (!message.Malformed && _client is { } approved && message.Attempt == approved.Attempt &&
                message.Payload == BeginPrefix + approved.Rules.Digest)
            {
                ReadBegin(message.Attempt, approved.Rules.GameplayJson);
                Reply(lobby, message.Attempt, message.Payload);
                return;
            }
            if (message.Attempt <= _lastOffer) return;
            _lastOffer = message.Attempt;
            _client = null;
            try
            {
                if (message.Malformed) throw new InvalidDataException("Malformed rule payload.");
                var offer = LobbyRuleOffer.Parse(message.Payload);
                if (offer.Preferences.Enabled) RegisteredEnchantmentCatalog.Refresh();
                var rules = RunEnchantmentRules.Build(offer.Gameplay, offer.Preferences);
                if (rules.Digest != offer.Digest)
                    throw new InvalidDataException($"Activity directory mismatch. Host={offer.Digest} local={rules.Digest}.");
                _client = (message.Attempt, rules);
                Reply(lobby, message.Attempt, rules.Digest);
            }
            catch (Exception e)
            {
                MainFile.Logger.Error($"[Lobby rules] {e.Message}");
                Reply(lobby, message.Attempt, "");
                Reject(lobby, e.Message);
            }
        }
    }

    private static void Reply(StartRunLobby lobby, uint attempt, string digest) =>
        CustomMessageWrapper.Send(new LobbyRuleMessage { Attempt = attempt, IsAnswer = true, Payload = digest }, lobby.NetService);

    internal static void ReadBegin(uint attempt, string gameplay)
    {
        _receivedBegin = _client is { } approved && approved.Attempt == attempt &&
            approved.Rules.GameplayJson == gameplay ? attempt : 0;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(StartRunLobby), "HandleLobbyBeginRunMessage")]
    private static bool BeforeClientBegin(StartRunLobby __instance, ulong senderId, out RunEnchantmentRules? __state)
    {
        __state = RunEnchantmentRules.ConfirmedLobbyRules.Value;
        if (__instance.NetService is not NetClientGameService client || senderId != client.HostNetId) return false;
        Track(__instance);
        if (_rejected) return false;
        if (_client is not { } approved || _receivedBegin != approved.Attempt)
        {
            Reject(__instance, "Run start did not match a confirmed rule offer.");
            return false;
        }
        _client = null;
        _receivedBegin = 0;
        GameplaySettings.ActivateSession(approved.Rules.GameplayJson, "ConfirmedHostSync");
        BookRulesSession.PendingNewRunSnapshot = BookRulesSnapshot.FromGlobalSettings();
        RunEnchantmentRules.ConfirmedLobbyRules.Value = approved.Rules;
        return true;
    }

    [HarmonyFinalizer]
    [HarmonyPatch(typeof(StartRunLobby), "HandleLobbyBeginRunMessage")]
    private static void AfterClientBegin(RunEnchantmentRules? __state) =>
        RunEnchantmentRules.ConfirmedLobbyRules.Value = __state;

    private static void Reject(StartRunLobby lobby, string reason)
    {
        if (_rejected) return;
        _rejected = true;
        Cancel(lobby);
        MainFile.Logger.Error($"[Lobby rules] Start blocked: {reason}");
        // ENet is still polling the connection while dispatching a received packet.
        Callable.From(() =>
        {
            if (ReferenceEquals(lobby, _lobby) && lobby.NetService.IsConnected)
                lobby.NetService.Disconnect(NetError.ModMismatch);
        }).CallDeferred();
    }
}
