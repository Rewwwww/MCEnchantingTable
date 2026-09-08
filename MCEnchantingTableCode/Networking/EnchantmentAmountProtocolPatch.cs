using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace MCEnchantingTable.MCEnchantingTableCode.Networking;

internal static class EnchantmentAmountProtocol
{
    internal const int Version = 2;
    internal const int AmountBits = 16;
    internal const int MaxNetworkAmount = (1 << AmountBits) - 1;

    internal static void ValidateInstallation()
    {
        ValidatePatchOwners(nameof(SerializableEnchantment.Serialize));
        ValidatePatchOwners(nameof(SerializableEnchantment.Deserialize));

        int[] values = [0, 1, 254, 255, 256, 999, 1000, 32767, 65535];
        foreach (int value in values)
        {
            PacketWriter writer = new();
            writer.WriteInt(value, AmountBits);
            PacketReader reader = new();
            reader.Reset(writer.Buffer);
            int roundTrip = reader.ReadInt(AmountBits);
            if (roundTrip != value)
                throw new InvalidOperationException(
                    $"Enchant Amount protocol round-trip failed: {value} -> {roundTrip}.");
        }

        MainFile.Logger.Info(
            $"[Enchant Amount MP] ProtocolVersion={Version} AmountBits={AmountBits} " +
            $"round-trip passed: {string.Join(',', values)}.");
    }

    private static void ValidatePatchOwners(string methodName)
    {
        MethodInfo original = AccessTools.Method(typeof(SerializableEnchantment), methodName)
            ?? throw new MissingMethodException(typeof(SerializableEnchantment).FullName, methodName);
        HarmonyLib.Patches? patches = Harmony.GetPatchInfo(original);
        string[] foreignPatches = (patches is null
                ? Enumerable.Empty<HarmonyLib.Patch>()
                : patches.Prefixes.Concat(patches.Postfixes).Concat(patches.Transpilers).Concat(patches.Finalizers))
            .Select(patch => patch.owner)
            .Where(owner => !string.Equals(owner, MainFile.ModId, StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (foreignPatches.Length > 0)
        {
            MainFile.Logger.Warn(
                $"[Enchant Amount MP] Other Harmony owners patch {original.DeclaringType?.FullName}.{methodName}: " +
                string.Join(", ", foreignPatches));
        }
    }

    internal static IEnumerable<CodeInstruction> ExpandAmountBitWidth(
        IEnumerable<CodeInstruction> instructions,
        MethodInfo packetMethod,
        string operation)
    {
        List<CodeInstruction> codes = instructions.ToList();
        int replacements = 0;
        for (int index = 1; index < codes.Count; index++)
        {
            if (!codes[index].Calls(packetMethod) || !LoadsInt(codes[index - 1], 8))
                continue;

            codes[index - 1].opcode = OpCodes.Ldc_I4_S;
            codes[index - 1].operand = (sbyte)AmountBits;
            replacements++;
        }

        if (replacements != 1)
        {
            throw new InvalidOperationException(
                $"Expected exactly one SerializableEnchantment Amount {operation} 8-bit site, found {replacements}.");
        }

        MainFile.Logger.Info(
            $"[Enchant Amount MP] ProtocolVersion={Version} patched {operation} Amount 8-bit -> {AmountBits}-bit.");
        return codes;
    }

    private static bool LoadsInt(CodeInstruction instruction, int value) => instruction.opcode switch
    {
        var opcode when opcode == OpCodes.Ldc_I4_0 => value == 0,
        var opcode when opcode == OpCodes.Ldc_I4_1 => value == 1,
        var opcode when opcode == OpCodes.Ldc_I4_2 => value == 2,
        var opcode when opcode == OpCodes.Ldc_I4_3 => value == 3,
        var opcode when opcode == OpCodes.Ldc_I4_4 => value == 4,
        var opcode when opcode == OpCodes.Ldc_I4_5 => value == 5,
        var opcode when opcode == OpCodes.Ldc_I4_6 => value == 6,
        var opcode when opcode == OpCodes.Ldc_I4_7 => value == 7,
        var opcode when opcode == OpCodes.Ldc_I4_8 => value == 8,
        var opcode when opcode == OpCodes.Ldc_I4_S => Convert.ToInt32(instruction.operand) == value,
        var opcode when opcode == OpCodes.Ldc_I4 => Convert.ToInt32(instruction.operand) == value,
        _ => false,
    };
}

[HarmonyPatch(typeof(SerializableEnchantment), nameof(SerializableEnchantment.Serialize))]
internal static class SerializableEnchantmentSerializePatch
{
    private static readonly MethodInfo WriteInt = AccessTools.Method(
        typeof(PacketWriter), nameof(PacketWriter.WriteInt), [typeof(int), typeof(int)])!;

    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> ExpandAmountBitWidth(IEnumerable<CodeInstruction> instructions) =>
        EnchantmentAmountProtocol.ExpandAmountBitWidth(instructions, WriteInt, "serialize");

    [HarmonyPrefix]
    private static void LogAmount(SerializableEnchantment __instance)
    {
        MainFile.Logger.Debug(
            $"[Enchant Amount MP] ProtocolVersion={EnchantmentAmountProtocol.Version} " +
            $"enchantment={__instance.Id} amountBeforeSerialize={__instance.Amount}.");
    }
}

[HarmonyPatch(typeof(SerializableEnchantment), nameof(SerializableEnchantment.Deserialize))]
internal static class SerializableEnchantmentDeserializePatch
{
    private static readonly MethodInfo ReadInt = AccessTools.Method(
        typeof(PacketReader), nameof(PacketReader.ReadInt), [typeof(int)])!;

    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> ExpandAmountBitWidth(IEnumerable<CodeInstruction> instructions) =>
        EnchantmentAmountProtocol.ExpandAmountBitWidth(instructions, ReadInt, "deserialize");

    [HarmonyPostfix]
    private static void LogAmount(SerializableEnchantment __instance)
    {
        MainFile.Logger.Debug(
            $"[Enchant Amount MP] ProtocolVersion={EnchantmentAmountProtocol.Version} " +
            $"enchantment={__instance.Id} amountAfterDeserialize={__instance.Amount}.");
    }
}

/// <summary>
/// Adds the explicit protocol revision to the game's existing gameplay-mod handshake identity.
/// The native JoinFlow rejects differing entries before a run starts.
/// </summary>
[HarmonyPatch(typeof(ModManager), nameof(ModManager.GetGameplayRelevantModNameList))]
internal static class EnchantMultiplayerProtocolIdentityPatch
{
    [HarmonyPostfix]
    private static void AddProtocolIdentity(ref List<string>? __result)
    {
        if (__result is null) return;
        for (int index = 0; index < __result.Count; index++)
        {
            string identity = __result[index];
            if (!identity.StartsWith(MainFile.ModId + "-", StringComparison.Ordinal) ||
                identity.Contains("-protocol", StringComparison.Ordinal))
                continue;

            __result[index] = $"{identity}-protocol{EnchantmentAmountProtocol.Version}";
            MainFile.Logger.Debug($"[Enchant Amount MP] Handshake identity={__result[index]}.");
            return;
        }
    }
}
