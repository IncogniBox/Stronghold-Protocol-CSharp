// Stronghold.Sim / Notices.cs
//
// 逐行移植自 public/js/ui/notices.js 的纯函数 `noticesView`：把 `/data/notices.json` 的合并体整理成面板要画的东西
// （公告上限 / 章节目录 / 鸣谢去重 / 只认 https 链接）。
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class NoticeView
    {
        public const int ANNOUNCEMENTS_MAX = 8;
        public const int CREDITS_MAX = 40;
        public const int SECTIONS_MAX = 12;
        public const int ITEMS_MAX = 40;
        public const int CHARS_MAX = 200;

        static readonly Regex SPACE_RUN = new Regex("\\s+", RegexOptions.CultureInvariant);
        static readonly Regex HTTPS_URL = new Regex("^https://[^\\s]+$", RegexOptions.CultureInvariant);

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>空白折叠 + 去首尾；非字符串 / 超长（正文字数上限）→ 空串。</summary>
        static string Text(object v, int max = CHARS_MAX)
        {
            if (!(v is string s)) return "";
            s = SPACE_RUN.Replace(s, " ").Trim();
            return s.Length > max ? "" : s;
        }

        static string HttpsUrl(object v)
        {
            string s = v is string str ? str.Trim() : "";
            return HTTPS_URL.IsMatch(s) ? s : "";
        }

        /// <summary>公告与鸣谢的展示视图；坏条目在这里也复判一次。</summary>
        public static Dictionary<string, object> NoticesView(object body)
        {
            var src = body as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var announcements = new List<object>();
            foreach (var raw in Get(src, "announcements") as List<object> ?? new List<object>())
            {
                if (announcements.Count >= ANNOUNCEMENTS_MAX) break;
                if (!(raw is Dictionary<string, object> a)) continue;
                string version = Text(Get(a, "version"), 32);
                string date = Text(Get(a, "date"), 32);
                string summary = Text(Get(a, "summary"), 600);
                if (version.Length == 0 || summary.Length == 0) continue; // 少了这两样就没有可展示的东西
                var sections = new List<object>();
                foreach (var secRaw in Get(a, "sections") as List<object> ?? new List<object>())
                {
                    if (sections.Count >= SECTIONS_MAX) break;
                    if (!(secRaw is Dictionary<string, object> sec)) continue;
                    string name = Text(Get(sec, "name"), 80);
                    var items = new List<object>();
                    foreach (var i in Get(sec, "items") as List<object> ?? new List<object>())
                    {
                        string t = Text(i);
                        if (t.Length > 0) items.Add(t);
                        if (items.Count >= ITEMS_MAX) break;
                    }
                    if (name.Length > 0 && items.Count > 0)
                        sections.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["name"] = name, ["items"] = items });
                }
                announcements.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["pack"] = Text(Get(a, "pack"), 64).Length > 0 ? Text(Get(a, "pack"), 64) : null,
                    ["version"] = version,
                    ["date"] = date,
                    ["summary"] = summary,
                    ["sections"] = sections,
                });
            }

            var credits = new List<object>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var raw in Get(src, "credits") as List<object> ?? new List<object>())
            {
                if (credits.Count >= CREDITS_MAX) break;
                if (!(raw is Dictionary<string, object> c)) continue;
                string name = Text(Get(c, "name"), 80);
                if (name.Length == 0) continue;
                string url = HttpsUrl(Get(c, "url")); // 认不出的网址丢掉网址，名字照旧
                string key = name + "|" + url;
                if (!seen.Add(key)) continue;
                credits.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = name, ["note"] = Text(Get(c, "note"), 200), ["url"] = url,
                });
            }

            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["announcements"] = announcements, ["credits"] = credits,
            };
        }
    }
}

