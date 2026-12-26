using System.Security.Cryptography;
using System.Text;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/workshop.js` 的 **C 层面板清单**（`modDeclarationsFor` / `loadWorkshopPanels` / `workshopThemeFor`）
    /// 与 `server/http/mods.js` 的两条只读端点：
    ///   * `GET /mods/panels.json` —— 握手之前就能拿到的那份 `modPanels` / `modTheme`（`welcome` 也带同一份）；
    ///   * `GET /workshop-panels/&lt;包&gt;/&lt;模块&gt;` —— 面板自己的模块与样式表（只服务**声明过**的文件）。
    ///
    /// 工程范围：只读取 `<app>/workshop/*/pack.json` 的 `client` 声明，不跑包的 `server.modules`、不做工坊目录热装载。
    /// 面板声明的 `messages` 收进 <see cref="Channels"/> / <see cref="LobbyChannels"/>，由大厅的 `pack.msg` 转发
    /// （`server/lobby.js packMsg`）；本条 lane 只负责把清单送出去。
    /// </summary>
    internal sealed class PackPanels
    {
        sealed class Pack
        {
            public string Id;
            public string Dir;
            public Dictionary<string, object> Manifest;
            public string Hash;
        }

        readonly List<object> _panels = new();
        readonly Dictionary<string, object> _themeVars = new(StringComparer.Ordinal);
        /// <summary>面板 URL（不含 `?v=`）→ 磁盘上的绝对路径。</summary>
        readonly Dictionary<string, string> _files = new(StringComparer.Ordinal);
        /// <summary>包 id → 包目录（`/workshop-assets/` 从这里解析）。</summary>
        readonly Dictionary<string, string> _dirs = new(StringComparer.Ordinal);
        /// <summary>`pack.msg` 能说的通道（`client.panels[].messages`，按包分组）。</summary>
        public readonly Dictionary<string, HashSet<string>> Channels = new(StringComparer.Ordinal);
        /// <summary>其中声明成大厅通道的那几条（`scope: 'lobby'`）：不在房间里也能发，广播给大厅。</summary>
        public readonly Dictionary<string, HashSet<string>> LobbyChannels = new(StringComparer.Ordinal);

        /// <summary>`/workshop-assets/` 走静态处理器同一条 `serveFile` 出口（Range / 压缩 / ETag）。</summary>
        readonly StaticSite _site;

        public PackPanels(string appDir, StaticSite site)
        {
            _site = site;
            string workshopDir = WorkshopSet.DirFor(appDir);
            var packs = new List<Pack>();
            if (Directory.Exists(workshopDir))
            {
                foreach (var dir in Directory.EnumerateDirectories(workshopDir))
                {
                    string manifestFile = Path.Combine(dir, "pack.json");
                    if (!System.IO.File.Exists(manifestFile)) continue;
                    Dictionary<string, object> manifest;
                    try { manifest = Stronghold.Sim.Json.Parse(System.IO.File.ReadAllText(manifestFile)) as Dictionary<string, object>; }
                    catch (Exception e)
                    {
                        Console.Error.WriteLine($"[workshop] {Path.GetFileName(dir)}: pack.json unreadable ({e.Message})");
                        continue;
                    }
                    // 没有 client 声明的包与面板无关（连摘要都不用算），但它的 `assets/` 仍要能通过
                    // `/workshop-assets/` 取到（音乐库会列出它的 `assets/bgm`）：目录表在声明判据之前先登记。
                    if (manifest == null) continue;
                    string packId = AccountUtil.S(manifest, "id") ?? Path.GetFileName(dir);
                    // 装载期依赖裁决：被拒绝的包没有面板、也没有 `/workshop-assets/`（JS 的 workshopAssets 同样只来自装载集合）。
                    if (!WorkshopSet.IsKept(appDir, packId)) continue;
                    _dirs[packId] = dir;
                    if (AccountUtil.D(manifest.TryGetValue("client", out var client) ? client : null) == null)
                        continue;
                    packs.Add(new Pack
                    {
                        Id = packId,
                        Dir = dir,
                        Manifest = manifest,
                    });
                }
            }
            packs.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));

            foreach (var pack in packs)
            {
                var client = AccountUtil.D(pack.Manifest["client"]);
                pack.Hash = ComputeHash(pack);

                CollectPanels(pack, client, "panels", false);
                CollectPanels(pack, client, "screens", true);

                var theme = AccountUtil.D(client.TryGetValue("theme", out var t) ? t : null);
                var vars = AccountUtil.D(theme != null && theme.TryGetValue("vars", out var v) ? v : null);
                if (vars == null) continue;
                // 冲突规则与内容层一致：包 id 小的持有那个变量（`packs` 已按 id 排序）。
                foreach (var kv in vars.OrderBy(kv => kv.Key, StringComparer.Ordinal))
                {
                    if (_themeVars.ContainsKey(kv.Key))
                    {
                        Console.Error.WriteLine($"[workshop] theme {pack.Id}: CLIENT_THEME_VAR_TAKEN {kv.Key}");
                        continue;
                    }
                    _themeVars[kv.Key] = kv.Value;
                }
            }

            _panels.Sort((a, b) =>
            {
                var left = AccountUtil.D(a);
                var right = AccountUtil.D(b);
                int byOrder = AccountUtil.Num(left, "order").CompareTo(AccountUtil.Num(right, "order"));
                if (byOrder != 0) return byOrder;
                int byPack = string.CompareOrdinal(AccountUtil.S(left, "pack"), AccountUtil.S(right, "pack"));
                return byPack != 0 ? byPack : string.CompareOrdinal(AccountUtil.S(left, "id"), AccountUtil.S(right, "id"));
            });

            if (_panels.Count > 0)
                Console.WriteLine($"[workshop] {_panels.Count} panel(s) declared: "
                    + string.Join(", ", _panels.Select(item => AccountUtil.S(AccountUtil.D(item), "pack") + "/" + AccountUtil.S(AccountUtil.D(item), "id"))));
        }

        void CollectPanels(Pack pack, Dictionary<string, object> client, string key, bool screen)
        {
            var list = AccountUtil.A(client.TryGetValue(key, out var value) ? value : null);
            if (list == null) return;
            var requires = AccountUtil.A(client.TryGetValue("requires", out var rawRequires) ? rawRequires : null)
                ?.OfType<string>().Cast<object>().ToList() ?? new List<object>();

            foreach (var item in list)
            {
                var entry = AccountUtil.D(item);
                if (entry == null) continue;
                string id = AccountUtil.S(entry, "id");
                string module = AccountUtil.S(entry, "module");
                if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(module)) continue;

                var styles = AccountUtil.A(entry.TryGetValue("styles", out var rawStyles) ? rawStyles : null)
                    ?.OfType<string>().ToList() ?? new List<string>();
                if (!TryRegisterFile(pack, module, ".js")) continue;
                var styleEntries = new List<object>();
                foreach (var style in styles)
                    if (TryRegisterFile(pack, style, ".css"))
                    {
                        styleEntries.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["path"] = style,
                            ["url"] = FileUrl(pack, style),
                        });
                    }

                // `pack.msg` 的通道（`client.panels[].messages`）：一条声明就是一条能说的通道；
                // `scope: 'lobby'` 的那几条同时进大厅通道表（不在房间里也能发）。
                var messages = AccountUtil.A(entry.TryGetValue("messages", out var rawMessages) ? rawMessages : null);
                bool lobbyScope = AccountUtil.S(entry, "scope") == "lobby";
                if (messages != null)
                {
                    foreach (var channel in messages.OfType<string>())
                    {
                        if (!Channels.TryGetValue(pack.Id, out var set))
                            Channels[pack.Id] = set = new HashSet<string>(StringComparer.Ordinal);
                        set.Add(channel);
                        if (lobbyScope)
                        {
                            if (!LobbyChannels.TryGetValue(pack.Id, out var lobbySet))
                                LobbyChannels[pack.Id] = lobbySet = new HashSet<string>(StringComparer.Ordinal);
                            lobbySet.Add(channel);
                        }
                    }
                }

                var panel = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = id,
                    ["pack"] = pack.Id,
                    ["module"] = module,
                    ["order"] = AccountUtil.Num(entry, "order") is double order && double.IsFinite(order) ? order : 0.0,
                    ["gate"] = AccountUtil.S(entry, "gate"),
                    ["url"] = FileUrl(pack, module),
                    ["hash"] = pack.Hash,
                    ["requires"] = requires.ToList(),
                };
                if (screen)
                {
                    panel["kind"] = "screen";
                    panel["route"] = AccountUtil.S(entry, "route");
                    panel["slot"] = "root.overlays";
                }
                else panel["slot"] = AccountUtil.S(entry, "slot");
                if (styleEntries.Count > 0) panel["styles"] = styleEntries;

                var data = AccountUtil.A(entry.TryGetValue("data", out var rawData) ? rawData : null);
                if (data != null && data.Count > 0) panel["data"] = data.ToList();
                var scope = AccountUtil.S(entry, "scope");
                if (scope == "lobby") panel["scope"] = "lobby";
                // `messages` 必须随清单一起送到浏览器：客户端的 `extensions.js` 用它判「这个面板能不能发这条通道」，
                // 缺了字段就是 `CLIENT_CHANNEL_UNDECLARED`（服务端这边已经在转发了，两边必须同一份声明）。
                if (messages != null && messages.Count > 0) panel["messages"] = messages.ToList();
                var wraps = AccountUtil.A(entry.TryGetValue("wraps", out var rawWraps) ? rawWraps : null);
                if (wraps != null && wraps.Count > 0)
                {
                    panel["wraps"] = wraps
                        .Select(wrap => AccountUtil.D(wrap))
                        .Where(wrap => wrap != null)
                        .Select(wrap => new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["component"] = AccountUtil.S(wrap, "component"),
                            ["mode"] = AccountUtil.S(wrap, "mode"),
                        })
                        .Cast<object>()
                        .ToList();
                }

                _panels.Add(panel);
            }
        }

        static string FileUrl(Pack pack, string rel)
            => $"/workshop-panels/{Uri.EscapeDataString(pack.Id)}/"
               + string.Join("/", rel.Split('/').Select(Uri.EscapeDataString))
               + "?v=" + pack.Hash.Substring(0, Math.Min(12, pack.Hash.Length));

        bool TryRegisterFile(Pack pack, string rel, string extension)
        {
            if (string.IsNullOrEmpty(rel) || !rel.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) return false;
            string abs = Path.GetFullPath(Path.Combine(pack.Dir, rel.Replace('/', Path.DirectorySeparatorChar)));
            string root = Path.GetFullPath(pack.Dir);
            if (!abs.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return false;
            if (!System.IO.File.Exists(abs)) return false;
            _files[pack.Id + "/" + rel] = abs;
            return true;
        }

        /// <summary>
        /// 面板缓存键（`?v=`）：`pack.json` + 该包**声明过**的面板模块 / 样式表的摘要，按路径排序后再哈希。
        /// 引擎不校验它（`ui/extensions.js` 不读 `hash`），它只负责「改了面板就换一个 URL」。
        /// 这里刻意**不**遍历整包：`skin-supplement` 那类 500 MB 的资源包会把启动拖成分钟级。
        /// </summary>
        static string ComputeHash(Pack pack)
        {
            var rels = new SortedSet<string>(StringComparer.Ordinal) { "pack.json" };
            var client = AccountUtil.D(pack.Manifest["client"]);
            foreach (var key in new[] { "panels", "screens" })
            {
                var list = AccountUtil.A(client.TryGetValue(key, out var value) ? value : null);
                if (list == null) continue;
                foreach (var item in list)
                {
                    var entry = AccountUtil.D(item);
                    if (entry == null) continue;
                    string module = AccountUtil.S(entry, "module");
                    if (!string.IsNullOrEmpty(module)) rels.Add(module);
                    var styles = AccountUtil.A(entry.TryGetValue("styles", out var rawStyles) ? rawStyles : null);
                    if (styles == null) continue;
                    foreach (var style in styles.OfType<string>()) rels.Add(style);
                }
            }

            var builder = new StringBuilder();
            foreach (var rel in rels)
            {
                string abs = Path.Combine(pack.Dir, rel.Replace('/', Path.DirectorySeparatorChar));
                byte[] bytes;
                try { bytes = System.IO.File.ReadAllBytes(abs); }
                catch { continue; }
                builder.Append(rel).Append('\n').Append(AccountUtil.Hex(SHA256.HashData(bytes))).Append('\n');
            }
            return AccountUtil.Hex(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));
        }

        /// <summary>`welcome.modPanels` / `welcome.modTheme`（都只在非空时出现）。</summary>
        public void ApplyWelcome(Dictionary<string, object> welcome)
        {
            if (_panels.Count > 0) welcome["modPanels"] = _panels.ToList();
            if (_themeVars.Count > 0)
                welcome["modTheme"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["vars"] = _themeVars };
        }

        /// <summary>`GET /mods/panels.json`：没有包声明时 404（干净安装的正常形态）。</summary>
        public async Task ServeDeclarations(HttpContext context)
        {
            if (_panels.Count == 0)
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                await context.Response.WriteAsync("页面不存在 · Not found");
                return;
            }
            // `mods.js` 的声明清单是 `sendJson`（`res.writeHead`）：不压缩。
            var body = new Dictionary<string, object>(StringComparer.Ordinal) { ["modPanels"] = _panels.ToList() };
            if (_themeVars.Count > 0)
                body["modTheme"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["vars"] = _themeVars };
            context.Response.StatusCode = StatusCodes.Status200OK;
            context.Response.ContentType = "application/json; charset=utf-8";
            context.Response.Headers["Cache-Control"] = "no-cache";
            await context.Response.WriteAsync(Wire.Stringify(body));
        }

        /// <summary>
        /// 工坊素材的扩展名白名单（`server/http/workshop.js WORKSHOP_ASSET_TYPES`）：`/workshop-assets/` 只送这些，
        /// `.js` / `.html` 这类能被页面执行的文件一律 404 —— 这条路由任何客户端都能访问。
        /// </summary>
        static readonly Dictionary<string, string> AssetTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            [".png"] = "image/png",
            [".jpg"] = "image/jpeg",
            [".jpeg"] = "image/jpeg",
            [".webp"] = "image/webp",
            [".gif"] = "image/gif",
            [".svg"] = "image/svg+xml",
            [".avif"] = "image/avif",
            [".ico"] = "image/x-icon",
            [".mp3"] = "audio/mpeg",
            [".ogg"] = "audio/ogg",
            [".wav"] = "audio/wav",
            [".m4a"] = "audio/mp4",
            [".woff"] = "font/woff",
            [".woff2"] = "font/woff2",
            [".ttf"] = "font/ttf",
            [".otf"] = "font/otf",
            [".json"] = "application/json; charset=utf-8",
            [".atlas"] = "text/plain; charset=utf-8",
            [".skel"] = "application/octet-stream",
        };

        /// <summary>
        /// `GET /workshop-assets/&lt;包&gt;/&lt;包内 assets 下的路径&gt;`（`server/http/static.js` 的工坊素材路由）：
        /// 只服务已登记包里 `assets/` 子树，扩展名走白名单，`.` / `..` / 点段与越界路径同一条 404。
        /// </summary>
        public async Task<bool> TryServeAssetAsync(HttpContext context)
        {
            const string prefix = "/workshop-assets/";
            string path = context.Request.Path.Value ?? string.Empty;
            if (!path.StartsWith(prefix, StringComparison.Ordinal)) return false;

            string rest = Uri.UnescapeDataString(path.Substring(prefix.Length));
            var segments = rest.Split('/', StringSplitOptions.RemoveEmptyEntries).ToList();
            string id = segments.Count > 0 ? segments[0] : string.Empty;
            var relParts = segments.Skip(1).ToList();
            bool bad = id.Length == 0 || relParts.Count == 0 || !_dirs.ContainsKey(id)
                || relParts.Any(s => s == ".." || s == "." || s.StartsWith(".", StringComparison.Ordinal));
            string extension = bad ? string.Empty : Path.GetExtension(relParts[relParts.Count - 1]).ToLowerInvariant();
            if (bad || !AssetTypes.ContainsKey(extension))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                await context.Response.WriteAsync("页面不存在 · Not found");
                return true;
            }

            string root = Path.GetFullPath(Path.Combine(_dirs[id], "assets"));
            // 作者自备 CDN 的语音（`server/voiceCdn.js`）：缓存文件的键就是 `"<包>/<assets 内的相对路径>"`，
            // 在拼包目录**之前**查它 —— 命中时字节来自 `<state>/voice-cdn/<sha256>`，URL 与「素材本来就在包里」逐字相同。
            if (VoiceCdn.Overrides.TryGetValue(id + "/" + string.Join("/", relParts), out var cachedAbs))
            {
                if (!System.IO.File.Exists(cachedAbs))
                {
                    context.Response.StatusCode = StatusCodes.Status404NotFound;
                    await context.Response.WriteAsync("页面不存在 · Not found");
                    return true;
                }
                // `static.js` 的工坊素材走 `serveFile`（包素材实际不可变：一天缓存）。
                await _site.SendFileAsync(context, cachedAbs, "public, max-age=86400", null, AssetTypes[extension]);
                return true;
            }
            string abs = Path.GetFullPath(Path.Combine(root, string.Join(Path.DirectorySeparatorChar, relParts)));
            if (!abs.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                || !System.IO.File.Exists(abs))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                await context.Response.WriteAsync("页面不存在 · Not found");
                return true;
            }

            // 包素材实际不可变（重新打包换新版本）：与 `/assets/` 同一条一天缓存；`serveFile` 同源。
            await _site.SendFileAsync(context, abs, "public, max-age=86400", null, AssetTypes[extension]);
            return true;
        }

        /// <summary>`GET /workshop-panels/...`：只服务清单里登记过的文件（路径穿越与未登记路径同一条 404）。</summary>
        public async Task<bool> TryServeAsync(HttpContext context)
        {
            const string prefix = "/workshop-panels/";
            string path = context.Request.Path.Value ?? string.Empty;
            if (!path.StartsWith(prefix, StringComparison.Ordinal)) return false;

            string rest = Uri.UnescapeDataString(path.Substring(prefix.Length));
            if (!_files.TryGetValue(rest, out var abs))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                await context.Response.WriteAsync("页面不存在 · Not found");
                return true;
            }
            byte[] bytes;
            try { bytes = System.IO.File.ReadAllBytes(abs); }
            catch (Exception e)
            {
                Console.Error.WriteLine("[workshop] panel file read failed: " + e.Message);
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return true;
            }
            // `static.js` 的 `/workshop-panels/` 是 `writeHead` 直出：不压缩。
            string extension = Path.GetExtension(abs).ToLowerInvariant();
            context.Response.ContentType = extension switch
            {
                ".js" => "text/javascript; charset=utf-8",
                ".css" => "text/css; charset=utf-8",
                ".json" => "application/json; charset=utf-8",
                _ => "application/octet-stream",
            };
            context.Response.Headers["Cache-Control"] = context.Request.Query.ContainsKey("v")
                ? "public, max-age=31536000, immutable"
                : "no-cache";
            await context.Response.Body.WriteAsync(bytes, 0, bytes.Length);
            return true;
        }
    }
}
