namespace Stronghold.Server
{
    /// <summary>
    /// `server/http/workshop.js workshopRoutesFor` + `server/http/routeMount.js coreRouteShadow` 的移植：
    /// 包声明的**只读 HTTP 路由**（`pack.json.routes`，DESIGN §28.13 / §28.35）—— 绝对路径 → 包内的一个 `.json`。
    ///
    /// 纪律（与 JS 逐条相同）：
    ///   * 只服务**逐字命中**的声明路径：目录穿越在这里不是「被挡住」，而是拼不出一个已声明的键；
    ///   * 声明路径必须是绝对路径、无 `\` / `.` / `..` 段；文件必须是包内相对路径且以 `.json` 结尾（这一格是数据，不是代码）；
    ///   * 两个包声明同一路径：**包 id 小的赢**（`WorkshopSet.LoadedPacks` 已按 id 排序），输家点名；
    ///   * **核心先吃**：引擎真的会服务这条路径（逐字常量端点，或核心挂载目录里真的存在那个文件）⇒ 这条声明**不生效**，
    ///     但**不拒包**；只落在引擎命名空间里、而核心今天没有那个文件 ⇒ 照常服务（`reserved`，不点名）；
    ///   * 文件缺失的声明**留在表里**：服务它回 404，而不是悄悄回落到核心同名文件。
    /// </summary>
    internal sealed class WorkshopRoutes
    {
        internal sealed class Entry
        {
            public string Path;
            public string File;
            public string Cache;
            public string Pack;
        }

        /// <summary>`routeMount.js CORE_ROUTE_EXACT`：引擎自己的**逐字**端点。</summary>
        static readonly string[] CoreExact = { "/healthz", "/data.js", "/mods/catalog.json" };

        /// <summary>`routeMount.js CORE_ROUTE_PREFIXES`：引擎自己的顶层命名空间（`/data` 与 `/data/x` 都算）。</summary>
        static readonly string[] CorePrefixes =
        {
            "/ws", "/data", "/shared", "/sim", "/i18n", "/mods", "/media", "/packs", "/assets", "/fonts",
            "/workshop-assets", "/workshop-kits", "/workshop-panels", "/workshop-resources", "/workshop-battle",
            "/room-data", "/asset-pack",
        };

        static readonly HashSet<string> CachePolicies =
            new HashSet<string>(StringComparer.Ordinal) { "no-cache", "no-store", "public" };

        readonly Dictionary<string, Entry> _routes = new Dictionary<string, Entry>(StringComparer.Ordinal);

        public int Count => _routes.Count;

        public WorkshopRoutes(string appDir)
        {
            var packs = WorkshopSet.LoadedPacks(appDir); // 已按包 id 排序：小 id 先声明先赢（DESIGN §28.3）
            foreach (var pack in packs)
            {
                if (!(Wire.Get(pack.Manifest, "routes") is List<object> routes)) continue;
                string dir;
                try { dir = Path.GetFullPath(pack.Dir); }
                catch { continue; }
                foreach (var item in routes)
                {
                    var route = item as Dictionary<string, object>;
                    string declPath = Wire.Str(Wire.Get(route, "path"));
                    string rel = Wire.Str(Wire.Get(route, "file")) ?? string.Empty;
                    if (route == null || declPath == null || declPath.Length < 2 || !declPath.StartsWith("/", StringComparison.Ordinal)
                        || declPath.Contains('\\') || declPath.Split('/').Any(s => s == ".." || s == ".")
                        || Path.IsPathRooted(rel) || !rel.EndsWith(".json", StringComparison.Ordinal)
                        || rel.Split('/').Any(s => s == ".." || s == "."))
                    {
                        Warn(pack.Id, declPath ?? Wire.Str(Wire.Get(route, "path")) ?? string.Empty,
                            "not a servable route: an absolute HTTP path and a pack-relative .json file (this channel never serves code or markup)");
                        continue;
                    }
                    string abs;
                    try { abs = Path.GetFullPath(Path.Combine(dir, rel.Replace('/', Path.DirectorySeparatorChar))); }
                    catch { Warn(pack.Id, declPath, "\"" + rel + "\" is not a valid path"); continue; }
                    if (!Inside(abs, dir))
                    {
                        Warn(pack.Id, declPath, "\"" + rel + "\" resolves outside the pack");
                        continue;
                    }
                    if (_routes.TryGetValue(declPath, out var prior))
                    {
                        Warn(pack.Id, declPath, "already declared by pack \"" + prior.Pack
                            + "\" (the smaller pack id wins, DESIGN §28.3)");
                        continue;
                    }
                    string shadow = CoreShadow(declPath, appDir, out string where);
                    if (shadow == "exact" || shadow == "file")
                    {
                        // 核心先吃（DESIGN §28.35）：声明不生效、包照常装载，响亮点名。
                        Warn(pack.Id, declPath, "the engine answers this path first — " + where
                            + "; the declaration is ignored and the engine's own route serves it (a pack may not shadow a core path, DESIGN §28.35). The pack still loads.");
                        continue;
                    }
                    bool exists;
                    try { exists = System.IO.File.Exists(abs); }
                    catch { exists = false; }
                    if (!exists)
                        Warn(pack.Id, declPath, "\"" + rel + "\" is declared in pack.json but missing (the path is still served, as a 404)");
                    string cache = Wire.Str(Wire.Get(route, "cache"));
                    _routes[declPath] = new Entry
                    {
                        Path = declPath,
                        File = abs,
                        Cache = cache != null && CachePolicies.Contains(cache) ? cache : "no-cache",
                        Pack = pack.Id,
                    };
                }
            }
        }

