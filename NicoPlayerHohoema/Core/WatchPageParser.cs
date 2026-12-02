using System;
using System.Net;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
namespace NiconicoDiagnostics.Core
{
    // Reads inert metadata only. Does not run JavaScript or instantiate a WebView.
    public static class WatchPageParser
    {
        public static JObject Parse(string html)
        {
            foreach (Match tag in Regex.Matches(html, @"<meta\b[^>]*>", RegexOptions.IgnoreCase))
            {
                string name = null, content = null;
                foreach (Match attr in Regex.Matches(tag.Value, "([a-zA-Z-]+)\\s*=\\s*([\"'])(.*?)\\2", RegexOptions.Singleline))
                {
                    var key = attr.Groups[1].Value;
                    if (key.Equals("name", StringComparison.OrdinalIgnoreCase)) name = WebUtility.HtmlDecode(attr.Groups[3].Value);
                    if (key.Equals("content", StringComparison.OrdinalIgnoreCase)) content = WebUtility.HtmlDecode(attr.Groups[3].Value);
                }
                if (name != "server-response" || content == null) continue;
                var json = JObject.Parse(content);
                int status = (int?)json.SelectToken("meta.status") ?? 200;
                if (status >= 400) throw new ApiException(status);
                return json;
            }
            throw new FormatException("Missing watch metadata.");
        }
    }
}
