using System;
using System.Linq;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
using Xunit;
public class FragmentStreamLayoutTests
{
    static byte[] Media(int length)
    {
        var fragment = new byte[length];
        fragment[0] = (byte)(length >> 24); fragment[1] = (byte)(length >> 16);
        fragment[2] = (byte)(length >> 8); fragment[3] = (byte)length;
        Buffer.BlockCopy(System.Text.Encoding.ASCII.GetBytes("mdat"), 0, fragment, 4, 4);
        return fragment;
    }
    [Fact]
    public void AcceptsFullResponseWhenServerIgnoresRange()
    {
        Assert.Equal(64L, FragmentStreamLayout.ResponseLength(200, 64, null));
        Assert.Equal(64L, FragmentStreamLayout.ResponseLength(206, 1, 64));
        Assert.Equal(64L, FragmentStreamLayout.ResponseLength(416, 0, 64));
        Assert.Null(FragmentStreamLayout.ResponseLength(405, 100, null));
        Assert.Null(FragmentStreamLayout.ResponseLength(206, 1, null));
    }
    [Fact]
    public void EveryPkcs7PaddingLengthProducesValidFreeBoxAndPreservesMedia()
    {
        long reserved = FragmentStreamLayout.Reserve(64, true);
        for (int padding = 1; padding <= 16; padding++)
        {
            var plain = Media(64 - padding);
            var output = FragmentStreamLayout.FillEncryptedSlot(plain, reserved);
            Assert.Equal(80, output.Length);
            Assert.Equal(plain, output.Take(plain.Length).ToArray());
            var boxes = FragmentedMp4Muxer.Boxes(output);
            Assert.Equal(2, boxes.Count);
            Assert.Equal("free", FragmentedMp4Muxer.Type(boxes[1]));
            Assert.Equal(16 + padding, boxes[1].Length);
        }
    }
    [Fact]
    public void RejectsInvalidRemoteLengthsAndChangedFragmentSize()
    {
        Assert.Throws<FormatException>(() => FragmentStreamLayout.Reserve(0, true));
        Assert.Throws<FormatException>(() => FragmentStreamLayout.Reserve(33, true));
        Assert.Throws<FormatException>(() => FragmentStreamLayout.Reserve(21 * 1024 * 1024, false));
        Assert.Throws<FormatException>(() => FragmentStreamLayout.FillEncryptedSlot(Media(64), 80));
        Assert.Throws<FormatException>(() => FragmentStreamLayout.FillEncryptedSlot(Media(47), 80));
        Assert.Equal(33, FragmentStreamLayout.Reserve(33, false));
    }
    [Fact]
    public async Task ReservedSlotsRemainLazyAndSeekable()
    {
        int requests = 0;
        using var stream = new LazyMediaStream(new[] { 80L, 80L }, index =>
        {
            requests++;
            return Task.FromResult(FragmentStreamLayout.FillEncryptedSlot(Media(63), 80));
        });
        Assert.Equal(0, requests);
        await stream.ReadAsync(new byte[1], 0, 1);
        Assert.Equal(1, requests);
        stream.Position = 80;
        await stream.ReadAsync(new byte[1], 0, 1);
        Assert.Equal(2, requests);
    }
    [Fact]
    public async Task UnknownLengthSlotsReadFreeHeadersAndZerosWithoutEagerFetch()
    {
        int requests = 0;
        long slot = FragmentStreamLayout.UnknownSlotLength;
        var media = Media(63);
        using var stream = LazyMediaStream.CreateSparse(new[] { slot, slot }, index =>
        {
            requests++;
            return Task.FromResult(FragmentStreamLayout.FillUnknownSlot(media));
        });
        Assert.Equal(0, requests);
        stream.Position = media.Length;
        var header = new byte[8];
        Assert.Equal(8, await stream.ReadAsync(header, 0, 8));
        Assert.Equal((uint)(slot - media.Length), FragmentedMp4Muxer.Read32(header, 0));
        Assert.Equal("free", System.Text.Encoding.ASCII.GetString(header, 4, 4));
        var tail = Enumerable.Repeat((byte)123, 16).ToArray();
        stream.Position = slot - 16;
        Assert.Equal(16, await stream.ReadAsync(tail, 0, 16));
        Assert.All(tail, value => Assert.Equal(0, value));
        Assert.Equal(1, requests);
        stream.Position = slot;
        await stream.ReadAsync(header, 0, 8);
        Assert.Equal(2, requests);
        Assert.Equal(63u, FragmentedMp4Muxer.Read32(header, 0));
    }
    [Fact]
    public async Task SparseCacheBudgetCountsActualMemoryInsteadOfVirtualPadding()
    {
        int requests = 0;
        long slot = FragmentStreamLayout.UnknownSlotLength;
        using var stream = LazyMediaStream.CreateSparse(new[] { slot, slot }, index =>
        {
            requests++;
            return Task.FromResult(FragmentStreamLayout.FillUnknownSlot(Media(63)));
        });
        var buffer = new byte[1];
        await stream.ReadAsync(buffer, 0, 1);
        stream.Position = slot;
        await stream.ReadAsync(buffer, 0, 1);
        stream.Position = 0;
        await stream.ReadAsync(buffer, 0, 1);
        Assert.Equal(2, requests);
        Assert.Equal(1, stream.CacheHits);
    }}
