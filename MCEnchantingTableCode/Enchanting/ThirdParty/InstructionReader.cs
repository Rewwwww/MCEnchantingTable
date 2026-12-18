using System.Buffers.Binary;
using System.Reflection;
using System.Reflection.Emit;

namespace MCEnchantingTable.MCEnchantingTableCode.Enchanting.ThirdParty;

internal readonly record struct Instruction(int Offset, int End, OpCode Op, int Operand, int[]? SwitchTargets = null)
{
    internal int? Constant => Op.Value switch
    {
        >= 0x16 and <= 0x1e => Op.Value - 0x16,
        0x15 => -1,
        0x1f or 0x20 => Operand,
        _ => null
    };
}

internal static class InstructionReader
{
    private static readonly IReadOnlyDictionary<ushort, OpCode> Codes = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(field => field.FieldType == typeof(OpCode))
        .Select(field => (OpCode)field.GetValue(null)!)
        .ToDictionary(code => unchecked((ushort)code.Value));

    internal static Instruction[] Read(ReadOnlySpan<byte> bytes)
    {
        List<Instruction> result = [];
        int position = 0;
        while (position < bytes.Length)
        {
            int offset = position;
            ushort code = bytes[position++];
            if (code == 0xfe)
            {
                Require(bytes, position, 1);
                code = (ushort)(0xfe00 | bytes[position++]);
            }
            if (!Codes.TryGetValue(code, out OpCode op))
                throw new BadImageFormatException("Unknown IL opcode.");
            int size = op.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => SwitchSize(bytes, position),
                _ => 4
            };
            Require(bytes, position, size);
            int value = size switch
            {
                1 => unchecked((sbyte)bytes[position]),
                4 => BinaryPrimitives.ReadInt32LittleEndian(bytes[position..]),
                _ => 0
            };
            if (op.OperandType == OperandType.InlineSwitch)
            {
                value = int.MaxValue;
                for (int arm = position + 4; arm < position + size; arm += 4)
                    value = Math.Min(value, BinaryPrimitives.ReadInt32LittleEndian(bytes[arm..]));
            }
            int[]? switchTargets = null;
            if (op.OperandType == OperandType.InlineSwitch)
            {
                switchTargets = new int[(size - 4) / 4];
                for (int arm = 0; arm < switchTargets.Length; arm++)
                    switchTargets[arm] = checked(position + size + BinaryPrimitives.ReadInt32LittleEndian(bytes[(position + 4 + arm * 4)..]));
            }
            position += size;
            result.Add(new(offset, position, op, value, switchTargets));
        }
        return result.ToArray();
    }

    private static int SwitchSize(ReadOnlySpan<byte> bytes, int position)
    {
        Require(bytes, position, 4);
        int count = BinaryPrimitives.ReadInt32LittleEndian(bytes[position..]);
        if (count < 0 || count > (bytes.Length - position - 4) / 4)
            throw new BadImageFormatException("Invalid IL switch.");
        return 4 + count * 4;
    }

    private static void Require(ReadOnlySpan<byte> bytes, int position, int size)
    {
        if (size > bytes.Length - position)
            throw new BadImageFormatException("Truncated IL operand.");
    }
}
