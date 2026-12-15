using System.Buffers.Binary;
using PolyInstall.Cli.Build;
using PolyInstall.Payload;

namespace PolyInstall.Core.Build.Tests;

public sealed class MacOsMachOTests
{
    [Theory]
    [InlineData(0, false)]
    [InlineData(70_000, true)]
    public void UsesJit_ShouldCheckBundleHeaderOffset_WhenMarkerSpansReadBoundary(long headerOffset, bool usesJit)
    {
        var stub = new byte[75_000];
        var markerOffset = 64 * 1024 - 16;
        BinaryPrimitives.WriteInt64LittleEndian(stub.AsSpan(markerOffset - sizeof(long)), headerOffset);
        Convert.FromHexString("8b1202b96a612038727b930214d7a03213f5b9e6efae3318ee3b2dce24b36aae")
            .CopyTo(stub, markerOffset);
        using var executable = new MemoryStream(stub);

        MacOsMachO.UsesJit(executable, CancellationToken.None).Must().Be(usesJit);
    }

    [Theory]
    [InlineData(0x0100000cu, 16_384ul)]
    [InlineData(0x01000007u, 4_096ul)]
    public void ExtendLinkEdit_ShouldCoverBundleWithoutChangingFooter_WhenStubHasTerminalLinkEdit(
        uint architecture, ulong pageSize)
    {
        var stub = new byte[256];
        BinaryPrimitives.WriteUInt32LittleEndian(stub, 0xfeedfacf);
        BinaryPrimitives.WriteUInt32LittleEndian(stub.AsSpan(4), architecture);
        BinaryPrimitives.WriteUInt32LittleEndian(stub.AsSpan(16), 1);
        BinaryPrimitives.WriteUInt32LittleEndian(stub.AsSpan(20), 72);
        var segment = stub.AsSpan(32, 72);
        BinaryPrimitives.WriteUInt32LittleEndian(segment, 0x19);
        BinaryPrimitives.WriteUInt32LittleEndian(segment[4..], 72);
        "__LINKEDIT"u8.CopyTo(segment[8..]);
        BinaryPrimitives.WriteUInt64LittleEndian(segment[32..], pageSize);
        BinaryPrimitives.WriteUInt64LittleEndian(segment[40..], 128);
        BinaryPrimitives.WriteUInt64LittleEndian(segment[48..], 128);
        using var executable = new MemoryStream();
        executable.Write(stub);
        executable.Write("{}"u8);
        executable.Write(new byte[4_096]);
        InstallPayloadTrailer.WriteFooter(executable, 2, 4_096);
        var bundleEnd = executable.Length;
        var bundle = executable.ToArray()[stub.Length..];

        MacOsMachO.ExtendLinkEdit(executable, stub.Length);

        var updated = executable.ToArray();
        BinaryPrimitives.ReadUInt64LittleEndian(updated.AsSpan(64))
            .Must().Be(architecture == 0x0100000c ? 16_384ul : 8_192ul);
        BinaryPrimitives.ReadUInt64LittleEndian(updated.AsSpan(80)).Must().Be((ulong)bundleEnd - 128);
        updated.AsSpan(stub.Length).SequenceEqual(bundle).Must().BeTrue();
        executable.Position = bundleEnd;
        executable.Write("signature data"u8);
        InstallPayloadTrailer.ReadFooterWithOffset(executable)
            .Must().Be((2, 4_096L, bundleEnd - InstallPayloadTrailer.FooterSize));
    }
}
