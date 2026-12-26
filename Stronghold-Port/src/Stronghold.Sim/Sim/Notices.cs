// Stronghold.Sim / Notices.cs
//
// 逐行移植自原工程 shared/plugins/notices.js（插件公告：文本/日期校验、目录字节上限、排序、按语言取文案）。
// 原模块依赖 i18n 注册表的 langChain；这里把它作为委托传入（LocalizeNotice 的第三个参数）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class Notices
    {
        public static readonly Dictionary<string, object> NOTICE_LIMITS = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["perPlugin"] = 20.0, ["title"] = 80.0, ["body"] = 2000.0,
            ["catalogue"] = 100.0, ["catalogueBytes"] = 48.0 * 1024,
        };

        public const string NOTICES_SEEN_KEY = "sp.pref.notices-seen";
        const int SEEN_CAP = 400;

        static readonly Regex NOTICE_ID = new Regex("^[a-z0-9][a-z0-9-]{0,31}$", RegexOptions.CultureInvariant);
        static readonly Regex NOTICE_DATE = new Regex("^[0-9]{4}-[0-9]{2}-[0-9]{2}$", RegexOptions.CultureInvariant);
        static readonly Regex CONTROLS = new Regex("[\\u0000-\\u0008\\u000B\\u000C\\u000E-\\u001F\\u007F]",
            RegexOptions.CultureInvariant);
        static readonly Regex LINE_BREAK = new Regex("[\\r\\n]", RegexOptions.CultureInvariant);
        static readonly HashSet<string> NOTICE_KEYS = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "title", "body", "date", "i18n",
        };

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => v is Dictionary<string, object>;
        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>按码点计数（`[...raw].length`）。</summary>
        static int CodePoints(string s)
        {
            int n = 0;
            for (int i = 0; i < s.Length; i++)
            {
                if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1])) i++;
                n++;
            }
            return n;
        }

        public static bool IsNoticeDate(object value)
        {
            if (!(value is string s) || !NOTICE_DATE.IsMatch(s)) return false;
            var parts = s.Split('-').Select(x => int.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToList();
            int year = parts[0], month = parts[1], day = parts[2];
            bool leap = year % 4 == 0 && (year % 100 != 0 || year % 400 == 0);
            var days = new[] { 31, leap ? 29 : 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };
            return year > 0 && month >= 1 && month <= 12 && day >= 1 && day <= days[month - 1];
        }

        static string ReadText(object raw, List<object> at, List<object> problems, bool title)
        {
            if (!(raw is string s) || !Truthy(s.Trim()) || CONTROLS.IsMatch(s) || (title && LINE_BREAK.IsMatch(s)))
            {
                problems.Add(KitShared.M("code", "PLUGIN_NOTICE_TEXT",
                    "text", "\"notices\" has a title or a body that is empty or not plain text", "at", at));
                return null;
            }
            int max = (int)(double)NOTICE_LIMITS[title ? "title" : "body"];
            if (CodePoints(s) > max)
            {
                problems.Add(KitShared.M("code", "PLUGIN_NOTICE_LIMIT",
                    "text", "\"notices\" exceeds 20 notices, 80 characters of title or 2000 of body", "at", at));
                return null;
            }
            return s;
        }

        static List<object> At(List<object> at, params string[] more)
        {
            var outp = new List<object>(at);
            foreach (var m in more) outp.Add(m);
            return outp;
        }

        /// <summary>读清单的 `notices`；任何问题都拒绝整份（notices 为 null）。</summary>
        public static Dictionary<string, object> ReadNotices(object raw)
        {
            var problems = new List<object>();
            if (!(raw is List<object> list))
            {
                problems.Add(KitShared.M("code", "PLUGIN_NOTICE_SHAPE",
                    "text", "\"notices\" is not a list of { id, title, body }", "at", new List<object> { "notices" }));
                return KitShared.M("notices", null, "problems", problems);
            }
            if (list.Count > (double)NOTICE_LIMITS["perPlugin"])
                problems.Add(KitShared.M("code", "PLUGIN_NOTICE_LIMIT",
                    "text", "\"notices\" exceeds 20 notices, 80 characters of title or 2000 of body",
                    "at", new List<object> { "notices" }));
            var notices = new List<object>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var rows = list.Count > (double)NOTICE_LIMITS["perPlugin"] ? list.Take(20).ToList() : list;
            for (int i = 0; i < rows.Count; i++)
            {
                var rowRaw = rows[i];
                var at = new List<object> { "notices", i.ToString(System.Globalization.CultureInfo.InvariantCulture) };
                if (!IsObj(rowRaw))
                {
                    problems.Add(KitShared.M("code", "PLUGIN_NOTICE_SHAPE",
                        "text", "\"notices\" is not a list of { id, title, body }", "at", at));
                    continue;
                }
                var row = (Dictionary<string, object>)rowRaw;
                foreach (var k in row.Keys)
                    if (!NOTICE_KEYS.Contains(k))
                        problems.Add(KitShared.M("code", "PLUGIN_NOTICE_SHAPE",
                            "text", "\"notices\" is not a list of { id, title, body }", "at", At(at, k)));
                var id = Get(row, "id") is string idStr ? idStr : "";
                if (!NOTICE_ID.IsMatch(id) || seen.Contains(id))
                    problems.Add(KitShared.M("code", "PLUGIN_NOTICE_SHAPE",
                        "text", "\"notices\" is not a list of { id, title, body }", "at", At(at, "id")));
                else seen.Add(id);
                var title = ReadText(Get(row, "title"), At(at, "title"), problems, true);
                var body = ReadText(Get(row, "body"), At(at, "body"), problems, false);
                var item = KitShared.M("id", id, "title", title ?? "", "body", body ?? "");
                if (row.ContainsKey("date"))
                {
                    if (!IsNoticeDate(row["date"]))
                        problems.Add(KitShared.M("code", "PLUGIN_NOTICE_SHAPE",
                            "text", "\"notices\" is not a list of { id, title, body }", "at", At(at, "date")));
                    else item["date"] = row["date"];
                }
                if (row.ContainsKey("i18n"))
                {
                    if (!IsObj(row["i18n"]))
                        problems.Add(KitShared.M("code", "PLUGIN_NOTICE_SHAPE",
                            "text", "\"notices\" is not a list of { id, title, body }", "at", At(at, "i18n")));
                    else
                    {
                        var i18n = new Dictionary<string, object>(StringComparer.Ordinal);
                        foreach (var kv in (Dictionary<string, object>)row["i18n"])
                        {
                            var code = I18nPacks.CanonicalLang(kv.Key);
                            if (code == null)
                            {
                                problems.Add(KitShared.M("code", "PLUGIN_NOTICE_LANG",
                                    "text", "\"notices\" names a language this game does not know", "at", At(at, "i18n", kv.Key)));
                                continue;
                            }
                            if (i18n.ContainsKey(code))
                            {
                                problems.Add(KitShared.M("code", "PLUGIN_NOTICE_SHAPE",
                                    "text", "\"notices\" is not a list of { id, title, body }", "at", At(at, "i18n", kv.Key)));
                                continue;
                            }
                            if (!IsObj(kv.Value))
                            {
                                problems.Add(KitShared.M("code", "PLUGIN_NOTICE_SHAPE",
                                    "text", "\"notices\" is not a list of { id, title, body }", "at", At(at, "i18n", kv.Key)));
                                continue;
                            }
                            var tr = (Dictionary<string, object>)kv.Value;
                            if (tr.Keys.Any(key => key != "title" && key != "body"))
                                problems.Add(KitShared.M("code", "PLUGIN_NOTICE_SHAPE",
                                    "text", "\"notices\" translation only accepts title and body", "at", At(at, "i18n", kv.Key)));
                            var trTitle = ReadText(Get(tr, "title"), At(at, "i18n", code, "title"), problems, true);
                            var trBody = ReadText(Get(tr, "body"), At(at, "i18n", code, "body"), problems, false);
                            if (trTitle != null && trBody != null)
                                i18n[code] = KitShared.M("title", trTitle, "body", trBody);
                        }
                        if (i18n.Count > 0) item["i18n"] = i18n;
                    }
                }
                if (id.Length > 0 && Truthy(title) && Truthy(body)) notices.Add(item);
            }
            if (problems.Count > 0) return KitShared.M("notices", null, "problems", problems);
            return KitShared.M("notices", notices, "problems", problems);
        }

        /// <summary>去掉 notices / theme 后的规范清单文本。</summary>
        public static string ManifestTextWithoutNotices(object doc)
        {
            if (!IsObj(doc)) return null;
            var copy = new Dictionary<string, object>((Dictionary<string, object>)doc, StringComparer.Ordinal);
            copy.Remove("notices");
            copy.Remove("theme");
            return Identity.CanonicalJson(copy);
        }

        /// <summary>新的在前（有日期的比无日期的新）。</summary>
        public static int CompareNotices(Dictionary<string, object> a, Dictionary<string, object> b)
        {
            var ad = Get(a, "date") is string da ? da : "";
            var bd = Get(b, "date") is string db ? db : "";
            if (ad != bd)
            {
                if (ad.Length == 0) return 1;
                if (bd.Length == 0) return -1;
                return string.CompareOrdinal(ad, bd) < 0 ? 1 : -1;
            }
            var ap = JsStr(Get(a, "pluginId"));
            var bp = JsStr(Get(b, "pluginId"));
            if (ap != bp) return string.CompareOrdinal(ap, bp) < 0 ? -1 : 1;
            var ai = JsStr(Get(a, "id"));
            var bi = JsStr(Get(b, "id"));
            int c = string.CompareOrdinal(ai, bi);
            return c < 0 ? -1 : c > 0 ? 1 : 0;
        }

        static string JsStr(object v)
        {
            if (v is string s) return s;
            if (v is double d) return GameLogicShared.JsNum(d);
            if (v is bool b) return b ? "true" : "false";
            return v == null ? "" : v.ToString();
        }

        /// <summary>JSON.stringify（插入顺序、无空白）。</summary>
        public static string Stringify(object v)
        {
            if (v == null) return "null";
            if (v is bool b) return b ? "true" : "false";
            if (v is double d) return double.IsNaN(d) || double.IsInfinity(d) ? "null" : Identity.JsonNumber(d);
            if (v is string s) return Identity.JsonString(s);
            if (v is List<object> list) return "[" + string.Join(",", list.Select(x => x == null ? "null" : Stringify(x))) + "]";
            if (v is Dictionary<string, object> obj)
                return "{" + string.Join(",", obj.Select(kv => Identity.JsonString(kv.Key) + ":" + Stringify(kv.Value))) + "}";
            return "null";
        }

        static double NoticeBytes(object n) => Sha256.Utf8(Stringify(n)).Length;

        /// <summary>按目录上限丢公告（新的优先，放不下的跳过）。</summary>
        public static List<object> CapCatalogueNotices(List<object> entries)
        {
            if (entries == null) return entries;
            if (!entries.Any(e => Get(e, "notices") is List<object> l && l.Count > 0)) return entries;
            var flat = new List<(string entryId, object notice)>();
            foreach (var e in entries)
            {
                if (!(Get(e, "notices") is List<object> ns)) continue;
                foreach (var n in ns) flat.Add((JsStr(Get(e, "id")), n));
            }
            flat.Sort((a, b) => CompareNotices(
                WithPlugin(a.notice, a.entryId), WithPlugin(b.notice, b.entryId)));
            var keep = new HashSet<string>(StringComparer.Ordinal);
            double bytes = 0;
            var withNotices = new HashSet<string>(StringComparer.Ordinal);
            foreach (var row in flat)
            {
                if (keep.Count >= (double)NOTICE_LIMITS["catalogue"]) break;
                double b = NoticeBytes(row.notice) + (withNotices.Contains(row.entryId) ? 1 : 2);
                if (bytes + b > (double)NOTICE_LIMITS["catalogueBytes"]) continue;
                keep.Add(row.entryId + "/" + JsStr(Get(row.notice, "id")));
                withNotices.Add(row.entryId);
                bytes += b;
            }
            if (keep.Count == flat.Count) return entries;
            var outp = new List<object>();
            foreach (var e in entries)
            {
                if (!(Get(e, "notices") is List<object> ns))
                {
                    outp.Add(e);
                    continue;
                }
                var filtered = ns.Where(n => keep.Contains(JsStr(Get(e, "id")) + "/" + JsStr(Get(n, "id")))).ToList();
                if (filtered.Count == ns.Count)
                {
                    outp.Add(e);
                    continue;
                }
                if (filtered.Count == 0)
                {
                    var copy = new Dictionary<string, object>((Dictionary<string, object>)e, StringComparer.Ordinal);
                    copy.Remove("notices");
                    outp.Add(copy);
                    continue;
                }
                var withList = new Dictionary<string, object>((Dictionary<string, object>)e, StringComparer.Ordinal)
                {
                    ["notices"] = filtered,
                };
                outp.Add(withList);
            }
            return outp;
        }

        static Dictionary<string, object> WithPlugin(object notice, string pluginId)
        {
            var copy = notice is Dictionary<string, object> d
                ? new Dictionary<string, object>(d, StringComparer.Ordinal)
                : new Dictionary<string, object>(StringComparer.Ordinal);
            copy["pluginId"] = pluginId;
            return copy;
        }

        /// <summary>已加载条目的公告（新的在前）。</summary>
        public static List<object> CollectNotices(object plugins)
        {
            var outp = new List<object>();
            var list = (plugins is List<object> l ? l : new List<object>())
                .Where(p => Truthy(p) && (!Truthy(Get(p, "status")) || Equals(Get(p, "status"), "loaded")))
                .ToList();
            foreach (var pRaw in CapCatalogueNotices(list))
            {
                if (!IsObj(pRaw)) continue;
                var p = (Dictionary<string, object>)pRaw;
                if (Truthy(Get(p, "status")) && !Equals(Get(p, "status"), "loaded")) continue;
                if (!(Get(p, "notices") is List<object> ns)) continue;
                foreach (var nRaw in ns)
                {
                    if (!IsObj(nRaw)) continue;
                    var n = new Dictionary<string, object>((Dictionary<string, object>)nRaw, StringComparer.Ordinal)
                    {
                        ["pluginId"] = Get(p, "id"),
                    };
                    outp.Add(n);
                }
            }
            outp.Sort((a, b) => CompareNotices(a as Dictionary<string, object>, b as Dictionary<string, object>));
            return outp;
        }

        /// <summary>按玩家语言取标题与正文（缺翻译回落公告自己的文本）。</summary>
        public static Dictionary<string, object> LocalizeNotice(Dictionary<string, object> notice,
            object lang, Func<string, List<object>> langChain)
        {
            var own = KitShared.M(
                "title", Get(notice, "title") is string t ? t : "",
                "body", Get(notice, "body") is string b ? b : "");
            if (!IsObj(Get(notice, "i18n"))) return own;
            var i18n = (Dictionary<string, object>)Get(notice, "i18n");
            Dictionary<string, object> Pick(object code)
            {
                if (!(code is string cs) || cs.Length == 0) return null;
                var tr = Get(i18n, cs) as Dictionary<string, object>;
                if (tr != null && Get(tr, "title") is string tt && tt.Length > 0
                    && Get(tr, "body") is string tb && tb.Length > 0)
                    return KitShared.M("title", tt, "body", tb);
                return null;
            }
            var asked = I18nPacks.CanonicalLang(lang) ?? (lang as string) ?? "";
            var direct = Pick(asked);
            if (direct != null) return direct;
            if (langChain != null)
                foreach (var code in langChain(JsStr(lang)))
                {
                    var tr = Pick(code);
                    if (tr != null) return tr;
                }
            return own;
        }

        /// <summary>弹窗列表：公告 + 每条是否已读。</summary>
        public static Dictionary<string, object> NoticeView(object plugins, object lang, object seen,
            Func<Dictionary<string, object>, string> nameOf = null, Func<string, List<object>> langChain = null)
        {
            var byId = new Dictionary<string, object>(StringComparer.Ordinal);
            if (plugins is List<object> list)
                foreach (var p in list)
                    if (IsObj(p) && Truthy(Get(p, "id"))) byId[JsStr(Get(p, "id"))] = p;
            HashSet<string> have = seen is List<object> sl
                ? new HashSet<string>(sl.OfType<string>(), StringComparer.Ordinal)
                : (seen as HashSet<string> ?? new HashSet<string>(StringComparer.Ordinal));
            string NameOf(Dictionary<string, object> p)
            {
                if (nameOf != null) return nameOf(p);
                return Get(p, "name") is string n && n.Length > 0 ? n : JsStr(Get(p, "id"));
            }
            var notices = new List<object>();
            foreach (var nRaw in CollectNotices(plugins))
            {
                var n = (Dictionary<string, object>)nRaw;
                var text = LocalizeNotice(n, lang, langChain);
                var pluginId = JsStr(Get(n, "pluginId"));
                var id = JsStr(Get(n, "id"));
                var key = pluginId + "/" + id;
                var plugin = byId.TryGetValue(pluginId, out var pv) ? pv as Dictionary<string, object>
                    : KitShared.M("id", pluginId);
                notices.Add(KitShared.M(
                    "key", key, "pluginId", pluginId, "id", Get(n, "id"),
                    "date", Get(n, "date") is string ds ? ds : "",
                    "pluginName", NameOf(plugin),
                    "title", text["title"], "body", text["body"],
                    "unread", !have.Contains(key)));
            }
            var anyUnread = notices.Any(x => (bool)Get(x, "unread"));
            return KitShared.M("notices", notices, "unread", anyUnread);
        }

        /// <summary>本浏览器已读的 id（存储坏掉 → 空集）。</summary>
        public static List<string> ReadSeen(Func<string, string> getItem)
        {
            try
            {
                var raw = getItem?.Invoke(NOTICES_SEEN_KEY);
                var v = Json.Parse(raw ?? "[]");
                if (!(v is List<object> list)) return new List<string>();
                return list.OfType<string>().Where(x => x.Length <= 80).Take(SEEN_CAP).Distinct().ToList();
            }
            catch { return new List<string>(); }
        }

        public static bool WriteSeen(IEnumerable<string> ids, Action<string, string> setItem)
        {
            try
            {
                var list = ids.ToList();
                if (list.Count > SEEN_CAP) list = list.Skip(list.Count - SEEN_CAP).ToList();
                setItem?.Invoke(NOTICES_SEEN_KEY, Stringify(list.Cast<object>().ToList()));
                return true;
            }
            catch { return false; }
        }

        /// <summary>把这些 id 记为已读（存储抛错也返回包含它们的集合）。</summary>
        public static List<string> MarkSeen(IEnumerable<object> ids, Func<string, string> getItem, Action<string, string> setItem)
        {
            var seen = ReadSeen(getItem);
            foreach (var id in ids)
                if (id is string s && s.Length > 0 && !seen.Contains(s)) seen.Add(s);
            WriteSeen(seen, setItem);
            return seen;
        }
    }
}

