using System;
namespace NiconicoDiagnostics.Core
{
    public static class FragmentStreamLayout
    {
        const long MaximumFragmentLength = 20 * 1024 * 1024;
        public const long UnknownSlotLength = MaximumFragmentLength + 32;
        public static MediaStreamFragment FillUnknownSlot(byte[] fragment)
        {
            if (fragment.Length <= 0 || fragment.Length > MaximumFragmentLength)
                throw new FormatException("Media fragment exceeds the streaming limit.");
            long gap = UnknownSlotLength - fragment.Length;
            var prefix = new byte[fragment.Length + 8];
            Buffer.BlockCopy(fragment, 0, prefix, 0, fragment.Length);
            uint size = (uint)gap;
            for (int i = 3; i >= 0; i--) { prefix[fragment.Length + i] = (byte)size; size >>= 8; }
            Buffer.BlockCopy(System.Text.Encoding.ASCII.GetBytes("free"), 0, prefix, fragment.Length + 4, 4);
            return new MediaStreamFragment(prefix, gap - 8);
        }
        public static long? ResponseLength(int status, long? contentLength, long? rangeLength)
        {
            if (status == 200) return contentLength;
            if (status == 206 || status == 416) return rangeLength;
            return null;
        }
        public static long Reserve(long remoteLength, bool encrypted)
        {
            if (remoteLength <= 0 || remoteLength > MaximumFragmentLength)
                throw new FormatException("Invalid media fragment length.");
            if (encrypted && remoteLength % 16 != 0)
                throw new FormatException("Encrypted media fragment is not block aligned.");
            // PKCS7 removes 1..16 bytes. Reserving an additional block leaves
            // enough room for a legal MP4 free box regardless of padding length.
            return encrypted ? checked(remoteLength + 16) : remoteLength;
        }
        public static byte[] FillEncryptedSlot(byte[] fragment, long reserved)
        {
            long gap = reserved - fragment.Length;
            if (reserved > MaximumFragmentLength + 16 || gap < 17 || gap > 32)
                throw new FormatException("Encrypted fragment length changed.");
            var output = new byte[checked((int)reserved)];
            Buffer.BlockCopy(fragment, 0, output, 0, fragment.Length);
            int offset = fragment.Length;
            uint size = (uint)gap;
            for (int i = 3; i >= 0; i--) { output[offset + i] = (byte)size; size >>= 8; }
            output[offset + 4] = (byte)'f';
            output[offset + 5] = (byte)'r';
            output[offset + 6] = (byte)'e';
            output[offset + 7] = (byte)'e';
            return output;
        }
    }
}
