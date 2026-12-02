using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
using Xunit;
public class OfflineMp4Tests
{
    static byte[] Box(string type, params byte[][] parts)
    {
        var data = parts.SelectMany(p => p).ToArray(); int n = data.Length + 8;
        return new[] { (byte)(n >> 24), (byte)(n >> 16), (byte)(n >> 8), (byte)n }.Concat(System.Text.Encoding.ASCII.GetBytes(type)).Concat(data).ToArray();
    }
    static byte[] Init()
    {
        var h = new byte[32]; h[14] = 3; h[15] = 232;
        return Box("ftyp", new byte[8]).Concat(Box("moov", Box("mvhd", h), Box("trak", Box("tkhd", new byte[40]), Box("mdia", Box("mdhd", h))))).ToArray();
    }
    static byte[] Fragment(byte value)
    {
        var header = new byte[8]; header[1] = 2;
        return Box("styp", new byte[8]).Concat(Box("moof", Box("mfhd", new byte[8]), Box("traf", Box("tfhd", header)))).Concat(Box("mdat", new[] { value })).ToArray();
    }
    [Fact]
    public async Task CompleteCompactFileHasExactSeekOffsetsAndBothUnchangedTracks()
    {
        using (var scratch = new MemoryStream())
        using (var output = new MemoryStream())
        {
            await OfflineMp4Writer.WriteAsync(Init(), new[] { 6.0, 2.5 }, true, (i, ct) => Task.FromResult<IReadOnlyList<OfflineFragment>>(new[] {
                new OfflineFragment { Data = Fragment((byte)(10+i)), TrackId = 1 },
                new OfflineFragment { Data = Fragment((byte)(20+i)), TrackId = 2 }
            }), scratch, output, null, CancellationToken.None);
            var boxes = FragmentedMp4Muxer.Boxes(output.ToArray());
            Assert.Equal(new[] { "ftyp", "moov", "sidx", "moof", "mdat", "moof", "mdat", "moof", "mdat", "moof", "mdat" }, boxes.Select(FragmentedMp4Muxer.Type));
            var index = boxes[2];
            long firstSize = boxes.Skip(3).Take(4).Sum(b => (long)b.Length);
            Assert.Equal((uint)firstSize, FragmentedMp4Muxer.Read32(index, 32));
            Assert.Equal((uint)boxes.Skip(7).Sum(b => b.Length), FragmentedMp4Muxer.Read32(index, 44));
            Assert.Equal(new byte[] { 10, 20, 11, 21 }, boxes.Where(b => FragmentedMp4Muxer.Type(b) == "mdat").Select(b => b[8]));
            var moofs = boxes.Where(b => FragmentedMp4Muxer.Type(b) == "moof").ToArray();
            Assert.Equal(new uint[] { 1, 2, 3, 4 }, moofs.Select(b => FragmentedMp4Muxer.Read32(b, 20)));
            Assert.Equal(new uint[] { 1, 2, 1, 2 }, moofs.Select(b => FragmentedMp4Muxer.Read32(b, 44)));
            Assert.True(output.Length < 1024); // No 20MiB streaming padding per fragment.
        }
    }
    [Fact]
    public async Task FailedDownloadDoesNotPublishPartialVideo()
    {
        using (var scratch = new MemoryStream())
        using (var output = new MemoryStream())
        {
            await Assert.ThrowsAsync<IOException>(() => OfflineMp4Writer.WriteAsync(Init(), new[] { 6.0, 6.0 }, true,
                (i, ct) => i == 1 ? throw new IOException() : Task.FromResult<IReadOnlyList<OfflineFragment>>(new[] { new OfflineFragment { Data = Fragment(1), TrackId = 1 } }),
                scratch, output, null, CancellationToken.None));
            Assert.True(scratch.Length > 0); Assert.Equal(0, output.Length);
        }
    }
    [Fact]
    public async Task CancellationStopsBeforeAnotherFragmentIsDownloaded()
    {
        using (var scratch = new MemoryStream())
        using (var output = new MemoryStream())
        using (var cancel = new CancellationTokenSource())
        {
            int fetches = 0;
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => OfflineMp4Writer.WriteAsync(Init(), new[] { 6.0, 6.0 }, true,
                (i, ct) => { fetches++; return Task.FromResult<IReadOnlyList<OfflineFragment>>(new[] { new OfflineFragment { Data = Fragment(1), TrackId = 1 } }); },
                scratch, output, (done, total) => cancel.Cancel(), cancel.Token));
            Assert.Equal(1, fetches); Assert.Equal(0, output.Length);
        }
    }
}
