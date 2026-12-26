// Stronghold.Sim / PluginErrors.cs
//
// 逐行移植自原工程 shared/plugins/errors.js 的**校验面**：错误码表（只看键）、makeIssue、issueList、issuesOf、
// errorLang、fillText、issueWhere。整份双语说明文（PLUGIN_ERRORS 的 zh/en/fix、describeIssue、symptomTable）
// 属于作者文案层，不在移植范围内；manifest / packs 的校验只用到这里这一层。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    /// <summary>一次校验的发现：problems / warnings 的纯文本 + 带码的 issues。</summary>
    public sealed class IssueList
    {
        public readonly List<object> problems = new List<object>();
        public readonly List<object> warnings = new List<object>();
        public readonly List<object> issues = new List<object>();

        void Add(string level, string code, object text, object extra)
        {
            (level == "warning" ? warnings : problems).Add(PluginErrors.JsString(text));
            issues.Add(PluginErrors.MakeIssue(level, code, text, extra));
        }

        public void Problem(string code, object text, object extra = null) => Add("problem", code, text, extra);
        public void Warning(string code, object text, object extra = null) => Add("warning", code, text, extra);

        /// <summary>并入另一份校验结果（没有 issues 时把它的问题串当 PLUGIN_INVALID）。</summary>
        public void Take(object r, bool warningsToo = true)
        {
            if (r == null) return;
            foreach (var iRaw in PluginErrors.IssuesOf(r))
            {
                var i = (Dictionary<string, object>)iRaw;
                if (Equals(KitShared.Get(i, "level"), "warning") && !warningsToo) continue;
                (Equals(KitShared.Get(i, "level"), "warning") ? warnings : problems).Add(KitShared.Get(i, "text"));
                issues.Add(i);
            }
        }

        public Dictionary<string, object> ToDict() => KitShared.M("problems", problems, "warnings", warnings, "issues", issues);
    }

    public static class PluginErrors
    {
        /// <summary>目录里认识的错误码（声明顺序）。</summary>
        public static readonly List<object> PLUGIN_ERROR_CODES = new List<object>
        {
            "PLUGIN_STUDIO_CHANGED", "PLUGIN_STUDIO_TRIAL_BUSY", "PLUGIN_STUDIO_TRIAL_TIMEOUT",
            "PLUGIN_STUDIO_TRIAL_FAILED", "PLUGIN_STUDIO_TRIAL_LIMIT", "PLUGIN_STUDIO_CONSOLE_SCENARIO",
            "PLUGIN_STUDIO_TRIAL_SCENARIO", "PLUGIN_CONSENT", "PLUGIN_TRUST_PUBLIC", "PLUGIN_TRUST_PIN",
            "PLUGIN_SCRIPTS_DISABLED", "PLUGIN_SCRIPT_CHECK", "PLUGIN_SCRIPT_OVERRIDE", "PLUGIN_SCRIPT_CONFLICT",
            "PLUGIN_WORKER_TIMEOUT", "PLUGIN_WORKER_FAILED", "PLUGIN_WORKER_STOPPED", "PLUGIN_SANDBOX_UNAVAILABLE",
            "PLUGIN_SANDBOX_DISABLED", "PLUGIN_SANDBOX_CLASS", "PLUGIN_SANDBOX_HASH", "PLUGIN_SANDBOX_IMPORT",
            "PLUGIN_SANDBOX_SYNTAX", "PLUGIN_SANDBOX_LIMIT", "PLUGIN_SANDBOX_MATH", "PLUGIN_UNKNOWN",
            "PLUGIN_BLOCKED", "PLUGIN_DEPENDENCY", "PLUGIN_CONFLICT", "PLUGIN_RULE_CONFLICT", "PLUGIN_RULES",
            "PLUGIN_LIMIT", "PLUGIN_INCOMPATIBLE", "PLUGIN_BUSY", "PLUGIN_NO_MANIFEST", "PLUGIN_JSON",
            "PLUGIN_JSON_LIMIT", "PLUGIN_MANIFEST_SHAPE", "PLUGIN_MANIFEST_VERSION", "PLUGIN_ID",
            "PLUGIN_ID_MISMATCH", "PLUGIN_FIELD_UNKNOWN", "PLUGIN_CLASS", "PLUGIN_TEXT", "PLUGIN_LANG_CODE",
            "PLUGIN_VERSION", "PLUGIN_VERSIONS", "PLUGIN_APP", "PLUGIN_APP_MISMATCH", "PLUGIN_API", "PLUGIN_SCOPE",
            "PLUGIN_HOMEPAGE", "PLUGIN_DEPS", "PLUGIN_ORDER_HINTS", "PLUGIN_SETTING", "PLUGIN_SETTING_FIELD",
            "PLUGIN_PART_CLASS", "PLUGIN_PART_SHAPE", "PLUGIN_ASSET_FILE", "PLUGIN_THEME_URL",
            "PLUGIN_THEME_UNUSED", "PLUGIN_THEME_NAME", "PLUGIN_THEME_VALUE", "PLUGIN_THEME_LIMIT",
            "PLUGIN_THEME_SHAPE", "PLUGIN_NOTICE_SHAPE", "PLUGIN_NOTICE_LIMIT", "PLUGIN_NOTICE_TEXT",
            "PLUGIN_NOTICE_LANG", "PLUGIN_ENTRY", "PLUGIN_LANG_ONLY", "PLUGIN_PERMISSION",
            "PLUGIN_PERMISSION_MISSING", "PLUGIN_PERMISSION_UNUSED", "PLUGIN_EMPTY", "PLUGIN_FILE_LINK",
            "PLUGIN_FILE_NAME", "PLUGIN_FILE_TYPE", "PLUGIN_FILE_FRAME", "PLUGIN_FILE_SIZE",
            "PLUGIN_FILE_MISSING", "PLUGIN_FILE_OUTSIDE", "PLUGIN_LANG", "PLUGIN_LANG_FILES", "PLUGIN_PACK",
            "PLUGIN_ASSETS_SHAPE", "PLUGIN_ASSET_KEY", "PLUGIN_ASSET_IGNORED", "PLUGIN_REF", "PLUGIN_SPINE",
            "PLUGIN_SPINE_PAGES", "PLUGIN_SPINE_NOTE", "PLUGIN_SPINE_PARSE", "PLUGIN_LOCK",
            "PLUGIN_LOCK_MISSING", "PLUGIN_LOCK_STALE", "PLUGIN_DUPLICATE", "PLUGIN_UNREADABLE",
            "PLUGIN_REQUIRES_MISSING", "PLUGIN_STUDIO_PATH", "PLUGIN_STUDIO_SIZE", "PLUGIN_STUDIO_EXISTS",
            "PLUGIN_STUDIO_TEMPLATE", "PLUGIN_STUDIO_TARGET", "PLUGIN_STUDIO_FILE_KIND", "PLUGIN_STUDIO_REQUEST",
            "PLUGIN_STUDIO_KEY", "PLUGIN_STUDIO_IN_USE", "PLUGIN_STUDIO_REMOVE", "PLUGIN_CONTENT_FILE",
            "PLUGIN_CONTENT_FORMAT", "PLUGIN_CONTENT_PERMISSION", "PLUGIN_DATA_LIMIT", "PLUGIN_DATA_NUMBER",
            "PLUGIN_DATA_TYPE", "PLUGIN_DATA_PATH", "PLUGIN_DATA_BOUND", "PLUGIN_DATA_REQUIRED",
            "PLUGIN_BOSS_CENTRE_DEPLOYABLE", "PLUGIN_DATA_REFERENCE", "PLUGIN_DATA_PAIR", "PLUGIN_PATCH_OP",
            "PLUGIN_PATCH_PATH", "PLUGIN_PATCH_TYPE", "PLUGIN_PATCH_SETTING", "PLUGIN_PATCH_OVERRIDE",
            "PLUGIN_RECORD_EXISTS", "PLUGIN_RECORD_DELETE", "PLUGIN_RECORD_ID", "PLUGIN_RECORD_HIDDEN",
            "PLUGIN_RECORD_PAIR", "PLUGIN_RECORD_ART", "PLUGIN_RECORD_ORIGIN", "PLUGIN_RECORD_TYPE",
            "PLUGIN_RECORD_SKILLS", "PLUGIN_KIT_REF", "PLUGIN_SKILL_SPEC", "PLUGIN_EFFECT_REF", "PLUGIN_I18N",
            "PLUGIN_UI_SLOTS", "PLUGIN_UI_NO_SLOT", "PLUGIN_SLOT", "PLUGIN_UI_SLOT_SHARED", "PLUGIN_RATE",
            "PLUGIN_STORAGE", "PLUGIN_INTENT", "PLUGIN_SHAPE", "PLUGIN_OFFER_REFERENCE", "PLUGIN_OFFER_SHAPE",
            "PLUGIN_OFFER_ROUNDS", "PLUGIN_DSL_SHAPE", "PLUGIN_DSL_VERSION", "PLUGIN_DSL_PLUGIN_ID",
            "PLUGIN_DSL_BUDGET", "PLUGIN_DSL_LOOP", "PLUGIN_DSL_TRIGGER", "PLUGIN_DSL_CONDITION",
            "PLUGIN_DSL_ACTION", "PLUGIN_DSL_TARGET", "PLUGIN_DSL_EVERY", "PLUGIN_DSL_NUMBER", "PLUGIN_DSL_DIV0",
            "PLUGIN_DSL_VALUE", "PLUGIN_DSL_SKILL", "PLUGIN_DSL_META", "PLUGIN_DSL_TALENT", "PLUGIN_CATALOG_SHAPE",
            "PLUGIN_CATALOG_URL", "PLUGIN_CATALOG_HASH", "PLUGIN_CATALOG_ID", "PLUGIN_CATALOG_FIELD",
            "PLUGIN_CATALOG_SIZE", "PLUGIN_CATALOG_FETCH", "PLUGIN_INSTALL_URL", "PLUGIN_INSTALL_HASH",
            "PLUGIN_INSTALL_SIZE", "PLUGIN_INSTALL_TIMEOUT", "PLUGIN_INSTALL_FETCH", "PLUGIN_INSTALL_REDIRECT",
            "PLUGIN_INSTALL_ZIP", "PLUGIN_INSTALL_CHECK", "PLUGIN_INSTALL_EXISTS", "PLUGIN_FORGE_INPUT",
            "PLUGIN_FORGE_ZIP", "PLUGIN_FORGE_JSON", "PLUGIN_FORGE_ID", "PLUGIN_FORGE_EXISTS", "PLUGIN_FORGE_MOUNT",
            "PLUGIN_FORGE_PANEL_SCRIPT", "PLUGIN_FORGE_SCRIPT", "PLUGIN_INVALID",
        };

        static readonly HashSet<string> CODE_SET = new HashSet<string>(PLUGIN_ERROR_CODES.Cast<string>(), StringComparer.Ordinal);
        static readonly Regex FILL = new Regex("\\{(\\w+)\\}", RegexOptions.CultureInvariant);

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => v is Dictionary<string, object>;

        public static bool IsPluginErrorCode(object code) => code is string s && CODE_SET.Contains(s);

        internal static string JsString(object v)
        {
            if (v is string s) return s;
            if (v is double d) return GameLogicShared.JsNum(d);
            if (v is bool b) return b ? "true" : "false";
            return v == null ? "null" : v.ToString();
        }

        /// <summary>一条带码的发现（未知码降级为 PLUGIN_INVALID，原文放进 params.detail）。</summary>
        public static Dictionary<string, object> MakeIssue(string level, string code, object text, object extra = null)
        {
            var extraDict = IsObj(extra) ? (Dictionary<string, object>)extra : new Dictionary<string, object>(StringComparer.Ordinal);
            var prms = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in extraDict)
                if (kv.Key != "at" && kv.Key != "file") prms[kv.Key] = kv.Value;
            var at = Get(extraDict, "at");
            var file = Get(extraDict, "file");
            var issue = KitShared.M("level", level,
                "code", IsPluginErrorCode(code) ? code : "PLUGIN_INVALID",
                "text", JsString(text), "params", prms);
            if (at is List<object> atList && atList.Count > 0)
                issue["at"] = atList.Select(x => (object)JsString(x)).ToList();
            if (file is string fs && fs.Length > 0) issue["file"] = fs;
            if ((string)issue["code"] != code)
            {
                var merged = new Dictionary<string, object>(prms, StringComparer.Ordinal)
                {
                    ["detail"] = JsString(text),
                    ["code"] = code,
                };
                issue["params"] = merged;
            }
            return issue;
        }

        public static IssueList NewIssueList() => new IssueList();

        public static List<object> IssuesOf(object r)
        {
            if (r == null) return new List<object>();
            var problems = Get(r, "problems") as List<object> ?? new List<object>();
            var warnings = Get(r, "warnings") as List<object> ?? new List<object>();
            if (Get(r, "issues") is List<object> issues && issues.Count == problems.Count + warnings.Count) return issues;
            var outp = new List<object>();
            foreach (var t in problems) outp.Add(MakeIssue("problem", "PLUGIN_INVALID", t, KitShared.M("detail", t)));
            foreach (var t in warnings) outp.Add(MakeIssue("warning", "PLUGIN_INVALID", t, KitShared.M("detail", t)));
            return outp;
        }

        /// <summary>界面语言 → 目录文案语言（zh / zh-TW 用中文，其余英文）。</summary>
        public static string ErrorLang(object lang)
        {
            var s = JsString(Json.Truthy(lang) ? lang : "zh");
            return Regex.IsMatch(s, "^zh", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) ? "zh" : "en";
        }

        static string ParamText(object v)
        {
            if (v == null) return "";
            if (v is string s) return s;
            if (v is double || v is bool) return JsString(v);
            if (v is List<object> list) return string.Join(", ", list.Select(ParamText));
            var json = JsonLike(v);
            return json.Substring(0, Math.Min(80, json.Length));
        }

        /// <summary>JS JSON.stringify 的紧凑形式（纯数据）。</summary>
        static string JsonLike(object v)
        {
            if (v == null) return "null";
            if (v is bool b) return b ? "true" : "false";
            if (v is double d) return GameLogicShared.JsNum(d);
            if (v is string s)
            {
                var sb = new System.Text.StringBuilder("\"");
                foreach (var ch in s)
                {
                    switch (ch)
                    {
                        case '"': sb.Append("\\\""); break;
                        case '\\': sb.Append("\\\\"); break;
                        case '\b': sb.Append("\\b"); break;
                        case '\f': sb.Append("\\f"); break;
                        case '\n': sb.Append("\\n"); break;
                        case '\r': sb.Append("\\r"); break;
                        case '\t': sb.Append("\\t"); break;
                        default:
                            if (ch < 0x20) sb.Append("\\u").Append(((int)ch).ToString("x4"));
                            else sb.Append(ch);
                            break;
                    }
                }
                return sb.Append('"').ToString();
            }
            if (v is List<object> arr) return "[" + string.Join(",", arr.Select(JsonLike)) + "]";
            if (v is Dictionary<string, object> obj)
                return "{" + string.Join(",", obj.Select(kv => JsonLike(kv.Key) + ":" + JsonLike(kv.Value))) + "}";
            return "null";
        }

        /// <summary>`{name}` 占位符按 params 填（缺的填空串）。</summary>
        public static string FillText(object text, object prms)
        {
            var src = JsString(text);
            return FILL.Replace(src, m =>
            {
                var k = m.Groups[1].Value;
                object v = IsObj(prms) && ((Dictionary<string, object>)prms).ContainsKey(k) ? Get(prms, k) : "";
                return ParamText(v);
            });
        }

        /// <summary>一条发现的位置：`at` 用点连接，否则 `file`，否则空串。</summary>
        public static string IssueWhere(Dictionary<string, object> issue)
        {
            var at = Get(issue, "at") as List<object>;
            if (at != null && at.Count > 0) return string.Join(".", at.Select(JsString));
            return (Get(issue, "file") as string) ?? "";
        }
    }
}
