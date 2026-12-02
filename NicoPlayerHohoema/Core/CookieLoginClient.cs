using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
namespace NiconicoDiagnostics.Core
{
    public sealed class CookieLoginException : Exception
    {
        public CookieLoginException(string message) : base(message) { }
    }
    public sealed class SessionIdentity
    {
        public string UserId { get; set; }
        public string Nickname { get; set; }
        public string IconUrl { get; set; }
        public bool IsPremium { get; set; }
    }
    public sealed class NiconicoCookieSession
    {
        public static NiconicoCookieSession Shared { get; } = new NiconicoCookieSession();
        public CookieContainer Cookies { get; } = new CookieContainer();
        readonly HashSet<string> importedNames = new HashSet<string>(StringComparer.Ordinal) { "user_session", "user_session_secure" };
        public static string NormalizeCredential(string input)
        {
            string session = Normalize(input);
            string raw = input.Trim();
            if (raw.StartsWith("Cookie:", StringComparison.OrdinalIgnoreCase)) raw = raw.Substring(7).Trim();
            if (!raw.Contains("=")) return "user_session=" + session;
            if (raw.Length > 32768) throw new CookieLoginException("Cookieヘッダーが長すぎます。");
            var pairs = new List<string>();
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in raw.Split(';'))
            {
                string pair = item.Trim();
                if (pair.Length == 0) continue;
                int equals = pair.IndexOf('=');
                if (equals <= 0) throw new CookieLoginException("Cookieヘッダーの形式を確認してください。");
                string name = pair.Substring(0, equals), value = pair.Substring(equals + 1);
                if (!System.Text.RegularExpressions.Regex.IsMatch(name, @"\A[A-Za-z0-9_\-]{1,128}\z") || !names.Add(name) ||
                    value.Length > 4096 || value.Any(c => c < 0x21 || c > 0x7e || c == '"' || c == ',' || c == '\\'))
                    throw new CookieLoginException("Cookieヘッダーの形式を確認してください。");
                pairs.Add(name + "=" + (name == "user_session" ? session : value));
            }
            return string.Join("; ", pairs);
        }
        public static string Normalize(string input)
        {
            string token = (input ?? "").Trim();
            if (token.IndexOf('\r') >= 0 || token.IndexOf('\n') >= 0)
                throw new CookieLoginException("Cookie値を1行で入力してください。");
            if (token.StartsWith("Cookie:", StringComparison.OrdinalIgnoreCase)) token = token.Substring(7).Trim();
            if (token.Contains("user_session="))
            {
                var match = System.Text.RegularExpressions.Regex.Match(token, @"(?:\A|;\s*)user_session=([^;]+)");
                if (!match.Success) throw new CookieLoginException("user_session の値を入力してください。");
                token = match.Groups[1].Value.Trim().Trim('"');
            }
            if (token.Length > 4000 || !System.Text.RegularExpressions.Regex.IsMatch(token, @"\Auser_session_[0-9]+_[A-Za-z0-9_\-]+\z"))
                throw new CookieLoginException("user_session Cookieの値を確認してください。");
            return token;
        }
        public void Install(string token)
        {
            token = NormalizeCredential(token);
            Clear();
            foreach (var pair in token.Split(';'))
            {
                string entry = pair.Trim(); int equals = entry.IndexOf('='); string name = entry.Substring(0, equals);
                Cookies.Add(new Uri("https://www.nicovideo.jp/"), new Cookie(name, entry.Substring(equals + 1), "/", ".nicovideo.jp") { Secure = true, HttpOnly = true });
                importedNames.Add(name);
            }
        }
        public void Clear()
        {
            foreach (var host in new[] { "www.nicovideo.jp", "nicovideo.jp", "account.nicovideo.jp", "nvapi.nicovideo.jp" })
                foreach (Cookie cookie in Cookies.GetCookies(new Uri("https://" + host + "/")))
                    if (importedNames.Contains(cookie.Name)) cookie.Expired = true;
        }
    }
    public sealed class CookieLoginClient : IDisposable
    {
        readonly HttpClient http;
        // Sensitive: only for encrypted storage and the authenticated HTTP client.
        public string ValidatedCredential { get; private set; }
        static void CaptureCookies(CookieContainer jar, Uri origin, HttpResponseMessage response)
        {
            IEnumerable<string> headers;
            if (!response.Headers.TryGetValues("Set-Cookie", out headers)) return;
            foreach (var header in headers)
            {
                try { jar.SetCookies(origin, header); }
                catch (CookieException) { System.Diagnostics.Debug.WriteLine("Login bootstrap: invalid Set-Cookie ignored."); }
            }
        }
        static string ExportCookies(CookieContainer jar)
        {
            var pairs = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var host in new[] { "www.nicovideo.jp", "nvapi.nicovideo.jp" })
                foreach (Cookie cookie in jar.GetCookies(new Uri("https://" + host + "/")))
                    if (!cookie.Expired) pairs[cookie.Name] = cookie.Value;
            return NiconicoCookieSession.NormalizeCredential(string.Join("; ", pairs.Select(p => p.Key + "=" + p.Value)));
        }
        public CookieLoginClient() : this(new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false }) { }
        public CookieLoginClient(HttpMessageHandler handler)
        {
            http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
        }
        static HttpRequestMessage Request(string url, string token)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.TryAddWithoutValidation("Cookie", NiconicoCookieSession.NormalizeCredential(token));
            request.Headers.TryAddWithoutValidation("User-Agent", "niconico.py");
            request.Headers.TryAddWithoutValidation("X-Frontend-Id", "6");
            request.Headers.TryAddWithoutValidation("X-Frontend-Version", "0");
            return request;
        }
        public async Task<SessionIdentity> ValidateAsync(string input, CancellationToken token = default(CancellationToken))
        {
            string session = NiconicoCookieSession.Normalize(input);
            string credential = NiconicoCookieSession.NormalizeCredential(input);
            ValidatedCredential = null;
            var bootstrap = new NiconicoCookieSession();
            bootstrap.Install(credential);
            SessionIdentity identity;
            using (var request = Request("https://www.nicovideo.jp/", credential))
            using (var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false))
            {
                if ((int)response.StatusCode >= 500) throw new ApiException((int)response.StatusCode);
                IEnumerable<string> flags;
                string flag = response.Headers.TryGetValues("x-niconico-authflag", out flags) ? flags.FirstOrDefault() : null;
                if (!response.IsSuccessStatusCode || (flag != "1" && flag != "3"))
                    throw new CookieLoginException("Cookieが無効か期限切れです。公式サイトでログインし直して取得してください。");
                CaptureCookies(bootstrap.Cookies, request.RequestUri, response);
                credential = ExportCookies(bootstrap.Cookies);
                IEnumerable<string> ids;
                string id = response.Headers.TryGetValues("x-niconico-id", out ids) ? ids.FirstOrDefault() : null;
                if (string.IsNullOrEmpty(id)) id = session.Split('_')[2];
                identity = new SessionIdentity { UserId = id, Nickname = "ユーザー " + id, IsPremium = flag == "3" };
            }
            // The validated cookie remains usable if optional profile metadata is unavailable.
            try
            {
                using (var request = Request("https://nvapi.nicovideo.jp/v1/users/me", credential))
                using (var response = await http.SendAsync(request, token).ConfigureAwait(false))
                {
                    if (response.IsSuccessStatusCode)
                    {
                        CaptureCookies(bootstrap.Cookies, request.RequestUri, response);
                        var user = JObject.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false)).SelectToken("data.user") as JObject;
                        if (user != null)
                        {
                            identity.UserId = (string)user["id"] ?? identity.UserId;
                            identity.Nickname = (string)user["nickname"] ?? identity.Nickname;
                            string icon = (string)user.SelectToken("icons.small") ?? (string)user.SelectToken("icons.large");
                            Uri uri;
                            if (Uri.TryCreate(icon, UriKind.Absolute, out uri) && uri.Scheme == "https") identity.IconUrl = uri.AbsoluteUri;
                        }
                    }
                }
            }
            catch (OperationCanceledException) { token.ThrowIfCancellationRequested(); }
            catch (HttpRequestException) { }
            catch (Newtonsoft.Json.JsonException) { }
            ValidatedCredential = ExportCookies(bootstrap.Cookies);
            return identity;
        }
        public void Dispose() { http.Dispose(); }
    }
}
