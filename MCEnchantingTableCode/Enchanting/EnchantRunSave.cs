using System.Runtime.CompilerServices;
using System.Text.Json;
using BaseLib.Patches.Saves;
using HarmonyLib;
using MCEnchantingTable.MCEnchantingTableCode.Enchanting.ThirdParty;
using MCEnchantingTable.MCEnchantingTableCode.Networking;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Hooks;
using MCEnchantingTable.MCEnchantingTableCode.RestSite;
using MCEnchantingTable.MCEnchantingTableCode.Ancient;

namespace MCEnchantingTable.MCEnchantingTableCode.Enchanting;

internal enum EnchantCommitState { Open, Applying, Complete, Quarantined }

internal sealed record SavedEnchantRoll(int Index, EnchantOfferItem[] Items);
internal sealed record SavedEnchantOpportunity(ulong Owner, string Encounter, string DeckDigest,
    EnchantCommitState Commit, SavedEnchantRoll[] Rolls);

internal static class EnchantRunSave
{
    private const int Schema = 1;
    private const string Key = "MCEnchantingTable.enchantRun";
    private const int MaxBytes = 512 * 1024;
    private sealed record Snapshot(int Version, int RulesVersion, string Gameplay, ThirdPartySettings Settings,
        string Directory, string Digest, SavedEnchantOpportunity[] Opportunities);

    private sealed class RunData
    {
        internal Dictionary<(ulong Owner, string Encounter), EnchantSession> Sessions { get; } = new();
        internal Dictionary<(ulong Owner, string Encounter), SavedEnchantOpportunity> Restored { get; } = new();
        internal HashSet<(ulong Owner, string Encounter)> EnteredRestoredAncients { get; } = new();
    }

    private static readonly ConditionalWeakTable<RunState, RunData> Runs = new();

    internal static void Install() =>
        ExtendedSaveHandlers<IRunState, SerializableRun>.RegisterSave<string>(Key,
            Capture, Restore, (json, writer) =>
            {
                var bytes = System.Text.Encoding.UTF8.GetBytes(json);
                if (bytes.Length > MaxBytes) throw new InvalidDataException("MC enchant save exceeds limit.");
                writer.WriteInt(bytes.Length);
                writer.WriteBytes(bytes, bytes.Length);
            }, reader =>
            {
                int count = reader.ReadInt();
                if (count < 0 || count > MaxBytes) throw new InvalidDataException("Invalid MC enchant save length.");
                var bytes = new byte[count];
                reader.ReadBytes(bytes, count);
                return new System.Text.UTF8Encoding(false, true).GetString(bytes);
            });

    internal static void Attach(Player owner, string encounter, EnchantSession session)
    {
        if (owner.RunState is not RunState run || RunEnchantmentRules.For(run) is null) return;
        var data = Runs.GetOrCreateValue(run);
        var key = (owner.NetId, encounter);
        foreach (var obsolete in data.Sessions.Where(pair => pair.Key != key &&
                     (ReferenceEquals(pair.Value, session) || !AtLocation(run, pair.Key.Encounter))).Select(pair => pair.Key).ToArray())
            data.Sessions.Remove(obsolete);
        if (data.Sessions.TryGetValue(key, out var previous) && !ReferenceEquals(previous, session))
            session.Restore(previous.Snapshot(), owner);
        else if (data.Restored.Remove(key, out var restored))
            session.Restore(restored, owner);
        data.Sessions[key] = session;
    }

    internal static bool IsBlocked(Player owner, string encounter)
    {
        if (owner.RunState is not RunState run || !Runs.TryGetValue(run, out var data)) return false;
        var key = (owner.NetId, encounter);
        return data.Sessions.TryGetValue(key, out var session) && session.Stopped ||
            data.Restored.TryGetValue(key, out var saved) && saved.Commit != EnchantCommitState.Open;
    }

    internal static bool IsRestCheckpoint(Player owner) =>
        owner.RunState is RunState run && Runs.TryGetValue(run, out var data) &&
        RestSiteEnchantController.TryCreateEncounterKey(owner, out var encounter) &&
        data.Restored.ContainsKey((owner.NetId, encounter));

