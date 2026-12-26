using System.Security.Cryptography;
using System.Text;

namespace Stronghold.Server
{
    /// <summary>
    /// `pack.json.assets` / `fx.manifest` 的**服务面**（`server/http/workshop.js` 的 `workshopResourceFilesFor` /
    /// `workshopModAssetsFrom` / `workshopModFxFrom` + `server/http/static.js` 的 `/workshop-resources/` 分支）：
    ///   * `GET /workshop-resources/&lt;包&gt;/&lt;声明路径&gt;` —— **只回答装载器注册过的那两个 URL**（容器与清单）；
    ///     容器带 `X-SP-Resource-Sha256`（装载期与字节核对过的摘要，不重算）、流式送出；
    ///   * `welcome.modAssets` —— 声明了 `assets` 的包的声明清单（container / manifest / digest / serverPolicy /
    ///     verify / 可用镜像），没有任何包声明时这一格不出现；
    ///   * `welcome.modFx` —— 声明了 `fx.manifest` 的包的特效清单 URL（走 `/workshop-assets/` 那条既有路由）。
    ///
    /// `?v=` 是缓存键：本服务器用「归一化清单 + 容器摘要 + 清单文件字节」的摘要前 12 位，引擎不校验它
    /// （与 `/workshop-panels/` 同一条做法）—— 改包 / 换容器都会换一个 URL。
    /// </summary>
    internal sealed class PackResources
    {
        const string ResourcePrefix = "/workshop-resources/";
        const string MediaPrefix = "/workshop-assets/";

        sealed class Entry
        {
            public string Kind;
            public string File;
            public string Sha256;
        }

        readonly Dictionary<string, Entry> _files = new(StringComparer.Ordinal);
        readonly List<object> _modAssets = new();
        readonly List<object> _modFx = new();

        /// <summary>
        /// `resourceServerPolicy`：任一装载包把 `assets.serverPolicy` 声明成 `cache-only` ⇒ 进程级策略变成
        /// `cache-only`（`/assets` `/fonts` 回 412，且必须在启动日志里点名）；没有包声明 `assets` 时是 `serve`。
        /// </summary>
        public bool CacheOnly { get; }

        public PackResources(string appDir)
        {
            var cacheOnly = new List<string>();
            foreach (var pack in WorkshopSet.LoadedPacks(appDir))
            {
                var manifest = pack.Manifest;
                var assets = AccountUtil.D(manifest.TryGetValue("assets", out var rawAssets) ? rawAssets : null);
                if (assets != null)
                {
                    RegisterAssets(pack, assets);
                    if (Equals(AccountUtil.S(assets, "serverPolicy"), "cache-only")) cacheOnly.Add(pack.Id);
                }
                var fx = AccountUtil.D(manifest.TryGetValue("fx", out var rawFx) ? rawFx : null);
                string fxRel = fx != null ? AccountUtil.S(fx, "manifest") : null;
                if (!string.IsNullOrEmpty(fxRel))
                    _modFx.Add(EntryMap("pack", pack.Id, "manifest", MediaUrl(pack.Id, fxRel)));
            }
            SortByPack(_modAssets);
            SortByPack(_modFx);
            if (cacheOnly.Count > 0)
            {
                cacheOnly.Sort(StringComparer.Ordinal);
                CacheOnly = true;
                // 与 JS `resourceServerPolicy` 同一行日志：一个包改变了全服务器的素材策略，必须说出来。
                Console.WriteLine($"[workshop] serverPolicy \"cache-only\" declared by "
                    + string.Join(", ", cacheOnly.Select(id => "\"" + id + "\""))
                    + " — /assets/ and /fonts/ now answer 412 for the whole server, and the packs no longer serve them");
            }
        }

