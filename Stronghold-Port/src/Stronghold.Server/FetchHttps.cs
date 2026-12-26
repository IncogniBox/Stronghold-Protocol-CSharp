using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/plugins/install.js InstallError`：带码的安装 / 目录抓取失败（状态码由码决定，部署处转成 StudioError）。
    /// </summary>
    internal sealed class InstallError : Exception
    {
        public readonly string Code;
        public readonly int Status;
        public readonly Dictionary<string, object> Params;

        public InstallError(string code, string detail = "", Dictionary<string, object> parms = null, int status = 0)
            : base(string.IsNullOrEmpty(detail) ? code : detail)
        {
            Code = code;
            Params = parms ?? new Dictionary<string, object>(StringComparer.Ordinal);
            Status = status != 0 ? status : StatusOf(code);
        }

        static int StatusOf(string code)
        {
            switch (code)
            {
                case "PLUGIN_CATALOG_SIZE":
                case "PLUGIN_INSTALL_SIZE":
                    return 413;
                case "PLUGIN_CATALOG_FETCH":
                case "PLUGIN_INSTALL_TIMEOUT":
                case "PLUGIN_INSTALL_FETCH":
                case "PLUGIN_INSTALL_REDIRECT":
                    return 502;
                case "PLUGIN_INSTALL_HASH":
                case "PLUGIN_INSTALL_ZIP":
                case "PLUGIN_INSTALL_CHECK":
                    return 422;
                case "PLUGIN_INSTALL_EXISTS":
                    return 409;
                default:
                    return 400;
            }
        }
    }

    /// <summary>
    /// `server/plugins/install.js fetchHttps`：**只**取一个公共 https 地址（目录文档或插件 zip）。
    ///
    /// 判据：`isCatalogUrl` 语法；https、无 user/password、端口 443；主机不是回环 / 私网 / 链路本地 / `.local` /
    /// `localhost` / 数字写法的 IPv4；每跳都重新判。DNS 结果**先分类再连接**（`pinningLookup`）：连接回调只连
    /// 已经判过的地址。重定向手动跟（最多 5 跳），体积上限与超时与原版相同。
    /// `SP_PLUGIN_DOWNLOAD_ALLOW` / `plugins/config.json` 的 `allowDownloadHosts` 允许非公网主机（运营商白名单）。
    /// 测试镜像：`NODE_TLS_REJECT_UNAUTHORIZED=0` 时不校验证书（与 Node 同名环境变量）。
    /// </summary>
    internal static class FetchHttps
    {
        public const int CATALOG_FETCH_TIMEOUT_MS = 20 * 1000;
        public const int ZIP_FETCH_TIMEOUT_MS = 60 * 1000;
        public const int MAX_REDIRECTS = 5;
        public const string PublicRefusal = "only a public https address on port 443, with no user or password, is accepted";

        sealed class NonPublicAddressException : Exception
        {
            public NonPublicAddressException() : base("refusing a non-public address") { }
        }

        sealed class Codes
        {
            public string url, size, timeout, fetch, redirect;
        }

        static Codes CodesFor(string kind)
            => kind == "catalog"
                ? new Codes
                {
                    url = "PLUGIN_CATALOG_URL", size = "PLUGIN_CATALOG_SIZE",
                    timeout = "PLUGIN_CATALOG_FETCH", fetch = "PLUGIN_CATALOG_FETCH", redirect = "PLUGIN_CATALOG_FETCH",
                }
                : new Codes
                {
                    url = "PLUGIN_INSTALL_URL", size = "PLUGIN_INSTALL_SIZE", timeout = "PLUGIN_INSTALL_TIMEOUT",
                    fetch = "PLUGIN_INSTALL_FETCH", redirect = "PLUGIN_INSTALL_REDIRECT",
                };

        // ---- 地址判据（install.js 的纯函数那一半） -------------------------------------------------------

        static string BareHost(string hostname)
        {
            string h = hostname ?? "";
            if (h.EndsWith(".", StringComparison.Ordinal)) h = h.Substring(0, h.Length - 1);
            var m = Regex.Match(h, "^\\[(.*)\\]$");
            return m.Success ? m.Groups[1].Value : h;
        }

        /// <summary>`isNonPublicAddress`：不是公网单播（读不出来也算）——所有 `::ffff:` 形式都拒。</summary>
        public static bool IsNonPublicAddress(string ip)
        {
            string bare = BareHost(ip);
            if (!IPAddress.TryParse(bare, out var addr)) return true;
            var b = addr.GetAddressBytes();
            if (addr.AddressFamily == AddressFamily.InterNetwork)
            {
                byte a0 = b[0], a1 = b[1], a2 = b[2];
                return a0 == 0 || a0 == 10 || a0 == 127
                    || (a0 == 100 && (a1 & 0xc0) == 64)
                    || (a0 == 169 && a1 == 254)
                    || (a0 == 172 && (a1 & 0xf0) == 16)
                    || (a0 == 192 && a1 == 0 && (a2 == 0 || a2 == 2))
                    || (a0 == 192 && a1 == 168)
                    || (a0 == 198 && (a1 & 0xfe) == 18)
                    || (a0 == 198 && a1 == 51 && a2 == 100)
                    || (a0 == 203 && a1 == 0 && a2 == 113)
                    || (a0 & 0xf0) == 224 || (a0 & 0xf0) == 240;
            }
            if (addr.AddressFamily != AddressFamily.InterNetworkV6) return true;
            if (b[10] == 0xff && b[11] == 0xff) return true;               // ::ffff:a.b.c.d
            byte v0 = b[0], v1 = b[1], v2 = b[2], v3 = b[3];
            bool allZero = true;
            for (int i = 0; i < 16; i++) if (b[i] != 0) { allZero = false; break; }
            if (allZero) return true;                                      // ::
            if (v0 == 0 && v1 == 0 && v2 == 0 && v3 == 0 && b[13] == 0 && b[14] == 0 && b[15] == 1) return true; // ::1
            if ((v0 & 0xfe) == 0xfc) return true;                          // fc00::/7
            if (v0 == 0xfe && (v1 & 0xc0) == 0x80) return true;            // fe80::/10
            if (v0 == 0xfe && (v1 & 0xc0) == 0xc0) return true;            // fec0::/10
            if (v0 == 0xff) return true;                                   // ff00::/8
            if (v0 == 0x20 && v1 == 0x01 && v2 == 0x0d && v3 == 0xb8) return true; // 2001:db8::/32
            if (v0 == 0x01 && v1 == 0x00) return true;                     // 100::/64
            if (v0 == 0x20 && v1 == 0x01 && v2 == 0 && v3 == 0) return true; // 2001::/32 (Teredo)
            if (v0 == 0x20 && v1 == 0x02) return true;                     // 2002::/16 (6to4)
            return false;
        }

        /// <summary>`readDownloadAllow`：环境变量 + `plugins/config.json` 的 `allowDownloadHosts`。</summary>
        public static List<string> ReadDownloadAllow(string pluginsDir)
        {
            var outp = new List<string>();
            string env = Environment.GetEnvironmentVariable("SP_PLUGIN_DOWNLOAD_ALLOW") ?? "";
            foreach (var part in env.Split(',')) if (part.Trim().Length > 0) outp.Add(part.Trim());
            if (pluginsDir == null) return outp;
            try
            {
                var doc = Json.Parse(File.ReadAllText(Path.Combine(pluginsDir, "config.json"))) as Dictionary<string, object>;
                if (doc != null && doc.TryGetValue("allowDownloadHosts", out var l) && l is List<object> list)
                    foreach (var item in list)
                        if (item is string s && s.Trim().Length > 0) outp.Add(s.Trim());
            }
            catch (Exception) { /* 没有文件 / 不是 JSON：安全表为空 */ }
            return outp;
        }

        /// <summary>`parseAllowEntry`：`host`、`host:port` 或 `[v6]` / `[v6]:port`；通配不匹配。</summary>
        static (string host, string port)? ParseAllowEntry(string entry)
        {
            string s = (entry ?? "").Trim();
            if (s.Length == 0 || Regex.IsMatch(s, "\\s") || s.Contains('*')) return null;
            var v6 = Regex.Match(s, "^\\[([0-9a-f:.]+)\\](?::(\\d{1,5}))?$", RegexOptions.IgnoreCase);
            if (v6.Success)
            {
                string p6 = v6.Groups[2].Success ? v6.Groups[2].Value : null;
                if (p6 != null)
                {
                    int n6 = int.Parse(p6, System.Globalization.CultureInfo.InvariantCulture);
                    if (n6 < 1 || n6 > 65535) return null;
                }
                return (v6.Groups[1].Value.ToLowerInvariant(), p6);
            }
            var hp = Regex.Match(s, "^([^\\[\\]]+):(\\d{1,5})$");
            if (hp.Success && !hp.Groups[1].Value.Contains(':'))
            {
                int port = int.Parse(hp.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
                if (port < 1 || port > 65535) return null;
                string h = hp.Groups[1].Value.ToLowerInvariant();
                if (h.EndsWith(".", StringComparison.Ordinal)) h = h.Substring(0, h.Length - 1);
                return (h, hp.Groups[2].Value);
            }
            if (s.Contains(':') || s.Contains('[') || s.Contains(']')) return null;
            string plain = s.ToLowerInvariant();
            if (plain.EndsWith(".", StringComparison.Ordinal)) plain = plain.Substring(0, plain.Length - 1);
            return (plain, null);
        }

        /// <summary>`hostAllowed`：白名单点名了主机（以及端口，若条目带端口）。</summary>
        public static bool HostAllowed(string hostname, string port, List<string> allow)
        {
            string host = BareHost(hostname).ToLowerInvariant();
            string p = string.IsNullOrEmpty(port) ? "443" : port;
            foreach (var entry in allow ?? new List<string>())
            {
                var parsed = ParseAllowEntry(entry);
                if (parsed.HasValue && parsed.Value.host == host && (parsed.Value.port == null || parsed.Value.port == p))
                    return true;
            }
            return false;
        }

        static readonly Regex NumericHost = new("^(?:\\d+|0x[0-9a-f]+)(?:\\.(?:\\d+|0x[0-9a-f]+))*$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static string HostOf(Uri u) => BareHost(u.Host);

        static string PortOf(Uri u)
            => u.IsDefaultPort ? "443" : u.Port.ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>`assertDownloadTarget`：null 不返回；不合格直接抛（重定向用 redirect 码）。</summary>
        static Uri AssertDownloadTarget(string target, Codes codes, bool redirect, List<string> allow)
        {
            string code = redirect ? codes.redirect : codes.url;
            string leftHttps = redirect ? "a redirect left https" : PublicRefusal;
            if (!Catalog.IsCatalogUrl(target)) throw new InstallError(code, leftHttps);
            if (!Uri.TryCreate(target, UriKind.Absolute, out var u)) throw new InstallError(code, leftHttps);
            if (u.Scheme != "https" || u.UserInfo.Length > 0) throw new InstallError(code, leftHttps);
            string host = HostOf(u);
            string port = PortOf(u);
            bool allowed = HostAllowed(host, port, allow);
            bool literal;
            if (IPAddress.TryParse(host, out _)) literal = IsNonPublicAddress(host);
            else
            {
                string lower = host.ToLowerInvariant();
                literal = lower == "localhost" || lower.EndsWith(".localhost", StringComparison.Ordinal)
                    || lower.EndsWith(".local", StringComparison.Ordinal) || NumericHost.IsMatch(host);
            }
            if (literal && !allowed)
                throw new InstallError(code, redirect ? "a redirect named a non-public address" : PublicRefusal);
            if (port != "443" && !allowed)
                throw new InstallError(code, redirect ? "a redirect left port 443" : PublicRefusal);
            return u;
        }

        // ---- 抓取 ----------------------------------------------------------------------------------------

        /// <summary>`fetchHttps(url, {kind, maxBytes, timeoutMs, pluginsDir})` → 正文。</summary>
        public static async Task<byte[]> GetAsync(string url, string kind, long maxBytes, string pluginsDir, int? timeoutMs = null)
        {
            var codes = CodesFor(kind);
            int wait = timeoutMs ?? (kind == "catalog" ? CATALOG_FETCH_TIMEOUT_MS : ZIP_FETCH_TIMEOUT_MS);
            var allow = ReadDownloadAllow(pluginsDir);
            if (!Catalog.IsCatalogUrl(url)) throw new InstallError(codes.url, PublicRefusal);

            using var cts = new CancellationTokenSource(wait);
            string current = url;
            for (int hop = 0; hop <= MAX_REDIRECTS; hop++)
            {
                bool redirect = hop > 0;
                var target = AssertDownloadTarget(current, codes, redirect, allow);
                using var handler = new SocketsHttpHandler
                {
                    AllowAutoRedirect = false,
                    UseProxy = false,
                    UseCookies = false,
                    AutomaticDecompression = DecompressionMethods.None,
                    ConnectCallback = ConnectPinned(allow),
                };
                if (Environment.GetEnvironmentVariable("NODE_TLS_REJECT_UNAUTHORIZED") == "0")
                    handler.SslOptions.RemoteCertificateValidationCallback = (a, b, c, d) => true;
                using var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
                using var req = new HttpRequestMessage(HttpMethod.Get, target);
                req.Headers.TryAddWithoutValidation("accept", "*/*");
                req.Headers.TryAddWithoutValidation("user-agent", "stronghold-protocol");

                HttpResponseMessage res;
                try
                {
                    res = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token);
                }
                catch (OperationCanceledException)
                {
                    throw new InstallError(codes.timeout, "timed out after " + wait + " ms");
                }
                catch (HttpRequestException e) when (IsNonPublic(e))
                {
                    throw new InstallError(redirect ? codes.redirect : codes.url,
                        redirect ? "a redirect named a non-public address" : PublicRefusal);
                }
                catch (HttpRequestException)
                {
                    throw new InstallError(codes.fetch, "the download failed");
                }

                using (res)
                {
                    int status = (int)res.StatusCode;
                    if (IsRedirect(status))
                    {
                        if (hop == MAX_REDIRECTS) throw new InstallError(codes.redirect, "more than " + MAX_REDIRECTS + " redirects");
                        var loc = res.Headers.Location;
                        if (loc == null) throw new InstallError(codes.redirect, "a redirect without a location");
                        try
                        {
                            current = new Uri(target, loc).AbsoluteUri;
                        }
                        catch (UriFormatException)
                        {
                            throw new InstallError(codes.redirect, "a redirect to an unreadable address");
                        }
                        continue;
                    }
                    if (status != 200)
                        throw new InstallError(codes.fetch, "HTTP " + status,
                            new Dictionary<string, object>(StringComparer.Ordinal) { ["status"] = (double)status });
                    return await ReadCappedAsync(res, maxBytes, codes, cts.Token);
                }
            }
            throw new InstallError(codes.redirect, "more than " + MAX_REDIRECTS + " redirects");
        }

        static bool IsRedirect(int status)
            => status == 301 || status == 302 || status == 303 || status == 307 || status == 308;

        static bool IsNonPublic(Exception e)
        {
            for (var x = e; x != null; x = x.InnerException)
                if (x is NonPublicAddressException) return true;
            return false;
        }

        /// <summary>`pinningLookup`：每个地址先分类，回调只连判过的地址。</summary>
        static Func<SocketsHttpConnectionContext, CancellationToken, ValueTask<Stream>> ConnectPinned(List<string> allow)
            => async (ctx, ct) =>
            {
                string host = BareHost(ctx.DnsEndPoint.Host);
                int port = ctx.DnsEndPoint.Port;
                IPAddress[] addresses;
                if (IPAddress.TryParse(host, out var literal)) addresses = new[] { literal };
                else
                {
                    // DNS 失败在 JS 里是普通下载失败（只有「解析结果为空」才按 ENONPUBLIC 拒）。
                    try { addresses = await Dns.GetHostAddressesAsync(host, ct); }
                    catch (Exception e) { throw new IOException("dns lookup failed", e); }
                }
                if (addresses.Length == 0) throw new NonPublicAddressException();
                if (!HostAllowed(host, port.ToString(System.Globalization.CultureInfo.InvariantCulture), allow))
                    foreach (var a in addresses)
                        if (IsNonPublicAddress(a.ToString())) throw new NonPublicAddressException();

                Exception last = null;
                foreach (var a in addresses)
                {
                    var socket = new Socket(a.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
                    try
                    {
                        await socket.ConnectAsync(new IPEndPoint(a, port), ct);
                        return new NetworkStream(socket, ownsSocket: true);
                    }
                    catch (Exception e)
                    {
                        last = e;
                        socket.Dispose();
                        if (ct.IsCancellationRequested) break;
                    }
                }
                throw last ?? new IOException("no address");
            };

        /// <summary>`readCapped`：超上限就停（不缓冲完整个响应）。</summary>
        static async Task<byte[]> ReadCappedAsync(HttpResponseMessage res, long maxBytes, Codes codes, CancellationToken ct)
        {
            long? len = res.Content.Headers.ContentLength;
            if (len.HasValue && len.Value > maxBytes)
                throw new InstallError(codes.size, "content-length " + len.Value + " is over the limit",
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["max"] = (double)maxBytes });
            using var ms = new MemoryStream();
            await using var stream = await res.Content.ReadAsStreamAsync(ct);
            var buf = new byte[81920];
            long n = 0;
            while (true)
            {
                int read;
                try { read = await stream.ReadAsync(buf, 0, buf.Length, ct); }
                catch (OperationCanceledException) { throw new InstallError(codes.timeout, "the download timed out"); }
                catch (HttpRequestException) { throw new InstallError(codes.fetch, "the download failed"); }
                if (read <= 0) break;
                n += read;
                if (n > maxBytes)
                    throw new InstallError(codes.size, "the download passed " + maxBytes + " bytes",
                        new Dictionary<string, object>(StringComparer.Ordinal) { ["max"] = (double)maxBytes });
                ms.Write(buf, 0, read);
            }
            return ms.ToArray();
        }
    }
}