    // The stock pause-menu path returns to its last checkpoint. Write a new native
    // checkpoint only for an MC encounter whose room has an explicit resume path.
    internal static async Task Checkpoint()
    {
        var manager = RunManager.Instance;
        if (!manager.ShouldSave || manager.NetService.Type != NetGameType.Singleplayer ||
            manager.DebugOnlyGetState() is not { } run || !Runs.TryGetValue(run, out var data) ||
            !data.Sessions.Keys.Any(key => AtLocation(run, key.Encounter))) return;
        var room = run.CurrentRoom;
        if (room is not RestSiteRoom && room is not EventRoom { CanonicalEvent: AncientEventModel }) return;
        string? expected = Capture(run);
        await SaveManager.Instance.SaveRun(room, saveProgress: false);
        var save = SaveManager.Instance.LoadRunSave();
        if (!save.Success || save.SaveData is not { } snapshot ||
            ExtendedSaveHandlers<IRunState, SerializableRun>.ExtendedData[snapshot]
                .DictForType<string>().GetValueOrDefault(Key) != expected)
            throw new IOException("MC enchant checkpoint was not written.");
    }

    [HarmonyPatch(typeof(AbstractRoom), nameof(AbstractRoom.FromSerializable))]
    private static class RestoreRestSite
    {
        private static bool Prefix(SerializableRoom? serializableRoom, IRunState? runState, ref AbstractRoom? __result)
        {
            if (serializableRoom?.RoomType != RoomType.RestSite || runState is not RunState run ||
                !Runs.TryGetValue(run, out var data)) return true;
            var rest = data.Restored.Values.Where(saved => AtLocation(run, saved.Encounter) &&
                saved.Encounter.Count(c => c == ':') == 2).ToDictionary(saved => saved.Owner);
            if (rest.Count == 0) return true;
            bool everyoneFinished = run.Players.All(player =>
                rest.TryGetValue(player.NetId, out var saved) &&
                (saved.Commit != EnchantCommitState.Open ||
                    run.CurrentMapPointHistoryEntry?.GetEntry(player.NetId).RestSiteChoices.Count > 0) &&
                Hook.ShouldDisableRemainingRestSiteOptions(run, player));
            __result = everyoneFinished ? new MapRoom() : new RestSiteRoom();
            return false;
        }
    }

    [HarmonyPatch(typeof(NGame), nameof(NGame.ReturnToMainMenu))]
    private static class SaveBeforeMenu
    {
        private static readonly AsyncLocal<bool> Resuming = new();
        private static bool Prefix(NGame __instance, ref Task __result)
        {
            if (Resuming.Value) return true;
            __result = SaveAndReturn(__instance);
            return false;
        }

        private static async Task SaveAndReturn(NGame game)
        {
            await Checkpoint();
            Resuming.Value = true;
            try { await game.ReturnToMainMenu(); }
            finally { Resuming.Value = false; }
        }
    }

    [HarmonyPatch(typeof(RunManager), nameof(RunManager.LoadIntoLatestMapCoord))]
    private static class RestoreInitialAncient
    {
        private static bool Prefix(RunManager __instance, AbstractRoom? preFinishedRoom, ref Task __result)
        {
            if (preFinishedRoom is not EventRoom { IsPreFinished: false, CanonicalEvent: AncientEventModel } ||
                __instance.DebugOnlyGetState() is not { } run || run.VisitedMapCoords.Count != 0 ||
                !Runs.TryGetValue(run, out var data) || !data.Restored.Values.Any(saved => AtLocation(run, saved.Encounter)))
                return true;
            __result = __instance.EnterRoom(preFinishedRoom);
            return false;
        }
    }

