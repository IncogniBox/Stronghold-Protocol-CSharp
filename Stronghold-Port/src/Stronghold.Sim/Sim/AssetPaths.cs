// Stronghold.Sim / AssetPaths.cs
//
// 逐行移植自 shared/assetPaths.js：内容哈希路径段与流量分类。
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class AssetPaths
    {
        /// <summary>URL 里内容哈希的十六进制位数。</summary>
        public const int ASSET_HASH_HEX = 16;
        /// <summary>内容哈希段：`~` + 16 位小写十六进制。</summary>
        public static readonly Regex HASH_SEGMENT_RE = new Regex("^~([0-9a-f]{16})$", RegexOptions.CultureInvariant);
        /// <summary>首段可以是内容哈希的 URL 根。</summary>
        public static readonly string[] HASHED_ROOTS = { "/assets/", "/fonts/", "/media/" };
        /// <summary>流量分类（报告顺序）。</summary>
        public static readonly string[] TRAFFIC_CATEGORIES = { "assets", "audio", "code", "data", "other" };

        static readonly Regex PLUGIN_AUDIO = new Regex("\\.(?:mp3|ogg)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex HAS_EXT = new Regex("\\.[A-Za-z0-9]+$", RegexOptions.CultureInvariant);
        static readonly Regex JSON_EXT = new Regex("\\.json$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex CODE_EXT = new Regex("\\.(?:m?js|css|html?|map|webmanifest)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static string Str(object v)
        {
            if (v is string s) return s;
            if (v is double d) return GameLogicShared.JsNum(d);
            return v == null ? "" : v.ToString();
        }

        /// <summary>拆出内容哈希段。</summary>
        public static Dictionary<string, object> SplitHashedPath(object path)
        {
            var p = Str(path);
            foreach (var root in HASHED_ROOTS)
            {
                if (!p.StartsWith(root, StringComparison.Ordinal)) continue;
                int slash = p.IndexOf('/', root.Length);
                if (slash < 0) break;
                var m = HASH_SEGMENT_RE.Match(p.Substring(root.Length, slash - root.Length));
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["hash"] = m.Success ? m.Groups[1].Value : null,
                    ["path"] = m.Success ? root + p.Substring(slash + 1) : p,
                };
            }
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["hash"] = null, ["path"] = p };
        }

        /// <summary>在根之后插入内容哈希段。</summary>
        public static string HashedPath(object path, object hash)
        {
            var p = Str(path);
            if (!(hash is string hs) || !HASH_SEGMENT_RE.IsMatch("~" + hs)) return p;
            string root = null;
            foreach (var r in HASHED_ROOTS) if (p.StartsWith(r, StringComparison.Ordinal)) { root = r; break; }
            if (root == null || p.Length == root.Length) return p;
            if (SplitHashedPath(p)["hash"] != null) return p;
            return root + "~" + hs + "/" + p.Substring(root.Length);
        }

        /// <summary>去掉内容哈希段（非字符串原样返回）。</summary>
        public static object UnhashedUrl(object url)
            => url is string s ? SplitHashedPath(s)["path"] : url;

        /// <summary>请求路径的流量分类（不看内容哈希段）。</summary>
        public static string TrafficCategory(object path)
        {
            var p = (string)SplitHashedPath(path)["path"];
            if (p.StartsWith("/media/", StringComparison.Ordinal) || p.StartsWith("/assets/audio/", StringComparison.Ordinal))
                return "audio";
            if (p.StartsWith("/p/", StringComparison.Ordinal))
                return PLUGIN_AUDIO.IsMatch(p) || !HAS_EXT.IsMatch(p) ? "audio" : "assets";
            if (p.StartsWith("/assets/", StringComparison.Ordinal) || p.StartsWith("/fonts/", StringComparison.Ordinal)
                || p.StartsWith("/icons/", StringComparison.Ordinal)) return "assets";
            if (p.StartsWith("/packs/", StringComparison.Ordinal)) return JSON_EXT.IsMatch(p) ? "data" : "assets";
            if (p.StartsWith("/data/", StringComparison.Ordinal) || p.StartsWith("/i18n/", StringComparison.Ordinal)
                || JSON_EXT.IsMatch(p)) return "data";
            if (p == "/" || p.EndsWith("/", StringComparison.Ordinal) || CODE_EXT.IsMatch(p)
                || p.StartsWith("/vendor/", StringComparison.Ordinal) || p.StartsWith("/sim/", StringComparison.Ordinal)
                || p.StartsWith("/shared/", StringComparison.Ordinal)) return "code";
            return "other";
        }
    }
}
