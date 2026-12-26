using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/assetPack.js`：「大型资源」备用源的**同源代理**（`GET /asset-pack/&lt;file&gt;`）。
    ///
    /// 页面的 CSP 是 `connect-src 'self'`，跨域请求根本发不出去；GitHub Release 的下载天生跨域。所以客户端只跟自己
    /// 同源说话，跨域那一跳由服务端去走：按 `data/asset-pack.json` 声明的源**按序回退**取字节，再流式转发。
    ///
    /// 三条 SSRF 约束：
    ///   1. **文件名白名单**：`&lt;file&gt;` 必须逐字等于某个 `groups[].file`，否则 404（不泄漏配置细节）；
    ///   2. **前缀锚定**：候选源一律由 `releaseBase` / `mirrors[]` 的前缀拼出来，且拼出来的 URL 必须仍以那个前缀
    ///      开头；前缀必须是干净的 http(s) URL（禁 `..`、userinfo、反斜杠 / 空白 / 控制字符），不合格的源被拒并记理由；
    ///   3. **超时 + 体积上限 + 限流**：上游 15 秒无数据即断；响应体按该组声明的 `bytes` × 1.2 封顶；
    ///      端点按客户端地址限流（每秒 1、突发 2）。
    ///
    /// 其余：没有配置（文件不在 / `groups` 为空）⇒ 404；只读（GET / HEAD）；全失败 ⇒ 502 并逐源点名。
    /// </summary>
    internal sealed class AssetPack
    {
        public const string Prefix = "/asset-pack/";
        const string ConfigRel = "data/asset-pack.json";
        const double MaxFactor = 1.2;
        const int IdleTimeoutMs = 15_000;
        const double RatePerSec = 1;
        const int RateBurst = 2;

        sealed class Bucket
        {
            public double Tokens;
            public double At;
        }

        readonly string _appDir;
        readonly object _gate = new object();
        readonly Dictionary<string, Bucket> _buckets = new Dictionary<string, Bucket>(StringComparer.Ordinal);
        static readonly HttpClient Http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true })
        {
            Timeout = Timeout.InfiniteTimeSpan,
        };

        public AssetPack(string appDir) => _appDir = appDir;

        // ---- 配置 / 判据（`assetPack.js` 的纯函数那一半）--------------------------------------------

        /// <summary>`readPackConfig`：文件不在 / 不是对象 / `groups` 为空都算「未配置」⇒ null（端点因此 404）。</summary>
        Dictionary<string, object> ReadConfig()
        {
            string path = Path.Combine(_appDir, ConfigRel.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(path)) return null;
            try
            {
                var doc = Stronghold.Sim.Json.Parse(File.ReadAllText(path)) as Dictionary<string, object>;
                if (doc == null) return null;
                if (!(doc.TryGetValue("groups", out var rawGroups) && rawGroups is List<object> groups) || groups.Count == 0) return null;
                return doc;
            }
            catch { return null; }
        }

        /// <summary>`fileGroup`：文件名必须**逐字**等于某个组声明的 `file`。</summary>
        static Dictionary<string, object> FileGroup(Dictionary<string, object> config, string file)
        {
            if (config == null || string.IsNullOrEmpty(file)) return null;
            if (!(config.TryGetValue("groups", out var raw) && raw is List<object> groups)) return null;
            foreach (var item in groups)
            {
                if (item is Dictionary<string, object> group
                    && group.TryGetValue("file", out var rawFile) && rawFile is string name && name == file)
                    return group;
            }
            return null;
        }

        static readonly Regex SchemeRe = new Regex("^[A-Za-z][A-Za-z0-9+.-]*://[^/]*", RegexOptions.Compiled);
        static readonly Regex DotSegRe = new Regex("(?:^|/)\\.\\.?(?:/|$)");
        static readonly Regex BadCharsRe = new Regex("[\\\\\\s\\x00-\\x1f]");

        /// <summary>`prefixProblem`：null = 可以用，否则是拒绝理由。</summary>
        public static string PrefixProblem(string prefix)
        {
            if (string.IsNullOrEmpty(prefix)) return "empty";
            if (BadCharsRe.IsMatch(prefix)) return "contains a backslash, whitespace or a control character";
            string afterAuthority = SchemeRe.Replace(prefix, "");
            if (DotSegRe.IsMatch(afterAuthority)) return "has a \".\" or \"..\" segment";
            if (!Uri.TryCreate(prefix, UriKind.Absolute, out var uri)) return "not an absolute URL";
            if (uri.Scheme != "http" && uri.Scheme != "https") return $"scheme {uri.Scheme}: is not http(s)";
            if (!string.IsNullOrEmpty(uri.UserInfo)) return "carries userinfo (user@host)";
            if (string.IsNullOrEmpty(uri.Host)) return "has no host";
            return null;
        }

        /// <summary>`upstreamCandidates`：`&lt;releaseBase&gt;/&lt;tag&gt;/&lt;file&gt;` → 每个 mirror 前缀 + `&lt;file&gt;`。</summary>
        public static List<(string Url, string Source, string Reason)> UpstreamCandidates(Dictionary<string, object> config, string file)
        {
            var output = new List<(string, string, string)>();
            void Add(string prefix, string source)
            {
                if (string.IsNullOrEmpty(prefix)) return;
                string problem = PrefixProblem(prefix);
                if (problem != null) { output.Add((prefix, source, problem)); return; }
                string trimmed = prefix.TrimEnd('/');
                string url = trimmed + "/" + file;
                bool anchored;
                try
                {
                    string baseNormalized = new Uri(trimmed).GetLeftPart(UriPartial.Path).TrimEnd('/');
                    string urlNormalized = new Uri(url).GetLeftPart(UriPartial.Path);
                    anchored = urlNormalized.StartsWith(baseNormalized + "/", StringComparison.Ordinal);
                }
                catch { anchored = false; }
                if (!anchored) { output.Add((url, source, "the built URL does not start with the declared prefix")); return; }
                output.Add((url, source, null));
            }
            string basePrefix = config.TryGetValue("releaseBase", out var rawBase) && rawBase is string b ? b.TrimEnd('/') : "";
            string tag = config.TryGetValue("tag", out var rawTag) && rawTag is string t ? t.Trim() : "";
            if (basePrefix.Length > 0 && tag.Length > 0) Add(basePrefix + "/" + tag, "releaseBase");
            if (config.TryGetValue("mirrors", out var rawMirrors) && rawMirrors is List<object> mirrors)
                foreach (var mirror in mirrors) Add(mirror as string ?? "", "mirror");
            return output;
        }

        /// <summary>`nameProblem`：单段、无分隔符、无点名前缀。</summary>
        static string NameProblem(string file)
        {
            if (string.IsNullOrEmpty(file)) return "missing";
            if (file.IndexOf('/') >= 0 || file.IndexOf('\\') >= 0) return "a path separator";
            if (file == "." || file == ".." || file.StartsWith(".", StringComparison.Ordinal)) return "a dot name";
            return null;
        }

        // ---- 端点 ---------------------------------------------------------------------------------

        public bool Owns(HttpContext ctx) => ctx.Request.Path.Value is string path
            && path.StartsWith(Prefix, StringComparison.Ordinal);

        public async Task ServeAsync(HttpContext ctx)
        {
            var res = ctx.Response;
            string rawPath = ctx.Request.Path.Value ?? "";
            string file = rawPath.Substring(Prefix.Length);

            if (!HttpMethods.IsGet(ctx.Request.Method) && !HttpMethods.IsHead(ctx.Request.Method))
            {
                res.StatusCode = StatusCodes.Status405MethodNotAllowed;
                return;
            }
            if (!Admit(ctx))
            {
                res.Headers["Retry-After"] = "1";
                await SendJsonAsync(ctx, 429, new Dictionary<string, object> { ["error"] = "RATE" });
                return;
            }
            string bad = NameProblem(file);
            if (bad != null)
            {
                Console.Error.WriteLine($"[素材包] 拒绝的请求（文件名 {bad}）：{(file.Length > 80 ? file.Substring(0, 80) : file)}");
                await SendJsonAsync(ctx, 404, new Dictionary<string, object> { ["error"] = "NOT_FOUND" });
                return;
            }
            var config = ReadConfig();
            if (config == null)
            {
                await SendJsonAsync(ctx, 404, new Dictionary<string, object> { ["error"] = "NOT_CONFIGURED" });
                return;
            }
            var group = FileGroup(config, file);
            if (group == null)
            {
                Console.Error.WriteLine($"[素材包] 未声明的包名：{file}");
                await SendJsonAsync(ctx, 404, new Dictionary<string, object> { ["error"] = "NOT_FOUND" });
                return;
            }
            double declaredBytes = group.TryGetValue("bytes", out var rawBytes) && rawBytes is double number ? number : 0;
            long cap = (long)Math.Ceiling(declaredBytes * MaxFactor);
            var tried = new List<object>();
            foreach (var candidate in UpstreamCandidates(config, file))
            {
                if (candidate.Reason != null)
                {
                    tried.Add(new Dictionary<string, object>
                    {
                        ["source"] = candidate.Source, ["url"] = candidate.Url, ["reason"] = candidate.Reason,
                    });
                    continue;
                }
                var outcome = await PullAsync(ctx, candidate.Url, cap);
                if (outcome.Ok) return;
                // 已经开始回了（`Content-Length` 已发出）：只能断流，不能换源 —— 与 JS 的 `res.destroy()` 同义。
                if (res.HasStarted) return;
                tried.Add(new Dictionary<string, object>
                {
                    ["source"] = candidate.Source, ["url"] = candidate.Url, ["reason"] = outcome.Reason,
                });
            }
            if (res.HasStarted) return;
            Console.Error.WriteLine($"[素材包] {file} 的每个源都失败："
                + string.Join("；", tried.Select(x => ((Dictionary<string, object>)x)["url"] + " → " + ((Dictionary<string, object>)x)["reason"])));
            await SendJsonAsync(ctx, 502, new Dictionary<string, object>
            {
                ["error"] = "UPSTREAM_FAILED",
                ["file"] = file,
                ["tried"] = tried.Count > 0 ? tried : new List<object>
                {
                    new Dictionary<string, object>
                    {
                        ["source"] = "none", ["url"] = "", ["reason"] = "no source is declared",
                    },
                },
            });
        }

        bool Admit(HttpContext ctx)
        {
            string key = ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            double now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            lock (_gate)
            {
                if (!_buckets.TryGetValue(key, out var bucket))
                {
                    bucket = new Bucket { Tokens = RateBurst, At = now };
                    _buckets[key] = bucket;
                }
                bucket.Tokens = Math.Min(RateBurst, bucket.Tokens + (now - bucket.At) / 1000.0 * RatePerSec);
                bucket.At = now;
                if (bucket.Tokens < 1) return false;
                bucket.Tokens -= 1;
                if (_buckets.Count > 64)
                    foreach (var stale in _buckets.Where(kv => now - kv.Value.At > 60_000).Select(kv => kv.Key).ToList())
                        _buckets.Remove(stale);
                return true;
            }
        }

        async Task<(bool Ok, string Reason)> PullAsync(HttpContext ctx, string url, long cap)
        {
            var res = ctx.Response;
            using var overall = new CancellationTokenSource();
            try
            {
                using var request = new HttpRequestMessage(HttpMethods.IsHead(ctx.Request.Method) ? HttpMethod.Head : HttpMethod.Get, url);
                using var headerTimeout = CancellationTokenSource.CreateLinkedTokenSource(overall.Token, ctx.RequestAborted);
                headerTimeout.CancelAfter(IdleTimeoutMs);
                using var up = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, headerTimeout.Token);
                if (!up.IsSuccessStatusCode)
                    return (false, "HTTP " + (int)up.StatusCode);
                long declared = up.Content.Headers.ContentLength ?? 0;
                if (declared > cap) return (false, $"{declared} bytes declared, over the {cap} byte cap");
                res.StatusCode = 200;
                res.ContentType = "application/zip";
                res.Headers.CacheControl = "no-store";
                if (declared > 0) res.ContentLength = declared;
                if (HttpMethods.IsHead(ctx.Request.Method)) return (true, null);
                await using var stream = await up.Content.ReadAsStreamAsync(headerTimeout.Token);
                var buffer = new byte[81920];
                long received = 0;
                while (true)
                {
                    using var readTimeout = CancellationTokenSource.CreateLinkedTokenSource(overall.Token, ctx.RequestAborted);
                    readTimeout.CancelAfter(IdleTimeoutMs);
                    int read;
                    try { read = await stream.ReadAsync(buffer, 0, buffer.Length, readTimeout.Token); }
                    catch (OperationCanceledException) { return (false, $"idle for {IdleTimeoutMs} ms"); }
                    if (read <= 0) break;
                    received += read;
                    if (received > cap)
                    {
                        Console.Error.WriteLine($"[素材包] 上游 {url} 超过声明的体积上限 {cap} 字节，已断流");
                        return (false, $"streamed past the {cap} byte cap");
                    }
                    await res.Body.WriteAsync(buffer, 0, read, ctx.RequestAborted);
                }
                return (true, null);
            }
            catch (OperationCanceledException) { return (false, $"idle for {IdleTimeoutMs} ms"); }
            catch (Exception e) { return (false, e.Message); }
        }

        static async Task SendJsonAsync(HttpContext ctx, int status, Dictionary<string, object> body)
        {
            var bytes = Encoding.UTF8.GetBytes(Wire.Stringify(body));
            ctx.Response.StatusCode = status;
            ctx.Response.ContentType = "application/json; charset=utf-8";
            ctx.Response.Headers.CacheControl = "no-store";
            ctx.Response.ContentLength = bytes.Length;
            if (!HttpMethods.IsHead(ctx.Request.Method))
                await ctx.Response.Body.WriteAsync(bytes, 0, bytes.Length);
        }
    }
}
