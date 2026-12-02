using System;
namespace NiconicoDiagnostics.Core
{
    public sealed class MediaStreamFragment
    {
        readonly byte[] prefix;
        public long Length { get; }
        internal long MemoryLength => prefix.Length;
        public MediaStreamFragment(byte[] prefix, long zeroPadding = 0)
        {
            this.prefix = prefix ?? throw new ArgumentNullException(nameof(prefix));
            if (zeroPadding < 0) throw new ArgumentOutOfRangeException(nameof(zeroPadding));
            Length = checked(prefix.Length + zeroPadding);
        }
        internal void CopyTo(byte[] buffer, int offset, long start, int count)
        {
            int available = start < prefix.Length ? (int)Math.Min(count, prefix.Length - start) : 0;
            if (available > 0) Buffer.BlockCopy(prefix, (int)start, buffer, offset, available);
            if (available < count) Array.Clear(buffer, offset + available, count - available);
        }
    }
}
