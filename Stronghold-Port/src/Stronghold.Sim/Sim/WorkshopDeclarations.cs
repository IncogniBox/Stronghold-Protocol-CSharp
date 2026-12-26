// Stronghold.Sim / WorkshopDeclarations.cs
//
// 逐行移植自原工程 server/workshop.js 的**声明装配面**：
//   * `loadWorkshopPanels(loaded, { baseUrl })`（859–927）—— 把已加载包的面板与整屏变成 C 层线表（URL / 样式 / 顺序 /
//     声明面透传），并复判一次 `panelModuleIssues`（手搓的 loaded 对象也拦得住）；
//   * `workshopThemeFor(loaded)`（943–972）—— 主题变量按包 id 仲裁（小者持有，后到者点名 `CLIENT_THEME_VAR_TAKEN`）；
//   * `modDeclarationsFor(loaded)`（986–991）—— 上面两份的合成（`welcome.modPanels` / `welcome.modTheme` 的唯一来源）；
//   * `dropUnavailablePreDispatchPacks(loaded, hookErrors)`（1590–1607）—— 声明了 `server.preDispatch` 却装不上的包
//     移出已加载集合（纯函数，不改入参）。
// 文件系统（面板模块复判）以 IWorkshopAssetsFs 注入；默认包目录由宿主给出。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Stronghold.Sim
{
    public static class WorkshopDeclarations
    {
        /// <summary>`WORKSHOP_PANEL_PREFIX`。</summary>
        public const string WORKSHOP_PANEL_PREFIX = "/workshop-panels/";

        // ---- loadWorkshopPanels -----------------------------------------------------------------------------------

        public sealed class PanelsResult
        {
            public List<object> Panels = new List<object>();
            public List<object> Errors = new List<object>();
        }

        public static PanelsResult LoadWorkshopPanels(Dictionary<string, object> loaded, string defaultWorkshopDir,
            IWorkshopAssetsFs fs, string baseUrl = WORKSHOP_PANEL_PREFIX)
        {
            var res = new PanelsResult();
            var packs = GetList(loaded, "packs");
            var ordered = new List<Dictionary<string, object>>();
            foreach (var raw in packs) if (raw is Dictionary<string, object> d) ordered.Add(d);
            ordered.Sort((a, b) => string.CompareOrdinal(JsString(Get(a, "id")), JsString(Get(b, "id"))));

            string basePath = TrimSlashes(baseUrl ?? WORKSHOP_PANEL_PREFIX);
            foreach (var pack in ordered)
            {
                var decl = Get(pack, "client") as Dictionary<string, object>;
                var declaredPanels = Get(decl, "panels") as List<object>;
                var declaredScreens = Get(decl, "screens") as List<object>;
                var list = new List<KeyValuePair<Dictionary<string, object>, string>>();
                if (declaredPanels != null)
                    foreach (var e in declaredPanels)
                        if (e is Dictionary<string, object> d) list.Add(new KeyValuePair<Dictionary<string, object>, string>(d, "panel"));
                if (declaredScreens != null)
                    foreach (var e in declaredScreens)
                        if (e is Dictionary<string, object> d) list.Add(new KeyValuePair<Dictionary<string, object>, string>(d, "screen"));
                if (list.Count == 0) continue;

                string dir = ResolveDir(pack, defaultWorkshopDir);
                var issues = WorkshopLoadChecks.PanelModuleIssues(pack, dir, fs);
                if (issues.Count > 0)
                {
                    var first = issues[0] as Dictionary<string, object>;
                    res.Errors.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["pack"] = Get(pack, "id"),
                        ["id"] = first != null ? Get(first, "id") : null,
                        ["code"] = first != null ? Get(first, "code") : null,
                        ["reason"] = first != null ? Get(first, "reason") : null,
                    });
                    continue;
                }

                var requires = new List<object>();
                if (Get(decl, "requires") is List<object> reqList) requires.AddRange(reqList);
                string hash = Get(pack, "hash") is string hs ? hs : "";
                string packId = JsString(Get(pack, "id"));
                string packIdEncoded = EncodeUriComponent(packId);

                foreach (var pair in list)
                {
                    var panel = pair.Key;
                    string kind = pair.Value;
                    string FileUrl(string rel)
                        => basePath + "/" + packIdEncoded + "/" +
                           string.Join("/", EncodeSegments(rel)) + "?v=" + Head(hash, 12);

                    string module = Get(panel, "module") is string ms ? ms : "";
                    string url = FileUrl(module);
                    var styles = new List<object>();
                    if (Get(panel, "styles") is List<object> styleList)
                        foreach (var s in styleList)
                            if (s is string rel)
                                styles.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                                {
                                    ["path"] = rel, ["url"] = FileUrl(rel),
                                });

                    var entry = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["id"] = Get(panel, "id"),
                        ["pack"] = Get(pack, "id"),
                    };
                    if (kind == "screen")
                    {
                        entry["kind"] = "screen";
                        entry["route"] = Get(panel, "route");
                        entry["slot"] = "root.overlays";
                    }
                    else
                    {
                        entry["slot"] = Get(panel, "slot");
                    }
                    entry["module"] = Get(panel, "module");
                    entry["order"] = IsInteger(Get(panel, "order")) ? Get(panel, "order") : (object)0.0;
                    entry["gate"] = Get(panel, "gate") is string gs && gs.Length > 0 ? gs : null;
                    entry["url"] = url;
                    entry["hash"] = hash;
                    entry["requires"] = requires;
                    if (styles.Count > 0) entry["styles"] = styles;
                    if (Get(panel, "data") is List<object> dataList && dataList.Count > 0)
                        entry["data"] = new List<object>(dataList);
                    if (Get(panel, "messages") is List<object> msgList && msgList.Count > 0)
                        entry["messages"] = new List<object>(msgList);
                    if (Get(panel, "scope") is string scope && scope == "lobby") entry["scope"] = "lobby";
                    if (Get(panel, "wraps") is List<object> wrapList && wrapList.Count > 0)
                    {
                        var wraps = new List<object>();
                        foreach (var w in wrapList)
                        {
                            var wd = w as Dictionary<string, object>;
                            wraps.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["component"] = Get(wd, "component"), ["mode"] = Get(wd, "mode"),
                            });
                        }
                        entry["wraps"] = wraps;
                    }
                    res.Panels.Add(entry);
                }
            }

            res.Panels.Sort((a, b) =>
            {
                var da = a as Dictionary<string, object>;
                var db = b as Dictionary<string, object>;
                int cmp = Num(Get(da, "order")).CompareTo(Num(Get(db, "order")));
                if (cmp != 0) return cmp;
                cmp = string.CompareOrdinal(JsString(Get(da, "pack")), JsString(Get(db, "pack")));
                if (cmp != 0) return cmp;
                return string.CompareOrdinal(JsString(Get(da, "id")), JsString(Get(db, "id")));
            });
            return res;
        }

        // ---- workshopThemeFor -------------------------------------------------------------------------------------

        public sealed class ThemeResult
        {
            public object Theme;
            public List<object> Errors = new List<object>();
        }

        public static ThemeResult WorkshopThemeFor(Dictionary<string, object> loaded)
        {
            var res = new ThemeResult();
            var packs = GetList(loaded, "packs");
            var valid = new List<Dictionary<string, object>>();
            foreach (var raw in packs)
            {
                var p = raw as Dictionary<string, object>;
                if (p == null) continue;
                var client = Get(p, "client") as Dictionary<string, object>;
                var theme = Get(client, "theme") as Dictionary<string, object>;
                if (theme == null || !(Get(theme, "vars") is Dictionary<string, object>)) continue;
                valid.Add(p);
            }
            valid.Sort((a, b) => string.CompareOrdinal(JsString(Get(a, "id")), JsString(Get(b, "id"))));

            var owners = new Dictionary<string, object>(StringComparer.Ordinal);
            var vars = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var pack in valid)
            {
                var client = (Dictionary<string, object>)Get(pack, "client");
                var theme = (Dictionary<string, object>)Get(client, "theme");
                var table = (Dictionary<string, object>)Get(theme, "vars");
                var names = new List<string>(table.Keys);
                names.Sort(StringComparer.Ordinal);
                foreach (var name in names)
                {
                    if (owners.TryGetValue(name, out var holder))
                    {
                        res.Errors.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["pack"] = Get(pack, "id"),
                            ["name"] = name,
                            ["code"] = "CLIENT_THEME_VAR_TAKEN",
                            ["reason"] = "client.theme.vars[\"" + name + "\"] is already written by pack \"" +
                                         JsString(holder) + "\" — the pack with the smaller id keeps it (DESIGN §28.3); " +
                                         "rename the variable, or let \"" + JsString(holder) + "\" drop it",
                        });
                        continue;
                    }
                    owners[name] = Get(pack, "id");
                    vars[name] = table[name];
                }
            }
            res.Theme = vars.Count > 0
                ? new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["vars"] = vars,
                }
                : null;
            return res;
        }

        // ---- modDeclarationsFor -----------------------------------------------------------------------------------

        public static Dictionary<string, object> ModDeclarationsFor(Dictionary<string, object> loaded,
            string defaultWorkshopDir, IWorkshopAssetsFs fs, string baseUrl = WORKSHOP_PANEL_PREFIX)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["panels"] = LoadWorkshopPanels(loaded, defaultWorkshopDir, fs, baseUrl).Panels,
                ["theme"] = WorkshopThemeFor(loaded).Theme,
            };

        // ---- dropUnavailablePreDispatchPacks ----------------------------------------------------------------------

        public static Dictionary<string, object> DropUnavailablePreDispatchPacks(Dictionary<string, object> loaded,
            List<object> hookErrors)
        {
            var failing = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            if (hookErrors != null)
            {
                foreach (var raw in hookErrors)
                {
                    var e = raw as Dictionary<string, object>;
                    if (e == null) continue;
                    if (!(Get(e, "pack") is string packId) || packId.Length == 0) continue;
                    if (failing.ContainsKey(packId)) continue;
                    object code = Get(e, "code");
                    object reason = Get(e, "reason");
                    failing[packId] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["code"] = Json.Truthy(code) ? JsString(code) : "PREDISPATCH_UNAVAILABLE",
                        ["reason"] = Json.Truthy(reason) ? JsString(reason) : "",
                    };
                }
            }

            var packs = new List<object>();
            var removed = new List<object>();
            var errors = new List<object>();
            if (Get(loaded, "errors") is List<object> existing) errors.AddRange(existing);
            foreach (var raw in GetList(loaded, "packs"))
            {
                string id = raw is Dictionary<string, object> pd && Get(pd, "id") is string s ? s : null;
                if (id == null || !failing.TryGetValue(id, out var hit))
                {
                    packs.Add(raw);
                    continue;
                }
                removed.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["pack"] = id, ["code"] = hit["code"], ["reason"] = hit["reason"],
                });
                errors.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["pack"] = id, ["reason"] = hit["code"] + ": " + hit["reason"],
                });
            }
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["packs"] = packs, ["removed"] = removed, ["errors"] = errors,
            };
        }

        // ---- 小工具 ----------------------------------------------------------------------------------------------

        static object Get(object o, string k) => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;

        static List<object> GetList(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) && v is List<object> l ? l : new List<object>();

        static string JsString(object v)
        {
            if (v == null) return "null";
            if (ReferenceEquals(v, JsJson.Undefined)) return "undefined";
            return DataUtils.JsString(v);
        }

        static double Num(object v) => v is double d ? d : 0;

        static bool IsInteger(object v)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Truncate(d) == d;

        static string Head(string s, int n) => s == null ? "" : (s.Length <= n ? s : s.Substring(0, n));

        static string TrimSlashes(string s)
        {
            int end = s.Length;
            while (end > 0 && s[end - 1] == '/') end--;
            return s.Substring(0, end);
        }

        static string ResolveDir(Dictionary<string, object> pack, string defaultWorkshopDir)
        {
            object dir = Get(pack, "dir");
            if (dir is string ds && ds.Length > 0) return Normalize(ds);
            return Normalize(Normalize(defaultWorkshopDir) + "/" + JsString(Get(pack, "id")));
        }

        static List<string> EncodeSegments(string rel)
        {
            var outp = new List<string>();
            foreach (var seg in (rel ?? "").Split('/')) outp.Add(EncodeUriComponent(seg));
            return outp;
        }

        /// <summary>JS `encodeURIComponent`（保留 `A-Za-z0-9-_.!~*'()`）。</summary>
        public static string EncodeUriComponent(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder();
            foreach (var ch in s)
            {
                if ((ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9')
                    || ch == '-' || ch == '_' || ch == '.' || ch == '!' || ch == '~' || ch == '*' || ch == '\''
                    || ch == '(' || ch == ')')
                {
                    sb.Append(ch);
                    continue;
                }
                foreach (var b in Encoding.UTF8.GetBytes(ch.ToString()))
                    sb.Append('%').Append(b.ToString("X2", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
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
