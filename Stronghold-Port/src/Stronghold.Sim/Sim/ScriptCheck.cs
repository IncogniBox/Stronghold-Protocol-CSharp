// Stronghold.Sim / ScriptCheck.cs
//
// 逐行移植自原工程 shared/plugins/scriptCheck.js：API v1 的词法检查（可移植性检查，不是安全边界）。
// JS 的 \s 与 .NET 不同（NEL / U+FEFF）：这里显式写出 JS 的空白集合。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    /// <summary>一个脚本 token：源码偏移、原文、是否为字符串字面量。</summary>
    public sealed class ScriptToken
    {
        public string value;
        public int start;
        public int end;
        public bool isString;
    }

    public sealed class ScriptCheckError : Exception
    {
        public readonly string code;
        public ScriptCheckError(string message, string code) : base(message) { this.code = code; }
    }

    public static class ScriptCheck
    {
        static readonly HashSet<string> BANNED = new HashSet<string>(StringComparer.Ordinal)
        {
            "eval", "Function", "require", "process", "globalThis", "fetch", "XMLHttpRequest",
            "WebSocket", "Date", "window", "document", "localStorage", "sessionStorage", "setTimeout", "setInterval",
            "Worker", "navigator",
        };

        static readonly HashSet<string> MATH_MEMBERS = new HashSet<string>(StringComparer.Ordinal)
        {
            "random", "acos", "acosh", "asin", "asinh", "atan", "atanh", "atan2", "cbrt", "cos", "cosh", "exp",
            "expm1", "hypot", "log", "log1p", "log2", "log10", "pow", "sin", "sinh", "tan", "tanh",
        };

        const string WS = " \\t\\n\\u000B\\f\\r\\u00A0\\u1680\\u2000-\\u200A\\u2028\\u2029\\u202F\\u205F\\u3000\\uFEFF";

        static readonly Regex TOKEN = new Regex(
            "/\\*[\\s\\S]*?\\*/|//[^\\n\\r]*|\"(?:\\\\.|[^\"\\\\])*\"|'(?:\\\\.|[^'\\\\])*'"
            + "|[A-Za-z_$][A-Za-z0-9_$]*|\\?\\.|\\*\\*=?|[^" + WS + "]",
            RegexOptions.CultureInvariant);

        static string Unquote(string s) => s.Substring(1, s.Length - 2);

        public static List<ScriptToken> ScriptTokens(string source)
        {
            var tokens = new List<ScriptToken>();
            foreach (Match m in TOKEN.Matches(source ?? ""))
            {
                var s = m.Value;
                if (s.StartsWith("//", StringComparison.Ordinal) || s.StartsWith("/*", StringComparison.Ordinal)) continue;
                tokens.Add(new ScriptToken
                {
                    value = s, start = m.Index, end = m.Index + s.Length,
                    isString = s.Length > 0 && (s[0] == '\'' || s[0] == '"'),
                });
            }
            return tokens;
        }

        static string Val(List<ScriptToken> ts, int i) => i >= 0 && i < ts.Count ? ts[i].value : null;
        static bool IsStr(List<ScriptToken> ts, int i) => i >= 0 && i < ts.Count && ts[i].isString;

        /// <summary>入口模块只能 import sp:sdk@1；不允许动态加载、环境 IO 或非确定性操作。</summary>
        public static Dictionary<string, object> CheckScript(string source)
        {
            var core = CheckCore(source);
            return KitShared.M("sandboxable", core.problems.Count == 0, "problems", core.problems,
                "imports", core.imports.Select(x => (object)TokenDict(x)).ToList());
        }

        static (List<object> problems, List<ScriptToken> imports) CheckCore(string source)
        {
            var problems = new List<object>();
            var imports = new List<ScriptToken>();
            var ts = ScriptTokens(source);
            void Bad(ScriptToken t, string message)
                => problems.Add(KitShared.M("code", "PLUGIN_SCRIPT_CHECK", "path", t.start.ToString(),
                    "message", message));
            for (int i = 0; i < ts.Count; i++)
            {
                var t = ts[i];
                var v = t.value;
                if (t.isString) continue;
                if (BANNED.Contains(v) || v == "localeCompare")
                    Bad(t, v + " is not available in sp:sdk@1");
                var member = Val(ts, i + 1) == "[" && IsStr(ts, i + 2)
                    ? Unquote(ts[i + 2].value) : Val(ts, i + 2);
                var next = Val(ts, i + 1);
                if (v == "Math" && (next == "." || next == "?." || next == "[") && member != null
                    && MATH_MEMBERS.Contains(member))
                    Bad(t, "use sp.math or battle.rng");
                if (v == "**" || v == "**=") Bad(t, "use sp.math.powi");
                if (v == "import")
                {
                    if (next == "(" || next == ".")
                    {
                        Bad(t, "dynamic import and import.meta are not available");
                        continue;
                    }
                    int j = i + 1;
                    if (!IsStr(ts, j))
                    {
                        while (j < ts.Count && !(Val(ts, j) == "from" || Val(ts, j) == ";" || Val(ts, j) == "import"
                                 || Val(ts, j) == "export")) j++;
                        j++;
                    }
                    var spec = j >= 0 && j < ts.Count ? ts[j] : null;
                    if (spec == null || !spec.isString || Unquote(spec.value) != "sp:sdk@1")
                        Bad(t, "imports may name only sp:sdk@1");
                    else imports.Add(spec);
                }
                if (v == "export")
                {
                    int j = i + 1;
                    if (Val(ts, j) == "*" || Val(ts, j) == "{")
                    {
                        while (j < ts.Count && !(Val(ts, j) == "from" || Val(ts, j) == ";")) j++;
                        if (Val(ts, j) == "from") Bad(t, "re-exports are not supported");
                    }
                }
            }
            return (problems, imports);
        }

        static Dictionary<string, object> TokenDict(ScriptToken t)
            => KitShared.M("value", t.value, "start", (double)t.start, "end", (double)t.end, "string", t.isString);

        /// <summary>检查后把 SDK import 的模块说明符换成本地 URL；作者可控的路径不会到达原生加载器。</summary>
        public static string LinkScript(string source, string sdkUrl)
        {
            var core = CheckCore(source);
            if (core.problems.Count > 0)
                throw new ScriptCheckError((string)((Dictionary<string, object>)core.problems[0])["message"],
                    "PLUGIN_SCRIPT_CHECK");
            var text = source;
            foreach (var t in Enumerable.Reverse(core.imports))
                text = text.Substring(0, t.start) + Identity.JsonString(sdkUrl) + text.Substring(t.end);
            return text;
        }
    }
}