        /// <summary>`isCacheOnlyPath`：`/assets` / `/fonts`（缺尾斜杠的裸挂载也算）。</summary>
        public static bool IsCacheOnlyPath(string pathname)
        {
            string p = pathname ?? string.Empty;
            foreach (var prefix in new[] { "/assets", "/fonts" })
                if (p == prefix || p.StartsWith(prefix + "/", StringComparison.Ordinal)) return true;
            return false;
        }

        void RegisterAssets(WorkshopSet.LoadedPack pack, Dictionary<string, object> assets)
        {
            string container = AccountUtil.S(assets, "container");
            string manifestRel = AccountUtil.S(assets, "manifest");
            string containerAbs = ResolveInPack(pack.Dir, container);
            string manifestAbs = ResolveInPack(pack.Dir, manifestRel);
            if (containerAbs == null || manifestAbs == null) return;
            string digest = pack.Digest;
            string version = CacheKey(pack, manifestAbs, digest);
            string containerUrl = UrlOf(pack.Id, container, version);
            string manifestUrl = UrlOf(pack.Id, manifestRel, version);
            // 服务表与声明清单**从同一处拼**（JS 的 workshopModAssetsFrom 从 files 反推）：一个注册了、另一个请求的
            // 不是同一个键，是这条路由最容易漂的地方。
            _files[KeyOf(pack.Id, container)] = new Entry { Kind = "container", File = containerAbs, Sha256 = digest };
            _files[KeyOf(pack.Id, manifestRel)] = new Entry { Kind = "manifest", File = manifestAbs };
            if (digest == null || digest.Length != 64) return;
            var entry = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["pack"] = pack.Id,
                ["container"] = containerUrl,
                ["manifest"] = manifestUrl,
                ["digest"] = digest,
                ["serverPolicy"] = AccountUtil.S(assets, "serverPolicy"),
                ["verify"] = AccountUtil.S(assets, "verify"),
            };
            // 与容器摘要不符的镜像在装载期已被摘掉；交给客户端的每一条都必须是**可用的**声明。
            if (assets.TryGetValue("mirrors", out var rawMirrors) && rawMirrors is List<object> mirrors)
            {
                var usable = new List<object>();
                foreach (var raw in mirrors)
                {
                    var m = AccountUtil.D(raw);
                    if (m == null || !Equals(AccountUtil.S(m, "sha256"), digest)) continue;
                    usable.Add(EntryMap("id", AccountUtil.S(m, "id"), "base", AccountUtil.S(m, "base"), "sha256", digest));
                }
                if (usable.Count > 0) entry["mirrors"] = usable;
            }
            _modAssets.Add(entry);
        }

        /// <summary>`welcome.modAssets` / `welcome.modFx`（都只在非空时出现）。</summary>
        public void ApplyWelcome(Dictionary<string, object> welcome)
        {
            if (_modAssets.Count > 0) welcome["modAssets"] = _modAssets.ToList();
            if (_modFx.Count > 0) welcome["modFx"] = _modFx.ToList();
        }