        public Entry Get(string path)
            => path != null && _routes.TryGetValue(path, out var entry) ? entry : null;

        /// <summary>`ROUTE_CACHE_HEADERS`：三种语义就是三种（`no-cache` 缺省 / `no-store` / `public` 一天）。</summary>
        public static string CacheHeader(string cache) => cache switch
        {
            "no-store" => "no-store",
            "public" => "public, max-age=86400",
            _ => "no-cache",
        };

        static bool Inside(string abs, string dir)
        {
            var cmp = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            if (string.Equals(abs, dir, cmp)) return true;
            string prefix = dir.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
                ? dir : dir + Path.DirectorySeparatorChar;
            return abs.StartsWith(prefix, cmp);
        }

        /// <summary>
        /// `coreRouteShadow`：`exact`（逐字常量端点）/ `file`（核心挂载里真的有那个文件）⇒ 声明不生效；
        /// `reserved`（落在引擎命名空间里、核心今天没有那个文件）⇒ 照常服务；`null` ⇒ 与核心无关。
        /// </summary>
        static string CoreShadow(string declared, string appDir, out string where)
        {
            where = null;
            if (CoreExact.Contains(declared)) { where = "the engine answers that exact path before any pack"; return "exact"; }
            // 先看「核心今天是不是真的服务这条路径」（按文件探），再看它只是「用了引擎的命名空间」。
            var mounts = new (string prefix, string name, string dir)[]
            {
                ("/data/", "data", Path.Combine(appDir, "data")),
                ("/shared/", "shared", Path.Combine(appDir, "shared")),
                ("/sim/", "sim", Path.Combine(appDir, "server", "sim")),
                ("/", "public", Path.Combine(appDir, "public")),
            };
            foreach (var mount in mounts)
            {
                if (mount.prefix != "/" && !declared.StartsWith(mount.prefix, StringComparison.Ordinal)) continue;
                string rest = mount.prefix == "/" ? declared.Substring(1) : declared.Substring(mount.prefix.Length);
                if (rest.Length == 0 || rest.Contains('\\')) continue;
                var segments = rest.Split('/').Where(s => s.Length > 0).ToArray();
                if (segments.Length == 0 || segments.Any(s => s == ".." || s == ".")) continue;
                string abs;
                try
                {
                    abs = Path.GetFullPath(Path.Combine(Path.GetFullPath(mount.dir),
                        string.Join(Path.DirectorySeparatorChar.ToString(), segments)));
                }
                catch { continue; }
                try
                {
                    if (System.IO.File.Exists(abs))
                    {
                        where = "the core mount \"" + mount.name + "\" already serves " + abs;
                        return "file";
                    }
                }
                catch { /* 这个挂载下没有这个文件 ⇒ 核心不服务这条路径 */ }
            }
            foreach (var prefix in CorePrefixes)
            {
                if (declared == prefix || declared.StartsWith(prefix + "/", StringComparison.Ordinal)) return "reserved";
            }
            return null;
        }

        static void Warn(string pack, string path, string reason)
            => Console.Error.WriteLine("[workshop] route " + pack + " " + path + ": " + reason);
    }
}
