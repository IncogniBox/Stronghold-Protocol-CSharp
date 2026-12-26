using System.Text.RegularExpressions;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/notices.js`：公告从 `CHANGELOG.md` 生成（单一事实源）、鸣谢来自代码里的名单，再把各包声明的公告 /
    /// 鸣谢（`pack.json.notices`, `workshopNotices`）并进同一份合并体。
    /// </summary>
    internal static class Notices
    {
        public const int AnnouncementLimit = 8;
        public const int CreditLimit = 40;
        public const int SectionLimit = 12;
        public const int ItemLimit = 40;
        public const int ItemChars = 200;
        public const int SummaryChars = 600;

        static readonly Regex ReleaseRe = new Regex(
            @"^##\s+(\d+\.\d+\.\d+)(?:-\d+\.\d+\.\d+)?\s+—\s+(\d{4}-\d{2}-\d{2})\s*$",
            RegexOptions.Compiled);
        static readonly Regex TopHeadingRe = new Regex(@"^#{1,2}\s", RegexOptions.Compiled);
        static readonly Regex SectionRe = new Regex(@"^###\s+(.+?)\s*$", RegexOptions.Compiled);
        static readonly Regex ItemRe = new Regex(@"^\s*[-*]\s+(.*)$", RegexOptions.Compiled);
        static readonly Regex IndentedRe = new Regex(@"^\s+\S", RegexOptions.Compiled);
        static readonly Regex SpaceRe = new Regex(@"\s+", RegexOptions.Compiled);

        /// <summary>`/data/notices.json` 的正文：`{ announcements, credits }`（引擎 + 各包的声明）。</summary>
        public static Dictionary<string, object> Build(string appDir)
        {
            var announcements = EngineAnnouncements(Path.Combine(appDir, "CHANGELOG.md"));
            var credits = EngineCredits();
            MergePackNotices(appDir, announcements, credits);
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["announcements"] = announcements,
                ["credits"] = credits,
            };
        }

        /// <summary>
        /// `workshopNotices`：每个包声明的 `notices.announcement` / `notices.credits` 并进合并体。坏的一条**跳过**、
        /// 其余照旧；超出上限时丢的是**引擎那一端最旧**的公告（包公告更该被看到）。
        /// </summary>
        static void MergePackNotices(string appDir, List<object> announcements, List<object> credits)
        {
            string workshopDir = WorkshopSet.DirFor(appDir);
            if (!Directory.Exists(workshopDir)) return;

            var packs = new List<(string Id, string Dir, Dictionary<string, object> Decl)>();
            foreach (var dir in Directory.EnumerateDirectories(workshopDir))
            {
                string manifestFile = Path.Combine(dir, "pack.json");
                if (!File.Exists(manifestFile)) continue;
                Dictionary<string, object> manifest;
                try { manifest = Stronghold.Sim.Json.Parse(File.ReadAllText(manifestFile)) as Dictionary<string, object>; }
                catch { continue; }
                if (manifest == null) continue;
                var decl = manifest.TryGetValue("notices", out var rawNotices) ? rawNotices as Dictionary<string, object> : null;
                if (decl == null) continue;
                string id = AccountUtil.S(manifest, "id") ?? Path.GetFileName(dir);
                // 装载期依赖裁决：被拒绝的包不贡献公告 / 鸣谢（`workshopNotices` 读的是装载集合）。
                if (!WorkshopSet.IsKept(appDir, id)) continue;
                packs.Add((id, dir, decl));
            }
            if (packs.Count == 0) return;
            packs.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));

            var seenCredit = new HashSet<string>(StringComparer.Ordinal);
            foreach (var credit in credits)
            {
                var entry = credit as Dictionary<string, object>;
                string name = AccountUtil.S(entry, "name");
                if (name != null) seenCredit.Add(name + "|" + (AccountUtil.S(entry, "url") ?? ""));
            }

            foreach (var pack in packs)
            {
                string announcementRel = AccountUtil.S(pack.Decl, "announcement");
                if (!string.IsNullOrEmpty(announcementRel))
                {
                    var raw = ReadJson(Path.Combine(pack.Dir, announcementRel.Replace('/', Path.DirectorySeparatorChar)))
                        as Dictionary<string, object>;
                    if (raw == null)
                    {
                        Console.Error.WriteLine($"[workshop] notices {pack.Id}: announcement \"{announcementRel}\" must be a JSON object {{ version, date, summary, sections }}");
                    }
                    else
                    {
                        string version = CleanText(AccountUtil.S(raw, "version"), 32);
                        string date = CleanText(AccountUtil.S(raw, "date"), 32);
                        string summary = CleanText(AccountUtil.S(raw, "summary"), SummaryChars);
                        var sections = new List<object>();
                        var rawSections = AccountUtil.A(raw.TryGetValue("sections", out var rawSectionsValue) ? rawSectionsValue : null);
                        foreach (var item in (rawSections ?? new List<object>()).Take(SectionLimit))
                        {
                            var section = item as Dictionary<string, object>;
                            if (section == null) continue;
                            string name = CleanText(AccountUtil.S(section, "name"), 80);
                            var items = new List<object>();
                            var rawItems = AccountUtil.A(section.TryGetValue("items", out var rawItemsValue) ? rawItemsValue : null);
                            foreach (var rawItem in rawItems ?? new List<object>())
                            {
                                if (items.Count >= ItemLimit) break;
                                string text = CleanText(rawItem as string, ItemChars);
                                if (text != null) items.Add(text);
                            }
                            if (name != null && items.Count > 0)
                                sections.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["name"] = name, ["items"] = items });
                        }
                        if (version == null || date == null || summary == null)
                        {
                            Console.Error.WriteLine($"[workshop] notices {pack.Id}: announcement needs a non-empty version, date and summary");
                        }
                        else
                        {
                            announcements.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["pack"] = pack.Id,
                                ["version"] = version,
                                ["date"] = date,
                                ["summary"] = summary,
                                ["sections"] = sections,
                            });
                        }
                    }
                }

                string creditsRel = AccountUtil.S(pack.Decl, "credits");
                if (!string.IsNullOrEmpty(creditsRel))
                {
                    var raw = ReadJson(Path.Combine(pack.Dir, creditsRel.Replace('/', Path.DirectorySeparatorChar))) as List<object>;
                    if (raw == null)
                    {
                        Console.Error.WriteLine($"[workshop] notices {pack.Id}: credits \"{creditsRel}\" must be a JSON array of {{ name, note?, url? }}");
                    }
                    else
                    {
                        foreach (var item in raw)
                        {
                            if (credits.Count >= CreditLimit) break;
                            var entry = item as Dictionary<string, object>;
                            string name = CleanText(AccountUtil.S(entry, "name"), 80);
                            string note = CleanText(AccountUtil.S(entry, "note"), 200);
                            string url = CleanText(AccountUtil.S(entry, "url"), 300);
                            if (name == null)
                            {
                                Console.Error.WriteLine($"[workshop] notices {pack.Id}: every credits entry needs a non-empty name");
                                continue;
                            }
                            if (url != null && !url.StartsWith("https://", StringComparison.Ordinal))
                            {
                                Console.Error.WriteLine($"[workshop] notices {pack.Id}: credits entry \"{name}\" url must start with https://");
                                continue;
                            }
                            string key = name + "|" + (url ?? "");
                            if (!seenCredit.Add(key)) continue;
                            var record = new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["pack"] = pack.Id,
                                ["name"] = name,
                            };
                            if (note != null) record["note"] = note;
                            if (url != null) record["url"] = url;
                            credits.Add(record);
                        }
                    }
                }
            }

            // 上限落在合并体上：包公告排在引擎条目之后，超出时删**引擎那一端最旧**的几条。
            int firstPack = announcements.FindIndex(a => AccountUtil.S(a as Dictionary<string, object>, "pack") != null);
            int engineEnd = firstPack < 0 ? announcements.Count : firstPack;
            int overflow = announcements.Count - AnnouncementLimit;
            if (overflow > 0 && engineEnd > 0)
            {
                int remove = Math.Min(overflow, engineEnd);
                announcements.RemoveRange(engineEnd - remove, remove);
            }
            if (announcements.Count > AnnouncementLimit)
                announcements.RemoveRange(AnnouncementLimit, announcements.Count - AnnouncementLimit);
        }

        static object ReadJson(string path)
        {
            try { return Stronghold.Sim.Json.Parse(File.ReadAllText(path)); }
            catch { return null; }
        }

        /// <summary>一条要展示给人看的文本：多余空白折叠、有长度上限（`null` = 这一条不能用）。</summary>
        static string CleanText(string value, int max)
        {
            if (value == null) return null;
            string text = SpaceRe.Replace(value, " ").Trim();
            if (text.Length == 0 || text.Length > max) return null;
            return text;
        }

        /// <summary>
        /// 从 `CHANGELOG.md` 生成公告：认「`## &lt;版本&gt; — &lt;日期&gt;`」一节，节内第一段正文是摘要，
        /// `### &lt;名字&gt;` 是小节，`- ` 行是条目（缩进续行并入上一条）；不认识的写法跳过而不是猜。
        /// </summary>
        public static List<object> EngineAnnouncements(string changelogPath, int limit = AnnouncementLimit)
        {
            var output = new List<object>();
            string text;
            try { text = File.ReadAllText(changelogPath); }
            catch { return output; }

            Dictionary<string, object> current = null;
            Dictionary<string, object> section = null;

            void FlushSection()
            {
                if (current != null && section != null)
                {
                    var items = (List<object>)section["items"];
                    if (items.Count > 0) ((List<object>)current["sections"]).Add(section);
                }
                section = null;
            }

            void FlushRelease()
            {
                FlushSection();
                if (current == null) return;
                if (!string.IsNullOrEmpty((string)current["summary"]) && output.Count < limit) output.Add(current);
                current = null;
            }

            foreach (var rawLine in text.Split('\n'))
            {
                string line = rawLine.TrimEnd('\r');
                var release = ReleaseRe.Match(line);
                if (release.Success)
                {
                    FlushRelease();
                    current = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["version"] = release.Groups[1].Value,
                        ["date"] = release.Groups[2].Value,
                        ["summary"] = "",
                        ["sections"] = new List<object>(),
                        ["pack"] = null,
                    };
                    continue;
                }
                if (current == null) continue;

                var heading = SectionRe.Match(line);
                if (heading.Success)
                {
                    FlushSection();
                    string name = CleanText(heading.Groups[1].Value, 80);
                    section = name == null
                        ? null
                        : new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["name"] = name,
                            ["items"] = new List<object>(),
                        };
                    continue;
                }
                if (TopHeadingRe.IsMatch(line))
                {
                    FlushRelease();
                    continue;
                }

                var item = ItemRe.Match(line);
                if (item.Success && section != null)
                {
                    var items = (List<object>)section["items"];
                    if (items.Count >= ItemLimit) continue;
                    string body = CleanText(item.Groups[1].Value, ItemChars);
                    if (body != null) items.Add(body);
                    continue;
                }
                if (IndentedRe.IsMatch(line) && section != null)
                {
                    var items = (List<object>)section["items"];
                    if (items.Count > 0)
                    {
                        string joined = CleanText(items[items.Count - 1] + " " + line, ItemChars);
                        if (joined != null) items[items.Count - 1] = joined;
                    }
                    continue;
                }
                if (string.IsNullOrEmpty((string)current["summary"]))
                {
                    string body = CleanText(line, SummaryChars);
                    if (body != null) current["summary"] = body;
                }
            }
            FlushRelease();
            return output;
        }

        static List<object> EngineCredits()
        {
            return new List<object>
            {
                new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = "Stronghold-Protocol-Forge",
                    ["note"] = "本仓库（工坊编辑器 + 引擎侧改动）",
                    ["url"] = "https://github.com/XiaMo233M/Stronghold-Protocol-Forge",
                },
                new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = "sganggs/Stronghold-Protocol",
                    ["note"] = "上游同人游戏本体",
                    ["url"] = "https://github.com/sganggs/Stronghold-Protocol",
                },
                new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = "上海鹰角网络 / Yostar",
                    ["note"] = "《明日方舟》及「卫戍协议」相关素材的版权方 —— 本项目与其无任何关系，素材仅限非商业使用",
                },
            };
        }
    }
}
