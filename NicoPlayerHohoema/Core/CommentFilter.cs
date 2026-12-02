using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
namespace NiconicoDiagnostics.Core
{
    public sealed class CommentFilter
    {
        readonly List<Regex> patterns = new List<Regex>();
        readonly HashSet<Regex> timedOut = new HashSet<Regex>();
        bool enabled, grassMower;
        public int Version { get; private set; }
        public string Error { get; private set; }
        public void Configure(bool enabled, string text, bool grassMower)
        {
            this.enabled = enabled;
            this.grassMower = grassMower;
            patterns.Clear();
            timedOut.Clear();
            Version++;
            Error = null;
            foreach (var line in (text ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                try { patterns.Add(new Regex(line, RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(50))); }
                catch (ArgumentException) { Error = "無効な正規表現があります。有効な行だけ適用します。"; }
            }
        }
        public bool Allows(string body)
        {
            if (!enabled) return true;
            foreach (var pattern in patterns)
            {
                if (timedOut.Contains(pattern)) continue;
                try { if (pattern.IsMatch(body ?? "")) return false; }
                catch (RegexMatchTimeoutException) { timedOut.Add(pattern); Error = "処理時間を超えたNGパターンがあります。"; }
            }
            return true;
        }
        public string DisplayText(string body)
        {
            return grassMower ? Regex.Replace(body ?? "", "[wｗ]{2,}", match => match.Value.Substring(0, 1)) : body;
        }
    }
}
