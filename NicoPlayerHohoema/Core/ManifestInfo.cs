using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
namespace NiconicoDiagnostics.Core
{
    public sealed class ManifestInfo
    {
        public bool IsHls { get; private set; }
        public string[] Codecs { get; private set; }
        public bool HasFragmentedMp4 { get; private set; }
        public bool HasAes128 { get; private set; }
        public bool HasOtherEncryption { get; private set; }
        public int ChildPlaylistsChecked { get; private set; }
        public static ManifestInfo Parse(string text)
        {
            if (!text.TrimStart().StartsWith("#EXTM3U", StringComparison.Ordinal)) throw new FormatException("Invalid HLS manifest.");
            var codecs = new HashSet<string>();
            foreach (Match m in Regex.Matches(text, "CODECS=\"([a-zA-Z0-9., -]+)\"")) codecs.Add(m.Groups[1].Value);
            var result = new ManifestInfo { IsHls = true, Codecs = new List<string>(codecs).ToArray() };
            return result;
        }
        internal static IEnumerable<string> ChildPlaylists(string text)
        {
            // Inspect one alternate audio and one variant; never fetch keys or segments.
            foreach (string line in text.Split('\n'))
                if (line.StartsWith("#EXT-X-MEDIA:") && line.Contains("TYPE=AUDIO"))
                {
                    var match = Regex.Match(line, "URI=\"([^\"]+)\"");
                    if (match.Success) { yield return match.Groups[1].Value; break; }
                }
            bool next = false;
            foreach (string raw in text.Split('\n'))
            {
                var line = raw.Trim();
                if (next && line.Length > 0 && line[0] != '#') { yield return line; break; }
                if (line.StartsWith("#EXT-X-STREAM-INF:")) next = true;
            }
        }
        internal void IncludeChild(string text)
        {
            Parse(text);
            ChildPlaylistsChecked++;
            HasFragmentedMp4 |= text.Contains("#EXT-X-MAP:");
            HasAes128 |= text.Contains("METHOD=AES-128");
            foreach (Match m in Regex.Matches(text, @"#EXT-X-KEY:[^\r\n]*METHOD=([A-Z0-9-]+)"))
                if (m.Groups[1].Value != "NONE" && m.Groups[1].Value != "AES-128") HasOtherEncryption = true;
        }
    }
}
