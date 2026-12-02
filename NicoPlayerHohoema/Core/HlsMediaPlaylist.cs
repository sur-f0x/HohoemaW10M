using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
namespace NiconicoDiagnostics.Core
{
    public sealed class HlsPart
    {
        public Uri Uri, Key;
        public byte[] IV;
        public double Duration;
        public ulong Sequence;
    }
    public sealed class HlsMediaPlaylist
    {
        public HlsPart Init;
        public List<HlsPart> Parts = new List<HlsPart>();
        public static Dictionary<string, string> Attributes(string line)
        {
            var result = new Dictionary<string, string>();
            foreach (Match m in Regex.Matches(line.Substring(line.IndexOf(':') + 1), "([A-Z0-9-]+)=(\"[^\"]*\"|[^,]*)"))
                result[m.Groups[1].Value] = m.Groups[2].Value.Trim('"');
            return result;
        }
        static byte[] Iv(string value, ulong sequence)
        {
            var bytes = new byte[16];
            if (value == null) { for (int i = 15; i >= 8; i--) { bytes[i] = (byte)sequence; sequence >>= 8; } return bytes; }
            if (!value.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) throw new FormatException("Invalid HLS IV.");
            string hex = value.Substring(2).PadLeft(32, '0');
            if (hex.Length != 32) throw new FormatException("Invalid HLS IV length.");
            for (int i = 0; i < 16; i++) bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            return bytes;
        }
        // The streaming path keeps only metadata and a bounded fragment cache.
        public static HlsMediaPlaylist Parse(string text, Uri uri, bool streaming)
            => ParseCore(text, uri, streaming, false);
        public static HlsMediaPlaylist ParseLive(string text, Uri uri)
            => ParseCore(text, uri, true, true);
        static HlsMediaPlaylist ParseCore(string text, Uri uri, bool streaming, bool live)
        {
            ManifestInfo.Parse(text);
            if (!live && !text.Contains("#EXT-X-ENDLIST")) throw new NotSupportedException("Only finite VOD supported.");
            var track = new HlsMediaPlaylist(); Uri key = null; string iv = null; ulong sequence = 0; double duration = 0;
            foreach (var raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.StartsWith("#EXTINF:")) duration = double.Parse(line.Substring(8).Split(',')[0], CultureInfo.InvariantCulture);
                if (line.StartsWith("#EXT-X-MEDIA-SEQUENCE:")) sequence = ulong.Parse(line.Substring(line.IndexOf(':') + 1));
                if (line.StartsWith("#EXT-X-BYTERANGE") || line == "#EXT-X-DISCONTINUITY") throw new NotSupportedException("Byte ranges/discontinuities are not yet supported.");
                if (line.StartsWith("#EXT-X-KEY:"))
                {
                    var a = Attributes(line); string format;
                    if (a.TryGetValue("KEYFORMAT", out format) && format != "identity") throw new NotSupportedException("DRM key format is not supported.");
                    if (a["METHOD"] == "NONE") { key = null; iv = null; }
                    else if (a["METHOD"] == "AES-128") { key = new Uri(uri, a["URI"]); a.TryGetValue("IV", out iv); }
                    else throw new NotSupportedException("Unsupported HLS encryption.");
                }
                if (line.StartsWith("#EXT-X-MAP:"))
                {
                    var a = Attributes(line);
                    if (a.ContainsKey("BYTERANGE")) throw new NotSupportedException("Initialization byte ranges unsupported.");
                    if (key != null && iv == null) throw new FormatException("Encrypted initialization requires explicit IV.");
                    track.Init = new HlsPart { Uri = new Uri(uri, a["URI"]), Key = key, IV = Iv(iv, 0) };
                }
                if (line.Length > 0 && line[0] != '#')
                {
                    if (track.Parts.Count >= (streaming ? 8192 : 512)) throw new NotSupportedException("HLS segment metadata limit exceeded.");
                    track.Parts.Add(new HlsPart { Uri = new Uri(uri, line), Key = key, IV = Iv(iv, sequence), Sequence = sequence++, Duration = duration });
                }
            }
            if (track.Init == null || track.Parts.Count == 0) throw new FormatException("Missing fMP4 initialization or segments.");
            return track;
        }
    }
}
