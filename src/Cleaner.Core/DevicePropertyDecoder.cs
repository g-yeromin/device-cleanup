using System.Buffers.Binary;

namespace Cleaner.Core;

public static class DevicePropertyDecoder
{
    // Windows SDK headers describe UINT32; some documentation/providers use
    // INT32. Accept both exact 32-bit encodings, but reject negative values,
    // arrays, other types and invalid lengths. Never reinterpret an error as 0.
    public static uint? NonNegativeInt32(uint propertyType, ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != 4) return null;
        return propertyType switch
        {
            0x7 => BinaryPrimitives.ReadUInt32LittleEndian(bytes),
            0x6 when BinaryPrimitives.ReadInt32LittleEndian(bytes) >= 0 => BinaryPrimitives.ReadUInt32LittleEndian(bytes),
            _ => null
        };
    }
}