        /// <summary>
        /// `GET /workshop-resources/...`：只服务注册过的 URL（未注册 / 穿越同一条 404）。容器流式送出，
        /// 带装载期核对过的 `X-SP-Resource-Sha256`；清单是小 JSON，同样走流式但带 JSON 类型。
        /// </summary>
        public async Task<bool> TryServeAsync(HttpContext context)
        {
            string path = context.Request.Path.Value ?? string.Empty;
            if (!path.StartsWith(ResourcePrefix, StringComparison.Ordinal)) return false;
            string rest = Uri.UnescapeDataString(path.Substring(ResourcePrefix.Length));
            if (!_files.TryGetValue(rest, out var entry))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                await context.Response.WriteAsync("页面不存在 · Not found");
                return true;
            }
            FileInfo info;
            try
            {
                info = new FileInfo(entry.File);
                if (!info.Exists) throw new FileNotFoundException();
            }
            catch (Exception e)
            {
                if (!(e is FileNotFoundException) && !(e is DirectoryNotFoundException))
                    Console.Error.WriteLine("[workshop] resource stat failed: " + e.Message);
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                await context.Response.WriteAsync("页面不存在 · Not found");
                return true;
            }
            // `static.js` 的 `/workshop-resources/` 是 `writeHead` + 流式直出：不压缩。
            context.Response.StatusCode = StatusCodes.Status200OK;
            context.Response.ContentType = entry.Kind == "manifest" ? "application/json; charset=utf-8" : "application/octet-stream";
            context.Response.ContentLength = info.Length;
            context.Response.Headers["Cache-Control"] = "no-cache";
            // 装载期核对过的容器摘要：下载方可以把收到的字节绑到服务器验过的那一份上（不再重算一遍）。
            if (!string.IsNullOrEmpty(entry.Sha256)) context.Response.Headers["X-SP-Resource-Sha256"] = entry.Sha256;
            if (HttpMethods.IsHead(context.Request.Method)) return true;
            try
            {
                await using var stream = System.IO.File.OpenRead(entry.File);
                await stream.CopyToAsync(context.Response.Body);
            }
            catch (Exception e)
            {
                // 头已经发出去了，唯一诚实的回答是断开：带完整 Content-Length 的半截 200 是客户端查不出来的。
                Console.Error.WriteLine("[workshop] resource stream failed: " + e.Message);
                context.Abort();
            }
            return true;
        }

        static Dictionary<string, object> EntryMap(params string[] pairs)
        {
            var dict = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < pairs.Length; i += 2) dict[pairs[i]] = pairs[i + 1];
            return dict;
        }

        static void SortByPack(List<object> list)
            => list.Sort((a, b) => string.CompareOrdinal(AccountUtil.S(AccountUtil.D(a), "pack"), AccountUtil.S(AccountUtil.D(b), "pack")));

        /// <summary>请求路径的键（`decodeURIComponent` 之后的那一段：`<包>/<声明路径>`）。</summary>
        static string KeyOf(string packId, string rel) => packId + "/" + rel;

        static string UrlOf(string packId, string rel, string version)
            => ResourcePrefix + Uri.EscapeDataString(packId) + "/"
               + string.Join("/", rel.Split('/').Select(Uri.EscapeDataString))
               + "?v=" + version;

        static string MediaUrl(string packId, string rel)
            => MediaPrefix + Uri.EscapeDataString(packId) + "/"
               + string.Join("/", rel.Split('/').Select(Uri.EscapeDataString));

        /// <summary>包内相对路径 → 绝对路径（空 / 绝对 / 点段 / 越界 ⇒ null）。服务面再判一次（形状层已判过）。</summary>
        static string ResolveInPack(string dir, string rel)
        {
            if (string.IsNullOrEmpty(rel) || Path.IsPathRooted(rel)) return null;
            var segments = rel.Split('/');
            if (segments.Any(s => s.Length == 0 || s == ".." || s == "." || s.StartsWith(".", StringComparison.Ordinal))) return null;
            string root = Path.GetFullPath(dir);
            string abs = Path.GetFullPath(Path.Combine(root, string.Join(Path.DirectorySeparatorChar.ToString(), segments)));
            return abs.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ? abs : null;
        }

        /// <summary>`?v=`：归一化清单 + 容器摘要 + 清单文件字节，取 sha256 前 12 位（引擎不校验，只做缓存键）。</summary>
        static string CacheKey(WorkshopSet.LoadedPack pack, string manifestAbs, string digest)
        {
            var builder = new StringBuilder();
            builder.Append(Wire.Stringify(pack.Manifest)).Append('\n').Append(digest ?? "").Append('\n');
            try
            {
                using var stream = System.IO.File.OpenRead(manifestAbs);
                builder.Append(AccountUtil.Hex(SHA256.HashData(stream)));
            }
            catch { /* 读不出来：只按清单 + 摘要算 */ }
            string full = AccountUtil.Hex(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));
            return full.Substring(0, 12);
        }
    }
}
