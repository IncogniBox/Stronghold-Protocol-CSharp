using System.Text.RegularExpressions;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>`tools/assets/atlas.mjs` 的读取面：Spine 纹理图集的页名 / 区域名 / 有没有 size 与 pma。</summary>
    internal static class SpineAtlas
    {
        public sealed class Page
        {
            public string Name;
            public int Line;
            public readonly Dictionary<string, string> Fields = new(StringComparer.Ordinal);
            public readonly Dictionary<string, int> FieldLines = new(StringComparer.Ordinal);
            public int LastFieldLine;
            public readonly List<string> Regions = new();
        }

        static readonly Regex SizeShape = new("^\\d+\\s*,\\s*\\d+$", RegexOptions.Compiled);

        static (string, string)? SplitEntry(string line)
        {
            string t = (line ?? "").Trim();
            if (t.Length == 0) return null;
            int colon = t.IndexOf(':');
            if (colon < 0) return null;
            return (t.Substring(0, colon).Trim(), t.Substring(colon + 1).Trim());
        }

        /// <summary>`parseAtlas(text)`：行数组 + 每页（页名、页字段、区域名）。</summary>
        public static (List<string> Lines, List<Page> Pages) Parse(string text)
        {
            string norm = (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
            if (norm.StartsWith("\uFEFF", StringComparison.Ordinal)) norm = norm.Substring(1);
            var lines = new List<string>(norm.Split('\n'));
            var pages = new List<Page>();
            Page page = null;
            int i = 0;
            while (i < lines.Count)
            {
                string line = lines[i];
                if (line.Trim().Length == 0) { page = null; i++; continue; }
                if (page == null)
                {
                    page = new Page { Name = line.Trim(), Line = i, LastFieldLine = i };
                    pages.Add(page);
                    i++;
                    while (i < lines.Count)
                    {
                        var e = SplitEntry(lines[i]);
                        if (e == null) break;
                        page.Fields[e.Value.Item1] = e.Value.Item2;
                        page.FieldLines[e.Value.Item1] = i;
                        page.LastFieldLine = i;
                        i++;
                    }
                    continue;
                }
                page.Regions.Add(line);
                i++;
                while (i < lines.Count && SplitEntry(lines[i]) != null) i++;
            }
            return (lines, pages);
        }

        /// <summary>`atlasInfo(text)`：页名、区域名（有序去重）、是否每页都有 size / pma。</summary>
        public static Dictionary<string, object> Info(string text)
        {
            var (_, pages) = Parse(text);
            var regions = new List<object>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in pages)
                foreach (var r in p.Regions)
                    if (seen.Add(r)) regions.Add(r);
            bool hasSize = pages.Count > 0 && pages.All(p =>
                p.Fields.TryGetValue("size", out var s) && SizeShape.IsMatch(s ?? ""));
            bool hasPma = pages.Count > 0 && pages.All(p =>
                p.Fields.TryGetValue("pma", out var s) && s == "true");
            return KitShared.M(
                "pages", pages.Select(p => (object)p.Name).ToList(),
                "regions", regions,
                "hasSize", hasSize,
                "hasPma", hasPma);
        }
    }
}
