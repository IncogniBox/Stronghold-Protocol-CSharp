using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Stronghold.Sim;

namespace Stronghold.Server
{
    public static class Program
    {
        /// <summary>`shared/constants.js UPSTREAM_VERSION`：`/healthz.app` 与启动横幅里的游戏版本。</summary>
        public const string UpstreamVersion = "0.4.2";
        /// <summary>`shared/constants.js APP_VERSION`：内容哈希（`content.cs`）用的服务端版本键。</summary>
        public const string AppVersion = "0.4.2";

        /// <summary>`server/http/routes.js MAX_URL_LENGTH`：请求地址（raw target）超过它就 414。</summary>
        const int MaxUrlLength = 4096;
        /// <summary>`server/http/common.js splitUrl`：绝对形式的请求地址（`scheme://…`）。</summary>
        static readonly System.Text.RegularExpressions.Regex AbsoluteUrlRe =
            new("^[a-z][a-z0-9+.-]*://", System.Text.RegularExpressions.RegexOptions.IgnoreCase
                | System.Text.RegularExpressions.RegexOptions.Compiled);

        public static int Main(string[] args)
        {
            // 原版 Node 的日志是 UTF-8；Windows 控制台 / 重定向默认代码页会把 `—` 之类打成 `??`。
            try { Console.OutputEncoding = System.Text.Encoding.UTF8; } catch { /* 没有控制台（服务宿主）时忽略 */ }
            string appDir = Arg(args, "--app")
                ?? Environment.GetEnvironmentVariable("SP_APP_DIR")
                ?? @"D:\Stronghold-Protocol\上游\v0.4.2";
            string host = Arg(args, "--host") ?? "127.0.0.1";
            int port = int.TryParse(Arg(args, "--port") ?? Environment.GetEnvironmentVariable("SP_PORT"), out var p) ? p : 3000;
            string stateDir = Arg(args, "--state")
                ?? Environment.GetEnvironmentVariable("SP_STATE_DIR")
                ?? Path.Combine(Environment.CurrentDirectory, "state");
            if (!Directory.Exists(appDir))
            {
                Console.Error.WriteLine("[server] app directory not found: " + appDir);
                return 2;
            }

            // 账号中心（0.4.2）：账号库落在 state 目录，HTTP 接口在 /api/account/*。
            var accountStore = new AccountStore(stateDir);
            var accountApi = new AccountApi(accountStore);
            Console.WriteLine($"[accounts] {accountStore.Count} account(s) in {accountStore.FilePath}");

            // 原生 mod 自检（`--native-mod-selftest <plugin dir>`）：只加载、打印登记的 kit，不开服务器。
            string nativeSelftest = Arg(args, "--native-mod-selftest");
            if (!string.IsNullOrEmpty(nativeSelftest)) return NativeMods.SelfTest(nativeSelftest);

            // `server/http/boot.js runMain` 的第一步（`server/update.js` applyPendingUpdate）：先把解压到安装目录上的
            // 更新包收尾；校验不过（state = failed）就**不启动**（退出码 1，消息已打出）。
            if (Update.ApplyPendingUpdate(appDir).State == "failed") return 1;

            // `/healthz.uptimeSec` 的起点（`server/index.js` 的 `startedAt`）。
            long startedAtMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args });
            builder.WebHost.UseUrls($"http://{host}:{port}");

