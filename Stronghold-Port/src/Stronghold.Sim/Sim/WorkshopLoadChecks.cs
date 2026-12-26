// Stronghold.Sim / WorkshopLoadChecks.cs
//
// 逐行移植自原工程 server/workshop.js 的三道**装载期**判据：
//   * `panelModuleIssues(pack, packDir)` —— 面板与整屏的 `module` / `styles[]` 必须是包内可读的 `.js` / `.css` 文件
//     （整屏与面板同一条判据、同一套拒绝码，按声明面分 `CLIENT_BAD_{PANEL,SCREEN}_{MODULE,STYLE}`）；
//   * `preDispatchIssues(pack, packDir)` —— `server.preDispatch` 的两个路径必须在包内可读，策略必须解析成 JSON 对象，
//     `intercepts` 必须都是**本服协议**认识的消息类型；
//   * `validateHookPolicy(mod, policy)` —— 钩子自检导出的返回值契约（通过 / 拒绝理由 / 抛错）。
// 文件系统以 IWorkshopAssetsFs 注入；协议类型集合以委托注入（宿主传 `C2S` 的键集合）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class WorkshopLoadChecks
    {
        // ---- panelModuleIssues ----------------------------------------------------------------------------------

        /// <summary>面板 / 整屏声明里的模块与样式表文件判据。</summary>
        public static List<object> PanelModuleIssues(Dictionary<string, object> pack, string packDir, IWorkshopAssetsFs fs)
        {
            var outp = new List<object>();
            var client = pack != null && pack.TryGetValue("client", out var c) ? c as Dictionary<string, object> : null;
            var panels = client != null && client.TryGetValue("panels", out var p) ? p as List<object> : null;
            var screens = client != null && client.TryGetValue("screens", out var s) ? s as List<object> : null;
            int panelCount = panels != null ? panels.Count : 0;
            int screenCount = screens != null ? screens.Count : 0;
            if ((panelCount == 0 && screenCount == 0) || string.IsNullOrEmpty(packDir)) return outp;
            string dir = Normalize(packDir);

            var declarations = new List<KeyValuePair<Dictionary<string, object>, string>>();
            if (panels != null)
                foreach (var raw in panels)
                    declarations.Add(new KeyValuePair<Dictionary<string, object>, string>(raw as Dictionary<string, object>, "panel"));
            if (screens != null)
                foreach (var raw in screens)
                    declarations.Add(new KeyValuePair<Dictionary<string, object>, string>(raw as Dictionary<string, object>, "screen"));

            foreach (var kv in declarations)
            {
                var entry = kv.Key;
                string kind = kv.Value;
                string module = entry != null && entry.TryGetValue("module", out var mv) && mv is string ms ? ms : "";
                var issue = FileIssue(fs, dir, entry, kind, "module", module, ".js", "code");
                if (issue != null) { outp.Add(issue); continue; }

                var styles = entry != null && entry.TryGetValue("styles", out var sv) ? sv as List<object> : null;
                if (styles == null) continue;
                foreach (var style in styles)
                {
                    string rel = style is string ss ? ss : "";
                    var styleIssue = FileIssue(fs, dir, entry, kind, "styles", rel, ".css", "a stylesheet");
                    if (styleIssue != null) { outp.Add(styleIssue); break; }
                }
            }
            return outp;
        }

        static Dictionary<string, object> FileIssue(IWorkshopAssetsFs fs, string dir,
            Dictionary<string, object> entry, string kind, string field, string rel, string ext, string what)
        {
            string id = entry != null && entry.TryGetValue("id", out var iv) ? JsString(iv) : "undefined";
            var segments = (rel ?? "").Split('/');
            string abs = Join(dir, segments);
            bool bad = string.IsNullOrEmpty(rel) || rel.StartsWith("/", StringComparison.Ordinal)
                       || !rel.EndsWith(ext, StringComparison.Ordinal)
                       || HasBadSegment(segments)
                       || (abs != dir && !abs.StartsWith(dir + "/", StringComparison.Ordinal));
            string prefix = kind == "screen" ? "client.screens" : "client.panels";
            string code = kind == "screen"
                ? (field == "module" ? "CLIENT_BAD_SCREEN_MODULE" : "CLIENT_BAD_SCREEN_STYLE")
                : (field == "module" ? "CLIENT_BAD_PANEL_MODULE" : "CLIENT_BAD_PANEL_STYLE");
            if (bad)
            {
                return PanelIssue(id, code,
                    prefix + "[\"" + id + "\"]." + field + " \"" + (rel ?? "") + "\" is not a pack-relative " + ext +
                    " file inside the pack (this channel serves " + what + ", and only the pack's own)");
            }
            if (fs == null || !fs.IsFile(abs))
            {
                return PanelIssue(id, code,
                    prefix + "[\"" + id + "\"]." + field + " \"" + (rel ?? "") +
                    "\" is declared in pack.json but is not a readable file inside the pack");
            }
            return null;
        }

        static Dictionary<string, object> PanelIssue(string id, string code, string reason)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = id, ["code"] = code, ["reason"] = reason,
            };

        static bool HasBadSegment(string[] segments)
        {
            foreach (var s in segments)
                if (s.Length == 0 || s == ".." || s == "." || s.StartsWith(".", StringComparison.Ordinal)) return true;
            return false;
        }

        // ---- preDispatchIssues ----------------------------------------------------------------------------------

        /// <summary>`server.preDispatch` 的装载期判据（路径 / 可读 / JSON 对象 / 拦截类型）。
        /// <paramref name="parseJson"/> 由宿主注入（Sim 层不绑任何 JSON 库）。</summary>
        public static List<object> PreDispatchIssues(Dictionary<string, object> pack, string packDir,
            IWorkshopAssetsFs fs, Func<string, bool> isProtocolType, Func<string, object> parseJson)
        {
            var outp = new List<object>();
            var server = pack != null && pack.TryGetValue("server", out var sv) ? sv as Dictionary<string, object> : null;
            var decl = server != null && server.TryGetValue("preDispatch", out var dv) ? dv as Dictionary<string, object> : null;
            if (decl == null || string.IsNullOrEmpty(packDir)) return outp;
            string dir = Normalize(packDir);
            string moduleRel = JsString(decl.TryGetValue("module", out var m) ? m : JsJson.Undefined);
            string policyRel = JsString(decl.TryGetValue("policy", out var p) ? p : JsJson.Undefined);
            string moduleAbs = Join(dir, moduleRel.Split('/'));
            string policyAbs = Join(dir, policyRel.Split('/'));
            if (!Inside(dir, moduleAbs) || !Inside(dir, policyAbs))
            {
                outp.Add(Issue("PREDISPATCH_BAD_PATH",
                    "server.preDispatch paths must resolve inside the pack (module \"" + moduleRel + "\", policy \"" + policyRel + "\")"));
                return outp;
            }
            if (fs == null || !fs.IsFile(moduleAbs))
            {
                outp.Add(Issue("PREDISPATCH_BAD_MODULE",
                    "server.preDispatch.module \"" + moduleRel + "\" is not a readable file inside the pack"));
                return outp;
            }
            if (fs == null || !fs.IsFile(policyAbs))
            {
                outp.Add(Issue("PREDISPATCH_BAD_POLICY",
                    "server.preDispatch.policy \"" + policyRel + "\" is not a readable file inside the pack"));
                return outp;
            }
            string text = fs.ReadText(policyAbs);
            object policy;
            try
            {
                if (text == null) throw new Exception("ENOENT");
                if (parseJson == null) throw new Exception("no JSON parser injected");
                policy = parseJson(text);
            }
            catch (Exception err)
            {
                outp.Add(Issue("PREDISPATCH_BAD_POLICY",
                    "server.preDispatch.policy \"" + policyRel + "\" is not readable JSON: " + err.Message));
                return outp;
            }
            if (!(policy is Dictionary<string, object>))
            {
                outp.Add(Issue("PREDISPATCH_BAD_POLICY",
                    "server.preDispatch.policy \"" + policyRel + "\" must be a JSON object (the hook's own data)"));
                return outp;
            }
            var intercepts = decl.TryGetValue("intercepts", out var iv) ? iv as List<object> : null;
            var unknown = new List<string>();
            if (intercepts != null)
            {
                foreach (var t in intercepts)
                {
                    if (t is string ts && isProtocolType != null && isProtocolType(ts)) continue;
                    unknown.Add("\"" + JsString(t) + "\"");
                }
            }
            if (unknown.Count > 0)
            {
                outp.Add(Issue("PREDISPATCH_UNKNOWN_TYPE",
                    "server.preDispatch.intercepts: " + string.Join(", ", unknown) +
                    " — not a message type of the protocol this server runs (shared/protocol.js C2S)"));
            }
            return outp;
        }

        // ---- validateHookPolicy ---------------------------------------------------------------------------------

        /// <summary>
        /// 钩子 `validatePolicy(policy)` 的返回值契约。返回拒绝理由；null = 通过（或模块没导出这一格）。
        /// <paramref name="validatePolicy"/> 为 null 表示模块没有这个导出。
        /// </summary>
        public static string ValidateHookPolicy(Func<object, object> validatePolicy, object policy)
        {
            if (validatePolicy == null) return null;
            object verdict;
            try { verdict = validatePolicy(policy); }
            catch (Exception err) { return "validatePolicy threw: " + err.Message; }
            if (verdict == null || ReferenceEquals(verdict, JsJson.Undefined)) return null;
            if (verdict is bool b)
            {
                if (b) return null;
                return "validatePolicy returned false";
            }
            if (verdict is string s)
            {
                string trimmed = s.Trim();
                return trimmed.Length > 0 ? trimmed : "validatePolicy returned an empty string";
            }
            if (verdict is Dictionary<string, object> d)
            {
                if (d.TryGetValue("ok", out var ok) && ok is bool okb)
                {
                    if (okb) return null;
                    foreach (var key in new[] { "detail", "reason", "error" })
                        if (d.TryGetValue(key, out var why) && why is string ws && ws.Trim().Length > 0) return ws;
                    return "validatePolicy refused the policy (ok: false)";
                }
            }
            string json = JsJson.Stringify(verdict);
            if (json == null || ReferenceEquals(json, JsJson.Undefined)) json = JsString(verdict);
            return "validatePolicy returned an unrecognised verdict (" + json +
                   ") — return true / a rejection string / { ok: false, detail }";
        }

        // ---- 小工具 ----------------------------------------------------------------------------------------------

        static Dictionary<string, object> Issue(string code, string reason)
            => new Dictionary<string, object>(StringComparer.Ordinal) { ["code"] = code, ["reason"] = reason };

        static bool Inside(string dir, string abs)
            => abs == dir || abs.StartsWith(dir + "/", StringComparison.Ordinal);

        static string Join(string dir, string[] segments)
        {
            var parts = new List<string>(segments);
            return Normalize(dir + "/" + string.Join("/", parts));
        }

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
