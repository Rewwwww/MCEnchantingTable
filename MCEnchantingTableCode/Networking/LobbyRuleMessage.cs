using System.Text;
using System.Text.Json;
using BaseLib.Abstracts;
using MCEnchantingTable.MCEnchantingTableCode.Config;
using MCEnchantingTable.MCEnchantingTableCode.Enchanting.ThirdParty;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;

namespace MCEnchantingTable.MCEnchantingTableCode.Networking;

internal sealed record LobbyRuleOffer(int Version, int RulesVersion, string Gameplay, ThirdPartySettings Preferences,
    string Digest)
{
    internal const int CurrentVersion = 3;

    internal static ThirdPartySettings EffectivePreferences(bool enabled)
    {
        var local = GameplaySettings.LocalThirdParty.Snapshot();
        if (!enabled || !local.Enabled)
            return local with { Enabled = false, ResolvedModelStates = true, Sources = null, Models = null, EnabledModels = null };
        var entries = RegisteredEnchantmentCatalog.Entries
            .Where(entry => entry.Identity.Origin == ModelOrigin.ThirdParty && entry.Identity.ModId is not null).ToArray();
        var identities = entries.Select(entry => entry.Identity).ToArray();
        var sources = identities.Select(id => id.ModId!).ToHashSet(StringComparer.Ordinal);
        var models = identities.Select(ThirdPartySettings.Key).ToHashSet(StringComparer.Ordinal);
        return local with
        {
            Sources = Filter(local.Sources, sources),
            ResolvedModelStates = true,
            EnabledModels = entries
                .Where(entry => !(local.EnabledModels?.GetValueOrDefault(ThirdPartySettings.Key(entry.Identity), entry.DefaultEnabled)
                    ?? entry.DefaultEnabled))
                .Select(entry => ThirdPartySettings.Key(entry.Identity)).Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal).ToDictionary(key => key, _ => false, StringComparer.Ordinal),
            Models = Filter(local.Models, models)
        };
    }

    private static Dictionary<string, T> Filter<T>(Dictionary<string, T>? values, HashSet<string> keys) =>
        (values ?? []).Where(x => keys.Contains(x.Key)).OrderBy(x => x.Key, StringComparer.Ordinal)
            .ToDictionary(x => x.Key, x => x.Value, StringComparer.Ordinal);

    internal static LobbyRuleOffer Parse(string json)
    {
        var offer = JsonSerializer.Deserialize<LobbyRuleOffer>(json) ?? throw new InvalidDataException("Missing rule offer.");
        if (offer.Version != CurrentVersion || offer.RulesVersion != EvidenceCache.RuleVersion)
            throw new InvalidDataException("Unsupported rule protocol or analysis version.");
        if (offer.Preferences is not { PerBook: >= 0 and <= 1, Cap: >= 0 and <= 999, Decay: >= 0 and <= 1, Slots: >= 0 and <= 7 } p ||
            !p.ResolvedModelStates || p.Models?.Values.Any(mask => mask is < 0 or > 7) == true ||
            string.IsNullOrEmpty(offer.Gameplay) || offer.Digest is not { Length: 64 } ||
            !string.Equals(JsonSerializer.Serialize(offer), json, StringComparison.Ordinal))
            throw new InvalidDataException("Malformed or noncanonical rule offer.");
        return offer;
    }
}

// BaseLib discovers this type through its existing custom-message registry.
internal sealed class LobbyRuleMessage : ICustomMessage
{
    internal const int MaxBytes = 48 * 1024;
    internal uint Attempt { get; set; }
    internal bool IsAnswer { get; set; }
    internal string Payload { get; set; } = "";
    internal bool Malformed { get; private set; }

    public bool ShouldBroadcast => false;
    public bool ShouldBuffer => false;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.VeryDebug;

    public void HandleMessage(ulong senderId) => LobbyRulePreflight.Receive(this, senderId);

    public void Serialize(PacketWriter writer)
    {
        var bytes = Encoding.UTF8.GetBytes(Payload);
        if (bytes.Length > MaxBytes) throw new InvalidDataException("Rule payload exceeds limit.");
        writer.WriteUInt(Attempt);
        writer.WriteBool(IsAnswer);
        writer.WriteInt(bytes.Length);
        writer.WriteBytes(bytes, bytes.Length);
    }

    public void Deserialize(PacketReader reader)
    {
        try
        {
            Attempt = reader.ReadUInt();
            IsAnswer = reader.ReadBool();
            int length = reader.ReadInt();
            if (length is < 0 or > MaxBytes || (IsAnswer && length > 70))
                throw new InvalidDataException("Invalid rule message length.");
            var bytes = new byte[length];
            reader.ReadBytes(bytes, length);
            Payload = new UTF8Encoding(false, true).GetString(bytes);
        }
        catch (Exception e) when (e is ArgumentException or IndexOutOfRangeException or InvalidDataException or OverflowException)
        {
            Malformed = true;
        }
    }
}
