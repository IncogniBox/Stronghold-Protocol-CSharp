using System.Security.Cryptography;
using System.Text;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/modCatalog.js` + `server/packFiles.js` + `server/http/mods.js` 的文件那一半：
    ///   * `GET /mods/catalog.json` —— 已装包的清单（id / name / version / hash / layer / combat / api + 逐文件
    ///     `path / bytes / sha256 / canonical`）；
    ///   * `GET /mods/file/&lt;包&gt;/&lt;包内路径&gt;` —— 清单里列出过的那些字节（未列出 / 穿越一律 404）。
    ///
    /// 与 JS 的口径：`sha256` 是磁盘字节的 sha256（客户端下载后按它核对），`canonical` 是身份贡献 ——
    /// `pack.json` 与声明的内容文件用**归一化后的 `canonicalJson`**（`identifyPack` 第 1 / 2 步），其余文件用磁盘
    /// 字节；包 `hash` = 客户端同一条算法 `modManifestDigest` 对 `[path, canonical]` 的结果，与 JS `identifyPack`
    /// 的包 hash 同一份（`smoke-mods` / `smoke-assetsgate` 逐包核对）。
    ///
    /// 清单在**第一次请求时**才构建（缓存到进程结束）：全部包约 900 MB，启动时哈希会把开服拖成十秒级；
    /// JS 的装载器同样在启动期哈希整包，本服务器的这套按需付费。
    /// </summary>
    internal sealed class ModCatalog
    {
        const string FilePrefix = "/mods/file/";
        const string AssetsDigestPath = "assets.container.sha256";

        internal static readonly Dictionary<string, string> ContentTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            [".png"] = "image/png", [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".webp"] = "image/webp",
            [".gif"] = "image/gif", [".svg"] = "image/svg+xml", [".avif"] = "image/avif", [".ico"] = "image/x-icon",
            [".mp3"] = "audio/mpeg", [".ogg"] = "audio/ogg", [".wav"] = "audio/wav", [".m4a"] = "audio/mp4",
            [".woff"] = "font/woff", [".woff2"] = "font/woff2", [".ttf"] = "font/ttf", [".otf"] = "font/otf",
            [".json"] = "application/json; charset=utf-8", [".atlas"] = "text/plain; charset=utf-8",
            [".skel"] = "application/octet-stream",
        };

        sealed class PackEntry
        {
            public string Id;
            public string Dir;
            public Dictionary<string, object> Manifest;
            public Dictionary<string, object> Wire;
            public HashSet<string> Files;
            /// <summary>`assetsIssues` 核对过的容器 sha256（没声明 `assets` 时为 null）。</summary>
            public string AssetsDigest;
            /// <summary>身份清单里那条**合成**的 `assets.container.sha256`（没有同名真实文件时才有）。</summary>
            public bool SyntheticDigest;
        }

        readonly string _appDir;
        readonly object _gate = new object();
        readonly Dictionary<string, PackEntry> _packs = new(StringComparer.Ordinal);
        readonly Task _ready;
        Dictionary<string, object> _catalog;
        bool _built;

        public ModCatalog(string appDir)
        {
            _appDir = appDir;
            // 整包哈希要读完全部包的字节（约 900 MB）：开服时在后台跑，别把监听拖住；第一个 `welcome` 会等它。
            _ready = Task.Run(() =>
            {
                lock (_gate)
                {
                    try { Build(); }
                    catch (Exception e) { Console.Error.WriteLine("[mods] catalog build failed: " + e.Message); }
                }
            });
        }

        /// <summary>等到清单（每包的 `hash` / `layer` / `combat` / `api`）算完；`welcome.mods` 要它。</summary>
        public void WaitReady()
        {
            try { _ready.Wait(TimeSpan.FromMinutes(5)); }
            catch (Exception e) { Console.Error.WriteLine("[mods] catalog wait failed: " + e.Message); }
        }

        // ---- 构建 ---------------------------------------------------------------------------------

        void Build()
        {
            if (_built) return;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var loadedPacks = WorkshopSet.LoadedPacks(_appDir);
            // 资源容器的摘要（`assetsIssues` 已与字节核对过）：身份清单里那条合成路径用它。
            var digests = new Dictionary<string, string>(StringComparer.Ordinal);
            var ids = new List<string>();
            // 清单来自**归一化过的装载集合**（`loadWorkshop` 交给 identifyPack 的那一份），不是磁盘原文。
            foreach (var loaded in loadedPacks)
            {
                if (!string.IsNullOrEmpty(loaded.Digest)) digests[loaded.Id] = loaded.Digest;
                _packs[loaded.Id] = new PackEntry { Id = loaded.Id, Dir = loaded.Dir, Manifest = loaded.Manifest };
                ids.Add(loaded.Id);
            }
            ids.Sort(StringComparer.Ordinal);

            var list = new List<object>();
            long totalFiles = 0;
            foreach (var id in ids)
            {
                var pack = _packs[id];
                // `identifyPack` 第 1 / 2 步：`pack.json`（归一化清单）与每个声明的内容文件（归一化记录）贡献的是
                // **canonicalJson 的 sha256**，而不是磁盘字节 —— 这正是「同一份包、两种书写」得到同一个摘要的方式。
                var normalizedContribution = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["pack.json"] = Stronghold.Sim.ModIdentity.Sha256Hex(
                        Stronghold.Sim.ModIdentity.CanonicalJson(pack.Manifest)),
                };
                var content = AccountUtil.A(pack.Manifest.TryGetValue("content", out var rawContent) ? rawContent : null);
                if (content != null)
                {
                    foreach (var item in content)
                    {
                        if (!(item is string file) || file.Length == 0) continue;
                        string rel = file + ".json";
                        object parsed;
                        try
                        {
                            parsed = Stronghold.Sim.Json.Parse(
                                System.IO.File.ReadAllText(Path.Combine(pack.Dir, rel.Replace('/', Path.DirectorySeparatorChar))));
                        }
                        catch { continue; }
                        var result = Stronghold.Sim.WorkshopExtras.NormalizeContentFile(file, parsed);
                        if (!(result.TryGetValue("ok", out var okRaw) && okRaw is bool ok && ok)) continue;
                        if (result.TryGetValue("records", out var records) && records is Dictionary<string, object> recDict)
                            normalizedContribution[rel] = Stronghold.Sim.ModIdentity.Sha256Hex(
                                Stronghold.Sim.ModIdentity.CanonicalJson(recDict));
                    }
                }

                var files = new List<object>();
                var known = new HashSet<string>(StringComparer.Ordinal);
                var diskShas = new Dictionary<string, string>(StringComparer.Ordinal);
                var pairs = new List<(string Path, string Hash, long Bytes)>();
                foreach (var rel in ListPackFiles(pack.Dir))
                {
                    string abs = Path.Combine(pack.Dir, rel.Replace('/', Path.DirectorySeparatorChar));
                    byte[] bytes;
                    try { bytes = System.IO.File.ReadAllBytes(abs); }
                    catch { continue; }
                    string diskSha = AccountUtil.Hex(SHA256.HashData(bytes));
                    string canonical = normalizedContribution.TryGetValue(rel, out var normHash) ? normHash : diskSha;
                    diskShas[rel] = diskSha;
                    pairs.Add((rel, canonical, bytes.LongLength));
                    known.Add(rel);
                }
                // 身份清单里的**合成**一条：声明的资源容器 sha256（`identifyPack` 第 6 步）。真实文件同名时让位
                // （`add` 的去重是「先到的赢」，这里先收磁盘文件）。
                string digest = digests.TryGetValue(id, out var found) ? found : null;
                bool synthetic = !string.IsNullOrEmpty(digest) && !known.Contains(AssetsDigestPath);
                if (synthetic)
                {
                    pairs.Add((AssetsDigestPath, digest, 64));
                    known.Add(AssetsDigestPath);
                }
                string hash = ManifestDigest(pairs);
                foreach (var pair in pairs.OrderBy(p => p.Path, StringComparer.Ordinal))
                {
                    // 合成条的载荷是摘要文本本身（64 个 ASCII 字符），它的贡献就是那个摘要；其余每条的
                    // `sha256` 是**磁盘字节**（客户端下载后按它核对），`canonical` 是身份贡献（上面归一化那一口径）。
                    bool isSynthetic = synthetic && pair.Path == AssetsDigestPath;
                    string sha = isSynthetic
                        ? AccountUtil.Hex(SHA256.HashData(Encoding.UTF8.GetBytes(pair.Hash)))
                        : diskShas.TryGetValue(pair.Path, out var disk) ? disk : pair.Hash;
                    files.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["path"] = pair.Path,
                        ["bytes"] = (double)pair.Bytes,
                        ["sha256"] = sha,
                        ["canonical"] = pair.Hash,
                    });
                }
                totalFiles += pairs.Count;

                pack.Files = known;
                pack.AssetsDigest = digest;
                pack.SyntheticDigest = synthetic;
                pack.Wire = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = pack.Id,
                    ["name"] = AccountUtil.S(pack.Manifest, "name") ?? pack.Id,
                    ["version"] = AccountUtil.S(pack.Manifest, "version") ?? string.Empty,
                    ["hash"] = hash,
                    ["layer"] = LayerOf(pack),
                    ["combat"] = CombatOf(pack),
                    ["api"] = AccountUtil.S(pack.Manifest, "api"),
                    ["files"] = files,
                };
                list.Add(pack.Wire);
            }

            _catalog = new Dictionary<string, object>(StringComparer.Ordinal) { ["packs"] = list };
            _built = true;
            Console.WriteLine($"[mods] catalog built: {list.Count} pack(s), {totalFiles} file(s) in {watch.ElapsedMilliseconds} ms");
        }

        /// <summary>包目录下的全部普通文件（`/` 分隔、按路径排序；符号链接既不跟随也不列出）。</summary>
        static IEnumerable<string> ListPackFiles(string dir)
        {
            var outList = new List<string>();
            Walk(dir, string.Empty, outList);
            outList.Sort(StringComparer.Ordinal);
            return outList;

            static void Walk(string current, string prefix, List<string> into)
            {
                IEnumerable<FileSystemInfo> entries;
                try { entries = new DirectoryInfo(current).EnumerateFileSystemInfos(); }
                catch { return; }
                foreach (var entry in entries)
                {
                    if (entry.LinkTarget != null) continue; // 链接：既不进清单也不进哈希
                    string rel = prefix.Length == 0 ? entry.Name : prefix + "/" + entry.Name;
                    if (entry is DirectoryInfo) Walk(entry.FullName, rel, into);
                    else if (entry is FileInfo) into.Add(rel);
                }
            }
        }

        /// <summary>`shared/modIdentity.js modManifestDigest`：`sha256(canonicalJson([[path, hash], …]))`，按路径排序。</summary>
        static string ManifestDigest(List<(string Path, string Hash, long Bytes)> pairs)
        {
            var sorted = pairs.OrderBy(pair => pair.Path, StringComparer.Ordinal).ToList();
            var builder = new StringBuilder("[");
            for (int i = 0; i < sorted.Count; i++)
            {
                if (i > 0) builder.Append(',');
                builder.Append('[').Append(Wire.Stringify(sorted[i].Path)).Append(',')
                    .Append(Wire.Stringify(sorted[i].Hash)).Append(']');
            }
            builder.Append(']');
            return AccountUtil.Hex(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));
        }

        /// <summary>
        /// `server/workshop.js identifyPack` 的层推导：声明优先；否则
        /// `kits>0 || server.modules/meta/battle/room` ⇒ B；`媒体 / 面板模块 / 样式表 / 主题变量` ⇒ C；其余 A。
        /// `combat = 声明 ?? (kits>0)`（服务端模块不算 —— 只挂 boot/shutdown 的模块碰不到对局）。
        /// </summary>
        static string LayerOf(PackEntry pack)
        {
            string declared = AccountUtil.S(pack.Manifest, "layer");
            if (declared == "A" || declared == "B" || declared == "C") return declared;
            var facts = Declarations(pack);
            if (facts.Kits || facts.ServerModules || facts.ServerLogic) return "B";
            if (facts.Media || facts.Panels || facts.Styles || facts.Theme) return "C";
            return "A";
        }

        static bool CombatOf(PackEntry pack)
        {
            if (pack.Manifest.TryGetValue("combat", out var value) && value is bool combat) return combat;
            return Declarations(pack).Kits;
        }

        /// <summary>层推导要读的那几格声明（`identifyPack` 第 5 / 5b / 层推导段）。</summary>
        static (bool Kits, bool ServerModules, bool ServerLogic, bool Media, bool Panels, bool Styles, bool Theme) Declarations(PackEntry pack)
        {
            bool kits = HasTopLevelKits(pack.Dir);

            var server = AccountUtil.D(pack.Manifest.TryGetValue("server", out var rawServer) ? rawServer : null);
            var modules = AccountUtil.A(server != null && server.TryGetValue("modules", out var rawModules) ? rawModules : null);
            bool serverModules = modules != null && modules.Any(m =>
            {
                var entry = AccountUtil.D(m);
                return !string.IsNullOrEmpty(AccountUtil.S(entry, "entry"));
            });
            bool ServerModuleKey(string key)
                => server != null && AccountUtil.D(server.TryGetValue(key, out var raw) ? raw : null) is { } dict
                    && !string.IsNullOrEmpty(AccountUtil.S(dict, "module"));
            bool serverLogic = ServerModuleKey("meta") || ServerModuleKey("battle") || ServerModuleKey("room");

            bool media = new[] { "voices", "voiceLangs", "bondIcons", "itemIcons", "art" }
                .Any(key => NonEmptyObject(pack.Manifest.TryGetValue(key, out var raw) ? raw : null));

            var client = AccountUtil.D(pack.Manifest.TryGetValue("client", out var rawClient) ? rawClient : null);
            bool panels = false, styles = false;
            foreach (var key in new[] { "panels", "screens" })
            {
                var list = AccountUtil.A(client != null && client.TryGetValue(key, out var rawList) ? rawList : null);
                if (list == null) continue;
                foreach (var item in list)
                {
                    var entry = AccountUtil.D(item);
                    if (entry == null) continue;
                    if (!string.IsNullOrEmpty(AccountUtil.S(entry, "module"))) panels = true;
                    var styleList = AccountUtil.A(entry.TryGetValue("styles", out var rawStyles) ? rawStyles : null);
                    if (styleList != null && styleList.OfType<string>().Any(s => s.Length > 0)) styles = true;
                }
            }
            var theme = AccountUtil.D(client != null && client.TryGetValue("theme", out var rawTheme) ? rawTheme : null);
            bool themeVars = NonEmptyObject(theme != null && theme.TryGetValue("vars", out var rawVars) ? rawVars : null);
            return (kits, serverModules, serverLogic, media, panels, styles, themeVars);
        }

        static bool NonEmptyObject(object value)
            => value is Dictionary<string, object> dict && dict.Count > 0;

        static bool HasTopLevelKits(string dir)
        {
            string kits = Path.Combine(dir, "kits");
            if (!Directory.Exists(kits)) return false;
            foreach (var file in Directory.EnumerateFiles(kits))
            {
                string name = Path.GetFileName(file);
                if (!name.EndsWith(".js", StringComparison.OrdinalIgnoreCase)) continue;
                if (name.StartsWith("_", StringComparison.Ordinal)) continue;
                return true;
            }
            return false;
        }

        /// <summary>
        /// 进程级的包身份（`server/index.js workshopMods` → `welcome.mods.packs`）：`{ id, hash, layer, combat, api }`，
        /// 声明过 `behaviour` 的包再带归一化后的那一份（客户端 `roomMods.js` 用它合成行为开关的档位）。
        /// 摘要只认 `[id, hash]`，所以多带的字段不改任何房间摘要。
        /// </summary>
        public List<Dictionary<string, object>> Identities()
        {
            lock (_gate)
            {
                Build();
                return _packs.Keys.OrderBy(id => id, StringComparer.Ordinal)
                    .Select(id => IdentityOf(_packs[id])).ToList();
            }
        }

        static Dictionary<string, object> IdentityOf(PackEntry pack)
        {
            var identity = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = pack.Id,
                ["hash"] = pack.Wire["hash"],
                ["layer"] = pack.Wire["layer"],
                ["combat"] = pack.Wire["combat"],
                ["api"] = pack.Wire["api"],
            };
            var behaviour = NormaliseBehaviour(pack.Manifest);
            if (behaviour != null && behaviour.Count > 0) identity["behaviour"] = behaviour;
            var variants = NormaliseVariants(pack.Manifest);
            if (variants != null && variants.Count > 0) identity["variants"] = variants;
            return identity;
        }

        /// <summary>
        /// `pack.json.variants` 的归一化那一半（`shared/variants.js parseVariantsDecl`，实现在 `Stronghold.Sim.Variants`）：
        /// `Match` 从 `mods.packs[].variants` 合成这一局的轴表，漏掉这一格 ⇒ 口径静默不生效。
        /// 不声明（或声明不合法）⇒ 不带这个键（与 JS「只在真的声明过时才存在」同一条）。
        /// </summary>
        static List<object> NormaliseVariants(Dictionary<string, object> manifest)
        {
            if (!manifest.TryGetValue("variants", out var raw)) return null;
            var parsed = Stronghold.Sim.Variants.ParseVariantsDecl(raw);
            if (!(parsed.TryGetValue("ok", out var ok) && ok is bool success && success)) return null;
            return parsed.TryGetValue("decl", out var decl) ? decl as List<object> : null;
        }

        /// <summary>`shared/behaviour.js parseBehaviourDecl` 的归一化那一半：缺省档补上、`name`/`desc` 置 null、按开关名排序。</summary>
        static List<object> NormaliseBehaviour(Dictionary<string, object> manifest)
        {
            var raw = AccountUtil.A(manifest.TryGetValue("behaviour", out var value) ? value : null);
            if (raw == null) return null;
            var entries = new List<Dictionary<string, object>>();
            foreach (var item in raw)
            {
                var entry = AccountUtil.D(item);
                string name = AccountUtil.S(entry, "switch");
                if (string.IsNullOrEmpty(name)) continue;
                string option = AccountUtil.S(entry, "option");
                if (option == null) BehaviourDefaults.TryGetValue(name, out option);
                if (string.IsNullOrEmpty(option)) continue;
                entries.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["switch"] = name,
                    ["option"] = option,
                    ["name"] = Wire.Get(entry, "name"),
                    ["desc"] = Wire.Get(entry, "desc"),
                });
            }
            entries.Sort((a, b) => string.CompareOrdinal(AccountUtil.S(a, "switch"), AccountUtil.S(b, "switch")));
            return entries.Cast<object>().ToList();
        }

        /// <summary>`BEHAVIOUR_SWITCHES` 里每一格的缺省档（未写 `option` 时用它）。</summary>
        static readonly Dictionary<string, string> BehaviourDefaults = new(StringComparer.Ordinal)
        {
            ["shopBias"] = "official",
            ["prepLoadout"] = "locked",
            ["morphPairing"] = "official",
            ["unequip"] = "official",
            ["diyPoolOverlap"] = "report",
        };

        // ---- HTTP ---------------------------------------------------------------------------------

        /// <summary>`GET /mods/catalog.json`（只读、公开、无鉴权）。</summary>
        public async Task ServeCatalog(HttpContext context)
        {
            Dictionary<string, object> catalog;
            lock (_gate)
            {
                Build();
                catalog = _catalog;
            }
            // `mods.js` 的清单是 `sendJson`：不压缩。
            context.Response.StatusCode = StatusCodes.Status200OK;
            context.Response.ContentType = "application/json; charset=utf-8";
            context.Response.Headers["Cache-Control"] = "no-cache";
            await context.Response.WriteAsync(Wire.Stringify(catalog));
        }

        /// <summary>`GET /mods/file/&lt;包&gt;/&lt;包内路径&gt;`：只服务清单里的文件（未列出 / 穿越同一条 404）。</summary>
        public async Task<bool> TryServeFileAsync(HttpContext context)
        {
            string path = context.Request.Path.Value ?? string.Empty;
            if (!path.StartsWith(FilePrefix, StringComparison.Ordinal)) return false;

            string rest = path.Substring(FilePrefix.Length);
            int slash = rest.IndexOf('/');
            string id = slash < 0 ? string.Empty : rest.Substring(0, slash);
            string rel = slash < 0 ? string.Empty : rest.Substring(slash + 1);
            if (id.Length == 0 || rel.Length == 0)
            {
                await NotFound(context);
                return true;
            }

            PackEntry pack;
            lock (_gate)
            {
                Build();
                _packs.TryGetValue(id, out pack);
            }
            if (pack == null || !pack.Files.Contains(rel) || !SafeRelPath(rel))
            {
                await NotFound(context);
                return true;
            }

            byte[] bytes;
            if (pack.SyntheticDigest && rel == AssetsDigestPath)
            {
                // 合成条没有磁盘字节：载荷就是摘要文本（`containerDigestBytes`）。
                bytes = Encoding.UTF8.GetBytes(pack.AssetsDigest);
            }
            else
            {
                try { bytes = System.IO.File.ReadAllBytes(Path.Combine(pack.Dir, rel.Replace('/', Path.DirectorySeparatorChar))); }
                catch
                {
                    await NotFound(context);
                    return true;
                }
            }

            // `mods.js handleFile` 是 `writeHead` 直出（刻意不走 serveFile）：不压缩。
            string extension = Path.GetExtension(rel).ToLowerInvariant();
            context.Response.StatusCode = StatusCodes.Status200OK;
            context.Response.ContentType = ContentTypes.TryGetValue(extension, out var type) ? type : "application/octet-stream";
            context.Response.Headers["X-Content-Type-Options"] = "nosniff";
            context.Response.Headers["Cache-Control"] = context.Request.Query.ContainsKey("v")
                ? "public, max-age=31536000, immutable"
                : "no-cache";
            await context.Response.Body.WriteAsync(bytes, 0, bytes.Length);
            return true;
        }

        static async Task NotFound(HttpContext context)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            await context.Response.WriteAsync("页面不存在 · Not found");
        }

        /// <summary>`server/modCatalog.js safeRelPath`：相对、无 `..` / `.` 段、无反斜杠、无 NUL、无盘符。</summary>
        static bool SafeRelPath(string rel)
        {
            if (string.IsNullOrEmpty(rel) || rel.Length > 1024) return false;
            if (rel.Contains('\0') || rel.Contains('\\')) return false;
            if (rel.StartsWith("/", StringComparison.Ordinal)) return false;
            if (rel.Length >= 2 && char.IsAsciiLetter(rel[0]) && rel[1] == ':') return false;
            foreach (var segment in rel.Split('/'))
                if (segment.Length == 0 || segment == "." || segment == "..") return false;
            return true;
        }
    }
}
