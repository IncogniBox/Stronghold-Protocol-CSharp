// Stronghold.Sim / ForgeNotice.cs
//
// 逐行移植自原工程 shared/forgeNotice.js：Forge 编辑器写进每个 Option 的署名与使用声明 ——
// `_meta` 块（JSON spec）与文件头注释（kit 这种代码文件），以及两者的一行读数。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class ForgeNotice
    {
        /// <summary>写进 `_meta.source`，让野外捡到的文件能追回这个编辑器。</summary>
        public const string FORGE_SOURCE = "Stronghold-Protocol-Forge";
        /// <summary>`_meta` 形状的版本号。</summary>
        public const int FORGE_META_SCHEMA = 1;

        const string COPYRIGHT_ZH = "本 Option 的著作权归创建它的作者本人所有。创作者可自由分享、分发自己的 Option，并可通过其获得合理回报。";
        const string COPYRIGHT_EN = "This Option is the property of the author who created it. Creators may freely share and distribute their own Options and may reasonably profit from them.";
        const string ANTI_RESALE_ZH = "禁止未经授权从公开渠道收集他人 Option 并打包、转售或批量分发；转载、整合或二次分发他人 Option 必须保留原作者署名与来源信息。";
        const string ANTI_RESALE_EN = "No one may, without authorization, collect Options created by others from public sources and package, resell, or bulk-distribute them. Any redistribution must retain the original author's attribution and source information.";
        const string SCOPE_ZH = "本声明只针对 Option 创作内容，不改变本项目代码的 GPL-3.0-or-later 授权，也不附加任何限制。";

        /// <summary>Forge 写出的文件头标记。</summary>
        public const string FORGE_HEADER_TAG = "@forge";

        const string JS_WS_CHARS = " \t\n\v\f\r\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000\uFEFF";
        const string JS_WS = "[" + JS_WS_CHARS + "]";

        static readonly Regex HEADER_LINE_RE = new Regex("^//[ \t]*@forge[ \t]+[^\\r\\n]*", RegexOptions.Multiline | RegexOptions.CultureInvariant);
        static readonly Regex HEADER_PREFIX_RE = new Regex("^//[ \t]*", RegexOptions.CultureInvariant);
        static readonly Regex AUTHOR_RE = new Regex("(?:^|" + JS_WS + ")author=([\\s\\S]*)\\z", RegexOptions.CultureInvariant);
        static readonly Regex ISO_T_RE = new Regex("\\d{4}-\\d{2}-\\d{2}T", RegexOptions.CultureInvariant);

        static readonly object Undefined = new object();

        // ---- 小工具 ----

        static bool IsPlain(object v) => DataUtils.IsPlain(v);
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

        static string Clean(object v) => v is string s && JsTrim(s).Length > 0 ? JsTrim(s) : null;

        static string NowIso() => DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

        /// <summary>ISO-8601 时刻（手改坏的值读作「没有」，免得毒化下一次保存）。</summary>
        static bool IsIso(object v)
        {
            if (!(v is string s)) return false;
            if (!ISO_T_RE.IsMatch(s)) return false;
            return DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
        }

        // ---- 声明文本 ----

        /// <summary>完整声明（kit 的文件头注释、包的 README 都用它）。</summary>
        public static string ForgeNoticeText()
            => string.Join("\n\n", new[]
            {
                COPYRIGHT_ZH + "\n" + COPYRIGHT_EN,
                ANTI_RESALE_ZH + "\n" + ANTI_RESALE_EN,
                SCOPE_ZH,
            });

        // ---- _meta ----

        /// <summary>一个 Option 的 `_meta` 块（created 跨编辑保留）。</summary>
        public static Dictionary<string, object> ForgeMeta(Dictionary<string, object> opts = null)
        {
            var op = opts ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var prevRaw = op.TryGetValue("previous", out var pv) ? pv : null;
            Dictionary<string, object> prev = null;
            if (prevRaw is Dictionary<string, object> pr)
                prev = pr.TryGetValue("_meta", out var pm) && pm is Dictionary<string, object> pmd ? pmd : pr;
            prev = prev ?? new Dictionary<string, object>(StringComparer.Ordinal);

            string now = IsIso(op.TryGetValue("now", out var nv) ? nv : null) ? (string)Json.Get(op, "now") : NowIso();
            string author = Clean(op.TryGetValue("author", out var av) ? av : null)
                ?? Clean(Json.Get(prev, "author")) ?? "未署名 (anonymous)";
            string pack = Clean(op.TryGetValue("packId", out var pk) ? pk : null) ?? Clean(Json.Get(prev, "pack"));
            string created = IsIso(Json.Get(prev, "created")) ? (string)Json.Get(prev, "created") : now;
            return KitShared.M(
                "schema", (double)FORGE_META_SCHEMA,
                "source", FORGE_SOURCE,
                "author", author,
                "pack", pack,
                "created", created,
                "modified", now,
                "copyright", KitShared.M("zh", COPYRIGHT_ZH, "en", COPYRIGHT_EN),
                "antiResale", KitShared.M("zh", ANTI_RESALE_ZH, "en", ANTI_RESALE_EN),
                "scope", SCOPE_ZH);
        }

        /// <summary>带署名戳的 spec 副本（不改输入）。</summary>
        public static object WithForgeMeta(object spec, Dictionary<string, object> opts = null)
        {
            if (!IsPlain(spec)) return spec;
            var op = opts ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var specDict = (Dictionary<string, object>)spec;
            object previous = op.TryGetValue("previous", out var pv) && pv != null
                ? pv
                : (specDict.TryGetValue("_meta", out var sm) && sm != null ? sm : null);
            var merged = new Dictionary<string, object>(op, StringComparer.Ordinal) { ["previous"] = previous };
            var copy = new Dictionary<string, object>(specDict, StringComparer.Ordinal) { ["_meta"] = ForgeMeta(merged) };
            return copy;
        }

        // ---- 文件头 ----

        /// <summary>从文件文本里读 Forge 头；没有就 null。</summary>
        public static Dictionary<string, object> ParseForgeHeader(object source)
        {
            var text = source is string s ? s : "";
            var m = HEADER_LINE_RE.Match(text);
            if (!m.Success) return null;
            var rest = HEADER_PREFIX_RE.Replace(m.Value, "");
            rest = rest.Length <= FORGE_HEADER_TAG.Length ? "" : rest.Substring(FORGE_HEADER_TAG.Length);
            rest = JsTrim(rest);

            var named = AUTHOR_RE.Match(rest);
            var head = named.Success ? rest.Substring(0, named.Index) : rest;
            string Field(string key)
            {
                var re = new Regex("(?:^|" + JS_WS + ")" + key + "=([^" + JS_WS_CHARS + "]+)", RegexOptions.CultureInvariant);
                var hit = re.Match(head);
                return hit.Success ? hit.Groups[1].Value : null;
            }
            var created = Field("created");
            var modified = Field("modified");
            return KitShared.M(
                "created", IsIso(created) ? created : null,
                "modified", IsIso(modified) ? modified : null,
                "pack", Field("pack"),
                "source", Field("source"),
                "author", named.Success && JsTrim(named.Groups[1].Value).Length > 0 ? JsTrim(named.Groups[1].Value) : null);
        }

        /// <summary>这次保存的标记行（沿用上一次的 created）。</summary>
        static string ForgeHeaderLine(object previous, Dictionary<string, object> opts = null)
        {
            var op = opts ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var prev = ParseForgeHeader(previous);
            string now = IsIso(op.TryGetValue("now", out var nv) ? nv : null) ? (string)Json.Get(op, "now") : NowIso();
            string author = Clean(op.TryGetValue("author", out var av) ? av : null)
                ?? Clean(Get(prev, "author")) ?? "未署名 (anonymous)";
            string pack = Clean(op.TryGetValue("packId", out var pk) ? pk : null) ?? Clean(Get(prev, "pack"));
            string created = prev != null && IsIso(Get(prev, "created")) ? (string)Get(prev, "created") : now;
            var fields = new List<string> { "created=" + created, "modified=" + now };
            if (!string.IsNullOrEmpty(pack)) fields.Add("pack=" + pack);
            fields.Add("source=" + FORGE_SOURCE);
            fields.Add("author=" + author);
            return "// " + FORGE_HEADER_TAG + " " + string.Join(" ", fields);
        }

        /// <summary>完整的头部块：标记行 + 声明的 `//` 注释（末尾带换行）。</summary>
        public static string ForgeHeader(object previous, Dictionary<string, object> opts = null)
        {
            var prose = new List<string>();
            foreach (var line in ForgeNoticeText().Split('\n'))
                prose.Add(JsTrim(line).Length > 0 ? "// " + line : "//");
            var lines = new List<string>
            {
                ForgeHeaderLine(previous, opts),
                "//",
                "// 本文件由 Forge 工坊编辑器保存：署名与使用声明随文件一起分发（著作权声明见 README「著作权声明」）。",
                "//",
            };
            lines.AddRange(prose);
            lines.Add("");
            return string.Join("\n", lines);
        }

        /// <summary>幂等地盖文件头：已有标记就只刷新那一行，别的字节一律不动。</summary>
        public static string StampForgeHeader(object source, Dictionary<string, object> opts = null)
        {
            var op = opts ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var text = source is string s ? s : "";
            var onDisk = op.TryGetValue("previous", out var pv) && pv is string ps ? ps : "";
            var anchor = ParseForgeHeader(text) != null ? text : onDisk;
            if (ParseForgeHeader(text) == null)
                return ForgeHeader(anchor, op) + (text.Length > 0 ? "\n" + text : "");
            return HEADER_LINE_RE.Replace(text, _ => ForgeHeaderLine(anchor, op), 1);
        }

        /// <summary>编辑器显示的一行：谁做的、什么时候。</summary>
        public static string ForgeMetaLine(object spec)
        {
            var m = spec is Dictionary<string, object> sd && sd.TryGetValue("_meta", out var mv) && mv is Dictionary<string, object> md
                ? md : null;
            if (m == null) return "（这个 Option 还没有署名信息：在编辑器里保存一次即可写入）";
            return JsStr(Json.Get(m, "author")) + " · 创建 " + Slice10(JsStr(Json.Get(m, "created")))
                + " · 最近修改 " + Slice10(JsStr(Json.Get(m, "modified"))) + " · " + JsStr(Json.Get(m, "source"));
        }

        static string Slice10(string s) => s.Length <= 10 ? s : s.Substring(0, 10);
    }
}
