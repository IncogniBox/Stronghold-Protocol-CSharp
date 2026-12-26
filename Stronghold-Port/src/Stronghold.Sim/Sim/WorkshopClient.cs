// Stronghold.Sim / WorkshopClient.cs
//
// 逐行移植自原工程 shared/workshop.js 的 `parseClientDecl`：`pack.json.client` 的 C 层注册点（面板 / 整屏 / 能力 /
// 主题变量）。所有清单都按稳定序写回（清单字节进身份哈希，不随作者书写顺序变）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class WorkshopClient
    {
        static readonly List<string> CLIENT_PANEL_FIELDS = new List<string>
            { "id", "slot", "module", "order", "gate", "styles", "data", "messages", "wraps", "scope" };
        const string CLIENT_PANEL_STYLES_EXT = ".css";
        const int CLIENT_MAX_PANEL_STYLES = 8;
        const int CLIENT_MAX_PANEL_MESSAGES = 8;
        const int CLIENT_MAX_SCREEN_STYLES = 8;
        static readonly List<string> CLIENT_THEME_FIELDS = new List<string> { "vars" };
        static readonly Regex CLIENT_THEME_VAR_RE = new Regex("^--[A-Za-z0-9_-]{1,64}$", RegexOptions.CultureInvariant);
        static readonly Regex CLIENT_THEME_VALUE_BAD = new Regex("[;{}<>\\n\\r]", RegexOptions.CultureInvariant);
        const int CLIENT_THEME_VALUE_MAX = 400;
        const int CLIENT_MAX_THEME_VARS = 200;

        static object Get(object o, string k) => o is Dictionary<string, object> d ? Json.Get(d, k) : null;
        static bool IsPlainObj(object v) => v is Dictionary<string, object>;

        static Dictionary<string, object> Fail(string error, string detail)
            => KitShared.M("ok", false, "error", error, "detail", detail);

        static string Str(object v) => v == null ? "undefined" : DataUtils.JsString(v);

        static string JsonOf(Dictionary<string, object> d, string key)
            => d == null || !d.ContainsKey(key) ? "undefined" : RecordDiff.Stringify(d[key]);

        static bool IsInt(object v) => v is double x && !double.IsNaN(x) && !double.IsInfinity(x) && Math.Floor(x) == x;

        static string FirstDup(List<object> list)
        {
            for (int i = 0; i < list.Count; i++)
                if (list.FindIndex(x => Equals(x, list[i])) != i) return Str(list[i]);
            return "";
        }

        static List<object> ObjList(object v) => v as List<object> ?? new List<object>();

        /// <summary>`pack.json.client` 的形状（面板 / 整屏 / requires / theme）。</summary>
        public static Dictionary<string, object> ParseClientDecl(object raw)
        {
            if (!IsPlainObj(raw))
                return Fail("CLIENT_DECL_BAD_SHAPE", "client must be an object: { panels?: [...], screens?: [...], requires?: [...], theme?: { vars } }");
            var d = (Dictionary<string, object>)raw;
            foreach (var key in d.Keys)
            {
                if (key != "panels" && key != "screens" && key != "requires" && key != "theme")
                    return Fail("CLIENT_UNKNOWN_FIELD", "client: \"" + key + "\" is not a declared field (panels, screens, requires, theme)");
            }
            if (d.ContainsKey("panels") && !(d["panels"] is List<object>))
                return Fail("CLIENT_BAD_PANELS", "client.panels must be an array of panel declarations");
            if (d.ContainsKey("panels") && d["panels"] is List<object> p0 && p0.Count == 0)
                return Fail("CLIENT_BAD_PANELS", "client.panels must declare at least one panel (drop the key instead of sending [])");
            if (d.ContainsKey("screens") && !(d["screens"] is List<object>))
                return Fail("CLIENT_BAD_SCREENS", "client.screens must be an array of whole-screen declarations");
            if (d.ContainsKey("screens") && d["screens"] is List<object> s0 && s0.Count == 0)
                return Fail("CLIENT_BAD_SCREENS", "client.screens must declare at least one screen (drop the key instead of sending [])");
            if (!d.ContainsKey("panels") && !d.ContainsKey("screens") && !d.ContainsKey("theme"))
                return Fail("CLIENT_BAD_PANELS", "client must declare at least one of: panels, screens (whole-screen routes), theme (CSS variables) — a client block that declares neither, or only requires, says nothing at all");

            var panels = new List<object>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var rawPanels = d.ContainsKey("panels") ? (List<object>)d["panels"] : new List<object>();
            for (int i = 0; i < rawPanels.Count; i++)
            {
                var panelObj = rawPanels[i];
                if (!IsPlainObj(panelObj))
                    return Fail("CLIENT_BAD_PANEL", "client.panels[" + i + "] must be an object: { id, slot, module, order?, gate? }");
                var panel = (Dictionary<string, object>)panelObj;
                foreach (var key in panel.Keys)
                {
                    if (!CLIENT_PANEL_FIELDS.Contains(key))
                        return Fail("CLIENT_PANEL_UNKNOWN_FIELD", "client.panels[" + i + "]: \"" + key + "\" is not a panel field ("
                            + string.Join(", ", CLIENT_PANEL_FIELDS) + ")");
                }
                var pid = Get(panel, "id");
                if (!(pid is string pids) || !WorkshopExtras.RECORD_ID_RE.IsMatch(pids))
                    return Fail("CLIENT_BAD_PANEL_ID", "client.panels[" + i + "].id: \"" + Str(pid) + "\" is not a valid panel id");
                if (seen.Contains(pids))
                    return Fail("CLIENT_PANEL_DUPLICATE_ID", "client.panels: \"" + pids + "\" is declared twice (one id, one panel: the second would overwrite the first)");
                seen.Add(pids);
                var slot = Get(panel, "slot");
                if (!WorkshopDecls.CLIENT_PANEL_SLOTS.Contains(slot))
                    return Fail("CLIENT_BAD_PANEL_SLOT", "client.panels[\"" + pids + "\"].slot must be one of: "
                        + string.Join(", ", WorkshopDecls.CLIENT_PANEL_SLOTS));
                var module = Get(panel, "module");
                if (!WorkshopPaths.IsSafeModulePath(module))
                    return Fail("CLIENT_BAD_PANEL_MODULE", "client.panels[\"" + pids + "\"].module must be a relative path inside the pack (e.g. \"resources/preloadModal.js\")");
                if (panel.ContainsKey("order") && !IsInt(panel["order"]))
                    return Fail("CLIENT_BAD_PANEL_ORDER", "client.panels[\"" + pids + "\"].order must be an integer");
                if (panel.ContainsKey("gate") && (!(panel["gate"] is string gs) || gs.Length == 0))
                    return Fail("CLIENT_BAD_PANEL_GATE", "client.panels[\"" + pids + "\"].gate must be a non-empty string (e.g. \"session.preloadRequired\")");

                var styles = new List<object>();
                if (panel.ContainsKey("styles"))
                {
                    if (!(panel["styles"] is List<object> styleList) || styleList.Count == 0)
                        return Fail("CLIENT_BAD_PANEL_STYLES", "client.panels[\"" + pids + "\"].styles must be a non-empty array of pack-relative \""
                            + CLIENT_PANEL_STYLES_EXT + "\" paths (drop the key instead of sending [])");
                    if (styleList.Count > CLIENT_MAX_PANEL_STYLES)
                        return Fail("CLIENT_BAD_PANEL_STYLES", "client.panels[\"" + pids + "\"].styles: at most " + CLIENT_MAX_PANEL_STYLES
                            + " stylesheets per panel (got " + styleList.Count + ")");
                    foreach (var styleObj in styleList)
                    {
                        if (!(styleObj is string style) || !WorkshopPaths.IsSafeRelativePath(style)
                            || !style.EndsWith(CLIENT_PANEL_STYLES_EXT, StringComparison.Ordinal)
                            || style.Length <= CLIENT_PANEL_STYLES_EXT.Length)
                        {
                            return Fail("CLIENT_BAD_PANEL_STYLE", "client.panels[\"" + pids + "\"].styles: \"" + Str(styleObj)
                                + "\" must be a pack-relative \"" + CLIENT_PANEL_STYLES_EXT + "\" path (e.g. \"ui/chat" + CLIENT_PANEL_STYLES_EXT + "\")");
                        }
                    }
                    styles = WorkshopPaths.StableStringList(panel["styles"]);
                    if (styles.Count != styleList.Count)
                    {
                        var dup = FirstDup(styleList);
                        return Fail("CLIENT_DUPLICATE_PANEL_STYLE", "client.panels[\"" + pids + "\"].styles: \"" + dup
                            + "\" is listed twice (a stylesheet injected twice is not a thing to reason about)");
                    }
                }
                var clean = new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = pid, ["slot"] = slot, ["module"] = module };
                if (panel.ContainsKey("order")) clean["order"] = panel["order"];
                if (panel.ContainsKey("gate")) clean["gate"] = panel["gate"];
                if (styles.Count > 0) clean["styles"] = styles;

                if (panel.ContainsKey("data"))
                {
                    if (!(panel["data"] is List<object> dataList) || dataList.Count == 0)
                        return Fail("CLIENT_BAD_PANEL_DATA", "client.panels[\"" + pids + "\"].data must be a non-empty array of table names (drop the key instead of sending [])");
                    if (dataList.Count > WorkshopExtras.CLIENT_MAX_PANEL_DATA_TABLES)
                        return Fail("CLIENT_BAD_PANEL_DATA", "client.panels[\"" + pids + "\"].data: at most "
                            + WorkshopExtras.CLIENT_MAX_PANEL_DATA_TABLES + " tables (that is all of them)");
                    foreach (var table in dataList)
                    {
                        if (!WorkshopDecls.CLIENT_PANEL_DATA_TABLES.Contains(table))
                            return Fail("CLIENT_BAD_PANEL_DATA", "client.panels[\"" + pids + "\"].data: \"" + Str(table)
                                + "\" is not a data table this page can read (one of: " + string.Join(", ", WorkshopDecls.CLIENT_PANEL_DATA_TABLES) + ")");
                    }
                    var wanted = WorkshopDecls.CLIENT_PANEL_DATA_TABLES.Where(t => dataList.Contains(t)).ToList();
                    if (dataList.Distinct().Count() != dataList.Count)
                        return Fail("CLIENT_DUPLICATE_PANEL_DATA", "client.panels[\"" + pids + "\"].data lists the same table twice");
                    clean["data"] = wanted;
                }
                if (panel.ContainsKey("messages"))
                {
                    if (!(panel["messages"] is List<object> msgList) || msgList.Count == 0)
                        return Fail("CLIENT_BAD_PANEL_MESSAGES", "client.panels[\"" + pids + "\"].messages must be a non-empty array of channel names (drop the key instead of sending [])");
                    if (msgList.Count > CLIENT_MAX_PANEL_MESSAGES)
                        return Fail("CLIENT_BAD_PANEL_MESSAGES", "client.panels[\"" + pids + "\"].messages: at most " + CLIENT_MAX_PANEL_MESSAGES + " channels per panel");
                    foreach (var channel in msgList)
                    {
                        if (!(channel is string cs) || !WorkshopExtras.PACK_CHANNEL_RE.IsMatch(cs))
                            return Fail("CLIENT_BAD_PANEL_CHANNEL", "client.panels[\"" + pids + "\"].messages: \"" + Str(channel)
                                + "\" is not a channel name (lowercase letter first, then a-z 0-9 _ -, at most 64 — the wire name is \"<this pack's id>.<channel>\")");
                    }
                    if (msgList.Distinct().Count() != msgList.Count)
                        return Fail("CLIENT_DUPLICATE_PANEL_CHANNEL", "client.panels[\"" + pids + "\"].messages lists the same channel twice");
                    clean["messages"] = WorkshopPaths.StableStringList(panel["messages"]);
                }
                if (panel.ContainsKey("scope") && !Equals(panel["scope"], "room") && !Equals(panel["scope"], "lobby"))
                    return Fail("CLIENT_BAD_PANEL_SCOPE", "client.panels[\"" + pids + "\"].scope must be \"room\" or \"lobby\" (got "
                        + JsonOf(panel, "scope") + ")");
                if (Equals(Get(panel, "scope"), "lobby")) clean["scope"] = "lobby";

                if (panel.ContainsKey("wraps"))
                {
                    if (!(panel["wraps"] is List<object> wrapList) || wrapList.Count == 0)
                        return Fail("CLIENT_WRAP_BAD_SHAPE", "client.panels[\"" + pids + "\"].wraps must be a non-empty array of { component, mode } (drop the key instead of sending [])");
                    if (wrapList.Count > WorkshopDecls.CLIENT_WRAP_COMPONENTS.Count)
                        return Fail("CLIENT_WRAP_BAD_SHAPE", "client.panels[\"" + pids + "\"].wraps: at most "
                            + WorkshopDecls.CLIENT_WRAP_COMPONENTS.Count + " components per panel (got " + wrapList.Count + ")");
                    var wraps = new List<object>();
                    foreach (var entryObj in wrapList)
                    {
                        if (!IsPlainObj(entryObj) || ((Dictionary<string, object>)entryObj).Keys.Any(k => k != "component" && k != "mode"))
                            return Fail("CLIENT_WRAP_BAD_SHAPE", "client.panels[\"" + pids + "\"].wraps: every entry must be an object { component, mode } (got "
                                + RecordDiff.Stringify(entryObj) + ")");
                        var entry = (Dictionary<string, object>)entryObj;
                        if (!(Get(entry, "component") is string comp) || comp.Length == 0)
                            return Fail("CLIENT_WRAP_BAD_SHAPE", "client.panels[\"" + pids + "\"].wraps: \"component\" must name an engine component (got "
                                + JsonOf(entry, "component") + ")");
                        if (!WorkshopDecls.CLIENT_WRAP_COMPONENTS.Contains(comp))
                            return Fail("CLIENT_WRAP_UNKNOWN_COMPONENT", "client.panels[\"" + pids + "\"].wraps: \"" + comp
                                + "\" is not an engine component this build renders (one of: " + string.Join(", ", WorkshopDecls.CLIENT_WRAP_COMPONENTS) + ")");
                        if (!WorkshopDecls.CLIENT_WRAP_MODES.Contains(Get(entry, "mode")))
                            return Fail("CLIENT_WRAP_BAD_MODE", "client.panels[\"" + pids + "\"].wraps[\"" + comp + "\"].mode must be one of: "
                                + string.Join(", ", WorkshopDecls.CLIENT_WRAP_MODES) + " (got " + JsonOf(entry, "mode") + ")");
                        wraps.Add(KitShared.M("component", comp, "mode", Get(entry, "mode")));
                    }
                    if (wraps.Select(w => (string)Get(w, "component")).Distinct().Count() != wraps.Count)
                        return Fail("CLIENT_WRAP_BAD_SHAPE", "client.panels[\"" + pids + "\"].wraps names the same component twice (one component, one link: two links would be two wrappers nobody can tell apart)");
                    wraps = wraps.OrderBy(w => (string)Get(w, "component"), StringComparer.Ordinal).ToList();
                    clean["wraps"] = wraps;
                }
                panels.Add(clean);
            }

            var screens = new List<object>();
            var screenRoutes = new HashSet<object>();
            var rawScreens = d.ContainsKey("screens") ? (List<object>)d["screens"] : new List<object>();
            for (int i = 0; i < rawScreens.Count; i++)
            {
                var screenObj = rawScreens[i];
                if (!IsPlainObj(screenObj))
                    return Fail("CLIENT_BAD_SCREEN", "client.screens[" + i + "] must be an object: { id, route, module, order?, styles?, data?, messages? }");
                var screen = (Dictionary<string, object>)screenObj;
                foreach (var key in screen.Keys)
                {
                    if (!WorkshopDecls.CLIENT_SCREEN_FIELDS.Contains(key))
                        return Fail("CLIENT_SCREEN_UNKNOWN_FIELD", "client.screens[" + i + "]: \"" + key + "\" is not a screen field ("
                            + string.Join(", ", WorkshopDecls.CLIENT_SCREEN_FIELDS) + ")");
                }
                var sid = Get(screen, "id");
                if (!(sid is string sids) || !WorkshopExtras.RECORD_ID_RE.IsMatch(sids))
                    return Fail("CLIENT_BAD_SCREEN_ID", "client.screens[" + i + "].id: \"" + Str(sid) + "\" is not a valid screen id");
                if (seen.Contains(sids))
                    return Fail("CLIENT_SCREEN_DUPLICATE_ID", "client.screens: \"" + sids + "\" is already used by a panel or screen (ids share one pack namespace)");
                seen.Add(sids);
                var route = Get(screen, "route");
                if (!WorkshopDecls.CLIENT_SCREEN_ROUTES.Contains(route))
                    return Fail("CLIENT_BAD_SCREEN_ROUTE", "client.screens[\"" + sids + "\"].route must be one of: "
                        + string.Join(", ", WorkshopDecls.CLIENT_SCREEN_ROUTES));
                if (!screenRoutes.Add(route))
                    return Fail("CLIENT_SCREEN_DUPLICATE_ROUTE", "client.screens: route \"" + Str(route)
                        + "\" is declared twice in one pack (one pack may provide at most one screen per route)");
                if (!WorkshopPaths.IsSafeModulePath(Get(screen, "module")))
                    return Fail("CLIENT_BAD_SCREEN_MODULE", "client.screens[\"" + sids + "\"].module must be a relative path inside the pack ending in .js (e.g. \"screens/lobby.js\")");
                if (screen.ContainsKey("order") && !IsInt(screen["order"]))
                    return Fail("CLIENT_BAD_SCREEN_ORDER", "client.screens[\"" + sids + "\"].order must be an integer");
                var clean = new Dictionary<string, object>(StringComparer.Ordinal)
                    { ["id"] = sid, ["route"] = route, ["module"] = Get(screen, "module") };
                if (screen.ContainsKey("order")) clean["order"] = screen["order"];
                if (screen.ContainsKey("styles"))
                {
                    if (!(screen["styles"] is List<object> styleList) || styleList.Count == 0)
                        return Fail("CLIENT_BAD_SCREEN_STYLES", "client.screens[\"" + sids + "\"].styles must be a non-empty array of pack-relative .css paths (drop the key instead of sending [])");
                    if (styleList.Count > CLIENT_MAX_SCREEN_STYLES)
                        return Fail("CLIENT_BAD_SCREEN_STYLES", "client.screens[\"" + sids + "\"].styles: at most " + CLIENT_MAX_SCREEN_STYLES + " stylesheets per screen");
                    var styles = new List<object>();
                    foreach (var styleObj in styleList)
                    {
                        if (!(styleObj is string style) || !WorkshopPaths.IsSafeRelativePath(style)
                            || !style.EndsWith(CLIENT_PANEL_STYLES_EXT, StringComparison.Ordinal)
                            || style.Length <= CLIENT_PANEL_STYLES_EXT.Length)
                        {
                            return Fail("CLIENT_BAD_SCREEN_STYLE", "client.screens[\"" + sids + "\"].styles: \"" + Str(styleObj)
                                + "\" must be a pack-relative .css path");
                        }
                        styles.Add(style);
                    }
                    if (styles.Distinct().Count() != styles.Count)
                        return Fail("CLIENT_DUPLICATE_SCREEN_STYLE", "client.screens[\"" + sids + "\"].styles lists a stylesheet twice");
                    clean["styles"] = styles.OrderBy(x => (string)x, StringComparer.Ordinal).ToList();
                }
                if (screen.ContainsKey("data"))
                {
                    if (!(screen["data"] is List<object> dataList) || dataList.Count == 0
                        || dataList.Count > WorkshopExtras.CLIENT_MAX_PANEL_DATA_TABLES)
                    {
                        return Fail("CLIENT_BAD_SCREEN_DATA", "client.screens[\"" + sids + "\"].data must be a non-empty list of readable table names");
                    }
                    foreach (var table in dataList)
                    {
                        if (!WorkshopDecls.CLIENT_PANEL_DATA_TABLES.Contains(table))
                            return Fail("CLIENT_BAD_SCREEN_DATA", "client.screens[\"" + sids + "\"].data: \"" + Str(table) + "\" is not a readable data table");
                    }
                    if (dataList.Distinct().Count() != dataList.Count)
                        return Fail("CLIENT_DUPLICATE_SCREEN_DATA", "client.screens[\"" + sids + "\"].data lists the same table twice");
                    clean["data"] = WorkshopDecls.CLIENT_PANEL_DATA_TABLES.Where(name => dataList.Contains(name)).ToList();
                }
                if (screen.ContainsKey("messages"))
                {
                    if (!(screen["messages"] is List<object> msgList) || msgList.Count == 0 || msgList.Count > CLIENT_MAX_PANEL_MESSAGES)
                        return Fail("CLIENT_BAD_SCREEN_MESSAGES", "client.screens[\"" + sids + "\"].messages must be a non-empty list of at most "
                            + CLIENT_MAX_PANEL_MESSAGES + " pack channels");
                    foreach (var channel in msgList)
                    {
                        if (!(channel is string cs) || !WorkshopExtras.PACK_CHANNEL_RE.IsMatch(cs))
                            return Fail("CLIENT_BAD_SCREEN_CHANNEL", "client.screens[\"" + sids + "\"].messages: \"" + Str(channel) + "\" is not a valid pack channel name");
                    }
                    if (msgList.Distinct().Count() != msgList.Count)
                        return Fail("CLIENT_DUPLICATE_SCREEN_CHANNEL", "client.screens[\"" + sids + "\"].messages lists the same channel twice");
                    clean["messages"] = WorkshopPaths.StableStringList(screen["messages"]);
                }
                screens.Add(clean);
            }
            screens = screens.OrderBy(s => (string)Get(s, "id"), StringComparer.Ordinal).ToList();

            var rawRequires = d.ContainsKey("requires") ? d["requires"] : new List<object>();
            if (!(rawRequires is List<object>))
                return Fail("CLIENT_BAD_REQUIRES", "client.requires must be an array (one of: " + string.Join(", ", WorkshopDecls.CLIENT_REQUIRES) + ")");
            var requires = WorkshopPaths.StableStringList(rawRequires);
            foreach (var r in requires)
            {
                if (!WorkshopDecls.CLIENT_REQUIRES.Contains(r))
                    return Fail("CLIENT_UNKNOWN_REQUIRE", "client.requires: \"" + Str(r) + "\" is not a capability this layer knows (one of: "
                        + string.Join(", ", WorkshopDecls.CLIENT_REQUIRES) + ")");
            }
            panels = panels.OrderBy(p => (string)Get(p, "id"), StringComparer.Ordinal).ToList();

            Dictionary<string, object> theme = null;
            if (d.ContainsKey("theme"))
            {
                var spec = d["theme"];
                if (!IsPlainObj(spec))
                    return Fail("CLIENT_THEME_BAD_SHAPE", "client.theme must be an object: { vars }");
                foreach (var key in ((Dictionary<string, object>)spec).Keys)
                {
                    if (!CLIENT_THEME_FIELDS.Contains(key))
                        return Fail("CLIENT_THEME_UNKNOWN_FIELD", "client.theme: \"" + key + "\" is not a declared field (vars)");
                }
                var specVars = Get(spec, "vars");
                if (!IsPlainObj(specVars) || ((Dictionary<string, object>)specVars).Count == 0)
                    return Fail("CLIENT_THEME_BAD_VARS", "client.theme.vars must be a non-empty object of CSS custom properties (e.g. { \"--sp-accent\": \"#c33\" })");
                var names = ((Dictionary<string, object>)specVars).Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
                if (names.Count > CLIENT_MAX_THEME_VARS)
                    return Fail("CLIENT_THEME_TOO_MANY_VARS", "client.theme.vars: at most " + CLIENT_MAX_THEME_VARS + " variables (got " + names.Count + ")");
                var vars = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var name in names)
                {
                    if (!CLIENT_THEME_VAR_RE.IsMatch(name))
                        return Fail("CLIENT_THEME_BAD_VAR_NAME", "client.theme.vars: \"" + name
                            + "\" is not a CSS custom property name — it must start with \"--\", or writing it would do nothing at all");
                    var value = ((Dictionary<string, object>)specVars)[name];
                    var text = value is double dv && !double.IsNaN(dv) && !double.IsInfinity(dv)
                        ? DataUtils.JsString(dv)
                        : value;
                    if (!(text is string ts) || ts.Trim().Length == 0)
                        return Fail("CLIENT_THEME_BAD_VAR_VALUE", "client.theme.vars[\"" + name + "\"] must be a non-empty string or a finite number");
                    if (ts.Length > CLIENT_THEME_VALUE_MAX || CLIENT_THEME_VALUE_BAD.IsMatch(ts))
                        return Fail("CLIENT_THEME_BAD_VAR_VALUE", "client.theme.vars[\"" + name
                            + "\"] may not contain ; { } < > or a newline, and is limited to " + CLIENT_THEME_VALUE_MAX
                            + " characters — a variable value must not be able to end its own declaration and start another");
                    vars[name] = ts;
                }
                theme = new Dictionary<string, object>(StringComparer.Ordinal) { ["vars"] = vars };
            }

            var decl = new Dictionary<string, object>(StringComparer.Ordinal);
            decl["panels"] = panels;
            if (d.ContainsKey("screens")) decl["screens"] = screens;
            decl["requires"] = WorkshopDecls.CLIENT_REQUIRES.Where(c => requires.Contains(c)).ToList();
            if (theme != null) decl["theme"] = theme;
            return KitShared.M("ok", true, "decl", decl);
        }
    }
}