            // 压缩只在原版的两条路上发生：`files.js serveFile` 与 `serveBuffer`（本端口各自实现 ——
            // `StaticSite.SendFileAsync` / `WriteBufferAsync`）。没有全局压缩中间件，别的回答一律不压缩，
            // 与 `common.js sendJson` / 各 `writeHead` 直出逐字节一致。
            // `boot.js runMain`：信号到来后进程最迟 5 秒退出（`setTimeout(() => process.exit(0), 5000)` 的同一条）。
            builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(5));

            var app = builder.Build();

            // `server/http/common.js setSecurityHeaders` + `server/http/csp.js`：**每条**回答都带的安全头，在任何路由
            // 之前设好（`SP_CSP=off` 只是不加 CSP 那一条，nosniff / referrer 照旧）。
            string cdnBase = Environment.GetEnvironmentVariable("SP_CDN_BASE");
            if (string.IsNullOrEmpty(cdnBase)) cdnBase = Environment.GetEnvironmentVariable("SP_ASSET_CDN");
            string siteCsp = Environment.GetEnvironmentVariable("SP_CSP") == "off"
                ? null
                : Csp.Site(Path.Combine(appDir, "public"), cdnBase, Environment.GetEnvironmentVariable("SP_WORKSHOP_CDN"));
            app.Use(async (context, next) =>
            {
                var headers = context.Response.Headers;
                headers["X-Content-Type-Options"] = "nosniff";
                headers["Referrer-Policy"] = "same-origin";
                if (siteCsp != null) headers["Content-Security-Policy"] = siteCsp;
                await next(context);
            });

            // `server/http/traffic.js` 的 HTTP 那一半：每一条件响应真正写出的体字节（在压缩中间件**之前**装上，
            // 所以量到的是压缩后的字节，与 JS 的 `meter` 同口径）。
            var traffic = new Traffic();
            app.Use(async (context, next) =>
            {
                string path = context.Request.Path.Value ?? "/";
                var originalBody = context.Response.Body;
                var counter = new CountingStream(originalBody);
                context.Response.Body = counter;
                try
                {
                    await next(context);
                }
                finally
                {
                    context.Response.Body = originalBody;
                    // 101 是 WebSocket 升级：那一份字节归 socket 计数器，HTTP 这一层不记（JS 同）。
                    if (context.Response.StatusCode != StatusCodes.Status101SwitchingProtocols)
                        traffic.Record(path, context.Response.StatusCode, counter.Bytes);
                }
            });

            // `server/http/routes.js handleRequest` 最前两道门：请求地址超过 4096 字符 → 414；绝对形式地址解析不了 → 400。
            // 放在 WebSocket 分支之前 —— 原版这两道门对 `/ws` 的升级请求同样先生效。
            app.Use(async (context, next) =>
            {
                string raw = context.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpRequestFeature>()?.RawTarget;
                if (raw != null && raw.Length > MaxUrlLength)
                {
                    await HttpErrors.WriteAsync(context, StatusCodes.Status414UriTooLong, HttpErrors.TitleTooLong);
                    return;
                }
                if (raw != null && AbsoluteUrlRe.IsMatch(raw) && !Uri.TryCreate(raw, UriKind.Absolute, out _))
                {
                    await HttpErrors.WriteAsync(context, StatusCodes.Status400BadRequest, HttpErrors.TitleBadRequest);
                    return;
                }
                await next(context);
            });

            app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(30) });

            // 官方数据（`data/*.json`）：模拟与 `/data/*.json` 共用这一份。
            var baseData = Lobby.LoadData(appDir);

            // `server/match/botEmotes.js` 的 `BOT_EMOTES_ON = process.env.SP_BOT_EMOTES !== '0'`：只有字面 `0` 关掉。
            MatchBotEmotes.BOT_EMOTES_ON = Environment.GetEnvironmentVariable("SP_BOT_EMOTES") != "0";

            // 素材内容哈希（`server/http/assetIndex.js`）：开服 1 秒后后台构建，缓存在 `app/.cache/asset-hashes.json`。
            // `http/config.js assetIndexOptionsFrom`：`SP_ASSET_INDEX` ∈ 0 / off / false / no 时整条通道关掉
            // （没有索引、没有带哈希的清单视图，`/healthz?traffic=1` 的 `assetHashes` 是 null）。
            string rawAssetIndex = (Environment.GetEnvironmentVariable("SP_ASSET_INDEX") ?? string.Empty).Trim().ToLowerInvariant();
            bool assetIndexOn = rawAssetIndex != "0" && rawAssetIndex != "off"
                && rawAssetIndex != "false" && rawAssetIndex != "no";
            var assets = assetIndexOn ? new AssetIndex(appDir) : null;
            // 语言包（`server/plugins/registry.js` 的包那一半）：`/packs/index.json` + `/packs/<id>/<file>`。
            // 与 JS 的 `registry.refresh(true)` 同一时机扫一次；兼容性按 PLUGIN_APP_VERSION（0.4.0，含 0.3 线）判。
            // `registry.js` 的 `scriptHost` / `scriptMode`：脚本类的信任判定读实际监听地址与 `SP_PLUGIN_SCRIPTS`。
            var packIndex = PackIndex.Scan(appDir, Manifests.PLUGIN_APP_VERSION, baseData, host,
                Environment.GetEnvironmentVariable("SP_PLUGIN_SCRIPTS"));
            var content = SimContent.Compute(appDir, StaticSite.DataShim, AppVersion);
            // `server/versions.js`：启用的官方版本（`SP_VERSIONS` / `SP_VERSION_DEFAULT`）。本批只做数据面，
            // 大厅仍只玩默认 act2（room.version / welcome.versions 在 P1b）。
            var enabledVersions = OfficialVersions.EnabledFromEnv(out string defaultVersionId);
            var versionSets = new VersionSets(appDir, content, baseData, enabledVersions, defaultVersionId);
            Console.WriteLine("[versions] enabled " + string.Join(", ", versionSets.Ids)
                + "; default " + versionSets.DefaultId);
            foreach (var versionId in versionSets.NonDefault)
                Console.WriteLine("[versions] " + versionId + " cs " + versionSets.CsOf(versionId).Substring(0, 16) + "…");
            var site = new StaticSite(appDir, assets, packIndex, versionSets);
            // 插件工坊（`server/studio/index.js`）：页面 + 入口语义 + `STUDIO_ROUTES` 全部 37 条 API 路由。
            var studio = new Studio(appDir, site, packIndex);
            // `server/index.js`：日志里只报 `cs` 的前 16 位（同一份值，`/healthz.content.vanilla` 才是全长）。
            Console.WriteLine($"[content] vanilla {content.Cs.Substring(0, 16)} ({content.CodeFiles} code files, {content.DataFiles} data files)");
            // `registry.refresh`：`[packs] lang en (English), lang ja (日本語), …`（没有包时是 `[packs] none`），
            // 之后是 `[plugins] <id> <version> (<class>, <status>), …`（只有 plugins/ 有条目时才打）。
            Console.WriteLine(packIndex.LogLine);
            if (packIndex.PluginsLogLine != null) Console.WriteLine(packIndex.PluginsLogLine);
            // 服主的插件策略（`server/plugins/policy.js`）与玩法插件的内容集（`contentSet.js` + `contentSets.js`）。
            var pluginPolicy = new PluginPolicy(appDir);
            var contentBuilder = new ContentSetBuilder(packIndex, appDir, content, AppVersion, Path.Combine(appDir, "shared"), versionSets);
            studio.AttachContentSets(contentBuilder);
            var contentSets = new ContentSets(contentBuilder, packIndex, () => pluginPolicy.Get().MaxSets);
            // 服务出去的三张素材清单（`server/http/assetViews.js`）：每个美术 URL 带上内容哈希段。
            // `SP_ASSET_INDEX` 关掉时两张表都不存在（JS 的 `assetIndex` / `views` 都是 null）。
            var assetViews = assetIndexOn ? new AssetViews(appDir, assets, null) : null;
            if (assetIndexOn)
            {
                // `assetViews.js`：`index.onChange(rebuildAll)` + `index.whenReady().then(rebuildAll)` ——
                // 代次一变 / 索引一就绪就重建三张视图（`/healthz?traffic=1` 的 `assetHashes.views` 才有东西可报）。
                assets.OnChange(assetViews.RebuildAll);
                assets.Start();
                _ = System.Threading.Tasks.Task.Run(async () =>
                {
                    while (!assets.Ready) await System.Threading.Tasks.Task.Delay(100);
                    assetViews.RebuildAll();
                });
            }
            var lobby = new Lobby(appDir, content, baseData, host, traffic, packIndex, contentSets, pluginPolicy, versionSets, accountStore);
            studio.AttachLobby(lobby);

            // `boot.js runMain` 的优雅停机：SIGINT（Ctrl+C）⇒ 先给每个房间发 `room.closed {reason:'shutdown'}`，
            // 再逐条 socket 发 1001 关闭帧（1 秒后 terminate）；第二次信号立刻 `forced exit`（退出码 1）；
            // 进程最迟 5 秒退出（`HostOptions.ShutdownTimeout`，对应 JS 的 5 秒兜底）。
            int signals = 0;
            Console.CancelKeyPress += (_, e) =>
            {
                e.Cancel = true;
                if (System.Threading.Interlocked.Increment(ref signals) > 1)
                {
                    Console.WriteLine("forced exit");
                    Environment.Exit(1);
                }
                Console.WriteLine("\n[SIGINT] shutting down…");
                app.Lifetime.StopApplication();
            };
            app.Lifetime.ApplicationStopping.Register(() =>
            {
                try { lobby.Shutdown("shutdown"); }
                catch (Exception e) { Console.Error.WriteLine("[shutdown] lobby: " + e.Message); }
                try { lobby.CloseAllSockets(); }
                catch (Exception e) { Console.Error.WriteLine("[shutdown] network: " + e.Message); }
            });

            app.Use(async (context, next) =>
            {
                if (context.Request.Path != "/ws")
                {
                    await next(context);
                    return;
                }
                if (!context.WebSockets.IsWebSocketRequest)
                {
                    // 原版只有 `upgrade` 事件认 `/ws`；一个**不是升级**的 GET /ws 就是普通 HTTP 请求，交给静态面（⇒ 404 页）。
                    await next(context);
                    return;
                }
                // `server/http/websocket.js` 升级时的每网络 / 进程连接闸：本地端没有转发头 ⇒ 不限流。
                var headers = context.Request.Headers;
                var (ip, key) = Lobby.ResolveClient(
                    context.Connection.RemoteIpAddress?.ToString(),
                    headers["CF-Connecting-IP"].LastOrDefault(),
                    headers["X-Real-IP"].LastOrDefault(),
                    headers["X-Forwarded-For"].LastOrDefault());
                string refused = lobby.TryAdmit(key);
                if (refused != null)
                {
                    context.Response.StatusCode = refused == "per-address"
                        ? StatusCodes.Status429TooManyRequests
                        : StatusCodes.Status503ServiceUnavailable;
                    return;
                }
                System.Net.WebSockets.WebSocket socket;
                try
                {
                    socket = await context.WebSockets.AcceptWebSocketAsync();
                }
                catch
                {
                    lobby.ReleaseAdmission(key);
                    throw;
                }
                using (socket) await lobby.AcceptAsync(socket, ip, key);
            });

            app.Run(async context =>
            {
                // 插件工坊（`server/http/routes.js` 的 studio 分支：在 lane 表与 405 **之前**）：路径是工坊的
                // （任何拼写）就交给它 —— 闸门 → 逐字拼写 → `/studio` 的 301 → API / 页面。
                if (studio.Handles(StudioPaths.RawPath(context)))
                {
                    await studio.HandleAsync(context);
                    return;
                }
                // 账号中心 API（注册 / 登录 / 资料 / 云存档 / 战绩）：POST 也走这里，排在 GET/HEAD 门之前。
                if (AccountApi.Handles(context))
                {
                    await accountApi.HandleAsync(context);
                    return;
                }
                // 这个引擎的 HTTP 面只开 GET / HEAD（`server/http/routes.js` 顶部那道门）。
                if (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method))
                {
                    await HttpErrors.WriteAsync(context, StatusCodes.Status405MethodNotAllowed,
                        HttpErrors.TitleMethodNotAllowed, null, "GET, HEAD");
                    return;
                }
                if (context.Request.Path == "/healthz")
                {
                    // `server/http/routes.js healthReport`：客户端 `ui/buildGuard.js` 读 `build`、标题屏读 `content`。
                    var body = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["ok"] = true,
                        // `routes.js healthReport`：`version` 是 PROTOCOL_VERSION（数字）、`app` 是 UPSTREAM_VERSION。
                        ["version"] = 1.0,
                        ["app"] = UpstreamVersion,
                        ["uptimeSec"] = (double)Math.Round((DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - startedAtMs) / 1000.0),
                        ["build"] = BuildTag.Of(appDir),
                        ["content"] = ContentHealth(content, contentSets, packIndex),
                        ["sockets"] = (double)lobby.SocketCount,
                        ["sessions"] = (double)lobby.SessionCount,
                    };
                    foreach (var kv in lobby.Stats()) body[kv.Key] = kv.Value;
                    // 官方版本（DESIGN §35.23）：只有启用了默认版本之外的版本时才出现（与 JS 同一条）。
                    if (versionSets.NonDefault.Count > 0)
                    {
                        body["versions"] = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["enabled"] = versionSets.Ids.Cast<object>().ToList(),
                            ["default"] = versionSets.DefaultId,
                            // 版本 match host 在 P1b/P1c；本批所有对局仍在主进程。
                            ["hosts"] = new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["workers"] = 0.0,
                                ["matches"] = 0.0,
                                ["transport"] = "process",
                            },
                        };
                    }
                    // `?traffic=1`：只给本地端（`wantsTraffic(query) && isLocalIp(clientAddress(req).ip)`；
                    // 转发头与 `/ws` 同一条客户端地址解析）。
                    if (WantsTraffic(context.Request.QueryString.Value)
                        && Lobby.IsLocalIp(Lobby.ResolveClient(
                            context.Connection.RemoteIpAddress?.ToString(),
                            context.Request.Headers["CF-Connecting-IP"].LastOrDefault(),
                            context.Request.Headers["X-Real-IP"].LastOrDefault(),
                            context.Request.Headers["X-Forwarded-For"].LastOrDefault()).ip))
                    {
                        body["traffic"] = traffic.Snapshot();
                        // `assetHashes = assetIndex ? { ...stats, views: views ? views.stats() : null } : null`。
                        if (assets != null)
                        {
                            var hashes = assets.Stats();
                            hashes["views"] = assetViews.Stats();
                            body["assetHashes"] = hashes;
                        }
                        else body["assetHashes"] = null;
                    }
                    // `common.js sendJson`：HEAD 也带 `Content-Length`（只不发体）。
                    var healthBytes = Encoding.UTF8.GetBytes(Wire.Stringify(body));
                    context.Response.Headers["Cache-Control"] = "no-store";
                    context.Response.ContentType = "application/json; charset=utf-8";
                    context.Response.ContentLength = healthBytes.Length;
                    if (!HttpMethods.IsHead(context.Request.Method))
                        await context.Response.Body.WriteAsync(healthBytes, 0, healthBytes.Length);
                    return;
                }
                string requestPath = context.Request.Path.Value ?? string.Empty;
                // 三张素材清单的**视图**（`server/http/assetViews.js`）：每个美术 URL 的第一段是文件内容哈希。
                // 视图不可用（索引未就绪且没有本地素材可并）⇒ 落回下面的普通合并体 / 磁盘文件。
                if (assetViews != null
                    && context.Request.Path.Value is string viewPath
                    && (viewPath == "/data/assets.json" || viewPath == "/data/local-assets.json" || viewPath == "/data/local-fx.json"))
                {
                    var viewBody = assetViews.Get(viewPath.Substring("/data/".Length));
                    if (viewBody != null)
                    {
                        // `static.js` 的视图走 `serveBuffer`：压缩、ETag 带编码后缀、`Vary` 恒在。
                        await site.WriteBufferAsync(context, viewBody, AssetIndex.Hash16(viewBody),
                            "application/json; charset=utf-8", "no-cache");
                        return;
                    }
                }
                // 插件目录（`registry.pluginIndex({ vanilla })`）与原生内容集的清单（`contentIndexOf`）。
                // 条目来自开服时的扫描（i18n / packs / plugins 三个来源，跨插件裁决之后），`content.vanilla` 是本服务器的 `cs`。
                if (requestPath == "/plugins/index.json")
                {
                    var indexBytes = Encoding.UTF8.GetBytes(Wire.Stringify(packIndex.PluginIndexBody(content.Cs)));
                    context.Response.StatusCode = StatusCodes.Status200OK;
                    context.Response.Headers["Cache-Control"] = "no-store";
                    context.Response.ContentType = "application/json; charset=utf-8";
                    context.Response.ContentLength = indexBytes.Length;
                    if (!HttpMethods.IsHead(context.Request.Method))
                        await context.Response.Body.WriteAsync(indexBytes, 0, indexBytes.Length);
                    return;
                }
                if (requestPath.StartsWith("/cs/", StringComparison.Ordinal))
                {
                    // `/cs/<cs16>/index.json`：这个 URL 自己点名内容 ⇒ 永久缓存 + ETag 304（`IMMUTABLE_JSON`）。
                    // 其它 `/cs/…` 是「带玩法插件的内容集」——本端口没有那一层，404（JS 同）。
                    string cs16 = Identity.CsUrlPart(content.Cs);
                    string csTail = requestPath.Substring("/cs/".Length);
                    if (csTail == cs16 + "/index.json")
                    {
                        var csBytes = Encoding.UTF8.GetBytes(Wire.Stringify(content.IndexBody()));
                        string csTag = "\"cs-" + cs16 + "-v" + ((int)Manifests.PLUGIN_INDEX_VERSION) + "\"";
                        context.Response.Headers["Cache-Control"] = "public, max-age=31536000, immutable";
                        context.Response.Headers["ETag"] = csTag;
                        context.Response.ContentType = "application/json; charset=utf-8";
                        if (context.Request.Headers["If-None-Match"].ToString() == csTag)
                        {
                            context.Response.StatusCode = StatusCodes.Status304NotModified;
                            return;
                        }
                        context.Response.StatusCode = StatusCodes.Status200OK;
                        context.Response.ContentLength = csBytes.Length;
                        if (!HttpMethods.IsHead(context.Request.Method))
                            await context.Response.Body.WriteAsync(csBytes, 0, csBytes.Length);
                        return;
                    }
                    // 官方版本的清单 / bounds（`server/versions.js` 的 `file`），否则带玩法插件的内容集。
                    var segments = csTail.Split('/');
                    string rel = segments.Length >= 2 ? string.Join("/", segments.Skip(1)) : null;
                    bool safe = segments.Length >= 2 && segments[0].Length == 16
                        && segments[0].All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))
                        && !segments.Skip(1).Any(s => s.Length == 0 || s == "." || s == ".." || s.StartsWith(".", StringComparison.Ordinal));
                    var versionFile = safe ? versionSets.VersionFile(segments[0], rel) : null;
                    if (versionFile.HasValue)
                    {
                        var vf = versionFile.Value;
                        await site.WriteBufferAsync(context, vf.Body,
                            "cs-" + segments[0] + "-" + vf.Sha.Substring(0, 8),
                            vf.Type, "public, max-age=31536000, immutable");
                        return;
                    }
                    var file = safe ? contentSets.File(segments[0], rel) : null;
                    if (file.HasValue)
                    {
                        var (fileBody, fileSha, fileType) = file.Value;
                        // `static.js` 的内容集文件走 `serveBuffer`：压缩、ETag 带编码后缀、`Vary` 恒在。
                        await site.WriteBufferAsync(context, fileBody,
                            "cs-" + segments[0] + "-" + (fileSha != null ? fileSha.Substring(0, 8) : "index"),
                            fileType, "public, max-age=31536000, immutable");
                        return;
                    }
                    context.Response.StatusCode = StatusCodes.Status404NotFound;
                    context.Response.ContentType = "text/plain; charset=utf-8";
                    await context.Response.WriteAsync("页面不存在 · Not found");
                    return;
                }
                await site.ServeAsync(context);
            });

            try
            {
                app.Start();
            }
            catch (Exception e) when (IsAddressInUse(e))
            {
                // `boot.js runMain`：端口被占用时一句提示并退出 1（不打印横幅）。
                Console.Error.WriteLine($"端口已被占用 / port in use: {port}. Try PORT=3001 npm start");
                return 1;
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("[boot] failed to start " + e.Message);
                return 1;
            }
            // 真正绑到的端口（JS 的 `actualPort`；`--port 0` 时是系统分配的那一个）。
            int boundPort = port;
            foreach (var boundUrl in app.Urls)
            {
                if (Uri.TryCreate(boundUrl, UriKind.Absolute, out var uri) && uri.Port > 0) { boundPort = uri.Port; break; }
            }
            Boot.PrintBanner(host, boundPort, studio);
            app.WaitForShutdown();
            return 0;
        }

        /// <summary>`boot.js` 的 EADDRINUSE 判定：Kestrel 把绑定失败包成 IOException，内层是 SocketException。</summary>
        static bool IsAddressInUse(Exception e)
        {
            for (var x = e; x != null; x = x.InnerException)
            {
                if (x is System.Net.Sockets.SocketException se && se.SocketErrorCode == System.Net.Sockets.SocketError.AddressAlreadyInUse)
                    return true;
                if (x is IOException && x.Message.IndexOf("address already in use", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        /// <summary>`routes.js wantsTraffic`：`traffic` / `traffic=1|true|yes`（空值不算）。</summary>
        static bool WantsTraffic(string query)
        {
            if (string.IsNullOrEmpty(query)) return false;
            string q = query[0] == '?' ? query.Substring(1) : query;
            foreach (var part in q.Split('&'))
            {
                int eq = part.IndexOf('=');
                string key = eq >= 0 ? part.Substring(0, eq) : part;
                if (!key.Equals("traffic", StringComparison.OrdinalIgnoreCase)) continue;
                if (eq < 0) return true;
                string value = part.Substring(eq + 1);
                if (value.Equals("1", StringComparison.OrdinalIgnoreCase)
                    || value.Equals("true", StringComparison.OrdinalIgnoreCase)
                    || value.Equals("yes", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        static string Arg(string[] args, string name)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                    return i + 1 < args.Length ? args[i + 1] : null;
                if (args[i].StartsWith(name + "=", StringComparison.OrdinalIgnoreCase))
                    return args[i].Substring(name.Length + 1);
            }
            return null;
        }

        /// <summary>
        /// `routes.js healthReport` 的 `content` 格：原版 `cs`、房间持有的内容集数，以及 `pluginCount(lobby)` 的两格
        /// （非官方插件数 > 0 才有 `plugins`；有已加载插件发布公告才有 `notices`）。
        /// </summary>
        static Dictionary<string, object> ContentHealth(SimContent content, ContentSets sets, PackIndex plugins)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["vanilla"] = content.Cs,
                ["sets"] = (double)sets.InUse,
            };
            int unofficial = plugins?.UnofficialCount() ?? 0;
            if (unofficial > 0) outp["plugins"] = (double)unofficial;
            if (plugins?.HasNotices() == true) outp["notices"] = true;
            return outp;
        }
    }

}
