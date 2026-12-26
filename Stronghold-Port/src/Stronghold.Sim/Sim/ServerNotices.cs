// Stronghold.Sim / ServerNotices.cs
//
// 逐行移植自原工程 server/notices.js（DESIGN §28.15，业主 2026-10-10 的 G5）：
//   * `cleanText` —— 折叠空白 + 上限（超限 / 非字符串 ⇒ null）；
//   * `engineAnnouncements` —— 从 `CHANGELOG.md` 的文本生成公告（`## x.y.z[-x.y.z] — date` 一节、节内第一段正文是摘要、
//     `###` 小节、`- ` / `* ` 条目、缩进续行并入上一条；没有摘要的整节丢掉）；
//   * `engineNotices` —— 引擎那一半（公告 + 代码里的鸣谢名单）；
//   * `noticesIssues` —— 包声明里两个 `.json` 的装载期判据（包内 / 可读 / 是 JSON）；
//   * `workshopNotices` —— 引擎与各包的合并体（逐条点名坏值、超出上限时丢**引擎**最旧的那几条）。
// 文件系统与 JSON 解析都注入。注意：`shared/plugins/notices.js` 那一侧（`Notices`）是**另一层**，不要混。
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class ServerNotices
    {
        public const double ANNOUNCEMENTS = 8;
        public const double CREDITS = 40;
        public const double SECTIONS = 12;
        public const double ITEMS = 40;
        public const double ITEM_CHARS = 200;
        public const double SUMMARY_CHARS = 600;

        static readonly Regex SPACES = new Regex("\\s+", RegexOptions.CultureInvariant);
        static readonly Regex RELEASE_RE = new Regex(
            "^##\\s+(\\d+\\.\\d+\\.\\d+)(?:-\\d+\\.\\d+\\.\\d+)?\\s+—\\s+(\\d{4}-\\d{2}-\\d{2})\\s*$",
            RegexOptions.CultureInvariant);
        static readonly Regex HEAD_RE = new Regex("^###\\s+(.+?)\\s*$", RegexOptions.CultureInvariant);
        static readonly Regex TOP_RE = new Regex("^#{1,2}\\s", RegexOptions.CultureInvariant);
        static readonly Regex ITEM_RE = new Regex("^\\s*[-*]\\s+(.*)$", RegexOptions.CultureInvariant);
        static readonly Regex INDENT_RE = new Regex("^\\s+\\S", RegexOptions.CultureInvariant);
        static readonly Regex HTTPS_RE = new Regex("^https://", RegexOptions.CultureInvariant);

        /// <summary>引擎自己的鸣谢（唯一一份，写在代码里）。</summary>
        public static List<object> EngineCredits()
            => new List<object>
            {
                Credit("Stronghold-Protocol-Forge", "本仓库（工坊编辑器 + 引擎侧改动）", "https://github.com/XiaMo233M/Stronghold-Protocol-Forge"),
                Credit("sganggs/Stronghold-Protocol", "上游同人游戏本体", "https://github.com/sganggs/Stronghold-Protocol"),
                Credit("上海鹰角网络 / Yostar", "《明日方舟》及「卫戍协议」相关素材的版权方 —— 本项目与其无任何关系，素材仅限非商业使用", null),
            };

        static Dictionary<string, object> Credit(string name, string note, string url)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal) { ["name"] = name, ["note"] = note };
            if (url != null) d["url"] = url;
            return d;
        }

        /// <summary>`cleanText(value, max)`：折叠空白、trim；空或超长 ⇒ null。</summary>
        public static string CleanText(object value, double max)
        {
            if (!(value is string s)) return null;
            string text = SPACES.Replace(s, " ").Trim();
            if (text.Length == 0 || text.Length > max) return null;
            return text;
        }

        /// <summary>`engineAnnouncements({ changelogPath })` —— 文本由宿主读好后传进来；读不到时传 null。</summary>
        public static List<object> EngineAnnouncements(string changelogText, double limit = ANNOUNCEMENTS)
        {
            var outp = new List<object>();
            if (changelogText == null) return outp;
            var lines = changelogText.Split('\n');
            Dictionary<string, object> cur = null;
            Dictionary<string, object> section = null;

            void FlushSection()
            {
                if (cur != null && section != null && Items(section).Count > 0) Sections(cur).Add(section);
                section = null;
            }
            void FlushRelease()
            {
                FlushSection();
                if (cur == null) return;
                if (!string.IsNullOrEmpty(cur["summary"] as string) && outp.Count < limit) outp.Add(cur);
                cur = null;
            }

            foreach (var rawLine in lines)
            {
                string line = rawLine.EndsWith("\r", StringComparison.Ordinal) ? rawLine.Substring(0, rawLine.Length - 1) : rawLine;
                var release = RELEASE_RE.Match(line);
                if (release.Success)
                {
                    FlushRelease();
                    cur = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["version"] = release.Groups[1].Value,
                        ["date"] = release.Groups[2].Value,
                        ["summary"] = "",
                        ["sections"] = new List<object>(),
                    };
                    continue;
                }
                if (cur == null) continue;
                var head = HEAD_RE.Match(line);
                if (head.Success)
                {
                    FlushSection();
                    string name = CleanText(head.Groups[1].Value, 80);
                    section = name != null
                        ? new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["name"] = name, ["items"] = new List<object>(),
                        }
                        : null;
                    continue;
                }
                if (TOP_RE.IsMatch(line)) { FlushRelease(); continue; }
                var item = ITEM_RE.Match(line);
                if (item.Success && section != null)
                {
                    var items = Items(section);
                    if (items.Count >= ITEMS) continue;
                    string body = CleanText(item.Groups[1].Value, ITEM_CHARS);
                    if (body != null) items.Add(body);
                    continue;
                }
                if (INDENT_RE.IsMatch(line) && section != null && Items(section).Count > 0)
                {
                    var items = Items(section);
                    string joined = CleanText(items[items.Count - 1] + " " + line, ITEM_CHARS);
                    if (joined != null) items[items.Count - 1] = joined;
                    continue;
                }
                if (!(cur["summary"] is string sum) || sum.Length == 0)
                {
                    string body = CleanText(line, SUMMARY_CHARS);
                    if (body != null) cur["summary"] = body;
                }
            }
            FlushRelease();
            return outp;
        }

        static List<object> Sections(Dictionary<string, object> release) => (List<object>)release["sections"];
        static List<object> Items(Dictionary<string, object> section) => (List<object>)section["items"];

        /// <summary>`engineNotices(...)`：公告（`pack: null`）+ 鸣谢。</summary>
        public static Dictionary<string, object> EngineNotices(string changelogText, double limit = ANNOUNCEMENTS)
        {
            var announcements = new List<object>();
            foreach (var a in EngineAnnouncements(changelogText, limit))
            {
                var src = (Dictionary<string, object>)a;
                var copy = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in src) copy[kv.Key] = kv.Value;
                copy["pack"] = null;
                announcements.Add(copy);
            }
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["announcements"] = announcements,
                ["credits"] = EngineCredits(),
            };
        }

        /// <summary>`noticesIssues(pack, packDir)`。</summary>
        public static List<object> NoticesIssues(Dictionary<string, object> pack, string packDir,
            IWorkshopAssetsFs fs, Func<string, object> parseJson)
        {
            var outp = new List<object>();
            var decl = pack != null && pack.TryGetValue("notices", out var dv) ? dv as Dictionary<string, object> : null;
            if (decl == null || string.IsNullOrEmpty(packDir)) return outp;
            string dir = Normalize(packDir);
            foreach (var field in new[] { "announcement", "credits" })
            {
                object relObj = decl.TryGetValue(field, out var rv) ? rv : null;
                if (!(relObj is string rel) || rel.Length == 0) continue;
                string abs = Normalize(dir + "/" + rel);
                if (abs == dir || !abs.StartsWith(dir + "/", StringComparison.Ordinal))
                {
                    outp.Add(Issue("NOTICES_BAD_PATH", "notices." + field + " \"" + rel + "\" must resolve inside the pack"));
                    return outp;
                }
                string raw = fs != null ? fs.ReadText(abs) : null;
                if (raw == null)
                {
                    outp.Add(Issue("NOTICES_BAD_FILE",
                        "notices." + field + " \"" + rel + "\" is declared in pack.json but is not a readable file inside the pack"));
                    return outp;
                }
                try
                {
                    if (parseJson == null) throw new Exception("no JSON parser injected");
                    parseJson(raw);
                }
                catch (Exception err)
                {
                    outp.Add(Issue("NOTICES_BAD_FILE", "notices." + field + " \"" + rel + "\" is not valid JSON: " + err.Message));
                    return outp;
                }
            }
            return outp;
        }

        /// <summary>`workshopNotices(loaded, { changelogPath })`。</summary>
        public static Dictionary<string, object> WorkshopNotices(Dictionary<string, object> loaded, string changelogText,
            IWorkshopAssetsFs fs, Func<string, object> parseJson)
        {
            var engine = EngineNotices(changelogText);
            var announcements = (List<object>)engine["announcements"];
            var credits = (List<object>)engine["credits"];
            var errors = new List<object>();

            var packs = new List<Dictionary<string, object>>();
            if (loaded != null && loaded.TryGetValue("packs", out var pv) && pv is List<object> list)
                foreach (var raw in list)
                    if (raw is Dictionary<string, object> p && p.TryGetValue("notices", out var n) && Json.Truthy(n))
                        packs.Add(p);
            packs.Sort((a, b) => string.CompareOrdinal(JsString(Get(a, "id")), JsString(Get(b, "id"))));

            var seenCredit = new HashSet<string>(StringComparer.Ordinal);
            foreach (var c in credits)
                if (c is Dictionary<string, object> cd)
                    seenCredit.Add(JsString(cd["name"]) + "|" + (cd.TryGetValue("url", out var u) ? JsString(u) : ""));

            foreach (var pack in packs)
            {
                var notices = (Dictionary<string, object>)pack["notices"];
                string dir = Get(pack, "dir") is string ds ? ds : "";
                string packId = JsString(Get(pack, "id"));

                object annRel = Get(notices, "announcement");
                if (Json.Truthy(annRel))
                {
                    object raw = dir.Length > 0 ? ReadPackJson(dir, JsString(annRel), fs, parseJson) : null;
                    if (!(raw is Dictionary<string, object> d))
                    {
                        errors.Add(Error(packId, "announcement", "NOTICES_BAD_VALUE",
                            "notices.announcement \"" + JsString(annRel) + "\" must be a JSON object { version, date, summary, sections }"));
                    }
                    else
                    {
                        string version = CleanText(Get(d, "version"), 32);
                        string date = CleanText(Get(d, "date"), 32);
                        string summary = CleanText(Get(d, "summary"), SUMMARY_CHARS);
                        var sections = new List<object>();
                        var rawSections = Get(d, "sections") as List<object>;
                        int take = rawSections != null ? (int)Math.Min(SECTIONS, rawSections.Count) : 0;
                        for (int i = 0; i < take; i++)
                        {
                            var section = rawSections[i] as Dictionary<string, object>;
                            if (section == null) continue;
                            string name = CleanText(Get(section, "name"), 80);
                            var items = new List<object>();
                            if (Get(section, "items") is List<object> rawItems)
                            {
                                foreach (var item in rawItems)
                                {
                                    string clean = CleanText(item, ITEM_CHARS);
                                    if (clean != null && items.Count < ITEMS) items.Add(clean);
                                }
                            }
                            if (name != null && items.Count > 0)
                                sections.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                                {
                                    ["name"] = name, ["items"] = items,
                                });
                        }
                        if (version == null || date == null || summary == null)
                        {
                            errors.Add(Error(packId, "announcement", "NOTICES_BAD_VALUE",
                                "notices.announcement needs a non-empty version, date and summary (a release note without them is not something the panel can show)"));
                        }
                        else
                        {
                            announcements.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["pack"] = Get(pack, "id"), ["version"] = version, ["date"] = date,
                                ["summary"] = summary, ["sections"] = sections,
                            });
                        }
                    }
                }

                object credRel = Get(notices, "credits");
                if (Json.Truthy(credRel))
                {
                    object raw = dir.Length > 0 ? ReadPackJson(dir, JsString(credRel), fs, parseJson) : null;
                    if (!(raw is List<object> entries))
                    {
                        errors.Add(Error(packId, "credits", "NOTICES_BAD_VALUE",
                            "notices.credits \"" + JsString(credRel) + "\" must be a JSON array of { name, note?, url? }"));
                    }
                    else
                    {
                        foreach (var entry in entries)
                        {
                            if (credits.Count >= CREDITS)
                            {
                                errors.Add(Error(packId, "credits", "NOTICES_TOO_MANY",
                                    "the merged credits already hold " + CREDITS.ToString("0") + " entries — the rest are dropped"));
                                break;
                            }
                            var ed = entry as Dictionary<string, object>;
                            string name = ed != null ? CleanText(Get(ed, "name"), 80) : null;
                            string note = ed != null ? CleanText(Get(ed, "note"), 200) : null;
                            string url = ed != null ? CleanText(Get(ed, "url"), 300) : null;
                            if (name == null)
                            {
                                errors.Add(Error(packId, "credits", "NOTICES_BAD_VALUE", "every credits entry needs a non-empty name"));
                                continue;
                            }
                            if (url != null && !HTTPS_RE.IsMatch(url))
                            {
                                errors.Add(Error(packId, "credits", "NOTICES_BAD_URL",
                                    "credits entry \"" + name + "\": url \"" + url +
                                    "\" must start with https:// (a page that links out must not be able to reach a local scheme)"));
                                continue;
                            }
                            string key = name + "|" + (url ?? "");
                            if (!seenCredit.Add(key)) continue;
                            var shaped = new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["pack"] = Get(pack, "id"), ["name"] = name,
                            };
                            if (note != null) shaped["note"] = note;
                            if (url != null) shaped["url"] = url;
                            credits.Add(shaped);
                        }
                    }
                }
            }

            // 上限落在合并体上：超出时丢**引擎**最旧的那几条（包自己的条目一条都不丢）。
            int firstPack = announcements.FindIndex(a => a is Dictionary<string, object> d2
                && d2.TryGetValue("pack", out var pk) && pk != null);
            int engineEnd = firstPack < 0 ? announcements.Count : firstPack;
            int overflow = (int)(announcements.Count - ANNOUNCEMENTS);
            if (overflow > 0 && engineEnd > 0)
            {
                int drop = Math.Min(overflow, engineEnd);
                announcements.RemoveRange(engineEnd - drop, drop);
            }
            if (announcements.Count > ANNOUNCEMENTS)
                announcements.RemoveRange((int)ANNOUNCEMENTS, announcements.Count - (int)ANNOUNCEMENTS);

            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["body"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["announcements"] = announcements, ["credits"] = credits,
                },
                ["errors"] = errors,
            };
        }

        // ---- 小工具 ----------------------------------------------------------------------------------------------

        static object ReadPackJson(string dir, string rel, IWorkshopAssetsFs fs, Func<string, object> parseJson)
        {
            try
            {
                string abs = Normalize(dir + "/" + rel);
                string text = fs != null ? fs.ReadText(abs) : null;
                if (text == null || parseJson == null) return null;
                return parseJson(text);
            }
            catch { return null; }
        }

        static Dictionary<string, object> Issue(string code, string reason)
            => new Dictionary<string, object>(StringComparer.Ordinal) { ["code"] = code, ["reason"] = reason };

        static Dictionary<string, object> Error(string pack, string field, string code, string reason)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["pack"] = pack, ["field"] = field, ["code"] = code, ["reason"] = reason,
            };

        static object Get(object o, string k) => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;

        static string JsString(object v)
        {
            if (v == null) return "null";
            if (ReferenceEquals(v, JsJson.Undefined)) return "undefined";
            return DataUtils.JsString(v);
        }

        static string Normalize(string p)
        {
            bool abs = p.StartsWith("/", StringComparison.Ordinal);
            var parts = new List<string>();
            foreach (var seg in p.Split('/'))
            {
                if (seg.Length == 0 || seg == ".") continue;
                if (seg == "..")
                {
                    if (parts.Count > 0) parts.RemoveAt(parts.Count - 1);
                    continue;
                }
                parts.Add(seg);
            }
            return (abs ? "/" : "") + string.Join("/", parts);
        }
    }
}
