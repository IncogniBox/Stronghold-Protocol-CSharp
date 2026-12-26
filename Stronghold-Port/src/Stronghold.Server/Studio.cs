using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>`server/studio/paths.js`：工坊的页面与 API 的 URL，以及「这个路径是不是工坊的」。</summary>
    internal static class StudioPaths
    {
        /// <summary>页面。</summary>
        public const string Url = "/studio/";
        /// <summary>API。</summary>
        public const string Api = "/studio/api/";

        static readonly Regex MultiSlash = new("/{2,}", RegexOptions.Compiled);
        static readonly Regex BadPercent = new("%(?![0-9A-Fa-f]{2})", RegexOptions.Compiled);
        static readonly Regex AbsoluteUrlRe = new("^[a-z][a-z0-9+.-]*://", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>`decodeURIComponent`：非法的 `%` 序列在 JS 会抛（这里抛 <see cref="FormatException"/>）。</summary>
        internal static string DecodeComponent(string s)
        {
            if (BadPercent.IsMatch(s)) throw new FormatException("URI malformed");
            return Uri.UnescapeDataString(s);
        }

        /// <summary>
        /// 这个原始路径是不是工坊的（任何静态文件服务器会映射到 `public/studio/` 的拼写）：另一个大小写、双斜杠、
        /// 百分号编码、会被折成 studio 的字母。工坊**全部**回答（先过闸门；只要不是逐字拼写就是 404），所以它的页面
        /// 永远不经过静态挂载。
        /// </summary>
        public static bool IsStudioPath(string rawPath)
        {
            string p;
            try { p = DecodeComponent(rawPath ?? ""); }
            catch (FormatException) { return false; }
            p = p.Replace('\\', '/');
            p = MultiSlash.Replace(p, "/");
            try { p = p.Normalize(NormalizationForm.FormKC); }
            catch (ArgumentException) { /* 孤立代理项：JS 的 normalize 原样返回 */ }
            p = p.ToUpperInvariant().ToLowerInvariant();
            return p == "/studio" || p.StartsWith(Url, StringComparison.Ordinal);
        }

        /// <summary>请求的**原始**路径（绝对形式地址取 path，去掉 `?` 之后的部分）。</summary>
        public static string RawPath(HttpContext ctx)
        {
            string raw = ctx.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpRequestFeature>()?.RawTarget
                ?? ctx.Request.Path.Value ?? "/";
            if (AbsoluteUrlRe.IsMatch(raw) && Uri.TryCreate(raw, UriKind.Absolute, out var abs)) raw = abs.PathAndQuery;
            int q = raw.IndexOf('?');
            return q >= 0 ? raw.Substring(0, q) : raw;
        }

        /// <summary>请求的**原始**查询串（没有 `?`；绝对形式地址同上）。</summary>
        public static string RawQuery(HttpContext ctx)
        {
            string raw = ctx.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpRequestFeature>()?.RawTarget
                ?? ctx.Request.Path.Value ?? "/";
            if (AbsoluteUrlRe.IsMatch(raw) && Uri.TryCreate(raw, UriKind.Absolute, out var abs)) raw = abs.PathAndQuery;
            int q = raw.IndexOf('?');
            return q >= 0 ? raw.Substring(q + 1) : "";
        }
    }

    /// <summary>
    /// `server/studio/gate.js`：谁能用工坊（DESIGN §34.9）。本机或局域网 —— 对端地址**以及**每一个转发头点名的地址
    /// 都必须是回环 / 私网（读不出来也算拒绝）；Host 必须是本机地址或本机名字；写请求另要 `X-SP-Studio`（在 API 那一层）。
    /// </summary>
    internal static class StudioGate
    {
        /// <summary>`gate.js studioMode`：默认 `lan`；`SP_STUDIO` 是 0/off/false/no ⇒ `off`，local/loopback ⇒ `local`。</summary>
        public static string Mode(string raw = null)
        {
            string v = (raw ?? Environment.GetEnvironmentVariable("SP_STUDIO") ?? "").Trim().ToLowerInvariant();
            if (v == "0" || v == "off" || v == "false" || v == "no") return "off";
            if (v == "local" || v == "loopback") return "local";
            return "lan";
        }

        /// <summary>`SP_STUDIO_HOSTS`：逗号分隔的额外 Host 名字（小写）。</summary>
        public static string[] ExtraHosts(string raw = null)
            => (raw ?? Environment.GetEnvironmentVariable("SP_STUDIO_HOSTS") ?? "")
                .Split(',').Select(s => s.Trim().ToLowerInvariant()).Where(s => s.Length > 0).ToArray();

        /// <summary>`gate.js isLoopback`：`ip` 已归一化。IPv4 看 `127.`，IPv6 只看 `::1`。</summary>
        public static bool IsLoopback(string ip)
        {
            if (string.IsNullOrEmpty(ip)) return false;
            if (!IPAddress.TryParse(ip, out var address)) return false;
            if (address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                return address.ToString().StartsWith("127.", StringComparison.Ordinal);
            return address.Equals(IPAddress.IPv6Loopback);
        }

        /// <summary>`gate.js hostName`：Host 头里的名字（去端口 / 方括号，小写）；没有一个名字时 null。</summary>
        public static string HostName(string host)
        {
            string h = (host ?? "").Trim().ToLowerInvariant();
            if (h.Length == 0 || h.Length > 255) return null;
            if (h.StartsWith("[", StringComparison.Ordinal))
            {
                int end = h.IndexOf(']');
                return end > 0 ? h.Substring(1, end - 1) : null;
            }
            int colon = h.LastIndexOf(':');
            string name = colon > 0 && Regex.IsMatch(h.Substring(colon + 1), "^[0-9]+$") ? h.Substring(0, colon) : h;
            return Regex.IsMatch(name, "^[a-z0-9._-]+$") ? name : null;
        }

        /// <summary>`gate.js isLocalHost`：Host 是回环 / 私网 IP 字面量，localhost / *.localhost，没有点的机器名，
        /// *.local / *.lan / *.home.arpa / *.internal，或 `extra` 点名的名字。</summary>
        public static bool IsLocalHost(string host, string[] extra = null)
        {
            string name = HostName(host);
            if (name == null) return false;
            if (IPAddress.TryParse(name, out _)) return Lobby.IsLocalIp(Lobby.NormalizeIpText(name));
            if (extra != null && Array.IndexOf(extra, name) >= 0) return true;
            if (name == "localhost" || name.EndsWith(".localhost", StringComparison.Ordinal)) return true;
            if (!name.Contains('.')) return true;
            return Regex.IsMatch(name, @"\.(local|lan|home\.arpa|internal)$");
        }

        static readonly string[] ForwardHeaders =
        {
            "X-Forwarded-For", "X-Real-IP", "CF-Connecting-IP", "True-Client-IP", "X-Client-IP",
            "X-Cluster-Client-IP", "Fastly-Client-IP", "Forwarded",
        };

        static readonly Regex ForwardedFor = new("(?:^|;)\\s*for\\s*=\\s*(?:\"([^\"]*)\"|([^;\\s]*))", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>
        /// `gate.js forwardedAddresses`：转发头点名的**每一个**客户端地址（读不出来的给空串）——
        /// X-Forwarded-For 的每一跳、每个单地址头的每个值、Forwarded 每个元素的 `for=`。
        /// </summary>
        public static List<string> ForwardedAddresses(IHeaderDictionary headers)
        {
            var outp = new List<string>();
            foreach (var name in ForwardHeaders)
            {
                var raw = headers[name];
                if (raw.Count == 0) continue;
                foreach (var value in raw)
                {
                    foreach (var part in (value ?? "").Split(','))
                    {
                        string v = part.Trim();
                        if (name == "Forwarded")
                        {
                            var m = ForwardedFor.Match(v);
                            if (!m.Success) continue;
                            v = (m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).Trim();
                        }
                        else if (v.Length == 0) continue;
                        outp.Add(Lobby.NormalizeIpText(v));
                    }
                }
            }
            return outp;
        }

        /// <summary>`gate.js studioAllowed`：null = 放行；否则是一句给日志的拒绝理由（永不回给客户端）。</summary>
        public static string Refused(HttpContext ctx)
        {
            string mode = Mode();
            if (mode == "off") return "the studio is off (SP_STUDIO=off)";
            bool localOnly = mode == "local";
            string where = localOnly ? "this machine (SP_STUDIO=local)" : "a local or private-network address";
            Func<string, bool> allowed = localOnly ? IsLoopback : (Func<string, bool>)Lobby.IsLocalIp;
            string peer = Lobby.NormalizeIpText(ctx.Connection.RemoteIpAddress?.ToString());
            if (peer.Length == 0 || !allowed(peer)) return (peer.Length == 0 ? "?" : peer) + " is not " + where;
            foreach (var ip in ForwardedAddresses(ctx.Request.Headers))
            {
                if (ip.Length == 0 || !allowed(ip))
                    return "a forwarding header names " + (ip.Length == 0 ? "an address that cannot be read" : ip) + ", not " + where;
            }
            string host = ctx.Request.Headers["Host"].ToString();
            if (!IsLocalHost(host, ExtraHosts()))
                return "Host " + (host.Length > 80 ? host.Substring(0, 80) : host) + " is not a local name";
            return null;
        }
    }

    /// <summary>
    /// `server/studio/files.js StudioError`：`{ code, status, params }`，`message` 缺省就是 code（错误体里的 `detail`）。
    /// </summary>
    internal sealed class StudioError : Exception
    {
        public readonly string Code;
        public readonly int Status;
        public readonly Dictionary<string, object> Params;

        public StudioError(string code, int status, Dictionary<string, object> parms = null, string message = null)
            : base(string.IsNullOrEmpty(message) ? code : message)
        {
            Code = code;
            Status = status;
            Params = parms ?? new Dictionary<string, object>(StringComparer.Ordinal);
        }
    }

    /// <summary>
    /// 插件工坊的 HTTP 面（`server/studio/index.js` 的 `handle`）：闸门 → 逐字拼写 → `/studio` 的 301 → API → 页面。
    /// **本批只移植页面与入口语义**：37 条 API 路由（编辑 / 打包 / 试玩 / 目录）还没进来，一律 404 页。
    /// </summary>
    internal sealed partial class Studio
    {
        /// <summary>页面自己的文件类型（`index.js PAGE_TYPES`）。</summary>
        static readonly HashSet<string> PageTypes = new(StringComparer.Ordinal)
        {
            ".html", ".js", ".css", ".png", ".svg", ".json",
        };

        readonly string _pageDir;
        readonly string _pluginsDir;
        readonly string _root;
        readonly StaticSite _site;
        /// <summary>`index.js` 的 `registry`：插件文件夹的扫描状态（插件列表用）。</summary>
        readonly PackIndex _registry;
        /// <summary>`files.js createPluginFiles(pluginsDir)`：插件文件夹里的路径。</summary>
        readonly StudioFiles _files;
        /// <summary>`pack.js checkPluginFolder`：一个文件夹的校验。</summary>
        readonly StudioCheck _check;
        /// <summary>`index.js lobby`：房间的插件集（删除时看有没有人在用）。</summary>
        Lobby _lobby;
        /// <summary>`pack.js buildPluginLock / packPlugin`：写 `plugin.lock.json`。</summary>
        readonly StudioPack _pack;
        /// <summary>`candidate.js`：改插件前的暂存副本与提交。</summary>
        readonly StudioCandidates _candidates;
        /// <summary>`gameplayCheck.js`：候选目录的严格检查（含内容集的数据面）。</summary>
        readonly StudioGameplayCheck _gameplay;
        /// <summary>`preview.js`：插件此刻的素材覆盖合成。</summary>
        readonly StudioPreview _preview;
        /// <summary>`trial.js`：作者的隔离战斗（内容集接上之后才有）。</summary>
        StudioTrial _trial;
        /// <summary>`targets.js createTargetIndex(dataDir)`：目标选择器的那张表（数据文件变了就重建）。</summary>
        readonly StudioTargets.Index _targetIndex;
        /// <summary>`authoring.js createAuthoring(...)`：向导要的材料。</summary>
        readonly StudioAuthoring _authoring;
        /// <summary>`watch.js createPluginWatcher(...)`：工坊在用时的热重载。</summary>
        readonly StudioWatcher _watcher;
        /// <summary>`index.js streams / streamFrom`：`GET /studio/api/events` 的 SSE 连接（最多 16 条、每地址 3 条）。</summary>
        sealed class StreamState
        {
            public HttpContext Ctx;
            public string From;
            public readonly object Sync = new();
        }
        readonly List<StreamState> _streams = new();
        readonly System.Threading.Timer _heartbeat;
        StudioKey.Loaded _key;
        bool _keyLoaded;
        bool _active;
        /// <summary>`index.js AUTHOR_TTL_MS`：工坊页面点名过的玩家当「作者」的有效期（10 分钟）。</summary>
        const double AuthorTtlMs = 10 * 60 * 1000;
        /// <summary>`index.js authors`：playerId → 页面最后一次点名这个会话的时刻。</summary>
        readonly Dictionary<string, double> _authors = new(StringComparer.Ordinal);
        readonly object _authorsGate = new();

        public Studio(string appDir, StaticSite site, PackIndex registry = null)
        {
            var root = Path.GetFullPath(appDir);
            _root = root;
            _pageDir = Path.Combine(root, "public", "studio");
            _pluginsDir = Path.Combine(root, "plugins");
            _targetIndex = new StudioTargets.Index(Path.Combine(root, "data"));
            _authoring = new StudioAuthoring(root, _targetIndex);
            _site = site;
            _registry = registry;
            _files = new StudioFiles(_pluginsDir);
            _check = new StudioCheck(registry, _files, root);
            _pack = new StudioPack(_files, Stronghold.Sim.Manifests.PLUGIN_APP_VERSION);
            _candidates = new StudioCandidates();
            _gameplay = new StudioGameplayCheck(_files, _check, registry, _pack, root);
            _preview = new StudioPreview(_files, registry, _pack);
            if (_registry != null)
                _watcher = new StudioWatcher(_pluginsDir, _registry, Broadcast,
                    msg => Console.Error.WriteLine(msg), msg => Console.Error.WriteLine(msg));
            _heartbeat = new System.Threading.Timer(_ => KeepAlive(), null, 25000, 25000);
        }

        /// <summary>`authoring.js` 的内容集（`buildContentSet({checkDataOnly})`）：Program 在造好它之后接上。</summary>
        public void AttachContentSets(ContentSetBuilder sets)
        {
            _check.AttachContentSets(sets);
            _gameplay.AttachContentSets(sets);
            _trial = new StudioTrial(_files, _check, _registry, sets, _targetIndex, _authoring, _preview, _root);
        }

        /// <summary>`index.js keyOf`：第一次用到时读或造（`plugins/.studio-key`）；`SP_STUDIO=off` 没有钥匙。</summary>
        string Key
        {
            get
            {
                if (!_keyLoaded)
                {
                    _keyLoaded = true;
                    _key = StudioGate.Mode() == "off"
                        ? null
                        : StudioKey.Load(_pluginsDir, msg => Console.Error.WriteLine(msg));
                }
                return _key?.Key;
            }
        }

        /// <summary>`index.js keyed`：请求带的是不是工坊的钥匙（常数时间比较）。</summary>
        public bool Keyed(HttpContext ctx)
            => StudioKey.SameKey(ctx.Request.Headers["X-SP-Studio"].ToString(), Key);

        /// <summary>`index.js pageUrl`：带钥匙的工坊页面地址（启动横幅那一行）；`SP_STUDIO=off` 时没有。</summary>
        public string PageUrl(string baseUrl)
        {
            string key = Key;
            return key == null ? null : baseUrl.TrimEnd('/') + StudioPaths.Url + "#key=" + key;
        }

        /// <summary>`index.js handles`：路径是不是工坊的（任何拼写）。</summary>
        public bool Handles(string rawPath) => StudioPaths.IsStudioPath(rawPath);

        /// <summary>`createStudio({ lobby })`：房间的插件集（`POST /studio/api/authors` 与删除用）。</summary>
        public void AttachLobby(Lobby lobby) { _lobby = lobby; }

        /// <summary>`index.js active`：工坊有没有被用过（带钥匙的请求）。</summary>
        public bool Active => _active;

        /// <summary>`watch.js watcher.active`：热重载是不是真的在看（`plugins/` 太大就不看）。</summary>
        public bool Watching => _watcher?.Active ?? false;

        /// <summary>`index.js activate()`：第一次带钥匙的请求 —— 开始看 `plugins/`（热重载），并让大厅按工坊的规则
        /// 对待它的房（`autoApplyPlugins`：作者的房 / 只有房主一人的房，插件一改就当场重新应用）。</summary>
        void Activate()
        {
            if (_active) return;
            _active = true;
            _watcher?.Start();
            if (_lobby != null) _lobby.AutoApplyPlugins = AutoApply;
        }

        /// <summary>`index.js autoApply(room)`：这间房的插件变化要不要当场重新应用。</summary>
        bool AutoApply(Dictionary<string, object> room)
        {
            if (room == null) return false;
            if (Wire.Get(room, "humans") is double humans && humans <= 1) return true;
            string hostId = Wire.Str(Wire.Get(room, "hostId"));
            if (hostId == null) return false;
            double now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            lock (_authorsGate)
            {
                return _authors.TryGetValue(hostId, out var at) && now - at < AuthorTtlMs;
            }
        }

        /// <summary>`index.js send(ids)`：把变化推给所有打开的 SSE 页面。</summary>
        void Broadcast(List<string> ids)
        {
            var bytes = Encoding.UTF8.GetBytes("event: change\ndata: "
                + Wire.Stringify(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["ids"] = ids.Cast<object>().ToList(),
                }) + "\n\n");
            List<StreamState> copy;
            lock (_streams) copy = _streams.ToList();
            foreach (var st in copy) WriteStream(st, bytes);
        }

        void WriteStream(StreamState st, byte[] bytes)
        {
            lock (st.Sync)
            {
                try
                {
                    // Kestrel 的同步 Flush 是空操作：SSE 每条帧必须走异步写 + 异步 flush。
                    st.Ctx.Response.Body.WriteAsync(bytes, 0, bytes.Length).GetAwaiter().GetResult();
                    st.Ctx.Response.Body.FlushAsync().GetAwaiter().GetResult();
                }
                catch (Exception)
                {
                    lock (_streams) _streams.Remove(st);
                }
            }
        }

        /// <summary>`index.js` 的 25 秒心跳。</summary>
        void KeepAlive()
        {
            var bytes = Encoding.UTF8.GetBytes(": keep-alive\n\n");
            List<StreamState> copy;
            lock (_streams) copy = _streams.ToList();
            foreach (var st in copy) WriteStream(st, bytes);
        }

        /// <summary>`index.js drop(old)`：结束最早的那条（页面会自己重连）。</summary>
        void Drop(StreamState st)
        {
            try { st.Ctx.Response.Body.Flush(); } catch (Exception) { /* 已断 */ }
            try { st.Ctx.Abort(); } catch (Exception) { /* 已断 */ }
        }

        /// <summary>`index.js handle`：闸门拒绝、或这里没有路由回答的请求，得到那张 404 页。</summary>
        public async Task HandleAsync(HttpContext ctx)
        {
            string rawPath = StudioPaths.RawPath(ctx);
            Task NotFound() => HttpErrors.WriteAsync(ctx, 404, HttpErrors.TitleNotFound, HttpErrors.DetailOrNull(rawPath));

            if (StudioGate.Refused(ctx) != null) { await NotFound(); return; }
            // 只有逐字拼写（另一个大小写、双斜杠、前缀的百分号编码：404，见 isStudioPath）
            if (rawPath != "/studio" && !rawPath.StartsWith(StudioPaths.Url, StringComparison.Ordinal))
            {
                await NotFound();
                return;
            }
            // 工坊在用（带钥匙的请求：页面自己的、作者工具的）—— 访问本身不带钥匙，别的站点的页面也发不出这个头
            if (Keyed(ctx)) Activate();
            // 永不在别的页面的框架里（它的按钮会改文件）
            ctx.Response.Headers["X-Frame-Options"] = "DENY";
            ctx.Response.Headers["Content-Security-Policy"] = "frame-ancestors 'none'";
            if (rawPath == "/studio")
            {
                string query = StudioPaths.RawQuery(ctx);
                ctx.Response.StatusCode = 301;
                ctx.Response.Headers.Location = "/studio/" + (query.Length > 0 ? "?" + query : "");
                ctx.Response.Headers.CacheControl = "no-cache";
                ctx.Response.ContentLength = 0;
                return;
            }
            if (rawPath.StartsWith(StudioPaths.Api, StringComparison.Ordinal))
            {
                string route = rawPath.Substring(StudioPaths.Api.Length);
                try { StudioPaths.DecodeComponent(route); }
                catch (FormatException) { await NotFound(); return; }
                try
                {
                    if (await ApiAsync(ctx, route)) return;
                }
                catch (StudioError e)
                {
                    // `index.js handle` 的 catch：`{ error, params, detail }`（`detail` 缺省就是 code）
                    if (e.Status == 413) ctx.Response.Headers["Connection"] = "close";
                    await WriteJsonAsync(ctx, e.Status, new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["error"] = e.Code,
                        ["params"] = e.Params,
                        ["detail"] = e.Message,
                    });
                    return;
                }
                catch (Exception e)
                {
                    // 其余失败与 `index.js handle` 同一个形状：文件系统拒绝给 PLUGIN_UNREADABLE，别的给 internal error。
                    if (ctx.Response.HasStarted) { ctx.Abort(); return; }
                    if (e is UnauthorizedAccessException)
                    {
                        await WriteJsonAsync(ctx, 500, new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["error"] = "PLUGIN_UNREADABLE",
                            ["params"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = "EACCES" },
                            ["detail"] = "EACCES",
                        });
                        return;
                    }
                    await WriteJsonAsync(ctx, 500, new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["error"] = "PLUGIN_STUDIO_REQUEST",
                        ["params"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = "internal error" },
                        ["detail"] = "internal error",
                    });
                    return;
                }
                // 还没移植的路由与「没有这条路由」同一个 404 页。
                await NotFound();
                return;
            }
            string rel;
            try { rel = StudioPaths.DecodeComponent(rawPath.Substring(StudioPaths.Url.Length)); }
            catch (FormatException) { await NotFound(); return; }
            if ((HttpMethods.IsGet(ctx.Request.Method) || HttpMethods.IsHead(ctx.Request.Method))
                && await ServePageAsync(ctx, rel)) return;
            await NotFound();
        }

        /// <summary>`targets.js TARGET_KINDS` 的键（`info.kinds`），按原对象的顺序。</summary>
        static readonly string[] TargetKinds =
        {
            "operator", "token", "enemy", "item", "bond", "band", "ui", "music", "sound",
        };

        /// <summary>`common.js sendJson`：`application/json` + `Content-Length` + `no-store`，HEAD 只发头。</summary>
        static async Task WriteJsonAsync(HttpContext ctx, int status, Dictionary<string, object> body)
        {
            var bytes = Encoding.UTF8.GetBytes(Wire.Stringify(body));
            ctx.Response.StatusCode = status;
            ctx.Response.ContentType = "application/json; charset=utf-8";
            ctx.Response.Headers["Cache-Control"] = "no-store";
            ctx.Response.ContentLength = bytes.Length;
            if (!HttpMethods.IsHead(ctx.Request.Method)) await ctx.Response.Body.WriteAsync(bytes, 0, bytes.Length);
        }

        /// <summary>`index.js text`：字符串取前 max 个字符（数字转字符串；别的给空串）。</summary>
        static string TextOf(string v, int max)
        {
            string s = v ?? "";
            return s.Length > max ? s.Substring(0, max) : s;
        }

        static readonly Regex PluginRoute = new("^plugins/([^/]+)(?:/(.*))?$", RegexOptions.Compiled | RegexOptions.Singleline);
        static readonly Regex PluginFileRoute = new("^(?:f/[0-9a-f]{8}|files)/(.+)$", RegexOptions.Compiled | RegexOptions.Singleline);
        static readonly Regex PluginFilesOnlyRoute = new("^files/(.+)$", RegexOptions.Compiled | RegexOptions.Singleline);

        /// <summary>`gate.js isStudioChange`：带钥匙头，`Sec-Fetch-Site` 只能是同源 / none，`Origin` 的 host 必须就是 Host。</summary>
        static bool IsStudioChange(HttpContext ctx)
        {
            var headers = ctx.Request.Headers;
            string key = headers["X-SP-Studio"].ToString();
            if (string.IsNullOrEmpty(key)) return false;
            if (headers.TryGetValue("Sec-Fetch-Site", out var site))
            {
                string s = site.ToString();
                if (s != "same-origin" && s != "none") return false;
            }
            if (!headers.TryGetValue("Origin", out var originRaw)) return true;
            try
            {
                var origin = new Uri(originRaw.ToString());
                return string.Equals(origin.Authority.ToLowerInvariant(), headers["Host"].ToString().ToLowerInvariant(),
                    StringComparison.Ordinal);
            }
            catch (Exception) { return false; }
        }

        /// <summary>`index.js mayChange`：不是工坊的页面 ⇒ false（404 页）；带钥匙头但不对 ⇒ 403 PLUGIN_STUDIO_KEY。</summary>
        bool MayChange(HttpContext ctx)
        {
            if (!IsStudioChange(ctx)) return false;
            if (!Keyed(ctx))
                throw new StudioError("PLUGIN_STUDIO_KEY", 403, new Dictionary<string, object>(StringComparer.Ordinal));
            return true;
        }

        /// <summary>`index.js readBody`：至多 limit 字节，超过 ⇒ 413 PLUGIN_STUDIO_SIZE。</summary>
        static async Task<byte[]> ReadBodyAsync(HttpContext ctx, long limit)
        {
            string max = System.Math.Round((double)limit / 1048576) + " MB";
            if (long.TryParse(ctx.Request.ContentLength?.ToString(), out long declared) && declared > limit)
                throw new StudioError("PLUGIN_STUDIO_SIZE", 413,
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["max"] = max });
            using var ms = new MemoryStream();
            var buf = new byte[81920];
            long n = 0;
            int read;
            while ((read = await ctx.Request.Body.ReadAsync(buf, 0, buf.Length)) > 0)
            {
                n += read;
                if (n > limit)
                    throw new StudioError("PLUGIN_STUDIO_SIZE", 413,
                        new Dictionary<string, object>(StringComparer.Ordinal) { ["max"] = max });
                ms.Write(buf, 0, read);
            }
            return ms.ToArray();
        }

        static readonly System.Text.Json.JsonSerializerOptions PrettyJson = new()
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        /// <summary>`templates/index.js manifestText`：两空格缩进 + 末尾换行（JSON 只用 `\n`，与 JS 相同）。</summary>
        static string ManifestText(object v)
            => System.Text.Json.JsonSerializer.Serialize(v, PrettyJson).Replace("\r\n", "\n") + "\n";

        /// <summary>`plugins/remove`：把插件文件夹挪进 `plugins/_removed/<id>-<时间>/`（从不删除）。</summary>
        Dictionary<string, object> RemovePlugins(Dictionary<string, object> body)
        {
            if (!(Get(body, "ids") is List<object> ids) || ids.Count == 0 || !ids.All(x => x is string))
                throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = "ids: a list of plugin ids" });
            if (ids.Count > 100)
                throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = "at most 100 plugins at once" });
            var removed = new List<object>();
            var refused = new List<object>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            void Refuse(string id, string error, Dictionary<string, object> parms)
                => refused.Add(M("id", id.Length > 64 ? id.Substring(0, 64) : id, "error", error, "params", parms));
            foreach (var idRaw in ids)
            {
                string id = (string)idRaw;
                if (!seen.Add(id)) continue;
                string dir;
                try { dir = _files.Root(id); }
                catch (StudioError e)
                {
                    Refuse(id, e.Code, e.Params);
                    continue;
                }
                catch (Exception e)
                {
                    Refuse(id, e is DirectoryNotFoundException ? "PLUGIN_UNKNOWN" : "PLUGIN_STUDIO_REMOVE",
                        e is DirectoryNotFoundException
                            ? M("id", id)
                            : M("id", id, "detail", e.GetType().Name));
                    continue;
                }
                if (!string.Equals(Path.GetFileName(dir), id, StringComparison.Ordinal))
                {
                    Refuse(id, "PLUGIN_UNKNOWN", M("id", id));
                    continue;
                }
                var rooms = _lobby?.RoomsUsingPlugin(id) ?? new List<Dictionary<string, object>>();
                if (rooms.Count > 0)
                {
                    string roomsText = string.Join(", ", rooms.Take(8).Select(r => Wire.Str(Get(r, "code"))))
                        + (rooms.Count > 8 ? " …" : "");
                    Refuse(id, "PLUGIN_STUDIO_IN_USE", M("id", id, "rooms", roomsText,
                        "matches", rooms.Count(r => Equals(Get(r, "match"), true))));
                    continue;
                }
                try
                {
                    string dest = MoveAside(Path.GetDirectoryName(dir) ?? _pluginsDir, id);
                    removed.Add(M("id", id, "to", "_removed/" + Path.GetFileName(dest)));
                }
                catch (Exception)
                {
                    Refuse(id, "PLUGIN_STUDIO_REMOVE", M("id", id, "detail", "the move failed"));
                }
            }
            if (removed.Count > 0) _registry?.NoteChanged();
            return M("removed", removed, "refused", refused);
        }

        /// <summary>`install.js movePluginAside(dir, id, '_removed')`：给被删的插件挑一个没被占用的名字再改名。</summary>
        static string MoveAside(string pluginsTop, string id)
        {
            string root = Path.Combine(pluginsTop, "_removed");
            Directory.CreateDirectory(root);
            var info = new DirectoryInfo(root);
            if (info.LinkTarget != null || !info.Exists) throw new IOException("plugins/_removed is not a real folder");
            string baseName = id + "-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff",
                System.Globalization.CultureInfo.InvariantCulture);
            string dest = Path.Combine(root, baseName);
            for (int n = 2; ExistsNoFollow(dest); n++)
            {
                if (n > 50) throw new IOException(id + " could not be moved aside");
                dest = Path.Combine(root, baseName + "-" + n);
            }
            Directory.Move(Path.Combine(pluginsTop, id), dest);
            return dest;
        }

        static bool ExistsNoFollow(string abs)
        {
            try
            {
                if (Directory.Exists(abs) || File.Exists(abs)) return true;
                return new FileInfo(abs).LinkTarget != null;
            }
            catch (Exception) { return false; }
        }


        /// <summary>`index.js slotAt`：插件 sections 里这条路（它的 dir 与 base），否则由路径造一个。</summary>
        Dictionary<string, object> SlotAt(string id, object overlay, List<object> at)
        {
            var loc = Stronghold.Sim.Visual.LocateAssetPath(at);
            if (loc == null)
                throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    { ["detail"] = string.Join(".", at) + " is not something a cosmetic plugin changes" });
            var (targets, manifest) = _targetIndex.Get();
            foreach (var sRaw in SectionsOf(id, overlay))
            {
                var s = Obj(sRaw);
                var t = StudioTargets.TargetOf(targets, Get(s, "target") as string);
                var tpl = StudioTemplates.ById(Get(s, "template") as string);
                if (t == null || tpl == null) continue;
                string wanted = string.Join("\u0001", at);
                var hit = StudioTemplates.SlotsOf(tpl, t, manifest)
                    .FirstOrDefault(x => string.Join("\u0001", (List<object>)Get(x, "at")) == wanted);
                if (hit != null) return hit;
            }
            if (Equals(at[0], "chars") && at.Count > 2 && Equals(at[2], "skins")
                && loc.kind is string skinKind && (skinKind == "image" || skinKind == "spine"))
            {
                // 完整的 UTF-8 十六进制保留 @ # + . 这些不同的键；净化会撞车。
                string field = (string)at[at.Count - 1];
                return M("at", at, "kind", loc.kind, "field", field,
                    "dir", "skins/" + StudioTemplates.KeyDir((string)at[1]) + "/"
                        + Convert.ToHexString(System.Text.Encoding.UTF8.GetBytes((string)at[3])).ToLowerInvariant()
                        + (skinKind == "spine" ? "/" + field : ""),
                    "base", field);
            }
            string kind = loc.kind as string;
            if (kind == null)
                throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    { ["detail"] = string.Join(".", at) + " is a whole record, not one place" });
            return M("at", at, "kind", kind, "field", at[at.Count - 1],
                "dir", "assets/" + StudioTemplates.KeyDir(loc.key), "base", StudioTemplates.KeyDir((string)at[at.Count - 1]));
        }

        sealed class SlotFile
        {
            public string Name;
            public string Ext;
            public byte[] Data;
            public string Role;
        }

        /// <summary>`Buffer.from(s, 'base64')`：`=` 处收尾，别的非字母表字符跳过（也收 `-` `_`）。</summary>
        static byte[] Base64Lenient(string s)
        {
            var outp = new List<byte>((s?.Length ?? 0) * 3 / 4);
            int acc = 0, bits = 0;
            foreach (var b in System.Text.Encoding.UTF8.GetBytes(s ?? ""))
            {
                int v;
                if (b >= 'A' && b <= 'Z') v = b - 'A';
                else if (b >= 'a' && b <= 'z') v = b - 'a' + 26;
                else if (b >= '0' && b <= '9') v = b - '0' + 52;
                else if (b == '+' || b == '-') v = 62;
                else if (b == '/' || b == '_') v = 63;
                else if (b == '=') break;
                else continue;
                acc = ((acc << 6) | v) & 0xFFFFFF;
                bits += 6;
                if (bits >= 8)
                {
                    bits -= 8;
                    outp.Add((byte)((acc >> bits) & 0xFF));
                }
            }
            return outp.ToArray();
        }

        /// <summary>`index.js decodeFiles`：槽位请求里的文件（base64），每个都在限额内。</summary>
        static List<SlotFile> DecodeFiles(object listRaw)
        {
            if (!(listRaw is List<object> list) || list.Count == 0 || list.Count > 24)
                throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = "no files" });
            var outp = new List<SlotFile>();
            foreach (var fRaw in list)
            {
                var f = fRaw as Dictionary<string, object>;
                string full = TextValue(f != null ? Get(f, "name") : null, 400);
                int cut = full.LastIndexOfAny(new[] { '/', '\\' });
                string name = cut >= 0 ? full.Substring(cut + 1) : full;
                string ext = Stronghold.Sim.Manifests.ExtOf(name);
                if (name.Length == 0 || name.Length > 120)
                    throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                        new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = "a file without a name" });
                var data = Base64Lenient(f != null && Get(f, "data") is string ds ? ds : "");
                if (data.LongLength > 64L * 1024 * 1024)
                    throw new StudioError("PLUGIN_STUDIO_SIZE", 413,
                        new Dictionary<string, object>(StringComparer.Ordinal) { ["max"] = "64 MB", ["file"] = name });
                object role = f != null ? Get(f, "role") : null;
                outp.Add(new SlotFile
                {
                    Name = name, Ext = ext, Data = data,
                    Role = Equals(role, "intro") ? "intro" : Equals(role, "loop") ? "loop" : null,
                });
            }
            return outp;
        }

        static readonly Regex TrackIntroName = new("intro|前奏", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>`index.js writeSlot`：把拖进来的文件放进槽位（写到槽位文件夹下的名字里），槽位指向它们，
        /// 以前点名、现在没人点名的文件删掉。</summary>
        void WriteSlot(string id, Dictionary<string, object> body, DraftFiles files)
        {
            var at = Get(body, "at") as List<object>;
            if (at == null || !at.All(k => k is string))
                throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = "no slot" });
            var p = OpenPlugin(files, id);
            var slot = new Dictionary<string, object>(SlotAt(id, p.Overlay, at), StringComparer.Ordinal);
            var got = DecodeFiles(Get(body, "files"));
            string kind = (string)slot["kind"];
            string kindName = kind switch
            {
                "image" => ".png / .jpg / .webp",
                "audio" => ".mp3 / .ogg",
                "audioList" => ".mp3 / .ogg",
                "track" => ".mp3 / .ogg",
                "spine" => ".skel + .atlas + .png",
                _ => null,
            };
            void Expect(bool ok, SlotFile f)
            {
                if (!ok)
                    throw new StudioError("PLUGIN_STUDIO_FILE_KIND", 400,
                        M("kind", kindName, "ext", f.Ext.Length > 0 ? f.Ext : f.Name),
                        f.Name + ": not " + kindName);
            }
            var before = new List<object>();
            StudioEdit.FilesOfValue(StudioEdit.GetIn(p.Overlay, at), before);
            // 改名可能让旧键的素材被另一个皮肤引用：写时复制，局部上传的 Spine 也是。
            if (Equals(at[0], "chars") && at.Count > 2 && Equals(at[2], "skins"))
            {
                object others = Json.Parse(Wire.Stringify(p.Overlay));
                if (others is Dictionary<string, object> othersObj) StudioEdit.DeleteIn(othersObj, at.Cast<string>().ToList());
                var used = StudioEdit.FilesOfOverlay(others);
                var current = StudioEdit.GetIn(p.Overlay, at) as Dictionary<string, object>;
                if (used.Any(rel => rel.StartsWith((string)slot["dir"] + "/", StringComparison.Ordinal))
                    || before.Any(rel => used.Contains((string)rel)))
                {
                    string baseDir = (string)slot["dir"];
                    var existing = files.List(id)
                        .Select(f => Wire.Str(Get(Obj(f), "rel"))).ToList();
                    for (int n = 1; n <= existing.Count + used.Count + 1; n++)
                    {
                        string dir = baseDir + "-" + n;
                        if (!existing.Concat(used).Any(rel => rel.StartsWith(dir + "/", StringComparison.Ordinal)))
                        {
                            slot["dir"] = dir;
                            break;
                        }
                    }
                    if (kind == "spine" && current != null && Get(current, "skel") is string)
                    {
                        var curTextures = (Get(current, "textures") as List<object> ?? new List<object>())
                            .Select(t => Wire.Str(t)).ToList();
                        var relocated = M(
                            "skel", slot["dir"] + "/" + slot["base"] + ".skel",
                            "atlas", slot["dir"] + "/" + slot["base"] + ".atlas",
                            "textures", curTextures.Select(t => slot["dir"] + "/" + t.Substring(t.LastIndexOf('/') + 1))
                                .Cast<object>().ToList());
                        var moves = new List<(object Old, object Rel)>
                        {
                            (Get(current, "skel"), Get(relocated, "skel")),
                            (Get(current, "atlas"), Get(relocated, "atlas")),
                        };
                        var newTextures = (List<object>)Get(relocated, "textures");
                        for (int i = 0; i < curTextures.Count; i++) moves.Add((curTextures[i], newTextures[i]));
                        foreach (var (oldRel, newRel) in moves)
                            files.Write(id, Wire.Str(newRel), File.ReadAllBytes(files.Stat(id, Wire.Str(oldRel))));
                        StudioEdit.SetIn((Dictionary<string, object>)p.Overlay, at.Cast<string>().ToList(), relocated);
                    }
                }
            }
            var written = new List<string>();
            string Put(string rel, byte[] data)
            {
                files.Write(id, rel, data);
                written.Add(rel);
                return rel;
            }
            object value;
            if (kind == "image" || kind == "audio")
            {
                var exts = kind == "image" ? Stronghold.Sim.Manifests.PLUGIN_IMAGE_EXTS : Stronghold.Sim.Manifests.PLUGIN_AUDIO_EXTS;
                if (got.Count != 1)
                    throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                        new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = "one file for this place" });
                Expect(exts.Contains(got[0].Ext), got[0]);
                value = Put((string)slot["dir"] + "/" + slot["base"] + got[0].Ext, got[0].Data);
            }
            else if (kind == "audioList")
            {
                foreach (var f in got) Expect(Stronghold.Sim.Manifests.PLUGIN_AUDIO_EXTS.Contains(f.Ext), f);
                object prevValue = StudioEdit.GetIn(p.Overlay, at);
                var prev = Equals(Get(body, "mode"), "append")
                    ? prevValue is List<object> prevList ? prevList
                      : prevValue is string prevStr ? new List<object> { prevStr } : new List<object>()
                    : new List<object>();
                int start = prev.Count;
                if (start + got.Count > 16)
                    throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                        new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = "at most 16 files in one line" });
                var rels = new List<object>();
                for (int i = 0; i < got.Count; i++)
                {
                    string suffix = start + i == 0 && got.Count == 1 && start == 0 ? "" : "_" + (start + i + 1);
                    rels.Add(Put((string)slot["dir"] + "/" + slot["base"] + suffix + got[i].Ext, got[i].Data));
                }
                var all = new List<object>(prev);
                all.AddRange(rels);
                value = all.Count == 1 ? all[0] : all;
            }
            else if (kind == "track")
            {
                foreach (var f in got) Expect(Stronghold.Sim.Manifests.PLUGIN_AUDIO_EXTS.Contains(f.Ext), f);
                // 没发的那部分留着：给 track 的 loop 加一段 intro，新 loop 保留它的 intro
                object curValue = StudioEdit.GetIn(p.Overlay, at);
                var track = curValue is Dictionary<string, object> curObj && Get(curObj, "loop") is string ? curObj : null;
                if (got.Count > 2)
                    throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                        new Dictionary<string, object>(StringComparer.Ordinal)
                        { ["detail"] = "a track is a loop and an optional intro" });
                var intro = got.FirstOrDefault(f => f.Role == "intro");
                // 一次拖两个又没有角色：名字里有 intro（或 前奏）的是 intro —— 绝不悄悄丢掉一个
                if (got.Count == 2 && intro == null && !got.Any(f => f.Role == "loop"))
                {
                    var named = got.Where(f => TrackIntroName.IsMatch(f.Name)).ToList();
                    if (named.Count != 1)
                        throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                            new Dictionary<string, object>(StringComparer.Ordinal)
                            { ["detail"] = "two files for a track: name the intro \"intro…\" (or put it with 放入前奏)" });
                    intro = named[0];
                }
                var loop = got.FirstOrDefault(f => f.Role == "loop") ?? got.FirstOrDefault(f => !ReferenceEquals(f, intro));
                if (loop == null && track == null)
                    throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                        new Dictionary<string, object>(StringComparer.Ordinal)
                        { ["detail"] = "put the loop of the track first, then its intro" });
                string introRel = intro != null ? Put((string)slot["dir"] + "/intro" + intro.Ext, intro.Data)
                    : track != null && Get(track, "intro") is string ti ? ti : null;
                value = M("loop", loop != null ? Put((string)slot["dir"] + "/loop" + loop.Ext, loop.Data) : Get(track, "loop"));
                if (!string.IsNullOrEmpty(introRel)) ((Dictionary<string, object>)value)["intro"] = introRel;
            }
            else if (kind == "spine")
            {
                var skel = got.Where(f => f.Ext == ".skel").ToList();
                var atlas = got.Where(f => f.Ext == ".atlas").ToList();
                var pages = got.Where(f => Stronghold.Sim.Manifests.PLUGIN_IMAGE_EXTS.Contains(f.Ext)).ToList();
                foreach (var f in got)
                    Expect(f.Ext == ".skel" || f.Ext == ".atlas"
                        || Stronghold.Sim.Manifests.PLUGIN_IMAGE_EXTS.Contains(f.Ext), f);
                var cur = StudioEdit.GetIn(p.Overlay, at) is Dictionary<string, object> now && Get(now, "skel") is string ? now : null;
                if (skel.Count > 1 || atlas.Count > 1)
                    throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                        new Dictionary<string, object>(StringComparer.Ordinal)
                        { ["detail"] = "one model at a time: one .skel and one .atlas" });
                if (skel.Count == 0 && cur == null)
                    throw new StudioError("PLUGIN_STUDIO_FILE_KIND", 400,
                        M("kind", kindName, "ext", string.Join(" ", got.Select(f => f.Ext))));
                // 新骨架用槽位自己的名字：它跟图集一起来（除非那里的模型就是它，它的图集与页留着）
                string own = slot["dir"] + "/" + slot["base"] + ".skel";
                if (skel.Count > 0 && atlas.Count == 0 && !Equals(Get(cur, "skel"), own))
                    throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                        new Dictionary<string, object>(StringComparer.Ordinal)
                        { ["detail"] = "a new .skel comes with its .atlas (and the .png pages the atlas names)" });
                string skelRel = skel.Count > 0 ? own : Wire.Str(Get(cur, "skel"));
                string atlasRel = Regex.Replace(skelRel, "\\.skel$", ".atlas");
                string folder = Regex.Replace(skelRel, "[^/]*$", "");
                // 图集按它给的名字在旁边找页：普通名字，每一页写在它自己的名字下
                var namedPages = new List<string>();
                if (atlas.Count > 0)
                {
                    try
                    {
                        var info = SpineAtlas.Info(System.Text.Encoding.UTF8.GetString(atlas[0].Data));
                        namedPages = (Arr(Get(info, "pages")) ?? new List<object>()).Select(p => Wire.Str(p)).ToList();
                    }
                    catch (Exception) { namedPages = new List<string>(); }
                }
                foreach (var n in namedPages.Concat(pages.Select(f => f.Name)))
                {
                    if (n.Contains('/') || !Stronghold.Sim.Manifests.IsPackPath(folder + n))
                        throw new StudioError("PLUGIN_FILE_NAME", 400,
                            new Dictionary<string, object>(StringComparer.Ordinal)
                            { ["where"] = n.Length > 80 ? n.Substring(0, 80) : n });
                }
                if (skel.Count > 0) Put(skelRel, skel[0].Data);
                if (atlas.Count > 0) Put(atlasRel, atlas[0].Data);
                foreach (var f in pages) Put(folder + f.Name, f.Data);
                List<string> textures;
                try { textures = AtlasPages(id, atlasRel); }
                catch (Exception)
                {
                    var curTextures = cur != null ? Get(cur, "textures") as List<object> : null;
                    textures = curTextures != null && curTextures.Count > 0
                        ? curTextures.Select(t => Wire.Str(t)).ToList()
                        : pages.Select(f => folder + f.Name).ToList();
                }
                value = M("skel", skelRel, "atlas", atlasRel, "textures", textures.Cast<object>().ToList());
            }
            else
                throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    { ["detail"] = kind + " is not a place for files" });
            StudioEdit.SetIn((Dictionary<string, object>)p.Overlay, at.Cast<string>().ToList(), value);
            p.Save();
            // 槽位以前点名、现在没人点名的文件（另一种文件类型替换了它们）
            var still = StudioEdit.FilesOfOverlay(p.Overlay);
            foreach (var relRaw in before)
                if (relRaw is string rel && !still.Contains(rel) && !written.Contains(rel))
                {
                    try { files.Remove(id, rel); } catch (Exception) { /* 已经没了或不是文件 */ }
                }
        }

        /// <summary>`index.js putSlot`：skins 模板的槽位走候选（改完再严格检查、通过才提交），别的槽位直接写。</summary>
        void PutSlot(string id, Dictionary<string, object> body)
        {
            var at = Get(body, "at") as List<object>;
            if (at != null && at.Count > 2 && Equals(at[0], "chars") && Equals(at[2], "skins"))
                EditMediaDraft(id, files => WriteSlot(id, body, files));
            else
                WriteSlot(id, body, new DraftFiles(_files, null));
        }

        /// <summary>
        /// `mediaDraft.js editMediaDraft`：在候选副本里改，`checkCandidate` 的严格检查通过才提交
        /// （`check.js` 的 de-dup：上传带不来新问题）。失败时副本删掉、插件目录一个字节不动。
        /// </summary>
        void EditMediaDraft(string id, Action<DraftFiles> edit)
        {
            var cand = _candidates.CreateAsync(_files, id);
            try
            {
                edit(new DraftFiles(cand.Files, cand));
                var checkedResult = _gameplay.CheckFull(cand.Dir, _files.Root(id), cand.Changes);
                if (!checkedResult.Ok)
                {
                    var p = checkedResult.Problems[0] as Dictionary<string, object>;
                    var parms = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["where"] = Wire.Str(Get(p, "path")),
                    };
                    object message = Get(p, "message");
                    if (message != null) parms["detail"] = message;
                    throw new StudioError(Wire.Str(Get(p, "code")), 400, parms);
                }
                StudioCandidates.CaptureLockChange(cand);
                _candidates.Commit(_files, id, cand);
            }
            finally { cand.Cleanup(); }
        }

        /// <summary>
        /// `index.js POST /studio/api/plugins`：新建插件。外观模板（art / spine / voice / audio）照原版直接建；
        /// 带 `build` 的向导模板（numbers、operator …）还没移植，明确报错。
        /// </summary>
        Dictionary<string, object> CreatePlugin(Dictionary<string, object> body)
        {
            var tpl = StudioTemplates.ById(TextValue(Get(body, "template"), 200));
            if (tpl == null)
                throw new StudioError("PLUGIN_STUDIO_TEMPLATE", 404,
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    { ["template"] = TextValue(Get(body, "template"), 40) });
            string id = TextValue(Get(body, "id"), 64);
            if (!Stronghold.Sim.Manifests.IsPluginId(id))
                throw new StudioError("PLUGIN_ID", 400, new Dictionary<string, object>(StringComparer.Ordinal)
                { ["id"] = TextOf(id, 40) });
            bool hasTarget = Truthy(Get(body, "target"));
            Dictionary<string, object> target = null;
            if (hasTarget)
            {
                var (targets, _) = _targetIndex.Get();
                target = StudioTargets.TargetOf(targets, TextValue(Get(body, "target"), 200));
            }
            if (hasTarget && target == null)
                throw new StudioError("PLUGIN_STUDIO_TARGET", 404,
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    { ["target"] = TextValue(Get(body, "target"), 80) });
            if (target != null && Array.IndexOf(tpl.Kinds, (string)target["kind"]) < 0)
                throw new StudioError("PLUGIN_STUDIO_TARGET", 400,
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    { ["target"] = StudioTargets.TargetSpec(target) });
            string name = TextValue(Get(body, "name"), 60).Trim();
            if (name.Length == 0) name = id;
            string lang = Equals(Get(body, "lang"), "en") ? "en" : "zh";
            var manifest = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["$schema"] = "../../schemas/plugin.schema.json",
                ["manifest"] = 2.0,
                ["name"] = M(lang, name),
                ["version"] = "1.0.0",
                ["app"] = AppRangeNow(),
                ["api"] = Get(Stronghold.Sim.Manifests.PLUGIN_API, "current"),
                ["class"] = tpl.Class,
                ["scope"] = new List<object> { "room", "personal" },
            };
            var authors = new List<object>();
            IEnumerable<object> authorItems = Get(body, "authors") is List<object> al
                ? al : new List<object> { Get(body, "authors") };
            foreach (var a in authorItems)
            {
                string s = a is string str ? str.Trim() : "";
                if (s.Length > 200) s = s.Substring(0, 200);
                if (s.Length > 0) authors.Add(s);
                if (authors.Count >= 32) break;
            }
            if (authors.Count > 0) manifest["authors"] = authors;
            string license = TextValue(Get(body, "license"), 100).Trim();
            if (license.Length > 0) manifest["license"] = license;
            string credits = TextValue(Get(body, "credits"), 500).Trim();
            if (credits.Length > 0) manifest["credits"] = credits;
            if (tpl.Built) return CreateWizardPlugin(tpl, id, name, target, body, manifest);
            manifest["permissions"] = new List<object> { "assets.override" };            manifest["assets"] = StudioTemplates.Overlay(tpl, target);

            string readme = StudioTemplates.ReadmeOf(id, name, tpl.Id, target);
            var files = new List<(string Rel, byte[] Data)>();
            // 外观目标先放一段原版自带的 CC0 样例（art 一张 32×32 棋盘，audio 一段正弦音）
            if (target != null && (tpl.Id == "art" || tpl.Id == "audio"))
            {
                var slot = StudioTemplates.SlotsOf(tpl, target, null).FirstOrDefault();
                if (slot != null)
                {
                    string ext = tpl.Id == "art" ? "png" : "ogg";
                    string rel = slot["dir"] + "/" + slot["base"] + "." + ext;
                    var at = (List<object>)slot["at"];
                    var node = (Dictionary<string, object>)manifest["assets"];
                    for (int i = 0; i < at.Count - 1; i++)
                    {
                        string key = (string)at[i];
                        if (!(node.TryGetValue(key, out var next) && next is Dictionary<string, object> nd))
                        {
                            nd = new Dictionary<string, object>(StringComparer.Ordinal);
                            node[key] = nd;
                        }
                        node = nd;
                    }
                    node[(string)at[at.Count - 1]] = Equals(slot["kind"], "track") ? M("loop", rel) : rel;
                    files.Add((rel, File.ReadAllBytes(Path.Combine(_root, "plugins", "_template", "cosmetic", "media",
                        "sample." + ext))));
                    readme += "\nOriginal CC0 sample included: a 32×32 checkerboard or a 0.15-second synthesized "
                        + "sine tone. Replace it in the studio.\n";
                }
            }
            files.Insert(0, ("README.md", System.Text.Encoding.UTF8.GetBytes(readme)));

            _files.RootCreate(id);
            _files.Write(id, "plugin.json", System.Text.Encoding.UTF8.GetBytes(ManifestText(manifest)));
            foreach (var (rel, data) in files) _files.Write(id, rel, data, generated: true);
            if (target != null)
                SaveSections(id, new List<object> { M("template", tpl.Id, "target", StudioTargets.TargetSpec(target)) });
            _registry?.NoteChanged();
            return BuildState(id, true);
        }

        /// <summary>
        /// `createPlugin` 的 `template.build` 分支：向导模板生成自己的文件与清单，写完 `plugin.json` / 每个生成文件 /
        /// `.studio.json` 的 `authoring` 副记，再回头（`changed(id)`）。DSL / 预置 spec 在这里按原版校验。
        /// </summary>
        Dictionary<string, object> CreateWizardPlugin(StudioTemplates.Template tpl, string id, string name,
            Dictionary<string, object> target, Dictionary<string, object> body, Dictionary<string, object> manifest)
        {
            object optionsRaw = Get(body, "options");
            var options = optionsRaw as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var made = StudioWizard.Build(tpl.Id, id, name, target, options, _authoring.OfficialData(), _root,
                Equals(Get(body, "previous"), true), _authoring);
            ValidateWizardFiles(made, id);
            foreach (var kv in made.Manifest) manifest[kv.Key] = kv.Value;
            // `index.js POST /plugins`：这九个模板在 createPlugin 之后还会 `authoring.generate`（严格校验生成物）。
            if (Array.IndexOf(WizardChecked, tpl.Id) >= 0)
                CheckWizardDraft(id, manifest, made.Files, Array.IndexOf(WizardStrict, tpl.Id) >= 0);

            var files = new List<(string Rel, byte[] Data)>();
            foreach (var kv in made.Files)
                files.Add((kv.Key, kv.Value is byte[] bytes ? bytes : Encoding.UTF8.GetBytes((string)kv.Value)));
            string text = name.Length > 0 ? name : id;
            files.Add(("README.md", Encoding.UTF8.GetBytes("# " + text + "\n\nPlugin: " + id + " (" + tpl.Id + ").\n\n"
                + "Open /studio/ to edit and try a battle.\n\nSelf-check: schema → node tools/plugin.mjs check " + id
                + " --strict → trial / node tools/plugin.mjs test " + id + " → node tools/plugin.mjs pack " + id
                + " --zip.\n\nSee docs/PLUGIN-GUIDE.md and docs/PLUGINS.md. Official kit references follow future "
                + "official kit fixes. No game art is included.\n")));

            _files.RootCreate(id);
            _files.Write(id, "plugin.json", Encoding.UTF8.GetBytes(ManifestText(manifest)));
            foreach (var (rel, data) in files) _files.Write(id, rel, data, generated: true);
            var authoring = M("template", tpl.Id,
                "target", target != null ? StudioTargets.TargetSpec(target) : "",
                "options", made.Options ?? options);
            _files.WriteSidecar(id, ".studio.json",
                Encoding.UTF8.GetBytes(ManifestText(M("v", 1.0, "authoring", authoring))));
            _registry?.NoteChanged();
            return BuildState(id, true);
        }

        /// <summary>`GAMEPLAY_TEMPLATES` + `PRESENTATION_TEMPLATES`：POST /plugins 里带 `build` 的模板还会跑生成物校验。</summary>
        static readonly string[] WizardChecked = { "bond", "item", "trait", "offers", "rules", "theme", "notices", "fx", "skins" };
        /// <summary>`PRESENTATION_TEMPLATES`：生成物按严格模式检查（警告也算失败）。</summary>
        static readonly string[] WizardStrict = { "theme", "notices", "fx", "skins" };

        /// <summary>`authoring.validateDraftAsync`：已有文件夹走暂存副本检查，否则只生成并检查生成物。</summary>
        Dictionary<string, object> ValidateDraft(Dictionary<string, object> input)
        {
            try
            {
                string id = Get(input, "id") as string;
                if (id != null && _files.Ids().Contains(id))
                    return StudioAuthoringSave.CheckDraft(_files, _candidates, _gameplay, _targetIndex, _authoring,
                        _root, id, input);
                StudioAuthoringSave.GenerateForDraft(id, input, _targetIndex, _authoring, _root, _gameplay);
                return M("ok", true, "problems", new List<object>());
            }
            catch (StudioError e)
            {
                return M("ok", false, "problems", new List<object> { M(
                    "code", e.Code ?? "PLUGIN_STUDIO_REQUEST",
                    "path", Get(e.Params, "where") as string ?? "",
                    "message", Get(e.Params, "detail") as string ?? e.Message) });
            }
            catch (Exception e)
            {
                return M("ok", false, "problems", new List<object> { M(
                    "code", "PLUGIN_STUDIO_REQUEST", "path", "", "message", e.Message) });
            }
        }

        /// <summary>
        /// `authoring.generate` 的收尾（`checkGameplayDraft`）：把生成物写进一个临时文件夹再跑 `checkGameplayFolder`
        /// （与原版一样，失败时线上目录里什么都不留）；第一条问题按 `{ where, detail }` 抛出。
        /// </summary>
        void CheckWizardDraft(string id, Dictionary<string, object> manifest, Dictionary<string, object> files, bool strict)
        {
            string tmp = Path.Combine(Path.GetTempPath(), "sp-studio-check-" + Guid.NewGuid().ToString("N"));
            string dir = Path.Combine(tmp, id);
            try
            {
                Directory.CreateDirectory(dir);
                var utf8 = new UTF8Encoding(false);
                File.WriteAllText(Path.Combine(dir, "plugin.json"), ManifestText(manifest), utf8);
                foreach (var kv in files)
                {
                    string abs = Path.Combine(new[] { dir }.Concat(kv.Key.Split('/')).ToArray());
                    Directory.CreateDirectory(Path.GetDirectoryName(abs) ?? dir);
                    if (kv.Value is byte[] bytes) File.WriteAllBytes(abs, bytes);
                    else if (kv.Value is string text) File.WriteAllText(abs, text, utf8);
                }
                var checkedResult = _gameplay.CheckFolder(dir, strict, updateLock: false, enforceLimits: false);
                if (checkedResult.Ok) return;
                var p = checkedResult.Problems.Count > 0 ? checkedResult.Problems[0] as Dictionary<string, object> : null;
                throw new StudioError(Wire.Str(Get(p, "code")) ?? "PLUGIN_STUDIO_REQUEST", 400,
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["where"] = Wire.Str(Get(p, "path")) ?? "",
                        ["detail"] = Wire.Str(Get(p, "message")) ?? "",
                    });
            }
            finally
            {
                try { Directory.Delete(tmp, true); } catch (Exception) { /* 已经没了 */ }
            }
        }

        /// <summary>`createPlugin` 对 `build` 结果的校验：`operators` 里每条 `<record>.kit.dsl` 的 pluginId 与 DSL 校验、
        /// `dsl` 里每份预置 spec 的校验（与原版同一组错误码 / where / 文案）。</summary>
        static void ValidateWizardFiles(StudioWizard.Made made, string id) => StudioWizard.ValidateFiles(made, id);

        /// <summary>`console.js consoleOptions(raw)`：默认场景 + 战术卡的 `supported`（有没有战斗部分）+ 悬赏卡。</summary>
        static Dictionary<string, object> ConsoleOptions(Dictionary<string, object> data)
        {
            var choicesRaw = Get(data, "choices") as Dictionary<string, object>;
            var cards = choicesRaw != null ? Get(choicesRaw, "cards") as Dictionary<string, object> : null;
            var tactics = Get(cards, "tactic") as List<object> ?? new List<object>();
            var effects = Get(data, "effects") as Dictionary<string, object>;
            var choices = new List<object>();
            foreach (var cRaw in tactics)
            {
                var c = cRaw is Dictionary<string, object> cd
                    ? new Dictionary<string, object>(cd, StringComparer.Ordinal)
                    : new Dictionary<string, object>(StringComparer.Ordinal);
                string effectId = Get(c, "effectId") as string;
                var effect = effectId != null && effects != null && effects.TryGetValue(effectId, out var eff)
                    ? eff as Dictionary<string, object> : null;
                c["supported"] = Stronghold.Sim.Choices.HasBattlePart(effect);
                choices.Add(c);
            }
            return M("scenario", Stronghold.Sim.StudioScenario.NewScenario(),
                "choices", choices,
                "bounties", Get(cards, "bounty") as List<object> ?? new List<object>());
        }

        /// <summary>`index.js fix(id, body)`：跑一键修复，答 `stateOf(id, true)` + `fixed: { code, did }`。</summary>
        async Task<bool> FixAsync(HttpContext ctx, string id, Dictionary<string, object> body)
        {
            string code = TextValue(Get(body, "code"), 64);
            if (!AutoFix.TryGetValue(code, out string name))
                throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    { ["detail"] = (code.Length > 40 ? code.Substring(0, 40) : code) + " has no one-click fix" });
            var at = Get(body, "at") is List<object> ? KeyList(Get(body, "at")) : null;
            string file = Get(body, "file") is string fs ? fs : null;
            var parms = Get(body, "params") is Dictionary<string, object> pd ? pd : new Dictionary<string, object>(StringComparer.Ordinal);
            string dir = _files.Root(id);
            string did;
            if (name == "pack")
            {
                var r = _pack.Pack(dir);
                did = Equals(Get(r, "wrote"), true) ? "packed" : "not packed";
            }
            else if (name == "moveOut")
            {
                if (file == null || !Stronghold.Sim.Manifests.IsPackPath(file))
                    throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                        new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = "no file" });
                var check = _check.Check(dir, "plugins/" + id + "/");
                bool flagged = (Arr(Get(check, "issues")) ?? new List<object>())
                    .OfType<Dictionary<string, object>>()
                    .Any(i => Equals(Get(i, "code"), "PLUGIN_FILE_TYPE") && Equals(Get(i, "file"), file));
                if (!flagged)
                    throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                        new Dictionary<string, object>(StringComparer.Ordinal)
                        { ["detail"] = (file.Length > 80 ? file.Substring(0, 80) : file) + " is a file the plugin may carry" });
                did = "moved to plugins/" + _files.MoveOut(id, file);
            }
            else
            {
                var p = OpenPlugin(id);
                did = FixOne(name, p, at, file, parms);
                p.Save();
            }
            _registry?.NoteChanged();
            var state = BuildState(id, true);
            state["fixed"] = M("code", code, "did", did);
            await WriteJsonAsync(ctx, 200, state);
            return true;
        }

        /// <summary>错误码 → `PLUGIN_ERRORS[code].autofix`（`shared/plugins/errors.js` 的那 19 个）。</summary>
        static readonly Dictionary<string, string> AutoFix = new(StringComparer.Ordinal)
        {
            ["PLUGIN_MANIFEST_VERSION"] = "setManifest",
            ["PLUGIN_ID_MISMATCH"] = "dropField",
            ["PLUGIN_FIELD_UNKNOWN"] = "dropField",
            ["PLUGIN_VERSION"] = "setVersion",
            ["PLUGIN_APP"] = "setApp",
            ["PLUGIN_APP_MISMATCH"] = "setApp",
            ["PLUGIN_API"] = "setApi",
            ["PLUGIN_SCOPE"] = "setScope",
            ["PLUGIN_LANG_ONLY"] = "dropField",
            ["PLUGIN_PERMISSION_MISSING"] = "addPermission",
            ["PLUGIN_PERMISSION_UNUSED"] = "dropPermission",
            ["PLUGIN_FILE_TYPE"] = "moveOut",
            ["PLUGIN_ASSET_IGNORED"] = "dropAsset",
            ["PLUGIN_REF"] = "dropAsset",
            ["PLUGIN_SPINE_PAGES"] = "setTextures",
            ["PLUGIN_LOCK"] = "pack",
            ["PLUGIN_LOCK_MISSING"] = "pack",
            ["PLUGIN_LOCK_STALE"] = "pack",
            ["PLUGIN_CONTENT_PERMISSION"] = "addPermission",
        };

        /// <summary>`edit.js FIXES`：每个修复改清单 / 覆盖层，返回一句做了什么。</summary>
        string FixOne(string name, OpenPluginState p, List<string> at, string file, Dictionary<string, object> parms)
        {
            var m = p.Manifest;
            switch (name)
            {
                case "setManifest":
                    m["manifest"] = 2.0;
                    return "manifest 2";
                case "setVersion":
                    m["version"] = "1.0.0";
                    return "version 1.0.0";
                case "setApp":
                    {
                        string app = AppRangeNow();
                        m["app"] = app;
                        return "app " + app;
                    }
                case "setApi":
                    m["api"] = 2.0;
                    return "api 2";
                case "setScope":
                    {
                        var kindDef = Obj(KitShared.Get(Stronghold.Sim.Manifests.PLUGIN_CLASSES,
                            Wire.Str(Get(m, "class")) ?? ""));
                        var defaults = Arr(Get(kindDef, "defaultScope")) ?? new List<object> { "room", "personal" };
                        var list = new List<object>(defaults);
                        m["scope"] = list;
                        return "scope " + string.Join(",", list.Cast<object>().Select(Wire.Str));
                    }
                case "dropField":
                    {
                        string k = at != null && at.Count > 0 ? at[0] : null;
                        if (string.IsNullOrEmpty(k) || k == "manifest" || k == "class" || k == "assets")
                            throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                                new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = "no field to remove" });
                        m.Remove(k);
                        return "removed \"" + k + "\"";
                    }
                case "addPermission":
                    {
                        string need = Wire.Str(Get(parms, "need")) ?? "";
                        if (!System.Text.RegularExpressions.Regex.IsMatch(need, "^[a-z.]+$"))
                            throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                                new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = "no permission named" });
                        var list = (Arr(Get(m, "permissions")) ?? new List<object>())
                            .Where(x => x is string).ToList();
                        if (!list.Contains(need)) list.Add(need);
                        m["permissions"] = list;
                        return "added permission " + need;
                    }
                case "dropPermission":
                    {
                        string perm = Wire.Str(Get(parms, "permission")) ?? "";
                        var loaded = Get(_registry?.CheckFolder(_files.Root(p.Id)) ?? new Dictionary<string, object>(), "plugin")
                            as PackIndex.Loaded;
                        if (loaded?.Content != null
                            && Stronghold.Sim.PluginTraits.OperatorTraitPermissions(
                                M("documents", loaded.Content.Documents), m).Contains(perm))
                            throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                                new Dictionary<string, object>(StringComparer.Ordinal)
                                { ["detail"] = "permission is used by record kits or traits" });
                        var list = (Arr(Get(m, "permissions")) ?? new List<object>())
                            .Where(x => !Equals(x, perm)).ToList();
                        if (list.Count > 0) m["permissions"] = list;
                        else m.Remove("permissions");
                        return "removed permission " + perm;
                    }
                case "dropAsset":
                    {
                        var path = at != null && at.Count > 0 && at[0] == "assets"
                            ? at.Skip(1).ToList() : null;
                        if (path == null || path.Count == 0
                            || !StudioEdit.DeleteIn((Dictionary<string, object>)p.Overlay, path, Math.Min(path.Count - 1, 2)))
                            throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                                new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = "no write to remove" });
                        return "removed assets." + string.Join(".", path);
                    }
                case "setTextures":
                    {
                        string atlas = file ?? "";
                        var pages = AtlasPages(p.Id, atlas);
                        int n = 0;
                        void Walk(object node)
                        {
                            if (!(node is Dictionary<string, object> d)) return;
                            if (Get(d, "skel") is string skel)
                            {
                                string a = Get(d, "atlas") is string aa ? aa
                                    : System.Text.RegularExpressions.Regex.Replace(skel, "\\.skel$", ".atlas");
                                if (a == atlas)
                                {
                                    d["textures"] = pages.Cast<object>().ToList();
                                    n++;
                                }
                                return;
                            }
                            foreach (var v in d.Values) Walk(v);
                        }
                        Walk(p.Overlay);
                        if (n == 0)
                            throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                                new Dictionary<string, object>(StringComparer.Ordinal)
                                { ["detail"] = "no model with the atlas " + atlas });
                        return "textures of " + atlas + ": " + string.Join(", ", pages);
                    }
            }
            throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = name + " has no one-click fix" });
        }

        /// <summary>`templates/index.js appRangeNow`：这个版本的次版本线（0.3.1 → "&gt;=0.3.0 &lt;0.4.0"）。</summary>
        internal static string AppRangeNow()
        {
            var mth = System.Text.RegularExpressions.Regex.Match(Stronghold.Sim.Manifests.PLUGIN_APP_VERSION, "^(\\d+)\\.(\\d+)\\.");
            if (!mth.Success) return "*";
            int major = int.Parse(mth.Groups[1].Value), minor = int.Parse(mth.Groups[2].Value);
            return ">=" + major + "." + minor + ".0 <" + major + "." + (minor + 1) + ".0";
        }

        /// <summary>`edit.js atlasPages(files, id, atlasRel)`：图集所在文件夹 + 每页的文件名。</summary>
        List<string> AtlasPages(string id, string atlasRel)
        {
            string text = File.ReadAllText(_files.Resolve(id, atlasRel));
            var info = SpineAtlas.Info(text);
            int slash = atlasRel.LastIndexOf('/');
            string folder = slash >= 0 ? atlasRel.Substring(0, slash + 1) : "";
            return (Arr(Get(info, "pages")) ?? new List<object>()).Select(p => folder + Wire.Str(p)).ToList();
        }

        /// <summary>`index.js readJson`：最多 limit 字节的 JSON 对象。</summary>
        static async Task<Dictionary<string, object>> ReadJsonAsync(HttpContext ctx, long limit)
        {
            var bytes = await ReadBodyAsync(ctx, limit);
            string text = System.Text.Encoding.UTF8.GetString(bytes);
            if (text.Length == 0) text = "{}";
            object v;
            try { v = Json.Parse(text); }
            catch (Exception)
            {
                throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = "the body is not JSON" });
            }
            if (!(v is Dictionary<string, object> obj))
                throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = "the body is not a JSON object" });
            return obj;
        }

        /// <summary>`index.js text`：字符串或数字转字符串，别的给空串，截前 max 个字符。</summary>
        static string TextValue(object v, int max)
        {
            string s = v is string str ? str : v is double d ? GameLogicShared.JsNum(d) : "";
            return s.Length > max ? s.Substring(0, max) : s;
        }

        /// <summary>`index.js keyList`：最多 16 个键，字符串 / 数字转字符串，别的给 '?'。</summary>
        static List<string> KeyList(object raw)
        {
            var outp = new List<string>();
            if (!(raw is List<object> list)) return outp;
            foreach (var k in list.Take(16))
                outp.Add(k is string s ? s : k is double d ? GameLogicShared.JsNum(d) : "?");
            return outp;
        }

        /// <summary>`edit.js openPlugin`：清单与覆盖层（inline 或它点名的 .json），保存时只写变过的。</summary>
        sealed class OpenPluginState
        {
            public Dictionary<string, object> Manifest;
            public object Overlay;
            public string OverlayFile;
            public string Id => _id;
            readonly DraftFiles _files;
            readonly string _id;
            readonly string _beforeManifest, _beforeOverlay;

            public OpenPluginState(DraftFiles files, string id, Dictionary<string, object> manifest, object overlay,
                string overlayFile, string beforeManifest, string beforeOverlay)
            {
                _files = files; _id = id; Manifest = manifest; Overlay = overlay; OverlayFile = overlayFile;
                _beforeManifest = beforeManifest; _beforeOverlay = beforeOverlay;
            }

            public void Save()
            {
                if (OverlayFile != null && Wire.Stringify(Overlay) != _beforeOverlay)
                    _files.Write(_id, OverlayFile, System.Text.Encoding.UTF8.GetBytes(ManifestText(Overlay)));
                if (Wire.Stringify(Manifest) != _beforeManifest)
                    _files.Write(_id, "plugin.json", System.Text.Encoding.UTF8.GetBytes(ManifestText(Manifest)));
            }
        }

        OpenPluginState OpenPlugin(string id) => OpenPlugin(new DraftFiles(_files, null), id);

        OpenPluginState OpenPlugin(DraftFiles files, string id)
        {
            string abs = files.Stat(id, "plugin.json");
            Dictionary<string, object> manifest;
            try { manifest = Json.Parse(File.ReadAllText(abs)) as Dictionary<string, object>; }
            catch (Exception e)
            {
                throw new StudioError("PLUGIN_JSON", 409, new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["file"] = "plugin.json", ["detail"] = e.Message,
                }, "plugin.json cannot be read");
            }
            if (manifest == null)
                throw new StudioError("PLUGIN_MANIFEST_SHAPE", 409, new Dictionary<string, object>(),
                    "plugin.json is not an object");
            string overlayFile = null;
            object overlay;
            if (Get(manifest, "assets") is string rel && Stronghold.Sim.Manifests.IsPackPath(rel))
            {
                overlayFile = rel;
                try { overlay = Json.Parse(File.ReadAllText(files.Resolve(id, overlayFile))); }
                catch (Exception) { overlay = new Dictionary<string, object>(StringComparer.Ordinal); }
                if (!(overlay is Dictionary<string, object>)) overlay = new Dictionary<string, object>(StringComparer.Ordinal);
            }
            else
            {
                if (!(Get(manifest, "assets") is Dictionary<string, object>))
                    manifest["assets"] = new Dictionary<string, object>(StringComparer.Ordinal);
                overlay = manifest["assets"];
            }
            return new OpenPluginState(files, id, manifest, overlay, overlayFile,
                Wire.Stringify(manifest), overlayFile != null ? Wire.Stringify(overlay) : null);
        }

        static readonly Regex MetaText = new("^[a-z]{2}$", RegexOptions.Compiled);
        static readonly Regex MetaTextRegion = new("^[a-z]{2}-[A-Z]{2}$", RegexOptions.Compiled);
        static readonly Regex MetaListSplit = new("[,，、\\n]", RegexOptions.Compiled);

        /// <summary>`edit.js editMeta`：表单的基本字段（name / description / version / authors / license / credits / homepage / scope）。</summary>
        void EditMeta(OpenPluginState p, object fieldsRaw, string lang)
        {
            var m = p.Manifest;
            string code = lang != null && (MetaText.IsMatch(lang) || MetaTextRegion.IsMatch(lang)) ? lang : "zh";
            if (!(fieldsRaw is Dictionary<string, object> fields)) return;
            foreach (var kv in fields)
            {
                string k = kv.Key;
                object v = kv.Value;
                string kind = k switch
                {
                    "name" => "text",
                    "description" => "longtext",
                    "version" => "version",
                    "authors" => "list",
                    "license" => "line",
                    "credits" => "line",
                    "homepage" => "line",
                    "scope" => "scope",
                    _ => null,
                };
                if (kind == null)
                    throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                        new Dictionary<string, object>(StringComparer.Ordinal)
                        { ["detail"] = k + " is not a field the studio edits" });
                string str = v is string s ? s : v is double d ? GameLogicShared.JsNum(d) : "";
                if (kind == "text" || kind == "longtext")
                {
                    string text = str.Trim();
                    int cap = kind == "text" ? 60 : 500;
                    if (text.Length > cap) text = text.Substring(0, cap);
                    Dictionary<string, object> cur;
                    if (Get(m, k) is Dictionary<string, object> curObj)
                        cur = new Dictionary<string, object>(curObj, StringComparer.Ordinal);
                    else if (Get(m, k) is string oldText && oldText.Length > 0)
                        cur = M(Get(m, "sourceLang") as string ?? "zh", oldText);
                    else cur = new Dictionary<string, object>(StringComparer.Ordinal);
                    if (text.Length > 0) cur[code] = text; else cur.Remove(code);
                    if (cur.Count > 0) m[k] = cur; else m.Remove(k);
                }
                else if (kind == "version")
                {
                    string semver = str.Trim();
                    if (!Stronghold.Sim.Manifests.IsSemver(semver))
                        throw new StudioError("PLUGIN_VERSION", 400, new Dictionary<string, object>(),
                            (semver.Length > 40 ? semver.Substring(0, 40) : semver) + " is not a version");
                    m["version"] = semver;
                }
                else if (kind == "list")
                {
                    IEnumerable<string> items = v is List<object> arr
                        ? arr.Select(x => x is string xs ? xs : "")
                        : MetaListSplit.Split(str);
                    var list = items.Select(x => x.Trim())
                        .Select(x => x.Length > 200 ? x.Substring(0, 200) : x)
                        .Where(x => x.Length > 0).Take(32).Cast<object>().ToList();
                    if (list.Count > 0) m[k] = list; else m.Remove(k);
                }
                else if (kind == "line")
                {
                    string line = str.Trim();
                    int cap = k == "homepage" ? 300 : k == "credits" ? 500 : 100;
                    if (line.Length > cap) line = line.Substring(0, cap);
                    if (line.Length > 0) m[k] = line; else m.Remove(k);
                }
                else if (kind == "scope")
                {
                    var kindDef = Obj(KitShared.Get(Stronghold.Sim.Manifests.PLUGIN_CLASSES,
                        Wire.Str(Get(m, "class")) ?? ""));
                    var allowed = Arr(Get(kindDef, "scopes")) ?? new List<object>();
                    var list = (v is List<object> l ? l : new List<object>())
                        .Where(x => allowed.Contains(x)).ToList();
                    if (list.Count == 0)
                        throw new StudioError("PLUGIN_SCOPE", 400, new Dictionary<string, object>(), "no scope");
                    m["scope"] = allowed.Where(x => list.Contains(x)).ToList();
                }
            }
        }

        /// <summary>`index.js saveSections`：合法的 sections（模板存在、目标解析得到，前 64 个）写进侧记。</summary>
        void SaveSections(string id, object sectionsRaw)
        {
            var (targets, _) = _targetIndex.Get();
            var clean = new List<object>();
            if (sectionsRaw is List<object> sections)
                foreach (var sRaw in sections)
                {
                    var s = Obj(sRaw);
                    if (s == null) continue;
                    string template = Get(s, "template") as string;
                    if (StudioTemplates.ById(template) == null) continue;
                    if (!(Get(s, "target") is string target)) continue;
                    if (StudioTargets.TargetOf(targets, target) == null) continue;
                    clean.Add(M("template", template, "target", target));
                    if (clean.Count >= 64) break;
                }
            var side = new Dictionary<string, object>(StringComparer.Ordinal);
            try
            {
                string text = _files.ReadSidecar(id, ".studio.json");
                if (text != null && Json.Parse(text) is Dictionary<string, object> parsed)
                    side = new Dictionary<string, object>(parsed, StringComparer.Ordinal);
                else if (text == null)
                    side = new Dictionary<string, object>(StringComparer.Ordinal);
            }
            catch (Exception) { side = new Dictionary<string, object>(StringComparer.Ordinal); }
            var payload = new Dictionary<string, object>(side, StringComparer.Ordinal)
            {
                ["v"] = 1.0,
                ["sections"] = clean,
            };
            _files.WriteSidecar(id, ".studio.json", System.Text.Encoding.UTF8.GetBytes(ManifestText(payload)));
        }

        /// <summary>`ref` / `clear` 的收尾：槽位不再点名的文件删掉。</summary>
        void RemoveUnnamed(string id, OpenPluginState p, List<object> before)
        {
            var still = StudioEdit.FilesOfOverlay(p.Overlay);
            foreach (var relRaw in before)
                if (relRaw is string rel && !still.Contains(rel))
                {
                    try { _files.Remove(id, rel); } catch (Exception) { /* 已经没了 */ }
                }
        }



        /// <summary>
        /// `index.js servePluginFile`：只发工坊写得出的文件类型（美术 / 模型 / 音频 / 字体 / JSON / 文档，绝不放页面或
        /// 脚本进这个源），并带 sandbox 头。
        /// </summary>
        async Task ServePluginFileAsync(HttpContext ctx, string id, string rel)
        {
            string abs = _files.Stat(id, rel);
            string ext = Stronghold.Sim.Manifests.ExtOf(rel);
            if (Array.IndexOf(StudioFiles.Writable, ext) < 0
                || (StaticSite.MimeOf(Path.GetExtension(abs).ToLowerInvariant()) == null && ext != ".skel"))
                throw new StudioError("PLUGIN_STUDIO_PATH", 404,
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = rel });
            ctx.Response.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox; frame-ancestors 'none'";
            ctx.Response.Headers["Cross-Origin-Resource-Policy"] = "same-origin";
            await _site.SendFileAsync(ctx, abs, "no-cache");
        }

        /// <summary>`index.js api`：已移植的 `STUDIO_ROUTES`；true = 已回答。</summary>
        async Task<bool> ApiAsync(HttpContext ctx, string route)
        {
            bool read = HttpMethods.IsGet(ctx.Request.Method) || HttpMethods.IsHead(ctx.Request.Method);
            if ((route == "forge/preview" || route == "forge/import") && HttpMethods.IsPost(ctx.Request.Method))
            {
                // `POST /studio/api/forge/{preview,import}`：Forge 包的预览 / 导入（报告 + 产品；安全码 400）。
                if (!MayChange(ctx)) return false;
                var body = await ReadJsonAsync(ctx, 160L * 1024 * 1024);
                var result = ForgeRun(body, route == "forge/preview");
                var issues = Get(result, "issues") as List<object> ?? new List<object>();
                foreach (var iRaw in issues)
                {
                    if (iRaw is Dictionary<string, object> issue && ForgeSafety.Contains(Get(issue, "code") as string))
                        throw new StudioError((string)Get(issue, "code"), 400,
                            new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = Get(issue, "detail") },
                            Get(issue, "detail") as string);
                }
                if (route == "forge/import" && Equals(Get(result, "wrote"), true)) _registry?.NoteChanged();
                var report = Get(result, "report") as Dictionary<string, object>;
                var products = Get(report, "products") as List<object> ?? new List<object>();
                await WriteJsonAsync(ctx, 200, new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["report"] = report,
                    ["plugins"] = products.Select(p => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["id"] = p is Dictionary<string, object> pd ? Get(pd, "id") : null,
                        ["class"] = p is Dictionary<string, object> pc ? Get(pc, "class") : null,
                    }).ToList(),
                });
                return true;
            }
            if (route == "targets" && read)
            {
                // `GET /studio/api/targets?q=&kinds=&limit=`：名字 / 别名 / 键的模糊搜索，按 kinds 过滤、按档排序。
                var query = ctx.Request.Query;
                string q = query.TryGetValue("q", out var qv) ? qv.ToString() : "";
                string kindsRaw = query.TryGetValue("kinds", out var kv) ? kv.ToString() : "";
                var kinds = kindsRaw.Split(',')
                    .Where(k => Array.IndexOf(StudioTargets.KindOrder, k) >= 0).ToList();
                double limitNumber = 40;
                if (query.TryGetValue("limit", out var lv)
                    && double.TryParse(lv.ToString(), System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var parsed)
                    && !double.IsNaN(parsed) && parsed != 0)
                    limitNumber = parsed;
                int limit = (int)Math.Min(200.0, Math.Max(1.0, limitNumber));
                var (targets, _) = _targetIndex.Get();
                var list = new List<object>();
                foreach (var t in StudioTargets.Search(targets, q, kinds.Count > 0 ? kinds : null, limit)) list.Add(t);
                await WriteJsonAsync(ctx, 200, new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["targets"] = list,
                });
                return true;
            }
            if (route == "suggest-id" && read)
            {
                var query = ctx.Request.Query;
                string spec = query.TryGetValue("target", out var tv) ? tv.ToString() : "";
                var (targets, _) = _targetIndex.Get();
                var target = spec.Length > 0 ? StudioTargets.TargetOf(targets, spec) : null;
                var taken = new HashSet<string>(StringComparer.Ordinal);
                try
                {
                    foreach (var entry in Directory.EnumerateFileSystemEntries(_pluginsDir))
                        taken.Add(Path.GetFileName(entry).ToLowerInvariant());
                }
                catch (DirectoryNotFoundException) { /* 还没有 plugins/ */ }
                await WriteJsonAsync(ctx, 200, new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = SuggestId(query.TryGetValue("name", out var nv) ? nv.ToString() : "",
                        target, query.TryGetValue("template", out var tplv) ? tplv.ToString() : "", taken),
                });
                return true;
            }
            if (route == "authoring" && read)
            {
                // `GET /studio/api/authoring?template=&target=`：向导要的默认值、字段、备选与上下限。
                var query = ctx.Request.Query;
                string templateId = query.TryGetValue("template", out var tv) ? tv.ToString() : null;
                string targetSpec = query.TryGetValue("target", out var sv) ? sv.ToString() : null;
                await WriteJsonAsync(ctx, 200, _authoring.Details(templateId, targetSpec));
                return true;
            }
            if (route == "dsl-example" && read)
            {
                var query = ctx.Request.Query;
                string name = query.TryGetValue("name", out var nv) ? nv.ToString() : null;
                string id = query.TryGetValue("id", out var iv) ? iv.ToString() : "";
                if (id.Length == 0) id = "draft-plugin";
                await WriteJsonAsync(ctx, 200, StudioAuthoring.DslExample(name, id));
                return true;
            }
            if (route == "validate-dsl" && HttpMethods.IsPost(ctx.Request.Method))
            {
                // `POST /studio/api/validate-dsl`：`{ spec }` 的 DSL 校验；`{ draft }` 是整份草稿的生成 + 暂存检查。
                if (!MayChange(ctx)) return false;
                var body = await ReadJsonAsync(ctx, 160L * 1024 * 1024);
                if (Get(body, "draft") != null)
                {
                    await WriteJsonAsync(ctx, 200, ValidateDraft(Get(body, "draft") as Dictionary<string, object>));
                    return true;
                }
                await WriteJsonAsync(ctx, 200, _authoring.ValidateSpec(Get(body, "spec")));
                return true;
            }
            if (route == "slots" && read)
            {
                // `GET /studio/api/slots?template=&target=`：这个模板给这个目标填的地方。
                var query = ctx.Request.Query;
                string templateId = query.TryGetValue("template", out var tv) ? tv.ToString() : "";
                var tpl = StudioTemplates.ById(templateId);
                if (tpl == null)
                    throw new StudioError("PLUGIN_STUDIO_TEMPLATE", 404,
                        new Dictionary<string, object>(StringComparer.Ordinal) { ["template"] = TextOf(templateId, 40) });
                var (targets, manifest) = _targetIndex.Get();
                string spec = query.TryGetValue("target", out var sv) ? sv.ToString() : "";
                var target = StudioTargets.TargetOf(targets, spec);
                if (target == null)
                    throw new StudioError("PLUGIN_STUDIO_TARGET", 404,
                        new Dictionary<string, object>(StringComparer.Ordinal) { ["target"] = TextOf(spec, 80) });
                var slots = new List<object>();
                if (Array.IndexOf(tpl.Kinds, (string)target["kind"]) >= 0)
                    foreach (var s in StudioTemplates.SlotsOf(tpl, target, manifest)) slots.Add(s);
                await WriteJsonAsync(ctx, 200, new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["template"] = tpl.Id,
                    ["target"] = target,
                    ["slots"] = slots,
                });
                return true;
            }
            if (route == "plugins" && read)
            {
                // `GET /studio/api/plugins`：plugins/ 下每个文件夹的名字 / 版本 / 类、状态、问题与告警。
                var plugins = _registry != null
                    ? StudioPlugins.List(_registry, _pluginsDir, Manifests.PLUGIN_APP_VERSION)
                    : new List<object>();
                await WriteJsonAsync(ctx, 200, new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["plugins"] = plugins,
                });
                return true;
            }
            if (route == "plugins" && HttpMethods.IsPost(ctx.Request.Method))
            {
                // `POST /studio/api/plugins`：新建插件（外观模板；带 build 的向导模板还没移植）。
                if (!MayChange(ctx)) return false;
                var body = await ReadJsonAsync(ctx, 64 * 1024);
                await WriteJsonAsync(ctx, 201, CreatePlugin(body));
                return true;
            }
            if (route == "plugins/remove" && HttpMethods.IsPost(ctx.Request.Method))
            {
                // `POST /studio/api/plugins/remove`：每个 id 挪进 `plugins/_removed/<id>-<时间>/`（从不删除）。
                if (!MayChange(ctx)) return false;
                var body = await ReadJsonAsync(ctx, 16 * 1024);
                await WriteJsonAsync(ctx, 200, RemovePlugins(body));
                return true;
            }
            // `plugins/<id>[/<sub>]`：状态 / zip / preview、文件（`files/*` 或 `f/<hash8>/*`）与写操作。
            var pm = PluginRoute.Match(route);
            if (pm.Success)
            {
                string id = StudioPaths.DecodeComponent(pm.Groups[1].Value);
                string sub = pm.Groups[2].Success ? pm.Groups[2].Value : "";
                if (!Stronghold.Sim.Manifests.IsPluginId(id))
                    throw new StudioError("PLUGIN_ID", 400, new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["id"] = TextOf(id, 40),
                    });
                if (read)
                {
                    if (sub.Length == 0)
                    {
                        // `GET /studio/api/plugins/<id>`：清单、文件、sections、校验、注册表视图、锁。
                        await StateOfAsync(ctx, id, Keyed(ctx));
                        return true;
                    }
                    if (sub == "preview")
                    {
                        // `GET /studio/api/plugins/<id>/preview`：此刻的素材覆盖合成（ops + issues）。
                        await WriteJsonAsync(ctx, 200, _preview.Preview(id));
                        return true;
                    }
                    if (sub == "zip")
                    {
                        // `GET /studio/api/plugins/<id>/zip`：文件夹打成的 zip（下载；不打包）。
                        string zipDir = _files.Root(id);
                        if (HttpMethods.IsHead(ctx.Request.Method))
                        {
                            ctx.Response.StatusCode = 200;
                            ctx.Response.ContentType = "application/zip";
                            ctx.Response.Headers["Cache-Control"] = "no-store";
                            return true;
                        }
                        var z = Stronghold.Server.ZipWrite.ZipPlugin(zipDir, id);
                        ctx.Response.StatusCode = 200;
                        ctx.Response.ContentType = "application/zip";
                        ctx.Response.Headers["Cache-Control"] = "no-store";
                        ctx.Response.Headers["Content-Disposition"] = "attachment; filename=\"" + z.name + "\"";
                        ctx.Response.ContentLength = z.body.Length;
                        await ctx.Response.Body.WriteAsync(z.body, 0, z.body.Length);
                        return true;
                    }
                    var fm = PluginFileRoute.Match(sub);
                    if (fm.Success)
                    {
                        string rel = string.Join("/", fm.Groups[1].Value.Split('/').Select(StudioPaths.DecodeComponent));
                        await ServePluginFileAsync(ctx, id, rel);
                        return true;
                    }
                    return false;
                }
                // 写请求：工坊自己的页面（isStudioChange）且带对钥匙。
                if (!MayChange(ctx)) return false;
                if (HttpMethods.IsPut(ctx.Request.Method) && sub == "manifest")
                {
                    var body = await ReadBodyAsync(ctx, 1024 * 1024);
                    Dictionary<string, object> v;
                    try { v = Json.Parse(System.Text.Encoding.UTF8.GetString(body)) as Dictionary<string, object>; }
                    catch (Exception e)
                    {
                        throw new StudioError("PLUGIN_JSON", 400, new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["file"] = "plugin.json", ["detail"] = e.Message,
                        });
                    }
                    if (v == null) throw new StudioError("PLUGIN_MANIFEST_SHAPE", 400, new Dictionary<string, object>());
                    _files.Root(id);
                    _files.Write(id, "plugin.json", System.Text.Encoding.UTF8.GetBytes(ManifestText(v)));
                    _registry?.NoteChanged();
                    await StateOfAsync(ctx, id, true);
                    return true;
                }
                var fileRoute = PluginFilesOnlyRoute.Match(sub);
                if (fileRoute.Success && HttpMethods.IsPut(ctx.Request.Method))
                {
                    // `PUT …/files/*`：整份文件写进候选，严格检查通过才提交（坏 png / 新问题都拒绝）。
                    string rel = string.Join("/", fileRoute.Groups[1].Value.Split('/').Select(StudioPaths.DecodeComponent));
                    var bytes = await ReadBodyAsync(ctx, 64L * 1024 * 1024);
                    _files.ResolveForWrite(id, rel);
                    EditMediaDraft(id, files => files.Write(id, rel, bytes));
                    _registry?.NoteChanged();
                    await StateOfAsync(ctx, id, true);
                    return true;
                }
                if (fileRoute.Success && HttpMethods.IsDelete(ctx.Request.Method))
                {
                    string rel = string.Join("/", fileRoute.Groups[1].Value.Split('/').Select(StudioPaths.DecodeComponent));
                    _files.Remove(id, rel);
                    _registry?.NoteChanged();
                    await StateOfAsync(ctx, id, true);
                    return true;
                }
                if (HttpMethods.IsPost(ctx.Request.Method) && sub == "slot")
                {
                    // `POST …/slot`：拖进来的文件进槽位（体上限 160 MB 装 base64 素材）。
                    var slotBody = await ReadJsonAsync(ctx, 160L * 1024 * 1024);
                    PutSlot(id, slotBody);
                    _registry?.NoteChanged();
                    await StateOfAsync(ctx, id, true);
                    return true;
                }
                if (HttpMethods.IsPost(ctx.Request.Method))
                {
                    if (sub == "authoring")
                    {
                        // `POST /studio/api/plugins/<id>/authoring`：向导保存（`authoring.saveAsync`）—— 生成物与现有文档
                        // 按字段合并，写进候选目录、严格检查通过后才提交，最后答 `changed(id)`。
                        if (!MayChange(ctx)) return false;
                        var input = await ReadJsonAsync(ctx, 160L * 1024 * 1024);
                        StudioAuthoringSave.Save(_files, _candidates, _gameplay, _targetIndex, _authoring, _root, id, input);
                        _registry?.NoteChanged();
                        await StateOfAsync(ctx, id, true);
                        return true;
                    }
                    var body = await ReadJsonAsync(ctx, 256 * 1024);
                    if (sub == "meta")
                    {
                        var p = OpenPlugin(id);
                        EditMeta(p, Get(body, "fields"), Get(body, "lang") is string lang ? lang : "zh");
                        p.Save();
                        _registry?.NoteChanged();
                        await StateOfAsync(ctx, id, true);
                        return true;
                    }
                    if (sub == "sections")
                    {
                        _files.Root(id);
                        SaveSections(id, Get(body, "sections"));
                        _registry?.NoteChanged();
                        await StateOfAsync(ctx, id, false);
                        return true;
                    }
                    if (sub == "ref")
                    {
                        string key = TextValue(Get(body, "ref"), 200);
                        var at = KeyList(Get(body, "at"));
                        var p = OpenPlugin(id);
                        var before = new List<object>();
                        StudioEdit.FilesOfValue(StudioEdit.GetIn(p.Overlay, at), before);
                        StudioEdit.SetIn((Dictionary<string, object>)p.Overlay, at, M("ref", key));
                        p.Save();
                        RemoveUnnamed(id, p, before);
                        _registry?.NoteChanged();
                        await StateOfAsync(ctx, id, true);
                        return true;
                    }
                    if (sub == "clear")
                    {
                        var at = KeyList(Get(body, "at"));
                        var p = OpenPlugin(id);
                        var before = new List<object>();
                        StudioEdit.FilesOfValue(StudioEdit.GetIn(p.Overlay, at), before);
                        if (!(StudioEdit.OkPath(at) && at.Count >= 2 && at.Count <= 8))
                            throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                                new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = "not a slot" });
                        StudioEdit.DeleteIn((Dictionary<string, object>)p.Overlay, at, Math.Min(at.Count - 1, 2));
                        p.Save();
                        RemoveUnnamed(id, p, before);
                        _registry?.NoteChanged();
                        await StateOfAsync(ctx, id, true);
                        return true;
                    }
                    if (sub == "fix")
                    {
                        // `POST …/fix`：错误目录的一键修复。
                        return await FixAsync(ctx, id, body);
                    }
                    if (sub == "pack")
                    {
                        // `POST …/pack`：写 `plugin.lock.json`（没有问题时）再答状态 + `pack`。
                        var r = _pack.Pack(_files.Root(id));
                        var build = Obj(Get(r, "build"));
                        var issues = Arr(Get(build, "issues")) ?? new List<object>();
                        _registry?.NoteChanged();
                        var state = BuildState(id, true);
                        state["pack"] = M("wrote", Get(r, "wrote"), "issues", issues);
                        await WriteJsonAsync(ctx, 200, state);
                        return true;
                    }
                }
                return false;
            }
            if ((route == "console/options" || route == "console/build") && HttpMethods.IsPost(ctx.Request.Method))
            {
                // `POST /studio/api/console/{options,build}`：战斗沙盒的默认场景 / 组装好的场景与战斗规格。
                if (!MayChange(ctx)) return false;
                var body = await ReadJsonAsync(ctx, Stronghold.Sim.StudioScenario.SCENARIO_BYTES);
                var data = StudioData.Read(Path.Combine(_root, "data"));
                if (route == "console/options")
                {
                    await WriteJsonAsync(ctx, 200, ConsoleOptions(data));
                    return true;
                }
                try
                {
                    await WriteJsonAsync(ctx, 200, StudioConsole.Build(body, data));
                }
                catch (Stronghold.Sim.ScenarioError e)
                {
                    throw new StudioError("PLUGIN_STUDIO_CONSOLE_SCENARIO", 400,
                        new Dictionary<string, object>(StringComparer.Ordinal) { ["path"] = e.path, ["reason"] = e.reason });
                }
                return true;
            }
            if ((route == "catalog" || route == "catalog/install") && HttpMethods.IsPost(ctx.Request.Method))
            {
                if (!MayChange(ctx)) return false;
                if (route == "catalog")
                {
                    // `POST /studio/api/catalog`：社区目录（`{text}` / `{catalog}` / `{url}`）→ 校验 + 安装状态注解。
                    var body = await ReadJsonAsync(ctx, (long)Stronghold.Sim.Catalog.CATALOG_FETCH_MAX_BYTES);
                    await WriteJsonAsync(ctx, 200, await StudioCatalog.List(body, _pluginsDir));
                    return true;
                }
                // `POST /studio/api/catalog/install`：服务端下载 https zip，校 sha256 后安装。
                var installBody = await ReadJsonAsync(ctx, 64 * 1024);
                string url = Get(installBody, "url") as string ?? "";
                string sha256 = Get(installBody, "sha256") as string ?? "";
                string expectedId = Get(installBody, "id") as string ?? "";
                long? expectedBytes = Get(installBody, "bytes") is double bytesNum
                    && !double.IsNaN(bytesNum) && !double.IsInfinity(bytesNum) && bytesNum == Math.Floor(bytesNum)
                        ? (long)bytesNum
                        : (long?)null;
                try
                {
                    var installed = await PluginInstall.InstallFromUrl(url, _pluginsDir, sha256,
                        Equals(Get(installBody, "force"), true), expectedId, expectedBytes,
                        (dir, where) => Arr(Get(_check.Check(dir, where), "problems")) ?? new List<object>());
                    if (_watcher != null) _watcher.Rescan();
                    else _registry?.NoteChanged();
                    Dictionary<string, object> plugin = null;
                    try { plugin = BuildState(installed.id, false); } catch (Exception) { plugin = null; }
                    await WriteJsonAsync(ctx, 201, M(
                        "id", installed.id,
                        "replaced", installed.replaced != null ? Path.GetFileName(installed.replaced) : null,
                        "plugin", plugin));
                }
                catch (InstallError e) { throw StudioCatalog.AsStudio(e); }
                return true;
            }
            if (route == "authors" && HttpMethods.IsPost(ctx.Request.Method))
            {
                // `POST /studio/api/authors`：页面点名本机的游戏会话 `{ tokens }` —— 它们当房主的房间，
                // 插件在磁盘上一变就当场重新应用（`refreshPlugins` / `autoApplyPlugins`）。
                if (!MayChange(ctx)) return false;
                var body = await ReadJsonAsync(ctx, 16 * 1024);
                var ids = new List<string>();
                var tokens = Get(body, "tokens") is List<object> listed ? listed : new List<object>();
                foreach (var tok in tokens.Take(8))
                {
                    if (!(tok is string token) || token.Length > 64) continue;
                    string playerId = _lobby?.PlayerIdForToken(token);
                    if (playerId == null) continue;
                    lock (_authorsGate) _authors[playerId] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    ids.Add(playerId);
                }
                double now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                lock (_authorsGate)
                {
                    foreach (var stale in _authors.Where(kv => now - kv.Value > AuthorTtlMs)
                        .Select(kv => kv.Key).ToList())
                        _authors.Remove(stale);
                }
                // 这些玩家当房主的房：插件按磁盘上的样子重新应用（其间被告知过的那一代）。
                if (ids.Count > 0) _lobby?.RefreshRoomsOfHosts(new HashSet<string>(ids, StringComparer.Ordinal));
                await WriteJsonAsync(ctx, 200, new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["players"] = (double)ids.Count,
                });
                return true;
            }
            if (route == "events" && read)
            {
                // `GET /studio/api/events`：页面的 SSE —— hello（watching）+ 之后的热重载 change(ids)。
                var res = ctx.Response;
                res.StatusCode = 200;
                res.ContentType = "text/event-stream; charset=utf-8";
                res.Headers["Cache-Control"] = "no-store";
                res.Headers["Connection"] = "keep-alive";
                res.Headers["X-Accel-Buffering"] = "no";
                if (HttpMethods.IsHead(ctx.Request.Method)) return true;
                await res.Body.FlushAsync();
                var stream = new StreamState
                {
                    Ctx = ctx,
                    From = ctx.Connection.RemoteIpAddress?.ToString() ?? "",
                };
                lock (_streams)
                {
                    var mine = _streams.Where(s => s.From == stream.From).ToList();
                    while (mine.Count >= 3) { var old = mine[0]; mine.RemoveAt(0); _streams.Remove(old); Drop(old); }
                    while (_streams.Count >= 16) { var old = _streams[0]; _streams.RemoveAt(0); Drop(old); }
                    _streams.Add(stream);
                }
                try
                {
                    WriteStream(stream, Encoding.UTF8.GetBytes("event: hello\ndata: "
                        + Wire.Stringify(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["watching"] = Watching,
                        }) + "\n\n"));
                    await Task.Delay(System.Threading.Timeout.Infinite, ctx.RequestAborted);
                }
                catch (OperationCanceledException) { /* 页面关了 */ }
                finally { lock (_streams) _streams.Remove(stream); }
                return true;
            }
            if (route == "trial-options" && read)
            {
                // `GET /studio/api/trial-options`：普通干员、普通波次（发行包里另有 golden 语料）。
                await WriteJsonAsync(ctx, 200, StudioTrialOptions.Get(_root));
                return true;
            }
            if (route == "trial" && HttpMethods.IsPost(ctx.Request.Method))
            {
                // `POST /studio/api/trial`：校验插件文件夹 → 合成内容集 → 按场景录两遍真实 Battle 并比较。
                if (!MayChange(ctx)) return false;
                if (_trial == null)
                    throw new StudioError("PLUGIN_STUDIO_TRIAL_FAILED", 503);
                var body = await ReadJsonAsync(ctx, 160L * 1024 * 1024);
                await WriteJsonAsync(ctx, 200, await _trial.RunAsync(body, ctx.RequestAborted));
                return true;
            }
            if (route == "info" && read)
            {
                string given = ctx.Request.Headers["X-SP-Studio"].ToString();
                var limits = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["fileBytes"] = 64.0 * 1024 * 1024,
                    ["manifestBytes"] = 1024.0 * 1024,
                    ["bodyBytes"] = 160.0 * 1024 * 1024,
                    ["pluginBytes"] = 200.0 * 1024 * 1024,
                    ["maxPluginBytes"] = 512.0 * 1024 * 1024,
                    ["trial"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["concurrent"] = 2.0,
                        ["timeoutMs"] = 20000.0,
                        ["heapMb"] = 512.0,
                        ["resultBytes"] = 16.0 * 1024 * 1024,
                    },
                    ["removeMax"] = 100.0,
                };
                var templates = new List<object>();
                foreach (var t in StudioTemplates.List)
                {
                    var kinds = new List<object>();
                    foreach (var k in t.Kinds) kinds.Add(k);
                    templates.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["id"] = t.Id,
                        ["class"] = t.Class,
                        ["kinds"] = kinds,
                    });
                }
                var kindsAll = new List<object>();
                foreach (var k in TargetKinds) kindsAll.Add(k);
                var body = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["key"] = Keyed(ctx) ? "ok" : given.Length > 0 ? "wrong" : "missing",
                    ["app"] = Program.AppVersion,
                    ["api"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["current"] = 2.0,
                        ["min"] = 1.0,
                    },
                    ["mode"] = StudioGate.Mode(),
                    ["watching"] = Watching,
                    ["limits"] = limits,
                    ["templates"] = templates,
                    ["kinds"] = kindsAll,
                };
                await WriteJsonAsync(ctx, 200, body);
                return true;
            }
            return false;
        }

        static readonly Regex SlugJunk = new("[^a-z0-9]+", RegexOptions.Compiled);        static readonly Regex SlugLead = new("^-+", RegexOptions.Compiled);
        static readonly Regex SlugTail = new("-+$", RegexOptions.Compiled);
        static readonly Regex TargetKeyPrefix = new("^(char|enemy|token|trap|band|skchr|sktok)_(\\d+_)?", RegexOptions.Compiled);
        static readonly Regex IdShape = new("^[a-z0-9][a-z0-9-]{1,31}$", RegexOptions.Compiled);
        static readonly Regex IdLead = new("^[a-z0-9]", RegexOptions.Compiled);

        /// <summary>
        /// `index.js suggestId`：新插件的空闲 id —— 名字里有拉丁字母就用名字，否则用目标的键 + 模板；小写、数字与 `-`，
        /// 2–32 个字符，被占了就 `-2`、`-3` …
        /// </summary>
        internal static string SuggestId(string name, Dictionary<string, object> target, string template, HashSet<string> taken)
        {
            string Slug(string s)
            {
                string lower = (s ?? "").ToLowerInvariant();
                try { lower = lower.Normalize(NormalizationForm.FormKD); }
                catch (ArgumentException) { /* 孤立代理项：原样 */ }
                lower = SlugJunk.Replace(lower, "-");
                lower = SlugLead.Replace(SlugTail.Replace(lower, ""), "");
                if (lower.Length > 24) lower = lower.Substring(0, 24);
                return SlugTail.Replace(lower, "");
            }

            string baseId = Slug(name);
            if (baseId.Length < 2 && target != null)
            {
                string key = TargetKeyPrefix.Replace((string)target["key"], "");
                baseId = Slug(key + (template.Length > 0 ? "-" + template : ""));
            }
            if (baseId.Length < 2) baseId = "plugin" + (template.Length > 0 ? "-" + template : "");
            baseId = SlugLead.Replace(baseId, "");
            if (!IdLead.IsMatch(baseId)) baseId = "p-" + baseId;
            if (baseId.Length > 28) baseId = baseId.Substring(0, 28);
            baseId = SlugTail.Replace(baseId, "");
            for (int n = 1; n < 1000; n++)
            {
                string id = n == 1 ? baseId : baseId + "-" + n;
                if (!taken.Contains(id.ToLowerInvariant()) && IdShape.IsMatch(id)) return id;
            }
            return null;
        }

        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;
        static List<object> Arr(object v) => v as List<object>;
        static object Get(Dictionary<string, object> o, string k)
            => o != null && o.TryGetValue(k, out var v) ? v : null;
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);
        static bool Truthy(object v) => Json.Truthy(v);

        static readonly string[] ImageExts = { ".png", ".jpg", ".webp" };
        static readonly string[] AudioExts = { ".mp3", ".ogg" };

        /// <summary>`index.js fileKind`：文件列表里每一行的类别。</summary>
        static string FileKind(string rel)
        {
            string e = Stronghold.Sim.Manifests.ExtOf(rel);
            if (Array.IndexOf(ImageExts, e) >= 0) return "image";
            if (Array.IndexOf(AudioExts, e) >= 0) return "audio";
            if (e == ".skel" || e == ".atlas") return "spine";
            if (e == ".json") return "json";
            if (e == ".md" || e == ".txt" || e.Length == 0) return "doc";
            return "other";
        }

        /// <summary>`linkedCheck`：一个装着链接的文件夹只查链接（注册表本来就不收这种文件夹）。</summary>
        static Dictionary<string, object> LinkedCheck(List<string> links)
        {
            var problems = new List<object>();
            var issues = new List<object>();
            foreach (var rel in links)
            {
                string text = rel + ": a symbolic link (a plugin's files are plain files inside its folder)";
                problems.Add(text);
                issues.Add(PluginErrors.MakeIssue("problem", "PLUGIN_FILE_LINK", text, M("file", rel)));
            }
            return M("problems", problems, "warnings", new List<object>(), "issues", issues);
        }

        /// <summary>`sectionsOf`：侧记里的，否则从覆盖层推（手工做的插件）。</summary>
        List<object> SectionsOf(string id, object overlay)
        {
            try
            {
                string text = _files.ReadSidecar(id, ".studio.json");
                var side = text != null ? Json.Parse(text) as Dictionary<string, object> : null;
                if (side != null && Get(side, "sections") is List<object> secs)
                {
                    var outp = new List<object>();
                    foreach (var sRaw in secs)
                    {
                        var s = Obj(sRaw);
                        if (s == null || StudioTemplates.ById(Get(s, "template") as string) == null) continue;
                        if (!(Get(s, "target") is string)) continue;
                        outp.Add(M("template", Get(s, "template"), "target", Get(s, "target")));
                        if (outp.Count >= 64) break;
                    }
                    return outp;
                }
            }
            catch (Exception) { /* 还没有 */ }
            return InferSections(overlay);
        }

        /// <summary>`inferSections`：覆盖层里写了哪几个条目，就属于那几个模板 × 目标。</summary>
        List<object> InferSections(object overlay)
        {
            var (targets, manifest) = _targetIndex.Get();
            var outp = new List<object>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            void Add(string template, Dictionary<string, object> t)
            {
                string k = template + "|" + StudioTargets.TargetSpec(t);
                if (seen.Add(k)) outp.Add(M("template", template, "target", StudioTargets.TargetSpec(t)));
            }
            foreach (var t in targets)
            {
                var container = Arr(Get(t, "container")) ?? new List<object>();
                var path = new List<object>(container) { (string)Get(t, "key") };
                if (StudioEdit.GetIn(overlay, path) == null) continue;
                foreach (var tpl in StudioTemplates.List)
                {
                    if (Array.IndexOf(tpl.Kinds, (string)Get(t, "kind")) < 0) continue;
                    var slots = StudioTemplates.SlotsOf(tpl, t, manifest);
                    if (slots.Any(s => StudioEdit.GetIn(overlay, Arr(Get(s, "at")) ?? new List<object>()) != null))
                        Add(tpl.Id, t);
                }
            }
            foreach (var (book, template) in new[]
            {
                (new object[] { "audio", "voice" }, "voice"),
                (new object[] { "audio", "sfx", "units" }, "audio"),
            })
            {
                var bookPath = new List<object>(book);
                if (!(StudioEdit.GetIn(overlay, bookPath) is Dictionary<string, object> bookObj)) continue;
                foreach (var key in bookObj.Keys)
                {
                    var hit = targets.FirstOrDefault(x => Equals(Get(x, "key"), key)
                        && (Equals(Get(x, "kind"), "operator") || Equals(Get(x, "kind"), "token") || Equals(Get(x, "kind"), "enemy")));
                    if (hit != null) Add(template, hit);
                }
            }
            return outp;
        }

        /// <summary>`authoring.read(id)`：侧记里有 authoring 才不是 null（options 从现有文档重算，revision 现算）。</summary>
        Dictionary<string, object> ReadAuthoring(string id)
            => StudioAuthoringSave.Read(_files, id, _authoring);

        /// <summary>`authoring.source(id)`：script 类插件的入口源码（前 100000 个字符）。</summary>
        Dictionary<string, object> AuthoringSource(string id)
        {
            try
            {
                var manifest = Json.Parse(File.ReadAllText(_files.Stat(id, "plugin.json"))) as Dictionary<string, object>;
                if (!(Get(Obj(Get(manifest, "entry")), "sim") is string rel)) return null;
                string text = File.ReadAllText(_files.Stat(id, rel));
                return M("rel", rel, "text", text.Length > 100000 ? text.Substring(0, 100000) : text);
            }
            catch (Exception) { return null; }
        }

        /// <summary>`index.js stateOf`：一个插件的状态（GET /studio/api/plugins/&lt;id&gt;）。</summary>
        async Task StateOfAsync(HttpContext ctx, string id, bool includeSource)
            => await WriteJsonAsync(ctx, 200, BuildState(id, includeSource));

        /// <summary>`stateOf(id, includeSource)` 的体（`changed` 与 `pack` 要往上面加字段）。</summary>
        Dictionary<string, object> BuildState(string id, bool includeSource)
        {
            string dir = _files.Root(id);
            string text = null;
            Dictionary<string, object> manifest = null;
            try
            {
                text = File.ReadAllText(_files.Stat(id, "plugin.json"));
                manifest = Json.Parse(text) as Dictionary<string, object>;
            }
            catch (Exception) { manifest = null; }

            var links = new List<string>();
            var all = new List<Dictionary<string, object>>();
            foreach (var fRaw in _files.List(id))
            {
                var f = Obj(fRaw);
                if (Equals(Get(f, "link"), true)) links.Add(Wire.Str(Get(f, "rel")));
                else all.Add(f);
            }
            var check = links.Count > 0
                ? LinkedCheck(links)
                : _check.Check(dir, "plugins/" + id + "/");
            var read = manifest != null
                ? FxManifests.Read(manifest, id, Stronghold.Sim.Manifests.PLUGIN_APP_VERSION)
                : null;
            var draft = Obj(Get(read, "manifest")) ?? Obj(Get(read, "draft"));

            object overlay = Get(manifest, "assets") is Dictionary<string, object> inlineAssets ? inlineAssets : new Dictionary<string, object>(StringComparer.Ordinal);
            if (Get(manifest, "assets") is string assetsRel && Stronghold.Sim.Manifests.IsPackPath(assetsRel))
            {
                try { overlay = Json.Parse(File.ReadAllText(_files.Resolve(id, assetsRel))); }
                catch (Exception) { overlay = new Dictionary<string, object>(StringComparer.Ordinal); }
            }
            var used = StudioEdit.FilesOfOverlay(overlay);
            var list = new List<object>();
            foreach (var f in all)
            {
                string rel = Wire.Str(Get(f, "rel"));
                list.Add(M("rel", rel, "bytes", Get(f, "bytes"), "kind", FileKind(rel),
                    "used", used.Contains(rel) || rel == "plugin.json"));
            }

            var entry = _registry?.Plugin(id);
            Dictionary<string, object> lockObj = M("present", false, "fresh", false);
            if (all.Any(f => Equals(Get(f, "rel"), StudioFiles.LockFile)))
            {
                var issues = Arr(Get(check, "issues")) ?? new List<object>();
                bool fresh = !issues.OfType<Dictionary<string, object>>().Any(i =>
                {
                    string code = Wire.Str(Get(i, "code"));
                    return code == "PLUGIN_LOCK_STALE" || code == "PLUGIN_LOCK_MISSING" || code == "PLUGIN_LOCK";
                });
                lockObj = M("present", true, "fresh", fresh);
                try
                {
                    var lockRead = Visual.ReadPluginLock(
                        Json.Parse(File.ReadAllText(_files.Stat(id, StudioFiles.LockFile))));
                    if (!Truthy(Get(lockRead, "lock"))) lockObj["fresh"] = false;
                }
                catch (Exception) { lockObj["fresh"] = false; }
            }

            var o = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = id,
                ["manifest"] = manifest,
                ["text"] = text,
                ["overlay"] = overlay,
                ["authoring"] = ReadAuthoring(id),
            };
            if (includeSource && Equals(Get(draft, "class"), "script"))
            {
                var source = AuthoringSource(id);
                if (source != null) o["source"] = source;
            }
            if (Equals(Get(draft, "class"), "ui")) o["frame"] = _registry?.PluginIndexEntry(id);
            o["class"] = Truthy(Get(draft, "class")) ? Get(draft, "class")
                : Truthy(Get(manifest, "class")) ? Get(manifest, "class") : null;
            o["names"] = Get(draft, "names") is Dictionary<string, object> names ? names : new Dictionary<string, object>(StringComparer.Ordinal);
            o["version"] = Truthy(Get(draft, "version")) ? Get(draft, "version") : null;
            o["files"] = list;
            o["sections"] = SectionsOf(id, overlay);
            var problems = Arr(Get(check, "problems")) ?? new List<object>();
            o["check"] = M(
                "ok", problems.Count == 0,
                "problems", problems.Count,
                "warnings", (Arr(Get(check, "warnings")) ?? new List<object>()).Count,
                "issues", Get(check, "issues"));
            o["loaded"] = entry != null && entry.Source == "plugins" && entry.Status == "loaded";
            object vs = null;
            if (entry?.Visual != null && entry.Visual.TryGetValue("vs", out var v1)) vs = v1;
            if (vs == null && entry?.Ui != null && entry.Ui.TryGetValue("vs", out var v2)) vs = v2;
            o["vs"] = vs;
            o["lock"] = lockObj;
            double bytes = 0;
            foreach (var f in list) if (Get(Obj(f), "bytes") is double b) bytes += b;
            o["bytes"] = bytes;
            return o;
        }

        /// <summary>`index.js servePage`：`public/studio/` 下的一个页面文件（类型白名单，不许点段，`no-cache`）。</summary>
        async Task<bool> ServePageAsync(HttpContext ctx, string rel)
        {
            var segments = rel.Split('/').Where(s => s.Length > 0).ToList();
            if (segments.Count == 0) segments.Add("index.html");
            if (segments.Any(s => s == ".." || s == "." || s.StartsWith(".", StringComparison.Ordinal))) return false;
            if (!PageTypes.Contains(Path.GetExtension(segments[^1]).ToLowerInvariant())) return false;
            string abs;
            try
            {
                abs = Path.GetFullPath(Path.Combine(_pageDir,
                    string.Join(Path.DirectorySeparatorChar.ToString(), segments)));
            }
            catch (Exception) { return false; }
            if (!abs.StartsWith(_pageDir + Path.DirectorySeparatorChar,
                    OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) return false;
            if (Directory.Exists(abs) || !File.Exists(abs)) return false;
            await _site.SendFileAsync(ctx, abs, "no-cache");
            return true;
        }
    }
}

