using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace NiconicoDiagnostics.Core
{
    // Never include a response body, request URI, cookie or inner HTTP exception in diagnostics.
    public sealed class ApiException : Exception
    {
        public int Status { get; }
        public string ErrorCode { get; }
        public string Operation { get; internal set; }
        public string ResponseKind { get; internal set; }
        public bool SessionAttached { get; internal set; }
        public ApiException(int status, string errorCode = null) : base("API request failed (HTTP " + status + ").")
        {
            Status = status;
            // Only known protocol codes are safe to expose; never echo arbitrary server text.
            switch (errorCode)
            {
                case "UNAUTHORIZED": case "NEED_LOGIN": case "FORBIDDEN": case "INVALID_TOKEN":
                case "EXPIRED_TOKEN": case "INVALID_PARAMETER": case "PREMIUM_ONLY": case "NOT_FOUND":
                case "TOO_MANY_REQUESTS": case "MAINTENANCE": case "CHALLENGE_REQUIRED":
                case "NOT_ALLOWED": case "BOT_USER": case "BANNED":
                case "INVALID_CHALLENGE_TOKEN": case "INTERNAL_SERVER_ERROR": ErrorCode = errorCode; break;
                default: ErrorCode = "UNKNOWN"; break;
            }
        }
        public string CommentRejectionMessage
        {
            get
            {
                switch (ErrorCode)
                {
                    case "BOT_USER": return "ニコニコ側がこのセッションからのコメント投稿を BOT_USER として拒否しました。公式サイトでログイン状態と投稿可否をご確認ください。";
                    case "BANNED": return "ニコニコ側がこのアカウントからのコメント投稿を BANNED として拒否しました。公式サイトでアカウントの状態をご確認ください。";
                    case "NOT_ALLOWED": return "ニコニコ側がコメント投稿を NOT_ALLOWED として許可しませんでした。公式サイトで投稿可否をご確認ください。";
                    default: return null;
                }
            }
        }
    }

    public sealed class NiconicoApiClient : IDisposable
    {
        private readonly HttpClient http;
        private readonly HttpClient commentHttp;
        public NiconicoApiClient() : this(new HttpClientHandler { CookieContainer = NiconicoCookieSession.Shared.Cookies, UseCookies = true }, new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false }) { }
        public NiconicoApiClient(HttpMessageHandler handler) : this(handler, null) { }
        public NiconicoApiClient(HttpMessageHandler handler, HttpMessageHandler commentHandler)
        {
            http = new HttpClient(handler); http.Timeout = TimeSpan.FromSeconds(30);
            commentHttp = commentHandler == null ? http : new HttpClient(commentHandler) { Timeout = TimeSpan.FromSeconds(30) };
        }
        internal async Task<JObject> SendAsync(HttpMethod method, string url, JObject body, string accessKey, CancellationToken ct, bool commentRequest = false)
        {
            using (var request = new HttpRequestMessage(method, url))
            {
                bool postKeyRequest = method == HttpMethod.Get && request.RequestUri.Scheme == "https" &&
                    request.RequestUri.Host == "nvapi.nicovideo.jp" && request.RequestUri.IsDefaultPort &&
                    request.RequestUri.AbsolutePath == "/v1/comment/keys/post";
                bool sessionAttached = false;
                if (postKeyRequest)
                {
                    // Preserve cookies established by watch/API requests. CookieContainer
                    // applies domain/path/secure rules for this exact HTTPS destination.
                    var jar = NiconicoCookieSession.Shared.Cookies;
                    var cookie = jar.GetCookies(request.RequestUri)["user_session"];
                    sessionAttached = cookie != null && !cookie.Expired;
                    var header = jar.GetCookieHeader(request.RequestUri);
                    if (!string.IsNullOrEmpty(header)) request.Headers.TryAddWithoutValidation("Cookie", header);
                    request.Headers.TryAddWithoutValidation("Accept", "application/json;charset=utf-8");
                    request.Headers.TryAddWithoutValidation("Accept-Language", "ja,en;q=0.9");
                    request.Headers.Add("X-Niconico-Language", "ja-jp");
                }
                request.Headers.TryAddWithoutValidation("User-Agent", "niconico.py");
                request.Headers.Add("X-Frontend-Id", "6");
                request.Headers.Add("X-Frontend-Version", "0");
                if (method == HttpMethod.Post && !commentRequest)
                {
                    request.Headers.Add("X-Niconico-Language", "ja-jp");
                    request.Headers.Add("X-Client-Os-Type", "others");
                    request.Headers.Add("X-Request-With", "https://www.nicovideo.jp");
                    request.Headers.Add("X-Requested-With", "XMLHttpRequest");
                    request.Headers.Add("Origin", "https://www.nicovideo.jp");
                    request.Headers.Referrer = new Uri("https://www.nicovideo.jp/");
                }
                if (commentRequest || postKeyRequest)
                {
                    request.Headers.Add("X-Request-With", "https://www.nicovideo.jp");
                    request.Headers.Add("Sec-Fetch-Dest", "empty");
                    request.Headers.Add("Sec-Fetch-Mode", "cors");
                    request.Headers.Add("Sec-Fetch-Site", "same-site");
                    if (commentRequest) request.Headers.Add("X-Niconico-Language", "ja-jp");
                    if (commentRequest) request.Headers.Add("X-Client-Os-Type", "others");
                    request.Headers.Add("Origin", "https://www.nicovideo.jp");
                    request.Headers.Referrer = new Uri("https://www.nicovideo.jp/");
                }
                if (accessKey != null) request.Headers.Add("X-Access-Right-Key", accessKey);
                if (body != null) request.Content = new StringContent(body.ToString(), Encoding.UTF8, commentRequest ? "text/plain" : "application/json");
                using (var response = await (commentRequest || postKeyRequest ? commentHttp : http).SendAsync(request, ct).ConfigureAwait(false))
                {
                    var responseText = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    JObject json = null;
                    try { json = JObject.Parse(responseText); }
                    catch (Newtonsoft.Json.JsonException) { if (response.IsSuccessStatusCode) throw new FormatException("Invalid API JSON."); }
                    if (!response.IsSuccessStatusCode) throw new ApiException((int)response.StatusCode, (string)json?.SelectToken("meta.errorCode"))
                    {
                        ResponseKind = json != null ? "json" : response.Content.Headers.ContentType?.MediaType == "text/html" ? "html" : "other",
                        SessionAttached = sessionAttached
                    };
                    var status = (int?)json.SelectToken("meta.status");
                    if (status.HasValue && status.Value >= 400) throw new ApiException(status.Value, (string)json.SelectToken("meta.errorCode"));
                    return json;
                }
            }
        }
        internal async Task<string> GetTextAsync(Uri uri, CancellationToken ct)
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, uri))
            {
                request.Headers.TryAddWithoutValidation("User-Agent", "niconico.py");
                using (var response = await http.SendAsync(request, ct).ConfigureAwait(false))
                {
                    if (!response.IsSuccessStatusCode) throw new ApiException((int)response.StatusCode);
                    return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                }
            }
        }
        internal async Task<JObject> SendAccountFormAsync(HttpMethod method, string url, System.Collections.Generic.IDictionary<string, string> fields, CancellationToken token)
        {
            var uri = new Uri(url);
            if (uri.Scheme != "https" || uri.Host != "nvapi.nicovideo.jp" || !uri.AbsolutePath.StartsWith("/v1/users/me/", StringComparison.Ordinal)) throw new ArgumentException("Invalid account endpoint.");
            using (var request = new HttpRequestMessage(method, uri))
            {
                request.Headers.Add("X-Frontend-Id", "6"); request.Headers.Add("X-Frontend-Version", "0");
                request.Headers.Add("X-Niconico-Language", "ja-jp");
                request.Headers.Add("Sec-Fetch-Dest", "empty"); request.Headers.Add("Sec-Fetch-Mode", "cors"); request.Headers.Add("Sec-Fetch-Site", "same-site");
                request.Headers.Add("X-Request-With", "https://www.nicovideo.jp"); request.Headers.Add("Origin", "https://www.nicovideo.jp");
                request.Headers.Referrer = new Uri("https://www.nicovideo.jp/");
                request.Headers.TryAddWithoutValidation("User-Agent", "niconico.py");
                if (fields != null) request.Content = new FormUrlEncodedContent(fields);
                using (var response = await http.SendAsync(request, token).ConfigureAwait(false))
                {
                    string text = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    JObject json = null;
                    try { if (!string.IsNullOrWhiteSpace(text)) json = JObject.Parse(text); } catch (Newtonsoft.Json.JsonException) { }
                    int status = response.IsSuccessStatusCode ? (int?)json?.SelectToken("meta.status") ?? (int)response.StatusCode : (int)response.StatusCode;
                    if (!response.IsSuccessStatusCode || status >= 400) throw new ApiException(status, (string)json?.SelectToken("meta.errorCode")) { Operation = "mylist-update", ResponseKind = json == null ? "other" : "json" };
                    if (json == null && !string.IsNullOrWhiteSpace(text)) throw new FormatException("Invalid account API response.");
                    return json ?? new JObject();
                }
            }
        }
        public void Dispose() { if (!ReferenceEquals(commentHttp, http)) commentHttp.Dispose(); http.Dispose(); }
    }

    public sealed class VideoInfo
    {
        internal JObject Data { get; }
        internal VideoInfo(JObject data)
        {
            Data = data;
            Id = (string)data.SelectToken("video.id") ?? throw new FormatException("Missing video ID.");
            Title = (string)data.SelectToken("video.title");
            Views = (long?)data.SelectToken("video.count.view") ?? 0;
            Owner = (string)data.SelectToken("owner.nickname") ?? (string)data.SelectToken("owner.name") ?? (string)data.SelectToken("channel.name");
            Thumbnail = (string)data.SelectToken("video.thumbnail.url") ?? (string)data.SelectToken("video.thumbnail.player");
        }
        public string Id { get; }
        public string Title { get; }
        public long Views { get; }
        public string Owner { get; }
        public string Thumbnail { get; }
        public override string ToString() { return Id; }
    }
    public sealed class VideoService
    {
        private readonly NiconicoApiClient api;
        public VideoService(NiconicoApiClient api) { this.api = api; }
        public async Task<VideoInfo> GetAsync(string id, CancellationToken ct = default(CancellationToken))
        {
            if (id == null || !System.Text.RegularExpressions.Regex.IsMatch(id, @"\A(?:sm|so|nm)[0-9]+\z")) throw new ArgumentException("Invalid video ID.");
            JObject json;
            try
            {
                json = await api.SendAsync(HttpMethod.Get, "https://www.nicovideo.jp/watch/" + id + "?responseType=json", null, null, ct).ConfigureAwait(false);
            }
            catch (ApiException ex) when (ex.Status == 400)
            {
                // Current PC watch JSON requires nvpcClientVersion. The public HTML embeds
                // the same server response; parse data without executing web content.
                json = WatchPageParser.Parse(await api.GetTextAsync(new Uri("https://www.nicovideo.jp/watch/" + id), ct).ConfigureAwait(false));
            }
            var response = json.SelectToken("data.response") as JObject;
            var data = response?["$watchV4"]?["data"] as JObject ?? response;
            return new VideoInfo(data ?? throw new FormatException("Missing watch response."));
        }
    }
    public sealed class StreamInfo
    {
        // Sensitive: intended only for the player, never for serialization or logs.
        internal Uri ContentUri { get; }
        internal StreamInfo(Uri uri) { ContentUri = uri; }
        public string Format => "HLS";
        public override string ToString() { return "HLS (URL redacted)"; }
    }
    public sealed class StreamingService
    {
        private readonly NiconicoApiClient api;
        public StreamingService(NiconicoApiClient api) { this.api = api; }
        public async Task<ManifestInfo> InspectAsync(StreamInfo stream, CancellationToken ct = default(CancellationToken))
        {
            var master = await api.GetTextAsync(stream.ContentUri, ct).ConfigureAwait(false);
            var result = ManifestInfo.Parse(master);
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (var child in ManifestInfo.ChildPlaylists(master))
            {
                if (seen.Count >= 2) break;
                var uri = new Uri(stream.ContentUri, child);
                if (uri.Scheme != "https" || !seen.Add(uri.AbsoluteUri)) continue;
                var text = await api.GetTextAsync(uri, ct).ConfigureAwait(false);
                result.IncludeChild(text);
            }
            return result;
        }
        public static JToken SelectVideo(JArray videos, VideoQualityPreference quality)
        {
            if(!Enum.IsDefined(typeof(VideoQualityPreference),quality))throw new ArgumentOutOfRangeException(nameof(quality));
            JToken lowest=null,selected=null;
            int cap=quality==VideoQualityPreference.UpTo480p?480:720;
            if(videos!=null)foreach(var v in videos)
            {
                if((bool?)v["isAvailable"]!=true)continue;
                if(lowest==null||(int)v["qualityLevel"]<(int)lowest["qualityLevel"])lowest=v;
                int height=(int?)v["height"]??int.MaxValue;
                if(height<=cap&&(selected==null||(int)v["qualityLevel"]>(int)selected["qualityLevel"]))selected=v;
            }
            return quality==VideoQualityPreference.Lowest?lowest:selected??lowest;
        }        public Task<StreamInfo> CreateAsync(VideoInfo info, CancellationToken ct = default(CancellationToken)) => CreateAsync(info, VideoQualityPreference.Lowest, ct);
        public async Task<StreamInfo> CreateAsync(VideoInfo info, VideoQualityPreference quality, CancellationToken ct = default(CancellationToken))
        {
            var domand = info.Data.SelectToken("media.domand") ?? info.Data["media"];
            var contents = domand?["contents"] ?? domand;
            var audios = contents?["audios"] as JArray;
            var videos = contents?["videos"] as JArray;
            JToken audio = null, video = null;
            if (audios != null) foreach (var a in audios) if ((bool?)a["isAvailable"] == true && (audio == null || (int)a["qualityLevel"] > (int)audio["qualityLevel"])) audio = a;
            // Start with the lowest available video quality for Mobile diagnostics.
            if (videos != null) foreach (var v in videos) if ((bool?)v["isAvailable"] == true && (video == null || (int)v["qualityLevel"] < (int)video["qualityLevel"])) video = v;
            if (audio == null || video == null) throw new InvalidOperationException("No available audio/video pair.");
            video = SelectVideo(videos, quality);
            System.Diagnostics.Debug.WriteLine("Video quality: preference=" + quality + " selectedHeight=" + ((int?)video["height"] ?? 0));
            var watchId = (string)info.Data.SelectToken("client.watchId");
            var track = (string)info.Data.SelectToken("client.watchTrackId");
            var key = (string)domand["accessRightKey"];
            if (string.IsNullOrEmpty(watchId) || string.IsNullOrEmpty(track) || string.IsNullOrEmpty(key)) throw new FormatException("Missing access-right fields.");
            var body = new JObject { ["outputs"] = new JArray { new JArray((string)video["id"], (string)audio["id"]) } };
            var response = await api.SendAsync(HttpMethod.Post, "https://nvapi.nicovideo.jp/v1/watch/" + Uri.EscapeDataString(watchId) + "/access-rights/hls?actionTrackId=" + Uri.EscapeDataString(track), body, key, ct).ConfigureAwait(false);
            Uri uri;
            if (!Uri.TryCreate((string)response.SelectToken("data.contentUrl"), UriKind.Absolute, out uri) || uri.Scheme != "https") throw new FormatException("Missing HTTPS stream URI.");
            return new StreamInfo(uri);
        }
    }
}






