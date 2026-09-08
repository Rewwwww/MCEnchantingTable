using BaseLib.Abstracts;
using MCEnchantingTable.MCEnchantingTableCode.Ancient;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Models;
using MCEnchantingTable.MCEnchantingTableCode.Enchanting;
using MegaCrit.Sts2.Core.Helpers;

namespace MCEnchantingTable.MCEnchantingTableCode.Networking;

public sealed class AncientEnchantOpportunityUsedMessage : ICustomTargetedMessage
{
    public string EncounterKey { get; set; } = string.Empty;

    public string AncientId { get; set; } = string.Empty;

    public RunLocation LocationValue { get; set; }
    public uint DeckIndex { get; set; }
    public string EnchantmentCategory { get; set; } = string.Empty;
    public string EnchantmentEntry { get; set; } = string.Empty;
    public int Level { get; set; }
    public int Amount { get; set; }

    public bool IsRewardMessage => false;

    public RunLocation Location => LocationValue;

    public bool ShouldBroadcast => true;

    public void HandleMessage(ulong senderId)
    {
        TaskHelper.RunSafely(AncientEnchantController.ApplyRemoteResult(
            senderId, AncientId, EncounterKey, DeckIndex,
            new ModelId(EnchantmentCategory, EnchantmentEntry),
            (MCEnchantmentLevel)Level, Amount));
    }

    public void Serialize(PacketWriter writer)
    {
        writer.WriteString(EncounterKey);
        writer.WriteString(AncientId);
        writer.WriteUInt(DeckIndex);
        writer.WriteString(EnchantmentCategory);
        writer.WriteString(EnchantmentEntry);
        writer.WriteInt(Level);
        writer.WriteInt(Amount);
        writer.Write(LocationValue);
    }

    public void Deserialize(PacketReader reader)
    {
        EncounterKey = reader.ReadString();
        AncientId = reader.ReadString();
        DeckIndex = reader.ReadUInt();
        EnchantmentCategory = reader.ReadString();
        EnchantmentEntry = reader.ReadString();
        Level = reader.ReadInt();
        Amount = reader.ReadInt();
        LocationValue = reader.Read<RunLocation>();
    }
}
