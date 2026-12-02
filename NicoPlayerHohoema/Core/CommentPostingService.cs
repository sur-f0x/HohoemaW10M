using System;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace NiconicoDiagnostics.Core
{
    public sealed class CommentChallengeException : Exception
    {
        public CommentChallengeException() : base("追加の認証が必要です。このアプリでは認証チャレンジを完了できないため、公式サイトから投稿してください。入力したコメントは保持しています。") { }
    }
    public sealed class CommentPostingService
    {
        readonly NiconicoApiClient api;
        public CommentPostingService(NiconicoApiClient api) { this.api = api; }
        public static bool AllowsAnonymous(VideoInfo video) => video != null && (video.Data["channel"] == null || video.Data["channel"].Type == JTokenType.Null);
        public async Task<VideoComment> PostAsync(VideoInfo video, string text, string[] commands, long positionMs, CancellationToken token)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > 75) throw new ArgumentException("コメントは1～75文字で入力してください。");
            if (positionMs < 0 || positionMs > int.MaxValue) throw new ArgumentOutOfRangeException(nameof(positionMs));
            var thread = (video.Data.SelectToken("comment.threads") as JArray)?.FirstOrDefault(t =>
                (bool?)t["isPostTarget"] == true && (string)t["forkLabel"] == "main" && (bool?)t["isOwnerThread"] != true);
            if (thread == null) throw new InvalidOperationException("この動画には投稿可能な通常コメントスレッドがありません。");
            if (thread["postNgReason"] != null && thread["postNgReason"].Type != JTokenType.Null)
                throw new InvalidOperationException("この動画の現在の設定ではコメントを投稿できません。");
            string id = (string)thread?["id"];
            Uri server;
            if (string.IsNullOrEmpty(id) || !id.All(char.IsDigit) || !Uri.TryCreate((string)video.Data.SelectToken("comment.nvComment.server"), UriKind.Absolute, out server) ||
                server.Scheme != "https" || !server.IsDefaultPort || server.UserInfo.Length != 0 || server.Query.Length != 0 || server.Fragment.Length != 0 ||
                !(server.Host == "nicovideo.jp" || server.Host.EndsWith(".nicovideo.jp", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("この動画の投稿先を取得できませんでした。");
            var mail = (commands ?? new string[0]).Where(c => !string.IsNullOrWhiteSpace(c) && (c != "184" || AllowsAnonymous(video))).Distinct().ToArray();
            JObject key;
            bool pcMode = false;
            try { key = await api.SendAsync(HttpMethod.Get, "https://nvapi.nicovideo.jp/v1/comment/keys/post?threadId=" + id, null, null, token).ConfigureAwait(false); }
            catch (ApiException ex) when (ex.Status == 403 && ex.ErrorCode == "NOT_ALLOWED")
            {
                // Older threads accept the Toolkit request. Newer threads may require
                // the official PC flow, which can require an interactive challenge.
                // This retries only a read; comment writes are never retried.
                pcMode = true;
                System.Diagnostics.Debug.WriteLine("Comment post key: Toolkit mode NOT_ALLOWED; requesting official PC mode.");
                try { key = await api.SendAsync(HttpMethod.Get, "https://nvapi.nicovideo.jp/v1/comment/keys/post?threadId=" + id + "&pc=1", null, null, token).ConfigureAwait(false); }
                catch (ApiException pcError) { pcError.Operation = "post-key-pc"; throw; }
            }
            catch (ApiException ex) { ex.Operation = "post-key"; throw; }
            if ((bool?)key.SelectToken("data.challenge.isRequired") == true)
            {
                System.Diagnostics.Debug.WriteLine("Comment post key: challengeRequired=True; comment was not sent.");
                throw new CommentChallengeException();
            }
            string postKey = (string)key.SelectToken("data.postKey");
            if (string.IsNullOrEmpty(postKey)) throw new InvalidOperationException("投稿キーを取得できませんでした。");
            token.ThrowIfCancellationRequested();
            var body = new JObject { ["videoId"] = video.Id, ["body"] = text, ["commands"] = new JArray(mail), ["vposMs"] = positionMs, ["postKey"] = postKey };
            // Never retry a write: a lost response can still mean the comment was published.
            JObject result;
            try { result = await api.SendAsync(HttpMethod.Post, server.AbsoluteUri.TrimEnd('/') + "/v1/threads/" + id + "/comments" + (pcMode ? "?pc=1" : ""), body, null, token, true).ConfigureAwait(false); }
            catch (ApiException ex) { ex.Operation = "comment-submit"; throw; }
            long? number = (long?)result.SelectToken("data.no");
            if (!number.HasValue) throw new InvalidOperationException("投稿結果を確認できませんでした。再投稿の前にコメントを確認してください。");
            return new VideoComment { Number = number.Value, Body = text, Commands = mail, PositionMilliseconds = positionMs };
        }
    }
}