    [HarmonyPatch(typeof(AncientEventModel), "BeforeEventStarted")]
    private static class KeepSavedAncientHealth
    {
        private static void Prefix(AncientEventModel __instance, ref bool isPreFinished)
        {
            if (isPreFinished || __instance.Owner is not { } player || player.RunState is not RunState run ||
                !Runs.TryGetValue(run, out var data) ||
                !AncientEnchantController.TryCreateEncounterKey(__instance, out string encounter)) return;
            var key = (player.NetId, encounter);
            // Only the native entry-heal method sees this flag. The event still
            // constructs its normal options from the actual open/finished state.
            if (data.Restored.ContainsKey(key) && data.EnteredRestoredAncients.Add(key))
                isPreFinished = true;
        }
    }

    private static string? Capture(IRunState state)
    {
        if (state is not RunState run || RunEnchantmentRules.For(run) is not { } rules) return null;
        var data = Runs.GetOrCreateValue(run);
        var active = data.Restored.Values.Concat(data.Sessions.Where(pair => AtLocation(run, pair.Key.Encounter))
                .Select(pair => pair.Value.Snapshot()))
            .Where(saved => AtLocation(run, saved.Encounter))
            .OrderBy(saved => saved.Owner).ThenBy(saved => saved.Encounter, StringComparer.Ordinal).ToArray();
        var json = JsonSerializer.Serialize(new Snapshot(Schema, EvidenceCache.RuleVersion, rules.GameplayJson,
            rules.ThirdParty.FrozenSettings, rules.ThirdParty.EffectiveDirectory, rules.Digest, active));
        if (System.Text.Encoding.UTF8.GetByteCount(json) > MaxBytes)
            throw new InvalidDataException("MC enchant save exceeds limit.");
        return json;
    }

    private static bool AtLocation(RunState run, string encounter)
    {
        string location = FormattableString.Invariant(
            $"{run.CurrentActIndex}:{run.CurrentMapCoord?.col ?? -1}:{run.CurrentMapCoord?.row ?? -1}");
        return encounter == location || encounter.StartsWith(location + ":", StringComparison.Ordinal);
    }

    [HarmonyPatch(typeof(RunState), nameof(RunState.FromSerializable))]
    private static class BeforeRunMaterialization
    {
        private static void Prefix(SerializableRun save)
        {
            string? json = ExtendedSaveHandlers<IRunState, SerializableRun>.ExtendedData[save]
                .DictForType<string>().GetValueOrDefault(Key);
            if (json is null) return;
            ValidateRestoreRisk(save);
            var snapshot = ReadSnapshot(json);
            // Only attached cards risk a silent native DeprecatedEnchantment substitution.
            var registered = ModelDb.All.OfType<EnchantmentModel>()
                .GroupBy(m => m.Id.ToString(), StringComparer.Ordinal).Where(g => g.Count() == 1)
                .Select(g => g.Key).ToHashSet(StringComparer.Ordinal);
            foreach (var card in save.Players.SelectMany(player => player.Deck))
                if (card.Enchantment is { } attached && (attached.Id is null || !registered.Contains(attached.Id.ToString())))
                    throw new InvalidDataException($"Cannot restore attached enchantment {attached.Id}.");
            if (save.Players.Count > 1 && snapshot.Opportunities.Any(saved =>
                    saved?.Commit is EnchantCommitState.Applying or EnchantCommitState.Quarantined))
                throw new InvalidDataException("The saved multiplayer enchant transaction has no confirmed outcome.");
        }
    }

    private static Snapshot ReadSnapshot(string json)
    {
        if (System.Text.Encoding.UTF8.GetByteCount(json) > MaxBytes)
            throw new InvalidDataException("MC enchant save exceeds limit.");
        var snapshot = JsonSerializer.Deserialize<Snapshot>(json);
        if (snapshot is null || snapshot.Version != Schema || snapshot.RulesVersion is not (17 or EvidenceCache.RuleVersion) ||
            string.IsNullOrEmpty(snapshot.Directory) || snapshot.Digest is not { Length: 64 } ||
            snapshot.Settings is null || snapshot.Opportunities is null)
            throw new InvalidDataException("Unsupported MC enchant save schema or analysis version.");
        return snapshot;
    }

