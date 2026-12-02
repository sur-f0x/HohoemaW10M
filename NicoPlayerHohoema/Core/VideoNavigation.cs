using System;
using System.Text.RegularExpressions;
namespace NiconicoDiagnostics.Core
{
    public static class VideoNavigation
    {
        public static bool IsOfficialWebUri(Uri uri) => uri != null && uri.IsAbsoluteUri &&
            (uri.Scheme == "https" || uri.Scheme == "http") && uri.UserInfo.Length == 0 && uri.IsDefaultPort &&
            (uri.Host == "www.nicovideo.jp" || uri.Host == "nicovideo.jp" || uri.Host == "sp.nicovideo.jp" || uri.Host == "nico.ms" || uri.Host == "www.nico.ms");
        public static bool TryGetActivationId(string input, out string id)
        {
            id = null;
            if (string.IsNullOrWhiteSpace(input) || input.Length > 4096) return false;
            Uri uri;
            if (!Uri.TryCreate(input.Trim(), UriKind.Absolute, out uri)) return false;
            if (IsOfficialWebUri(uri)) return TryGetId(input, out id);
            if (uri.Scheme != "hohoema" || uri.UserInfo.Length != 0 || uri.Port != -1) return false;
            if (uri.Host == "watch")
            {
                string candidate = Uri.UnescapeDataString(uri.AbsolutePath).Trim('/');
                if (!IsId(candidate)) return false;
                id = candidate.ToLowerInvariant(); return true;
            }
            // Opaque forms: hohoema:sm9 or hohoema:https://nico.ms/sm9.
            if (uri.Host.Length == 0) return TryGetId(input.Trim().Substring("hohoema:".Length), out id);
            return false;
        }
        static bool IsId(string value) => Regex.IsMatch(value, @"\A(?:sm|so|nm)[0-9]+\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        public static bool TryGetId(string input, out string id)
        {
            id = null;
            string text = input?.Trim();
            if (string.IsNullOrEmpty(text)) return false;
            if (IsId(text)) { id = text.ToLowerInvariant(); return true; }
            Uri uri;
            if (!Uri.TryCreate(text, UriKind.Absolute, out uri) || !IsOfficialWebUri(uri)) return false;
            string path = Uri.UnescapeDataString(uri.AbsolutePath).TrimEnd('/');
            string candidate;
            switch (uri.Host.ToLowerInvariant())
            {
                case "www.nicovideo.jp":
                case "nicovideo.jp":
                case "sp.nicovideo.jp":
                    if (!path.StartsWith("/watch/", StringComparison.OrdinalIgnoreCase)) return false;
                    candidate = path.Substring(7);
                    break;
                case "nico.ms":
                case "www.nico.ms":
                    candidate = path.TrimStart('/');
                    break;
                default: return false;
            }
            if (!IsId(candidate)) return false;
            id = candidate.ToLowerInvariant();
            return true;
        }
    }
}
