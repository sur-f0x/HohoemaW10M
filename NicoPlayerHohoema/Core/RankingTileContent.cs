using System;
using System.Xml.Linq;
namespace NiconicoDiagnostics.Core
{
    public static class RankingTileContent
    {
        public static string NormalizeTerm(string term) =>
            term == "hour" || term == "week" || term == "month" || term == "total" ? term : "24h";
        public static string Create(int rank, string title, string owner, string image)
        {
            if (rank < 1 || rank > 3) throw new ArgumentOutOfRangeException(nameof(rank));
            Uri uri;
            if (!Uri.TryCreate(image, UriKind.Absolute, out uri) ||
                (uri.Scheme != "https" && uri.Scheme != "ms-appdata")) throw new ArgumentException("Invalid tile image.");
            return new XElement("tile", new XAttribute("launch", "ranking"),
                new XElement("visual", new XAttribute("version", "3"), new XAttribute("branding", "name"),
                    Binding("TileMedium", rank, title, owner, image),
                    Binding("TileWide", rank, title, owner, image))).ToString(SaveOptions.DisableFormatting);
        }
        static XElement Binding(string template, int rank, string title, string owner, string image) =>
            new XElement("binding", new XAttribute("template", template),
                new XElement("image", new XAttribute("placement", "peek"), new XAttribute("src", image), new XAttribute("alt", title ?? "")),
                new XElement("text", new XAttribute("hint-style", "caption"), new XAttribute("hint-wrap", "true"), new XAttribute("hint-maxLines", "2"),
                    "👑 " + rank + "位  " + (string.IsNullOrWhiteSpace(owner) ? "情報なし" : owner)),
                new XElement("text", new XAttribute("hint-style", "body"), new XAttribute("hint-wrap", "true"), new XAttribute("hint-maxLines", "3"), title ?? ""));
    }
}