    internal static void ValidateMultiplayerCheckpoint(SerializableRun save)
    {
        string? json = ExtendedSaveHandlers<IRunState, SerializableRun>.ExtendedData[save]
            .DictForType<string>().GetValueOrDefault(Key);
        if (json is null) return;
        ValidateRestoreRisk(save);
        var snapshot = ReadSnapshot(json);
        if (snapshot.Opportunities.Any(saved => saved?.Commit is EnchantCommitState.Applying or EnchantCommitState.Quarantined))
            throw new InvalidDataException("The saved multiplayer enchant transaction has no confirmed outcome.");
        ValidateDirectory(snapshot, true);
    }

    internal static void ValidateRestoreCheckpoint(SerializableRun save)
    {
        if (ExtendedSaveHandlers<IRunState, SerializableRun>.ExtendedData[save]
            .DictForType<string>().GetValueOrDefault(Key) is not null) ValidateRestoreRisk(save);
    }

    private static void ValidateRestoreRisk(SerializableRun save)
    {
        if (!KnownRuntimeIssues.HasRestoreBlockers(save.Players.Count > 1, save.CurrentActIndex)) return;
        var affected = RegisteredEnchantmentCatalog.Entries.FirstOrDefault(entry =>
            entry.Identity.Origin == ModelOrigin.ThirdParty &&
            KnownRuntimeIssues.BlocksRestore(entry.Identity, save.Players.Count > 1, save.CurrentActIndex));
        if (affected is not null)
        {
            var error = new InvalidDataException($"Continue is unavailable in act {save.CurrentActIndex + 1} with source {affected.Identity.AssemblyIdentity} ({affected.Identity.ModuleVersionId}): this release has a confirmed native permanent-deck restore risk. Use a fixed upstream release. Disabling MC candidates does not disable upstream callbacks.");
            error.Data["Source"] = affected.Identity.ModId;
            error.Data["Version"] = affected.Identity.ModVersion;
            throw error;
        }
    }

    private static RunEnchantmentRules ValidateDirectory(Snapshot snapshot, bool multiplayer) =>
        RunEnchantmentRules.Bind(snapshot.Gameplay, snapshot.Settings, snapshot.Directory, snapshot.Digest,
            snapshot.RulesVersion, multiplayer);

    private static void Restore(IRunState state, string? json)
    {
        if (json is null || state is not RunState run) return;
        try
        {
            var snapshot = ReadSnapshot(json);
            var rules = ValidateDirectory(snapshot, run.Players.Count > 1 || snapshot.Settings.ResolvedModelStates);
            // Extra payloads are restored by their owner. Inspect the live models only.
            var registered = ModelDb.All.OfType<EnchantmentModel>().Select(e => e.Id).ToHashSet();
            foreach (var card in run.Players.SelectMany(player => player.Deck.Cards))
                foreach (var attached in ThirdParty.AttachedEnchantments.All(card))
                    if (!registered.Contains(attached.Id) || !ReferenceEquals(attached.Card, card))
                        throw new InvalidDataException("Invalid restored enchantment: " + attached.Id);
            var data = new RunData();
            foreach (var saved in snapshot.Opportunities)
            {
                if (saved is null || saved.Encounter is null || saved.DeckDigest is not { Length: 64 } ||
                    saved.Rolls is null || !Enum.IsDefined(saved.Commit) ||
                    !run.Players.Any(player => player.NetId == saved.Owner) ||
                    !data.Restored.TryAdd((saved.Owner, saved.Encounter), saved.Commit == EnchantCommitState.Applying
                        ? saved with { Commit = EnchantCommitState.Quarantined } : saved))
                    throw new InvalidDataException("Invalid saved enchant opportunity.");
            }
            RunEnchantmentRules.Restore(run, rules);
            Runs.Add(run, data);
        }
        catch (Exception error)
        {
            MainFile.Logger.Error($"[7C] Cannot restore MC enchant rules: {error.Message}");
            throw new InvalidDataException("Cannot safely continue this MC Enchanting Table run: " + error.Message, error);
        }
    }
}
