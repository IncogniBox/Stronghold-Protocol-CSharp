// Stronghold.Sim / KitImports.cs
//
// 逐行移植自原工程 shared/kitImports.js：工坊 kit / 战斗逻辑模块 / 房间钩子模块的 **import 面**。
//
//   · 三张白名单（kit / battle / room）与它们的 allowed 文本；
//   · 包相对 specifier（`./lib/util.js`）的判定与解路径；
//   · 注释遮蔽、静态 import/export-from 声明扫描、动态 import() 与 require() 扫描；
//   · kitImportIssues / kitImportUnavailableReason 的同一份裁决（编辑器与加载器共用）；
//   · 浏览器 import map、/sim/ 挂载 URL、服务端导入前的窄重写。
//
// 上游的行为（含它的怪癖）逐字保留：
//   · 块注释不保持长度（`/*x*/` 只写出两个空格），所以块注释之后的 specStart 会比源文件里的真实下标小 3；
//   · `import './x.js';` 这种无 from 的副作用 import 不被正则匹配；
//   · 用制表符分隔的 `import …\tfrom\t…` 会被正则匹配，但 `lastIndexOf(' from ')` 找不到而整条被跳过。
// 这些不是「改进点」，是移植目标本身。
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class KitImports
    {
        /// <summary>JS 的 \s 的**类内字符**（比 .NET 多 \uFEFF、少 \u0085）；用 [ 与 ] 包起来才是一个类。</summary>
        const string JS_WS_CHARS = " \t\n\v\f\r\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000\uFEFF";
        const string JS_WS = "[" + JS_WS_CHARS + "]";

        static readonly Regex DeclRe = new Regex(
            "(?:^|[;}" + JS_WS_CHARS + "])((?:import|export)" + JS_WS + "[\\s\\S]*?" + JS_WS + "from" + JS_WS + "*(['\"])([^'\"\\n]+)\\2)",
            RegexOptions.CultureInvariant);

        static readonly Regex DynamicImportRe = new Regex(
            "(?:^|[^.A-Za-z0-9_$])import" + JS_WS + "*\\(",
            RegexOptions.CultureInvariant);

        static readonly Regex RequireRe = new Regex(
            "(?:^|[^.A-Za-z0-9_$])require" + JS_WS + "*\\(",
            RegexOptions.CultureInvariant);

        /// <summary>一个 kit 可以 import 的命名空间。</summary>
        public static readonly List<string> KIT_IMPORT_PREFIXES = new List<string> { "@kit/", "@sim/", "@ops/" };

        /// <summary>战斗逻辑模块允许的两个前缀。</summary>
        public static readonly List<string> BATTLE_IMPORT_PREFIXES = new List<string> { "@battle/", "@sim/" };

        /// <summary>房间钩子模块允许的前缀：只有 @sim/。</summary>
        public static readonly List<string> ROOM_IMPORT_PREFIXES = new List<string> { "@sim/" };

        /// <summary>kit 与 battle 两份前缀的并集（只用于说清拒绝理由），按首次出现去重。</summary>
        public static readonly List<string> KNOWN_IMPORT_PREFIXES = Union(KIT_IMPORT_PREFIXES, BATTLE_IMPORT_PREFIXES);

        /// <summary>白名单：specifier → 工作区相对、POSIX 的真实路径。</summary>
        public static readonly List<(string specifier, string file)> KIT_IMPORT_FILES = new List<(string specifier, string file)>
        {
            ("@kit/tier1.js", "server/sim/content/kits/shared/tier1.js"),
            ("@kit/tier2.js", "server/sim/content/kits/shared/tier2.js"),
            ("@kit/tier3.js", "server/sim/content/kits/shared/tier3.js"),
            ("@kit/tier4.js", "server/sim/content/kits/shared/tier4.js"),
            ("@kit/tier5.js", "server/sim/content/kits/shared/tier5.js"),
            ("@kit/tier6.js", "server/sim/content/kits/shared/tier6.js"),
            ("@kit/summoner.js", "server/sim/content/kits/shared/summoner.js"),
            ("@sim/constants.js", "server/sim/constants.js"),
            ("@sim/dir.js", "server/sim/dir.js"),
            ("@sim/targeting.js", "server/sim/targeting.js"),
            ("@sim/detmath.js", "server/sim/detmath.js"),
            ("@sim/body.js", "server/sim/body.js"),
            ("@sim/professions.js", "server/sim/professions.js"),
            ("@ops/op-shwaz.js", "server/sim/content/kits/ops/op-shwaz.js"),
            ("@ops/op-ray.js", "server/sim/content/kits/ops/op-ray.js"),
            ("@ops/op-aglna2.js", "server/sim/content/kits/ops/op-aglna2.js"),
            ("@ops/op-thumpy.js", "server/sim/content/kits/ops/op-thumpy.js"),
            ("@ops/op-aphris.js", "server/sim/content/kits/ops/op-aphris.js"),
            ("@ops/op-nasti.js", "server/sim/content/kits/ops/op-nasti.js"),
            ("@ops/op-jesca2.js", "server/sim/content/kits/ops/op-jesca2.js"),
            ("@ops/op-heyak.js", "server/sim/content/kits/ops/op-heyak.js"),
            ("@ops/op-chen2.js", "server/sim/content/kits/ops/op-chen2.js"),
            ("@ops/op-lin.js", "server/sim/content/kits/ops/op-lin.js"),
            ("@battle/index.js", "server/sim/content/support/index.js"),
            ("@battle/mod.js", "server/sim/content/support/mod.js"),
        };

        /// <summary>战斗逻辑模块允许的名单（按前缀从 KIT_IMPORT_FILES 筛出来）。</summary>
        public static readonly List<(string specifier, string file)> BATTLE_IMPORT_FILES =
            Filter(KIT_IMPORT_FILES, BATTLE_IMPORT_PREFIXES);

        /// <summary>房间钩子模块允许的名单（@sim/ 那几行）。</summary>
        public static readonly List<(string specifier, string file)> ROOM_IMPORT_FILES =
            Filter(KIT_IMPORT_FILES, ROOM_IMPORT_PREFIXES);

        /// <summary>specifier → file（按白名单顺序插入）。</summary>
        public static readonly Dictionary<string, string> KIT_IMPORT_TARGETS = Targets(KIT_IMPORT_FILES);

        /// <summary>战斗逻辑模块的 specifier → file。</summary>
        public static readonly Dictionary<string, string> BATTLE_IMPORT_TARGETS = Targets(BATTLE_IMPORT_FILES);

        /// <summary>房间钩子模块的 specifier → file。</summary>
        public static readonly Dictionary<string, string> ROOM_IMPORT_TARGETS = Targets(ROOM_IMPORT_FILES);

        /// <summary>可写清单（给错误文案引用，保证文案与表不会各说各话）。</summary>
        public static readonly List<string> KIT_IMPORT_ALLOWED = Allowed(KIT_IMPORT_FILES);
        public static readonly List<string> BATTLE_IMPORT_ALLOWED = Allowed(BATTLE_IMPORT_FILES);
        public static readonly List<string> ROOM_IMPORT_ALLOWED = Allowed(ROOM_IMPORT_FILES);

        /// <summary>包相对模块那半句话：每个拒绝理由末尾都要说一遍。</summary>
        public const string kitImportRelativeText = "也可以用 ./… 开头的相对路径 import 本包 kits/ 下的文件（如 ./lib/util.js），"
            + "不得含 \"..\"、不得带 %、必须 .js";

        static List<string> Union(List<string> a, List<string> b)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var outList = new List<string>();
            foreach (var p in a) if (seen.Add(p)) outList.Add(p);
            foreach (var p in b) if (seen.Add(p)) outList.Add(p);
            return outList;
        }

        static bool HasPrefix(string s, List<string> prefixes)
        {
            foreach (var p in prefixes) if (s.StartsWith(p, StringComparison.Ordinal)) return true;
            return false;
        }

        static List<(string specifier, string file)> Filter(List<(string specifier, string file)> files, List<string> prefixes)
        {
            var outList = new List<(string specifier, string file)>();
            foreach (var e in files) if (HasPrefix(e.specifier, prefixes)) outList.Add(e);
            return outList;
        }

        static Dictionary<string, string> Targets(List<(string specifier, string file)> files)
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var e in files) d[e.specifier] = e.file;
            return d;
        }

        static List<string> Allowed(List<(string specifier, string file)> files)
        {
            var outList = new List<string>();
            foreach (var e in files) outList.Add(e.specifier);
            return outList;
        }

        public static string KitImportAllowedText() => string.Join(", ", KIT_IMPORT_ALLOWED);
        public static string BattleImportAllowedText() => string.Join(", ", BATTLE_IMPORT_ALLOWED);
        public static string RoomImportAllowedText() => string.Join(", ", ROOM_IMPORT_ALLOWED);

        /// <summary>
        /// 一个 specifier 是不是「向下相对」形式：./ 开头、.js 结尾、没有任何 ".." 段、没有反斜杠 / % / NUL / ? / #、
        /// 没有空段。
        /// </summary>
        public static bool IsPackRelativeSpecifier(string specifier)
        {
            var s = specifier ?? "";
            if (!s.StartsWith("./", StringComparison.Ordinal)) return false;
            if (!s.EndsWith(".js", StringComparison.Ordinal)) return false;
            if (s.Length <= 3) return false;
            if (s.IndexOf('\\') >= 0 || s.IndexOf('%') >= 0 || s.IndexOf('\0') >= 0) return false;
            if (s.IndexOf('?') >= 0 || s.IndexOf('#') >= 0) return false;
            foreach (var seg in s.Split('/'))
            {
                if (seg == ".") continue;
                if (seg.Length == 0 || seg == "..") return false;
            }
            return true;
        }

        /// <summary>把一条已被接受的包相对 specifier 解成包内相对路径（不做任何安全判定）。</summary>
        public static string PackRelativePath(string specifier)
        {
            var s = specifier ?? "";
            return s.Length <= 2 ? "" : s.Substring(2);
        }

        /// <summary>遮蔽注释、保留字符串字面量与换行（块注释不保长度 —— 上游如此）。</summary>
        static string MaskComments(string src)
        {
            var text = src ?? "";
            var sb = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                char n = i + 1 < text.Length ? text[i + 1] : '\0';
                if (c == '\'' || c == '"' || c == '`')
                {
                    char q = c;
                    sb.Append(c);
                    for (i++; i < text.Length; i++)
                    {
                        sb.Append(text[i]);
                        if (text[i] == '\\')
                        {
                            i++;
                            if (i < text.Length) sb.Append(text[i]);
                            continue;
                        }
                        if (text[i] == q) break;
                    }
                    continue;
                }
                if (c == '/' && n == '/')
                {
                    while (i < text.Length && text[i] != '\n') { sb.Append(' '); i++; }
                    sb.Append('\n');
                    continue;
                }
                if (c == '/' && n == '*')
                {
                    i += 2;
                    while (i < text.Length && !(text[i] == '*' && i + 1 < text.Length && text[i + 1] == '/'))
                    {
                        sb.Append(text[i] == '\n' ? '\n' : ' ');
                        i++;
                    }
                    i++;
                    sb.Append(' ');
                    continue;
                }
                sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>一条静态 import / export-from 声明（下标都指源文件）。</summary>
        public sealed class ImportDeclaration
        {
            public string specifier;
            public int specStart;
            public string quote;
            public string declaration;
            public int declStart;
        }

        /// <summary>源文件里每一条静态 import / export-from，按出现顺序。</summary>
        public static List<ImportDeclaration> KitImportDeclarations(string src)
        {
            var text = src ?? "";
            var code = MaskComments(text);
            var outList = new List<ImportDeclaration>();
            foreach (Match m in DeclRe.Matches(code))
            {
                var declaration = m.Groups[1].Value;
                int prefix = m.Groups[0].Value.Length - declaration.Length;
                int declStart = m.Index + prefix;
                var quote = m.Groups[2].Value;
                var specifier = m.Groups[3].Value;
                int from = declaration.LastIndexOf(" from ", StringComparison.Ordinal);
                if (from < 0) continue;
                int at = declaration.IndexOf(quote[0], from);
                if (at < 0) continue;
                outList.Add(new ImportDeclaration
                {
                    specifier = specifier,
                    specStart = declStart + at + 1,
                    quote = quote,
                    declaration = declaration,
                    declStart = declStart,
                });
            }
            return outList;
        }

        /// <summary>动态 import(…) 的位置（specifier 是表达式，无法静态检查）。</summary>
        public static List<int> KitDynamicImports(string src)
        {
            var code = MaskComments(src ?? "");
            var outList = new List<int>();
            foreach (Match m in DynamicImportRe.Matches(code))
                outList.Add(m.Index + (m.Groups[0].Value.StartsWith("import", StringComparison.Ordinal) ? 0 : 1));
            return outList;
        }

        /// <summary>require(…) 调用的位置。</summary>
        public static List<int> KitRequireCalls(string src)
        {
            var code = MaskComments(src ?? "");
            var outList = new List<int>();
            foreach (Match m in RequireRe.Matches(code))
                outList.Add(m.Index + (m.Groups[0].Value.StartsWith("require", StringComparison.Ordinal) ? 0 : 1));
            return outList;
        }

        /// <summary>一条 import 问题：机器可读 code + 中文 reason。</summary>
        public sealed class ImportIssue
        {
            public string code;
            public string reason;
        }

        /// <summary>一个源文件的 import 问题（校验器与加载器同一份裁决）。</summary>
        public static List<ImportIssue> KitImportIssues(string src, List<ImportDeclaration> decls = null,
            Dictionary<string, string> targets = null, Func<string> allowedText = null, bool allowRelative = true)
        {
            var targetsUse = targets ?? KIT_IMPORT_TARGETS;
            var allowedUse = allowedText ?? KitImportAllowedText;
            var outList = new List<ImportIssue>();

            if (KitDynamicImports(src).Count > 0)
            {
                outList.Add(new ImportIssue
                {
                    code = "KIT_IMPORT",
                    reason = "禁止动态 import()：它无法被双端静态解析（服务端按真实路径、浏览器按 URL），只允许写在文件顶部的静态 import；白名单："
                        + allowedUse(),
                });
            }
            if (KitRequireCalls(src).Count > 0)
            {
                outList.Add(new ImportIssue
                {
                    code = "KIT_IMPORT",
                    reason = "禁止 require()：kit 两端都按 ES 模块加载（服务端 import()、浏览器 import），CommonJS 在两端都不存在；白名单："
                        + allowedUse(),
                });
            }
            foreach (var d in decls ?? KitImportDeclarations(src))
            {
                if (targetsUse.ContainsKey(d.specifier)) continue;
                if (allowRelative && IsPackRelativeSpecifier(d.specifier)) continue;
                outList.Add(new ImportIssue
                {
                    code = "KIT_IMPORT",
                    reason = "import \"" + d.specifier + "\" 不在白名单里："
                        + KitImportUnavailableReason(d.specifier, allowedUse, allowRelative),
                });
            }
            return outList;
        }

        /// <summary>为什么一个 specifier 被拒（每条分支都以「能写什么」收尾）。</summary>
        public static string KitImportUnavailableReason(string specifier, Func<string> allowedText = null, bool allowRelative = true)
        {
            var s = specifier ?? "";
            var allowedUse = allowedText ?? KitImportAllowedText;
            var allowed = "白名单：" + allowedUse();
            var allowedBoth = allowed + "；" + kitImportRelativeText;

            if (s.StartsWith("..", StringComparison.Ordinal) || s.Contains("/../") || s == "..")
                return "相对路径（含 \"..\"）无法同时在服务端与浏览器成立，且路径穿越一律拒绝；" + allowedBoth;

            if (s.StartsWith("./", StringComparison.Ordinal))
            {
                if (!allowRelative)
                {
                    return "包相对路径 " + JsonQuote(s) + " 在**战斗逻辑模块**里不成立：服务端把这类模块当 data: URL 加载，而 data: 没有目录，相对路径无从解析；"
                        + "战斗内容层的辅助函数请走 @battle/（与官方 content/bonds/*.js 用的同一份）与 @sim/；白名单：" + allowedUse();
                }
                foreach (var seg in s.Split('/'))
                {
                    if (seg == "..")
                        return "包相对路径不得含 \"..\" 段：\"..\" 会走出 kits/，而浏览器的 URL 里没有 \"kits/\" 这一层可以退回来，两端必然指向不同文件；" + allowedBoth;
                }
                if (s.IndexOf('%') >= 0)
                    return "包相对路径不得含 \"%\"：百分号编码（如 %2e%2e）会在解析后变成 \"..\"，一律拒绝；" + allowedBoth;
                if (s.IndexOf('\\') >= 0)
                    return "包相对路径不得用反斜杠（工程路径一律 \"/\"）；" + allowedBoth;
                if (s.IndexOf('?') >= 0 || s.IndexOf('#') >= 0)
                    return "包相对路径不得带查询串或片段（\"?\" / \"#\"）：它们不是文件名的一部分；" + allowedBoth;
                if (s.EndsWith(".mjs", StringComparison.Ordinal) || s.EndsWith(".cjs", StringComparison.Ordinal)
                    || s.EndsWith(".css", StringComparison.Ordinal) || s.EndsWith(".json", StringComparison.Ordinal))
                    return "包相对 import 只支持 .js（浏览器把那一段 URL 当 ES 模块取）；" + allowedBoth;
                if (!s.EndsWith(".js", StringComparison.Ordinal))
                    return "包相对路径必须以 \".js\" 结尾（写全扩展名）；" + allowedBoth;
                return "不是可用的包相对路径：必须以 \"./\" 开头、没有空段、逐段可拼成 kits/ 下的一个 .js；" + allowedBoth;
            }

            if (s.StartsWith(".", StringComparison.Ordinal))
                return "相对路径无法同时在服务端与浏览器成立（只有 \"./…\" 这种向下的包相对形式可以，见 §28.18）；" + allowedBoth;
            if (s.StartsWith("/", StringComparison.Ordinal))
                return "绝对路径无法同时在服务端与浏览器成立；" + allowedBoth;
            if (HasPrefix(s, KNOWN_IMPORT_PREFIXES))
            {
                int slash = s.IndexOf('/');
                return "模块名 \"" + (slash < 0 ? s : s.Substring(slash + 1)) + "\" 未开放（前缀合法，但这个文件不在白名单里）；" + allowedBoth;
            }
            if (s.StartsWith("@", StringComparison.Ordinal))
            {
                int slash = s.IndexOf('/');
                // JS: s.slice(0, s.indexOf('/') + 1 || undefined) —— 没有 "/" 时 end 是 undefined，等于整串。
                var head = slash < 0 ? s : s.Substring(0, slash + 1);
                return "未知前缀 \"" + head + "\"；" + allowedBoth;
            }
            return "裸模块名 \"" + s + "\" 未开放（只能 import 引擎给出的 SDK 与那几个纯函数模块）；" + allowedBoth;
        }

        /// <summary>JSON.stringify 的字符串那一半（转义规则与 JSON 相同）。</summary>
        static string JsonQuote(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char ch in s)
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

        /// <summary>一个 specifier 的白名单文件，或 null。</summary>
        public static string KitImportTarget(string specifier)
        {
            return specifier != null && KIT_IMPORT_TARGETS.TryGetValue(specifier, out var file) ? file : null;
        }

        /// <summary>浏览器需要的 import map（按前缀，一份子树一条）。</summary>
        public static Dictionary<string, string> KitImportMap()
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var prefix in KNOWN_IMPORT_PREFIXES)
            {
                (string specifier, string file) first = default;
                bool found = false;
                foreach (var e in KIT_IMPORT_FILES)
                {
                    if (e.specifier.StartsWith(prefix, StringComparison.Ordinal)) { first = e; found = true; break; }
                }
                if (!found) continue;
                var tail = first.specifier.Substring(prefix.Length);
                map[prefix] = KitImportBrowserUrl(first.file.Substring(0, first.file.Length - tail.Length));
            }
            return map;
        }

        /// <summary>白名单模块在浏览器侧的 URL（/sim/ 挂载，只服务 .js）。</summary>
        public static string KitImportBrowserUrl(string file)
        {
            var s = file ?? "";
            const string Prefix = "server/sim/";
            return "/" + (s.StartsWith(Prefix, StringComparison.Ordinal) ? "sim/" + s.Substring(Prefix.Length) : s);
        }

        /// <summary>JS 的 slice(start, end)：负下标从尾部算，end &lt; start 时为空串。</summary>
        static string Slice(string s, int start, int end)
        {
            if (start < 0) start = Math.Max(s.Length + start, 0);
            if (end < 0) end = s.Length + end;
            if (start > s.Length) start = s.Length;
            if (end > s.Length) end = s.Length;
            if (end < start) end = start;
            return s.Substring(start, end - start);
        }

        /// <summary>
        /// 服务端导入前的窄重写：命中白名单的 specifier 换成 urlOf(file)；被接受的包相对 specifier 换成
        /// resolveRelative(specifier)；其余字节原样保留。解析不出 URL（null 或空串）的一律不动，留给加载器报错。
        /// </summary>
        public static string RewriteKitImports(string src, Func<string, string> urlOf,
            Dictionary<string, string> targets = null, Func<string, string> resolveRelative = null)
        {
            var text = src ?? "";
            var targetsUse = targets ?? KIT_IMPORT_TARGETS;
            var decls = KitImportDeclarations(text);
            if (decls.Count == 0) return text;
            var sb = new StringBuilder(text.Length + 64);
            int at = 0;
            foreach (var d in decls)
            {
                string url = null;
                // JS 用 `file ? …` 判真值：空串的白名单条目会落到相对路径那一支。
                if (targetsUse.TryGetValue(d.specifier, out var file) && !string.IsNullOrEmpty(file)) url = urlOf(file);
                else if (resolveRelative != null && IsPackRelativeSpecifier(d.specifier)) url = resolveRelative(d.specifier);
                if (string.IsNullOrEmpty(url)) continue;
                sb.Append(Slice(text, at, d.specStart)).Append(url);
                at = d.specStart + d.specifier.Length;
            }
            return sb.Append(Slice(text, at, text.Length)).ToString();
        }
    }
}
