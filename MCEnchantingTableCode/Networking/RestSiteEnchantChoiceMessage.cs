using BaseLib.Abstracts;
using MCEnchantingTable.MCEnchantingTableCode.Enchanting;
using MCEnchantingTable.MCEnchantingTableCode.RestSite;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Runs;

namespace MCEnchantingTable.MCEnchantingTableCode.Networking;

public sealed class RestSiteEnchantChoiceMessage : ICustomTargetedMessage
{
    public string EncounterKey { get; set; } = string.Empty;
    public uint ChoiceId { get; set; }
    public bool Success { get; set; }
    public uint DeckIndex { get; set; }
    public string EnchantmentCategory { get; set; } = string.Empty;
    public string EnchantmentEntry { get; set; } = string.Empty;
    public int Level { get; set; }
    public int Amount { get; set; }
    public RunLocation LocationValue { get; set; }

    public bool IsRewardMessage => false;
    public RunLocation Location => LocationValue;
    public bool ShouldBroadcast => true;

    public void HandleMessage(ulong senderId)
    {
        ModelId? id = Success ? new ModelId(EnchantmentCategory, EnchantmentEntry) : null;
        RestSiteEnchantMultiplayer.Receive(senderId, EncounterKey, ChoiceId,
            new EnchantChoiceResult(Success, DeckIndex, id, (MCEnchantmentLevel)Level, Amount));
    }

    public void Serialize(PacketWriter writer)
    {
        writer.WriteString(EncounterKey);
        writer.WriteUInt(ChoiceId);
        writer.WriteBool(Success);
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
        ChoiceId = reader.ReadUInt();
        Success = reader.ReadBool();
        DeckIndex = reader.ReadUInt();
        EnchantmentCategory = reader.ReadString();
        EnchantmentEntry = reader.ReadString();
        Level = reader.ReadInt();
        Amount = reader.ReadInt();
        LocationValue = reader.Read<RunLocation>();
    }
}
