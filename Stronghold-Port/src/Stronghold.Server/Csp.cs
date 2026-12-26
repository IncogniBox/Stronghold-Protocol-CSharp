using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/http/csp.js`：被服务页面的站点 CSP（DESIGN §34.11）。只给 import map 生成哈希，绝不哈希任意内联脚本；
    /// Worker / UI 的策略各自独立。`worker-src 'self'` 是素材 service worker（/sw.js），`blob:` 留给页面自己建
    /// worker（模拟 Worker）。远端 Worker 源永不加入。
    ///
    /// CDN 源（`SP_CDN_BASE` / `SP_ASSET_CDN` / `SP_WORKSHOP_CDN`）只进**被动**资源类型（img / media / font / connect）：
    /// 进 `script-src` 等于让一个被污染的 CDN 能跑代码，正是这条策略要防的。清洗过的绝对 `http(s)` URL 之外的
    /// 任何值（未设、空、`ftp:`、手滑）都是 null，策略回落到干净安装今天的逐字单。
    /// </summary>
    internal static class Csp
    {
        /// <summary>`SIM_WORKER_CSP`：模拟 Worker 自己的策略（SES 的 `unsafe-eval` 只属于那一页）。</summary>
        public const string SimWorker = "default-src 'none'; script-src 'self' 'unsafe-eval'; connect-src 'none'";

        /// <summary>被读 import map 的页面（`public/` 下；不存在的跳过 —— 干净安装只有 index.html）。</summary>
        static readonly string[] HtmlFiles =
        {
            "index.html", "studio/index.html", "studio/console.html", "dev/game-mock.html",
            "dev/render-demo.html", "dev/battle-perf.html", "dev/uikit.html",
        };

        static readonly Regex ImportMapRe = new Regex(
            "<script\\s+type=[\"']importmap[\"']\\s*>([\\s\\S]*?)</script>", RegexOptions.Compiled);

        /// <summary>`assetCdnOrigin(base)`：干净的绝对 `http(s)` URL 才给 origin，其余一律 null。</summary>
        public static string AssetCdnOrigin(string baseUrl)
        {
            if (string.IsNullOrWhiteSpace(baseUrl)) return null;
            if (!Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out var uri)) return null;
            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return null;
            return uri.GetLeftPart(UriPartial.Authority);
        }

        /// <summary>
        /// `siteCsp(publicDir, cdnBase, workshopBase)`：完整策略串。`cdnBase` 与 JS 同一条（
        /// `process.env.SP_CDN_BASE || process.env.SP_ASSET_CDN`，由调用方算好传进来）。
        /// </summary>
        public static string Site(string publicDir, string cdnBase, string workshopBase)
        {
            var hashes = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var rel in HtmlFiles)
            {
                string html;
                try { html = File.ReadAllText(Path.Combine(publicDir, rel)); }
                catch { continue; }
                foreach (Match m in ImportMapRe.Matches(html))
                {
                    string tag = "'sha256-" + Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(m.Groups[1].Value))) + "'";
                    if (seen.Add(tag)) hashes.Add(tag);
                }
            }

            var origins = new List<string>();
            foreach (var origin in new[]
            {
                AssetCdnOrigin(cdnBase),
                AssetCdnOrigin(Environment.GetEnvironmentVariable("SP_ASSET_CDN")),
                AssetCdnOrigin(workshopBase),
            })
            {
                if (origin != null && !origins.Contains(origin)) origins.Add(origin);
            }
            string cdn = origins.Count > 0 ? " " + string.Join(" ", origins) : "";

            string scriptSrc = "script-src 'self'" + (hashes.Count > 0 ? " " + string.Join(" ", hashes) : "");
            string fontSrc = $"font-src 'self' https://fonts.gstatic.com{cdn};";
            string imgSrc = $"img-src 'self' data: blob:{cdn};";
            string mediaSrc = $"media-src 'self' blob:{cdn};";
            string connectSrc = $"connect-src 'self'{cdn};";
            return $"default-src 'self'; {scriptSrc}; style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; "
                + $"{fontSrc} {imgSrc} {mediaSrc} {connectSrc} worker-src 'self' blob:; frame-src 'self'; object-src 'none'; base-uri 'none'";
        }
    }
}
