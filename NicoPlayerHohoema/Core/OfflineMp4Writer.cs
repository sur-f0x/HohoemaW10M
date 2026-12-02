using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
namespace NiconicoDiagnostics.Core
{
    public sealed class OfflineFragment
    {
        public byte[] Data { get; set; }
        public uint TrackId { get; set; }
    }
    public static class OfflineMp4Writer
    {
        // Scratch contains compact fragments, output is published by the caller
        // only after this method succeeds. Offsets in sidx describe actual bytes.
        public static async Task WriteAsync(byte[] initialization, double[] durations, bool independent,
            Func<int, CancellationToken, Task<IReadOnlyList<OfflineFragment>>> fetch,
            Stream scratch, Stream output, Action<int, int> progress, CancellationToken token)
        {
            if (!scratch.CanRead || !scratch.CanWrite || !scratch.CanSeek || !output.CanWrite || durations.Length == 0)
                throw new ArgumentException("Invalid offline streams.");
            var sizes = new long[durations.Length]; uint sequence = 1;
            for (int i = 0; i < durations.Length; i++)
            {
                token.ThrowIfCancellationRequested();
                foreach (var source in await fetch(i, token).ConfigureAwait(false))
                {
                    token.ThrowIfCancellationRequested();
                    if (source.TrackId != 1 && source.TrackId != 2) throw new ArgumentException("Invalid track.");
                    var data = FragmentedMp4Muxer.Fragment(source.Data, source.TrackId, sequence++);
                    await scratch.WriteAsync(data, 0, data.Length, token).ConfigureAwait(false);
                    sizes[i] = checked(sizes[i] + data.Length);
                }
                progress?.Invoke(i + 1, durations.Length);
            }
            token.ThrowIfCancellationRequested();
            byte[] init = independent ? FragmentedMp4Muxer.AddSeekIndex(initialization, sizes, durations) : initialization;
            await output.WriteAsync(init, 0, init.Length, token).ConfigureAwait(false);
            scratch.Position = 0;
            await scratch.CopyToAsync(output, 81920, token).ConfigureAwait(false);
            await output.FlushAsync(token).ConfigureAwait(false);
        }
    }
}
