using System.Buffers.Binary;

namespace PolyInstall.Cli.Build;

internal static class MacOsMachO
{
    private const uint MachO64 = 0xfeedfacf;
    private const uint Arm64 = 0x0100000c;
    private const uint X64 = 0x01000007;
    private const uint Segment64 = 0x19;
    private const uint CodeSignature = 0x1d;
    private const int SegmentHeaderSize = 72;

    internal static bool UsesJit(Stream stub, CancellationToken ct)
    {
        // The .NET apphost's single-file marker follows an eight-byte bundle header offset.
        ReadOnlySpan<byte> marker =
        [
            0x8b, 0x12, 0x02, 0xb9, 0x6a, 0x61, 0x20, 0x38, 0x72, 0x7b, 0x93, 0x02, 0x14, 0xd7, 0xa0, 0x32,
            0x13, 0xf5, 0xb9, 0xe6, 0xef, 0xae, 0x33, 0x18, 0xee, 0x3b, 0x2d, 0xce, 0x24, 0xb3, 0x6a, 0xae,
        ];
        const int offsetSize = sizeof(long);
        var buffer = new byte[64 * 1024];
        var overlap = marker.Length + offsetSize - 1;
        stub.Position = 0;
        var length = stub.Length;
        while (stub.Position < length)
        {
            ct.ThrowIfCancellationRequested();
            var start = stub.Position;
            var count = (int)Math.Min(buffer.Length, length - start);
            var chunk = buffer.AsSpan(0, count);
            stub.ReadExactly(chunk);
            var index = chunk.Length < offsetSize ? -1 : chunk[offsetSize..].IndexOf(marker);
            if (index >= 0)
            {
                var headerOffset = BinaryPrimitives.ReadInt64LittleEndian(chunk[index..]);
                if (headerOffset >= start + index + offsetSize + marker.Length && headerOffset < length)
                    return true;
            }

            if (stub.Position == length)
                break;
            stub.Position -= overlap;
        }

        return false;
    }

    internal static void ExtendLinkEdit(Stream executable, long stubLength)
    {
        executable.Position = 0;
        Span<byte> header = stackalloc byte[32];
        if (stubLength < header.Length || stubLength > executable.Length || executable.Length > uint.MaxValue - 15)
            throw InvalidLayout();

        executable.ReadExactly(header);
        var pageSize = BinaryPrimitives.ReadUInt32LittleEndian(header[4..]) switch
        {
            Arm64 => 16_384UL,
            X64 => 4_096UL,
            _ => 0UL,
        };
        var commandCount = BinaryPrimitives.ReadUInt32LittleEndian(header[16..]);
        var commandsEnd = header.Length + (long)BinaryPrimitives.ReadUInt32LittleEndian(header[20..]);
        if (BinaryPrimitives.ReadUInt32LittleEndian(header) != MachO64 || pageSize == 0 || commandsEnd > stubLength)
            throw InvalidLayout();

        long linkEditSizeOffset = 0;
        ulong linkEditFileOffset = 0;
        Span<byte> command = stackalloc byte[8];
        Span<byte> segment = stackalloc byte[SegmentHeaderSize - 8];
        for (var index = 0u; index < commandCount; index++)
        {
            var position = executable.Position;
            if (commandsEnd - position < command.Length)
                throw InvalidLayout();

            executable.ReadExactly(command);
            var type = BinaryPrimitives.ReadUInt32LittleEndian(command);
            var size = BinaryPrimitives.ReadUInt32LittleEndian(command[4..]);
            if (size < command.Length || size % 8 != 0 || size > commandsEnd - position || type == CodeSignature)
                throw InvalidLayout();

            if (type == Segment64)
            {
                if (size < SegmentHeaderSize)
                    throw InvalidLayout();

                executable.ReadExactly(segment);
                if (segment[..16].SequenceEqual("__LINKEDIT\0\0\0\0\0\0"u8))
                {
                    var fileOffset = BinaryPrimitives.ReadUInt64LittleEndian(segment[32..]);
                    var fileSize = BinaryPrimitives.ReadUInt64LittleEndian(segment[40..]);
                    if (linkEditSizeOffset != 0 || fileOffset < (ulong)commandsEnd ||
                        fileOffset > (ulong)stubLength || fileSize != (ulong)stubLength - fileOffset)
                        throw InvalidLayout();

                    linkEditSizeOffset = position + 32;
                    linkEditFileOffset = fileOffset;
                }
            }

            executable.Position = position + size;
        }

        if (linkEditSizeOffset == 0 || executable.Position != commandsEnd)
            throw InvalidLayout();

        // codesign puts its new signature after the bundle and requires the entire file tail to belong to __LINKEDIT.
        var newFileSize = (ulong)executable.Length - linkEditFileOffset;
        var newVirtualSize = (newFileSize + pageSize - 1) / pageSize * pageSize;
        executable.Position = linkEditSizeOffset;
        BinaryPrimitives.WriteUInt64LittleEndian(command, newVirtualSize);
        executable.Write(command);
        executable.Position += sizeof(ulong);
        BinaryPrimitives.WriteUInt64LittleEndian(command, newFileSize);
        executable.Write(command);
    }

    private static InvalidOperationException InvalidLayout() =>
        new("Cannot sign this macOS installer. Use a thin arm64 or x64 Mach-O stub with __LINKEDIT at the end of the file.");
}
