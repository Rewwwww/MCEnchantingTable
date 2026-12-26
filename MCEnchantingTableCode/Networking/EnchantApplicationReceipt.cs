using System.Security.Cryptography;
using System.Text.Json;
using MCEnchantingTable.MCEnchantingTableCode.Enchanting.ThirdParty;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;

namespace MCEnchantingTable.MCEnchantingTableCode.Networking;

internal sealed record EnchantApplicationReceipt(bool Applied, string? StateDigest)
{
    // Compare persisted state and observable card/attachment properties. Runtime references
    // and state absent from these public contracts still require representative host tests.
    internal static EnchantApplicationReceipt Capture(Player owner, CardModel card, EnchantOfferItem item, AttachedEnchantments before, int? expected)
    {
        var enchantment = before.ChangeWithAmount(item.ModelId, item.InputAmount, expected, true, out int effective);
        if (!ReferenceEquals(card.Owner, owner) || enchantment is null)
            return new(false, null);

        var writer = new PacketWriter();
        writer.Write(card.ToSerializable());
        var state = new
        {
            item.InputAmount,
            item.EffectiveAmount,
            ActualEffectiveAmount = effective,
            SerializedCard = Convert.ToHexString(SHA256.HashData(writer.Buffer.AsSpan(0, writer.BytePosition))),
            EnergyCost = card.EnergyCost.GetWithModifiers(CostModifiers.Local),
            card.EnergyCost.CostsX,
            Keywords = card.Keywords.Order().ToArray(),
            CardVariables = ReadVariables(card.DynamicVars),
            Attached = AttachedEnchantments.All(card).Select(e => new
            {
                Id = e.Id.ToString(), e.Amount, Primary = ReferenceEquals(e, card.Enchantment),
                Changed = before.WasChanged(e), Variables = ReadVariables(e.DynamicVars)
            }).ToArray(),
            owner.Creature.CurrentHp
        };
        return new(true, Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(state))));
    }

    private static object[] ReadVariables(DynamicVarSet variables) => variables
        .OrderBy(pair => pair.Key, StringComparer.Ordinal)
        // EnchantedValue is a native rendering cache: drawing the local card can
        // update it while the identical remote card has not been rendered yet.
        // Compare source values and serialized state without running callbacks
        // merely to synchronize presentation caches.
        .Select(pair => (object)new { pair.Key, pair.Value.BaseValue })
        .ToArray();
}

internal enum EnchantReceiptStatus { Ignored, Waiting, Complete, Inconsistent }

/// <summary>Receipts for one committed offer. The caller owns the run-stop and timeout policy.</summary>
internal sealed class EnchantReceiptSet(IEnumerable<ulong> peers)
{
    private readonly HashSet<ulong> _remaining = peers.ToHashSet();
    private string? _digest;
    private bool _failed;

    internal EnchantReceiptStatus Accept(ulong sender, EnchantApplicationReceipt receipt)
    {
        if (_failed || !_remaining.Remove(sender)) return EnchantReceiptStatus.Ignored;
        if (!receipt.Applied || receipt.StateDigest is not { Length: 64 } actual ||
            (_digest is not null && !string.Equals(_digest, actual, StringComparison.Ordinal)))
        {
            _failed = true;
            return EnchantReceiptStatus.Inconsistent;
        }
        _digest ??= actual;
        return _remaining.Count == 0 ? EnchantReceiptStatus.Complete : EnchantReceiptStatus.Waiting;
    }
}
