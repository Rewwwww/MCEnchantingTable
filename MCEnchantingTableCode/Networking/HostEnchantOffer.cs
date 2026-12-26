using System.Security.Cryptography;
using MCEnchantingTable.MCEnchantingTableCode.Enchanting;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer;
using MCEnchantingTable.MCEnchantingTableCode.Enchanting.ThirdParty;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Runs;

namespace MCEnchantingTable.MCEnchantingTableCode.Networking;

internal sealed record EnchantOfferItem(string ModelId, string? SourceMod, int Slot, int Level,
    int InputAmount, int EffectiveAmount)
{
    internal static EnchantOfferItem From(MCEnchantmentCandidate c) => new(c.EnchantmentModelId.ToString(),
        c.ThirdParty?.Identity.ModId, c.Slot, (int)c.Level, c.ThirdParty?.InputAmount ?? c.Amount,
        c.ThirdParty?.EffectiveAmount ?? c.Amount);
    // Resolution never rolls RNG and never reconstitutes authority from local preferences.
    internal MCEnchantmentCandidate? Resolve(Player owner, CardModel card)
    {
        try { return ResolveChecked(owner, card); }
        catch (Exception error)
        {
            MainFile.Logger.Warn($"Cannot bind enchantment {ModelId} to {card.Id}: {error.Message}");
            return null;
        }
    }

    private MCEnchantmentCandidate? ResolveChecked(Player owner, CardModel card)
    {
        if (!ReferenceEquals(card.Owner, owner) || Slot is < 0 or > 2 ||
            RunEnchantmentRules.For(owner.RunState) is not { } rules) return null;

        int books = EnchantSession.GetBookCount(owner);
        var slots = rules.Vanilla.GetBand(Math.Max(0, books)).Slots;
        if (Slot >= slots.Count) return null;
        if (SourceMod is { } source)
        {
            if (Level != default(int)) return null;
            var thirdParty = rules.ThirdParty.ResolveFrozenCandidate(card, books, Slot,
                ModelId, source, InputAmount, EffectiveAmount);
            return thirdParty is null ? null : new(thirdParty.ModelId, (MCEnchantmentLevel)Level, InputAmount,
                "", "", "") { ThirdParty = thirdParty, Slot = Slot };
        }

        if (InputAmount != EffectiveAmount ||
            !slots[Slot].LevelWeights.ContainsKey((MCEnchantmentLevel)Level)) return null;
        var entry = rules.Vanilla.Entries.FirstOrDefault(item => item.ModelId.ToString() == ModelId);
        if (entry is null) return null;
        var candidate = new MCEnchantmentCandidate(entry.ModelId, (MCEnchantmentLevel)Level, InputAmount,
            entry.ModelId.Entry + ".title", entry.ModelId.Entry + ".description", entry.IconPath) { Slot = Slot };
        return MCEnchantmentConfig.ValidateCandidate(card, candidate, out _, rules.Vanilla) ? candidate : null;
    }
}

/// <summary>Host-side reservation for one player's selected card within one active opportunity.</summary>
internal sealed class HostEnchantOffer(Player owner, EnchantSession session, Func<bool> canUse)
{
    private CardModel? _card;
    private NetDeckCard _reference;
    private string? _deckDigest;
    private IReadOnlyList<MCEnchantmentCandidate> _candidates = [];
    private uint _revision;
    private bool _reserved;

    internal void InvalidateSelection() => _card = null;

    // The digest guards deck topology and serialized state. Object identity is checked separately
    // on the host so replacing a card with an identical copy cannot reuse its confirmation.
    internal static string DigestDeck(Player player)
    {
        // Legacy decks keep their old digest. Out-of-packet single-player values must retain all 32 bits.
        if (player.Deck.Cards.SelectMany(AttachedEnchantments.All).Any(e => !ParameterRule.FitsPacket(e.Amount)))
        {
            if (RunManager.Instance.NetService?.Type.IsMultiplayer() == true)
                throw new InvalidDataException("Deck enchantment exceeds packet range.");
            return Convert.ToHexString(SHA256.HashData(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(
                player.Deck.Cards.Select(c => c.ToSerializable()).ToArray())));
        }
        var writer = new PacketWriter();
        writer.WriteInt(player.Deck.Cards.Count);
        foreach (var card in player.Deck.Cards)
            writer.Write(card.ToSerializable());
        return Convert.ToHexString(SHA256.HashData(writer.Buffer.AsSpan(0, writer.BytePosition)));
    }

    internal bool TryOffer(ulong sender, NetDeckCard reference, string deckDigest,
        out uint revision, out EnchantOfferItem[] items)
    {
        revision = 0;
        items = [];
        if (sender != owner.NetId) return false;
        InvalidateSelection();
        if (!CanOperate(sender) || reference.DeckIndex >= owner.Deck.Cards.Count ||
            !string.Equals(deckDigest, DigestDeck(owner), StringComparison.Ordinal)) return false;

        var card = reference.ToCardModel(owner);
        if (!session.HasHostCandidate(owner, card)) return false;
        if (_revision == uint.MaxValue) return false;
        // Only the host can shorten a roll, before assigning indices to the outgoing revision.
        // Leave the session cache intact so a failed check cannot purchase another roll.
        var candidates = session.GetHostCandidates(owner, card)
            .Where(c => EnchantOfferItem.From(c).Resolve(owner, card) is not null).ToArray();
        if (candidates.Length == 0) return false;
        _card = card;
        _reference = reference;
        _deckDigest = deckDigest;
        _candidates = candidates;
        revision = ++_revision;
        items = candidates.Select(EnchantOfferItem.From).ToArray();
        return true;
    }

    internal bool TryReserve(ulong sender, uint revision, int candidateIndex,
        out CardModel? card, out MCEnchantmentCandidate? candidate)
    {
        card = null;
        candidate = null;
        if (!CanOperate(sender) || _card is not { } selected || revision != _revision ||
            (uint)candidateIndex >= _candidates.Count || _reference.DeckIndex >= owner.Deck.Cards.Count ||
            !ReferenceEquals(_reference.ToCardModel(owner), selected) ||
            !string.Equals(_deckDigest, DigestDeck(owner), StringComparison.Ordinal)) return false;

        var chosen = _candidates[candidateIndex];
        if (EnchantOfferItem.From(chosen).Resolve(owner, selected) is null) return false;
        _reserved = true;
        card = selected;
        candidate = chosen;
        return true;
    }

    private bool CanOperate(ulong sender) => sender == owner.NetId && !_reserved && !session.Stopped &&
        RunManager.Instance.NetService.Type == NetGameType.Host &&
        RunEnchantmentRules.For(owner.RunState) is not null && canUse();
}
