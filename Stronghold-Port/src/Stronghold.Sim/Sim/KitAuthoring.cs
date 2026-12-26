// Stronghold.Sim / KitAuthoring.cs
//
// 逐行移植自原工程 shared/kitAuthoring.js：工坊 **behaviour-layer kit**（`<pack>/kits/<chessId>.js`）的静态校验 ——
// 默认导出、import 白名单（委托 KitImports）、确定性全局、钩子总线事件名与建议。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class KitAuthoring
    {
        /// <summary>钩子总线所在的文件与两个方法名（只按符号引用，不写行号）。</summary>
        public static readonly Dictionary<string, object> HOOK_BUS = KitShared.M(
            "file", "server/sim/battle/hooks.js", "register", "on", "fire", "emit");

        /// <summary>引擎会 emit 的全部事件（去掉引擎内部的那些）。</summary>
        public static readonly List<string> HOOK_EVENTS = new List<string>
        {
            "ammoUsed", "attack", "bardRegen", "battleEnd", "battleStart", "beforeAttack", "beforeStatus", "blocked",
            "boomerangCaught", "damaged", "death", "deploy", "dodge", "dollSwap", "dollSwitch", "elementBurst", "elementHit",
            "enemyAttackStart", "enemyLeak", "enemySpawn", "fatal", "heal", "hit", "hpDamage", "kill", "layerGain", "lpLoss",
            "merchantPay", "nearl2:knockdown", "palsyTrigger", "skillEnd", "skillStart", "spGain", "statusApplied", "summonKill",
            "tick",
        };

        /// <summary>让 kit 不确定或绑定环境的全局名，以及各自为什么是问题。</summary>
        public static readonly List<object> KIT_FORBIDDEN_GLOBALS = new List<object>
        {
            KitShared.L("Math.random", "the server recomputes this battle to verify the result — a different random draw rejects the player"),
            KitShared.L("Date.now", "wall-clock time differs between the player and the server"),
            KitShared.L("performance.now", "wall-clock time differs between the player and the server"),
            KitShared.L("new Date", "wall-clock time differs between the player and the server"),
            KitShared.L("fetch", "a kit runs inside the battle loop, in the player's browser — it must not talk to the network"),
            KitShared.L("XMLHttpRequest", "a kit runs inside the battle loop, in the player's browser — it must not talk to the network"),
            KitShared.L("WebSocket", "a kit runs inside the battle loop, in the player's browser — it must not talk to the network"),
            KitShared.L("document", "a kit has no DOM (the sim also runs headless on the server)"),
            KitShared.L("window", "a kit has no window (the sim also runs headless on the server)"),
            KitShared.L("localStorage", "a kit must not read or write player-machine state"),
            KitShared.L("setTimeout", "the battle has its own clock (battle.after / battle.every) — a real timer desynchronises it"),
            KitShared.L("setInterval", "the battle has its own clock (battle.after / battle.every) — a real timer desynchronises it"),
        };

        /// <summary>服务端跑的对局 / 战斗代码（server.meta / server.battle）额外禁掉的东西。</summary>
        public static readonly List<object> SERVER_CODE_FORBIDDEN_GLOBALS = new List<object>
        {
            KitShared.L("process", "a server-side match/battle module runs inside the match loop — reading the environment makes the same seed play out differently on another machine"),
            KitShared.L("globalThis", "a server-side match/battle module must not reach outside what the engine hands it (the registry / ctx, or the battle itself)"),
            KitShared.L("require", "the engine loads this file as ESM — require() does not exist here, and a CommonJS escape hatch would bypass this scan"),
            KitShared.L("eval", "eval defeats the deterministic scan (the scan is what keeps the golden corpus meaningful)"),
            KitShared.L("new Function", "new Function defeats the deterministic scan, like eval"),
        };

        const string JS_WS_CHARS = " \t\n\v\f\r\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000\uFEFF";
        const string JS_WS = "[" + JS_WS_CHARS + "]";

        static readonly Regex ID_RE = new Regex("^[A-Za-z0-9_\\-.:]{1,64}$", RegexOptions.CultureInvariant);
        static readonly Regex ON_RE = new Regex("\\.(?:on|hasHook)\\(" + JS_WS + "*(['\"])([^'\"]*)\\1", RegexOptions.CultureInvariant);
        static readonly Regex EMIT_RE = new Regex("\\.emit\\(" + JS_WS + "*(['\"])([^'\"]*)\\1", RegexOptions.CultureInvariant);
        static readonly Regex ON_ANY_RE = new Regex("\\.(?:(?:on)|(?:hasHook))\\(", RegexOptions.CultureInvariant);
        static readonly Regex DEFAULT_EXPORT_RE = new Regex("\\bexport" + JS_WS + "+default\\b", RegexOptions.CultureInvariant);
        static readonly Regex MODULE_EXPORTS_RE = new Regex("\\bmodule\\.exports\\b", RegexOptions.CultureInvariant);

        static readonly object Undefined = new object();

        // ---- 小工具 ----

        static object Get(object o, string k) => o is Dictionary<string, object> d ? Json.Get(d, k) : null;
        static object Prop(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) ? v : Undefined;
        static string JsStr(object v)
            => ReferenceEquals(v, Undefined) ? "undefined" : v == null ? "null" : DataUtils.JsString(v);

        static string JsTrim(string s)
        {
            int a = 0, b = s.Length;
            while (a < b && JsSpace(s[a])) a++;
            while (b > a && JsSpace(s[b - 1])) b--;
            return s.Substring(a, b - a);
        }

        static bool JsSpace(char ch)
            => ch == ' ' || ch == '\t' || ch == '\n' || ch == '\v' || ch == '\f' || ch == '\r'
               || ch == '\u00A0' || ch == '\u1680' || (ch >= '\u2000' && ch <= '\u200A')
               || ch == '\u2028' || ch == '\u2029' || ch == '\u202F' || ch == '\u205F' || ch == '\u3000' || ch == '\uFEFF';

        static bool IdOk(object v)
            => !ReferenceEquals(v, Undefined) && v != null && ID_RE.IsMatch(DataUtils.JsString(v));

        static HashSet<string> ToSet(object v)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            if (v is HashSet<string> hs) foreach (var x in hs) set.Add(x);
            else if (v is List<object> l) foreach (var x in l) if (x is string s) set.Add(s);
            return set;
        }

        // ---- 扫描 ----

        /// <summary>去掉注释、保留字符串字面量（块注释里的换行也一并删掉）。</summary>
        public static string StripComments(object src)
        {
            var text = Json.Truthy(src) ? DataUtils.JsString(src) : "";
            var sb = new System.Text.StringBuilder(text.Length);
            char? quote = null;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                char next = i + 1 < text.Length ? text[i + 1] : '\0';
                if (quote != null)
                {
                    sb.Append(c);
                    if (c == '\\')
                    {
                        if (i + 1 < text.Length) sb.Append(text[i + 1]);
                        i++;
                        continue;
                    }
                    if (c == quote.Value) quote = null;
                    continue;
                }
                if (c == '\'' || c == '"' || c == '`')
                {
                    quote = c;
                    sb.Append(c);
                    continue;
                }
                if (c == '/' && next == '/')
                {
                    while (i < text.Length && text[i] != '\n') i++;
                    sb.Append('\n');
                    continue;
                }
                if (c == '/' && next == '*')
                {
                    i += 2;
                    while (i < text.Length && !(text[i] == '*' && i + 1 < text.Length && text[i + 1] == '/')) i++;
                    i++;
                    sb.Append(' ');
                    continue;
                }
                sb.Append(c);
            }
            return sb.ToString();
        }

        static bool IsWordChar(char c)
            => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '$';

        /// <summary>`code` 是否把 `needle` 当作独立标识符 / 属性链引用（不是更长名字的一部分、也不是别人的属性）。</summary>
        public static bool MentionsIdentifier(string code, string needle)
        {
            for (int at = code.IndexOf(needle, StringComparison.Ordinal); at >= 0;)
            {
                bool beforeWord = at > 0 && IsWordChar(code[at - 1]);
                bool beforeDot = at > 0 && code[at - 1] == '.';
                bool afterWord = at + needle.Length < code.Length && IsWordChar(code[at + needle.Length]);
                if (!beforeWord && !beforeDot && !afterWord) return true;
                int next = at + 1;
                if (next > code.Length) break;
                at = code.IndexOf(needle, next, StringComparison.Ordinal);
            }
            return false;
        }

        /// <summary>kit 源码里注册与 emit 的事件名（只取字面量字符串；注释先删掉）。</summary>
        public static Dictionary<string, object> HookNamesInSource(object src)
        {
            var text = StripComments(src);
            var on = new List<object>();
            var emit = new List<object>();
            foreach (Match m in ON_RE.Matches(text)) on.Add(m.Groups[2].Value);
            foreach (Match m in EMIT_RE.Matches(text)) emit.Add(m.Groups[2].Value);
            int allOn = ON_ANY_RE.Matches(text).Count;
            return KitShared.M("on", on, "emit", emit, "dynamicOn", (double)Math.Max(0, allOn - on.Count));
        }

        /// <summary>Levenshtein 距离（只用于「你是不是想写…」）。</summary>
        static int EditDistance(string a, string b)
        {
            if (a == b) return 0;
            var prev = new int[b.Length + 1];
            for (int i = 0; i <= b.Length; i++) prev[i] = i;
            for (int i = 1; i <= a.Length; i++)
            {
                int last = prev[0];
                prev[0] = i;
                for (int j = 1; j <= b.Length; j++)
                {
                    int tmp = prev[j];
                    prev[j] = Math.Min(Math.Min(prev[j] + 1, prev[j - 1] + 1), last + (a[i - 1] == b[j - 1] ? 0 : 1));
                    last = tmp;
                }
            }
            return prev[b.Length];
        }

        /// <summary>已知事件里离 `name` 最近的那个；不够近就 null。</summary>
        public static string NearestEvent(string name, List<string> known = null)
        {
            var list = known ?? HOOK_EVENTS;
            string best = null;
            int bestD = int.MaxValue;
            foreach (var k in list)
            {
                int d = EditDistance(name, k);
                if (d < bestD) { bestD = d; best = k; }
            }
            int limit = name.Length <= 4 ? 1 : name.Length <= 8 ? 2 : 3;
            return bestD <= limit ? best : null;
        }

        // ---- 校验 ----

        public static List<object> ValidateKit(object source, Dictionary<string, object> opts = null)
        {
            var outp = new List<object>();
            void Err(string field, string code, string message, string hint = null)
            {
                var d = KitShared.M("field", field, "code", code, "message", message, "severity", "error");
                if (!string.IsNullOrEmpty(hint)) d["hint"] = hint;
                outp.Add(d);
            }
            void Warn(string field, string code, string message, string hint = null)
            {
                var d = KitShared.M("field", field, "code", code, "message", message, "severity", "warning");
                if (!string.IsNullOrEmpty(hint)) d["hint"] = hint;
                outp.Add(d);
            }

            var op = opts ?? new Dictionary<string, object>(StringComparer.Ordinal);
            object idObj = op.TryGetValue("id", out var idv) && idv != null ? idv : "";
            if (!IdOk(idObj))
                Err("id", "BAD_KIT_ID", "\"" + JsStr(idObj) + "\" is not a usable kit id",
                    "the file name (without .js) must equal the chess id it belongs to");

            if (!(source is string text) || JsTrim(text).Length == 0)
            {
                Err("source", "EMPTY_KIT", "the kit file is empty");
                return outp;
            }
            var code = StripComments(text);

            // ---- 归属：与 loadWorkshopKits 同一条规则
            if (IdOk(idObj))
            {
                var own = ToSet(Prop(op, "ownChessIds"));
                var ownChars = ToSet(Prop(op, "ownCharIds"));
                var ownTokens = ToSet(Prop(op, "ownTokenIds"));
                var declared = ToSet(Prop(op, "overrides"));
                var ambiguous = ToSet(Prop(op, "ambiguousIds"));
                var id = DataUtils.JsString(idObj);
                if (ambiguous.Contains(id))
                {
                    Err("id", "KIT_TARGET_AMBIGUOUS",
                        "\"" + id + "\" is both a chess id and a summon's token id, so this kit cannot say which one it is for",
                        "rename the record, or let the two key spaces keep different ids — otherwise the operator half wins the engine's lookup and the summon silently keeps its own behaviour");
                }
                else if (!own.Contains(id) && !ownChars.Contains(id) && !ownTokens.Contains(id)
                         && !declared.Contains("chess:" + id) && !declared.Contains("tokens:" + id))
                {
                    Err("id", "KIT_NO_TARGET",
                        "no chess record carries the id \"" + id + "\", and no summon does either, so this kit would never be used",
                        "name the file after an operator this pack defines (e.g. chess_ws_<slug>_a), after a 自选 charId it declares in pack.json operators, or after a summon it ships in tokens.json; to replace an official one, add \"chess:" + id + "\" (or \"tokens:" + id + "\") to pack.json overrides");
                }
            }

            // ---- 规则 1：默认导出
            if (!DEFAULT_EXPORT_RE.IsMatch(text) && !MODULE_EXPORTS_RE.IsMatch(text))
                Err("source", "NO_DEFAULT_EXPORT", "a kit must default-export the kit function (bb, chess, def) => Kit",
                    "the loader reads mod.default, so the file is reported and skipped without it");

            // ---- 规则 2：import 白名单（与加载器同一份扫描）
            foreach (var issue in KitImports.KitImportIssues(text))
                Err("source", issue.code, issue.reason, "a kit may import only: " + KitImports.KitImportAllowedText());

            // ---- 规则 3：确定性与环境无关
            foreach (var pair in KIT_FORBIDDEN_GLOBALS)
            {
                var p = (List<object>)pair;
                var needle = (string)p[0];
                if (MentionsIdentifier(code, needle))
                    Warn("source", "KIT_NONDETERMINISTIC", "\"" + needle + "\" makes this kit non-deterministic or environment-bound",
                        p[1] + ". Use battle.rng for randomness and the battle clock for time.");
            }

            // ---- 钩子总线：没人 emit 的名字永远不会触发
            var knownList = new List<string>();
            if (op.TryGetValue("knownEvents", out var ke) && ke != null)
                foreach (var x in ToSet(ke)) knownList.Add(x);
            else knownList.AddRange(HOOK_EVENTS);
            var known = new HashSet<string>(knownList, StringComparer.Ordinal);
            var hookInfo = HookNamesInSource(text);
            var onList = (List<object>)hookInfo["on"];
            var emitList = (List<object>)hookInfo["emit"];
            var emitted = new HashSet<string>(emitList.Select(x => (string)x), StringComparer.Ordinal);
            foreach (var nameObj in onList)
            {
                var name = (string)nameObj;
                if (known.Contains(name) || emitted.Contains(name)) continue;
                var near = NearestEvent(name, knownList);
                Warn("hooks." + name, "HOOK_UNKNOWN_EVENT", "nothing emits \"" + name + "\", so this handler never runs",
                    near != null ? "did you mean \"" + near + "\"?"
                        : "the event names a kit may hook are listed in shared/kitAuthoring.js HOOK_EVENTS");
            }
            double dynamicOn = (double)hookInfo["dynamicOn"];
            if (dynamicOn > 0)
                Warn("hooks", "HOOK_DYNAMIC_NAME", DataUtils.JsString(dynamicOn) + " hook registration(s) use a computed event name",
                    "a computed name cannot be checked — a typo there never fires and cannot be reported");
            return outp;
        }

        public static List<object> KitErrors(object issues)
        {
            if (!(issues is List<object> list)) return new List<object>();
            return list.Where(i => i is Dictionary<string, object> d && Json.Get(d, "severity") is string s && s == "error").ToList();
        }

        /// <summary>一行摘要（无钩子 / 钩子 a, b）。</summary>
        public static string KitSummaryLine(object source)
        {
            var info = HookNamesInSource(source);
            var unique = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var x in (List<object>)info["on"])
                if (seen.Add((string)x)) unique.Add((string)x);
            return unique.Count > 0 ? "钩子 " + string.Join(", ", unique) : "无钩子";
        }
    }
}
