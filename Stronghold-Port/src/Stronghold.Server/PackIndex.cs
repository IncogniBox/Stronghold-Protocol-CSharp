using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Loader;
using System.Text;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/plugins/registry.js` 的**扫描那一层**：`public/i18n/&lt;code&gt;.json` 单文件语言包 +
    /// `packs/&lt;id&gt;/pack.json` 文件夹包（manifest 1）+ `plugins/&lt;id&gt;/plugin.json` 插件（manifest 2）。产出：
    ///
    ///   * `GET /packs/index.json` 的正文（`packIndexOf` → `shared/packs.js buildPackIndex`：{version, app, packs}）；
    ///   * `GET /plugins/index.json` 的正文（`pluginIndexOf` → `shared/plugins/manifest.js buildPluginIndex`）；
    ///   * `GET /packs/&lt;id&gt;/&lt;rel&gt;` 的可服务表（**只有**清单点名的文件）；
    ///   * 启动日志 `[packs] …` / `[plugins] …` 与 `[… ] &lt;where&gt; skipped:` / `&lt;warning&gt;` 行。
    ///
    /// 插件层目前只读 **lang 类**（`files.ui` / `files.data`、`strings`）：cosmetic 的素材覆盖（`/vs/…`、`/p/…`）、
    /// ui 的 frame、content 的数据补丁都属于各自的载荷层，尚未移植——这类插件本层跳过并点名，不会半读半列。
    /// 单文件语言包的 `zh` 是源语言（永远不是包），与 JS 同一条。
    /// </summary>
    internal sealed class PackIndex
    {
        /// <summary>`shared/plugins/manifest.js PLUGIN_LIMITS.jsonBytes`：清单 / 语言文件的上限（8 MB）。</summary>
        const long MaxJsonBytes = 8L * 1024 * 1024;

        internal sealed class Loaded
        {
            public string Id;
            public string Type;
            public string Class;
            public string Where;
            /// <summary>`'i18n' | 'packs' | 'plugins'`。</summary>
            public string Source;
            public bool Folder;
            public bool Supported;
            public string Status = "loaded";
            /// <summary>原生 mod（`<app>/mods/<id>`）注册出来的 kit：id → <see cref="Stronghold.Sim.Content.KitBuilder"/>；没有时 null。</summary>
            public Dictionary<string, object> NativeKits;
            /// <summary>原生 mod 的 `content` / `enemies` 注册（折成 `battleInstallers` 的形状）；没有时 null。</summary>
            public List<object> NativeInstallers;
            /// <summary>原生 mod 的 `sp.meta.register` 登记；没有时 null。</summary>
            public List<NativeMeta> NativeMetas;
            /// <summary>原生 mod 的加载失败理由（没有 mod 包不是错误，保持 null）。</summary>
            public string NativeError;
            public Dictionary<string, object> Manifest;
            public readonly Dictionary<string, PackFile> Files = new(StringComparer.Ordinal);
            public double Strings;
            /// <summary>插件的文件字节数（`checkPluginFiles.bytes`）；i18n / packs 条目不发布它。</summary>
            public double? Bytes;
            /// <summary>插件的文件数（`checkPluginFiles.count`）。</summary>
            public double? Count;
            /// <summary>ui 插件的 frame：它服务的文件（`rel` → 散列与真实路径）。</summary>
            public Dictionary<string, ServedFile> Served = new(StringComparer.Ordinal);
            /// <summary>目录里的 `ui` 格（`pluginIndexEntry` 的 slots / entry / vs / frameBytes / frameFiles）。</summary>
            public Dictionary<string, object> Ui;
            /// <summary>cosmetic 插件的视觉集部分（目录的 `vs` / `artBytes`）：ops / vs / bytes / copyBytes / hash。</summary>
            public Dictionary<string, object> Visual;
            /// <summary>它进 `vs` 的组合（`/vs/` 文档的 overlays[0]）：{id, version, files, writes}。</summary>
            public Dictionary<string, object> Composition;
            /// <summary>content 类的玩法快照（`readContentData`）；其它类是 null。</summary>
            public ContentData.Snapshot Content;
            /// <summary>content 类的交互窗口（`readOffers`）；声明了 offers 部分才有，否则是 null。</summary>
            public List<object> Offers;
            /// <summary>script / trusted 类的 `readScripts` 快照（源码、逐文件哈希、锁判定、execution）；其它类是 null。</summary>
            public Dictionary<string, object> Script;
            /// <summary>`trusted.js applyTrust` 的拒绝理由 `{ code }`；允许执行 / 不是脚本类时是 null。</summary>
            public Dictionary<string, object> Disabled;
        }

        /// <summary>内容集构建器看到的插件面（`registry.plugin(id)`）。</summary>
        internal sealed class PluginInfo
        {
            public string Id;
            public string Class;
            public string Status;
            /// <summary>`plugin.source`：`'i18n' | 'packs' | 'plugins'`。</summary>
            public string Source;
            public Dictionary<string, object> Manifest;
            /// <summary>`plugin.ui`（ui 插件的目录格：slots / entry / vs / bytes / frameFiles）。</summary>
            public Dictionary<string, object> Ui;
            public ContentData.Snapshot Content;
            public Dictionary<string, object> Visual;
            /// <summary>`plugin.offers`：这个内容插件声明的交互窗口（`readOffers`）；没有声明时是 null。</summary>
            public List<object> Offers;
            /// <summary>`plugin.bytes` / `plugin.count`（清单声明的体积 / 数量，可缺）。</summary>
            public double? Bytes;
            public double? Count;
            /// <summary>`plugin.script`（script / trusted 插件：入口、锁哈希、execution）。</summary>
            public Dictionary<string, object> Script;
            /// <summary>原生 mod（`mod/*.dll`）注册出来的 kit：id → KitBuilder；没有时 null。</summary>
            public Dictionary<string, object> NativeKits;
            /// <summary>原生 mod 的 content / enemies 注册（`battleInstallers` 的形状）；没有时 null。</summary>
            public List<object> NativeInstallers;
            /// <summary>原生 mod 的 `sp.meta.register` 登记；没有时 null。</summary>
            public List<NativeMeta> NativeMetas;
            /// <summary>原生 mod 的加载失败理由；没点名原生入口时是 null。</summary>
            public string NativeError;
        }

        public sealed class PackFile
        {
            public string Rel;
            public string Abs;
            public string Url;
        }

        /// <summary>一个被服务的插件文件（`registry.js` 的 `ServedFile`）：扫描时哈希的字节、真实路径、URL 里的哈希段。</summary>
        public sealed class ServedFile
        {
            public string Abs;
            public string Real;
            public string Sha256;
            public long Bytes;
            public bool Frame;
            public readonly HashSet<string> UrlHashes = new(StringComparer.Ordinal);
        }

        readonly List<Loaded> _loaded = new();
        /// <summary>跨插件裁决之后留下的条目（`crossPluginFindings` 的 `plugins`）。</summary>
        List<Loaded> _kept = new();
        string _appVersion;
        string _dataDir;
        /// <summary>`openValidationView` 的可见插件目录（安装的 + 暂存的）：null ⇒ `<appDir>/plugins`。</summary>
        List<string> _pluginDirs;
        /// <summary>`offerData.js` 的 `official = getData()`：官方 + 工坊合并后的数据（扫描时由调用方交进来）。</summary>
        Dictionary<string, object> _officialData;
        /// <summary>`registry.js scriptHost`：实际监听地址（`trusted.js` 的公网闸门读它）。</summary>
        string _scriptHost = "0.0.0.0";
        /// <summary>`SP_PLUGIN_SCRIPTS`：未设置 ⇒ 脚本类一律 disabled。</summary>
        string _scriptMode;
        bool _vanillaRead;
        string _vanillaSha;
        object _vanillaBase;
        object _vanillaMerged;

        /// <summary>`GET /packs/index.json` 的正文对象。</summary>
        public Dictionary<string, object> Index { get; private set; }

        /// <summary>启动日志行（`[packs] …`）。</summary>
        public string LogLine { get; private set; }

        /// <summary>启动日志行（`[plugins] …`）；没有 plugins/ 条目时是 null（JS 不打这一行）。</summary>
        public string PluginsLogLine { get; private set; }

        readonly object _gate = new();
        string _appDir;
        string _sig;
        /// <summary>上一次扫描加载的原生 mod 上下文（plugin id → ALC）：重扫换新后卸载旧的（热重载不泄漏）。</summary>
        readonly Dictionary<string, AssemblyLoadContext> _nativeContexts = new(StringComparer.Ordinal);
        /// <summary>上一次扫描按**清单默认设置**加载的那一份（`NativeFor` 在设置相同时复用它）。</summary>
        readonly Dictionary<string, NativeMods.Loaded> _nativeLoaded = new(StringComparer.Ordinal);
        /// <summary>按房间级设置加载过的原生 mod（plugin id → 设置规范 JSON + 实例）；重扫时整体卸载。</summary>
        readonly Dictionary<string, (string key, NativeMods.Loaded loaded)> _nativeBySettings =
            new(StringComparer.Ordinal);
        DateTime _checkedAt = DateTime.MinValue;
        bool _stateBuilt;
        bool _dirty;
        /// <summary>`refresh` 的 `told`：同一行日志只打一次（跳过的条目在重扫后仍只报一次）。</summary>
        readonly HashSet<string> _told = new(StringComparer.Ordinal);
        /// <summary>`registry.report()` 的 `skipped`：每条跳过条目的 where / 问题文本 / 带码的问题。</summary>
        sealed class SkipRecord
        {
            public string Where;
            public List<string> Problems;
            public List<object> Issues;
        }
        readonly List<SkipRecord> _skipped = new();
        /// <summary>`registry.report()` 的 `warnings`：每条告警的 where 与原文（工坊的列表 / 热重载状态用）。</summary>
        readonly List<(string Where, string Warning)> _warningWheres = new();

        /// <summary>`registry.report()`：没加载的条目与原因，以及加载了的那些的告警（工坊的列表用）。</summary>
        public Dictionary<string, object> Report()
        {
            lock (_gate)
            {
                RefreshLocked(false);
                var skipped = _skipped.Select(s => (object)KitShared.M(
                    "where", s.Where, "problems", s.Problems.Cast<object>().ToList(), "issues", s.Issues)).ToList();
                var warnings = _warningWheres.Select(w => (object)KitShared.M("where", w.Where, "warning", w.Warning)).ToList();
                return KitShared.M("skipped", skipped, "warnings", warnings);
            }
        }

        // ---- 一个文件夹的校验（工坊的 GET /studio/api/plugins/<id> 用）--------------------------

        List<object> _capProblems, _capWarnings, _capIssues;
        Loaded _capLoaded;

        /// <summary>把 `mayChange` 之后的读文件夹结果收进 capture 而不是注册表（`checkPluginFolder` 不需要副作用）。</summary>
        bool Capturing => _capProblems != null;

        void AddLoaded(Loaded loaded)
        {
            if (Capturing) { _capLoaded = loaded; return; }
            _loaded.Add(loaded);
        }

        /// <summary>
        /// `registry.js readPluginFolder` 的只读调用：返回 `{ plugin, problems, warnings, issues }`（不写日志、不进注册表）。
        /// </summary>
        public Dictionary<string, object> CheckFolder(string dir)
        {
            lock (_gate)
            {
                string id = Path.GetFileName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                _capProblems = new List<object>();
                _capWarnings = new List<object>();
                _capIssues = new List<object>();
                _capLoaded = null;
                Dictionary<string, object> result;
                try
                {
                    ReadPluginFolder(dir, id, _appVersion);
                    result = KitShared.M("plugin", _capLoaded, "problems", _capProblems,
                        "warnings", _capWarnings, "issues", _capIssues);
                }
                finally
                {
                    _capProblems = null; _capWarnings = null; _capIssues = null; _capLoaded = null;
                }
                return result;
            }
        }

        /// <summary>`registry.pluginIndex().plugins.find(...)`：目录里那一条（没有这个 id 时 null）。</summary>
        public Dictionary<string, object> PluginIndexEntry(string id)
        {
            lock (_gate)
            {
                RefreshLocked(false);
                var body = PluginIndexBody(null);
                var plugins = KitShared.Get(body, "plugins") as List<object> ?? new List<object>();
                foreach (var raw in plugins)
                    if (raw is Dictionary<string, object> e && Equals(KitShared.Get(e, "id"), id)) return e;
                return null;
            }
        }

        /// <summary>`registry.vanillaAssets()`：原版清单（合并了 local-assets 的那一份）与它的 SHA-256。</summary>
        public Dictionary<string, object> VanillaAssets()
        {
            lock (_gate)
            {
                ReadVanilla();
                return KitShared.M("manifest", _vanillaMerged, "sha256", _vanillaSha);
            }
        }

        /// <summary>`GET /packs/index.json` 的正文（先按磁盘重扫：最多每秒一次）。</summary>
        public byte[] IndexJson
        {
            get { lock (_gate) { RefreshLocked(false); return Encoding.UTF8.GetBytes(Wire.Stringify(Index)); } }
        }

        /// <summary>`GET /plugins/index.json` 的正文（`pluginIndexOf`；`vanilla` 是本服务器的原生内容哈希）。</summary>
        public Dictionary<string, object> PluginIndexBody(string vanilla)
        {
            lock (_gate)
            {
                RefreshLocked(false);
                var entries = _kept.Select(p => (object)EntryOf(p)).ToList();
                var opts = KitShared.M("app", _appVersion);
                if (!string.IsNullOrEmpty(vanilla)) opts["vanilla"] = vanilla;
                return Manifests.BuildPluginIndex(entries, opts);
            }
        }

        /// <summary>
        /// 开服时的扫描（与 JS 的 `registry.refresh(true)` 同一条时机）。`officialData` 是 `getData()` 的那一份
        /// （官方 + 工坊合并）：offers 的引用检查在发现时就要它（`offerData.js`），没有声明 offers 的安装从不读它。
        /// </summary>
        public static PackIndex Scan(string appDir, string appVersion, Dictionary<string, object> officialData = null,
            string scriptHost = "0.0.0.0", string scriptMode = null, List<string> pluginDirs = null)
        {
            var self = new PackIndex
            {
                _appVersion = appVersion,
                _appDir = Path.GetFullPath(appDir),
                _dataDir = Path.Combine(Path.GetFullPath(appDir), "data"),
                _officialData = officialData,
                _scriptHost = scriptHost ?? "0.0.0.0",
                _scriptMode = scriptMode,
                _pluginDirs = pluginDirs == null ? null : pluginDirs.Select(Path.GetFullPath).ToList(),
            };
            lock (self._gate) self.RefreshLocked(true);
            return self;
        }

        /// <summary>`refresh(force)`：一秒内直接复用；名字 / 大小 / 时间没变也复用；变了就重读四个目录。</summary>
        void RefreshLocked(bool force)
        {
            var now = DateTime.UtcNow;
            if (!force && _stateBuilt && (now - _checkedAt).TotalMilliseconds < 1000 && !_dirty) return;
            _checkedAt = now;
            string sig = Signature();
            if (_stateBuilt && !_dirty && sig == _sig) return;
            _dirty = false;

            _loaded.Clear();
            _skipped.Clear();
            _warningWheres.Clear();
            // 原生 mod：这一轮会重新加载默认实例；按房间设置加载过的那些也一并卸载（dll 变了不能留旧委托）。
            foreach (var kv in _nativeBySettings)
                try { kv.Value.loaded?.Context?.Unload(); } catch { /* 卸载失败不影响扫描 */ }
            _nativeBySettings.Clear();
            _nativeLoaded.Clear();
            _vanillaRead = false;
            _vanillaSha = null;
            _vanillaBase = null;
            _vanillaMerged = null;

            string uiDir = Path.Combine(_appDir, "public", "i18n");
            string i18nDataDir = Path.Combine(_dataDir, "i18n");
            foreach (var name in SortedNames(uiDir))
            {
                if (!name.EndsWith(".json", StringComparison.Ordinal)) continue;
                ReadLangFile(uiDir, i18nDataDir, name, _appVersion);
            }
            string packsDir = Path.Combine(_appDir, "packs");
            foreach (var id in SortedNames(packsDir))
            {
                string dir = Path.Combine(packsDir, id);
                if (Directory.Exists(dir)) ReadPackFolder(dir, id, _appVersion);
            }
            // `plugins/<id>`：`_`（模板）与 `.` 开头的目录永不读；顶层文件（README.md）也不是插件。
            if (_pluginDirs == null)
            {
                string pluginsDir = Path.Combine(_appDir, "plugins");
                foreach (var id in SortedNames(pluginsDir))
                {
                    if (id.StartsWith("_", StringComparison.Ordinal)) continue;
                    string dir = Path.Combine(pluginsDir, id);
                    if (Directory.Exists(dir)) ReadPluginFolder(dir, id, _appVersion);
                }
            }
            else
            {
                // `openValidationView` 的可见目录：按给定顺序取（安装的在前、暂存产品在后），同名先到先得；
                // 与 JS 的 take() 一样只接 `plugin.json` 存在的目录，不把「缺清单」当作条目。
                var seenDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var root in _pluginDirs)
                {
                    foreach (var id in SortedNames(root))
                    {
                        if (id.StartsWith("_", StringComparison.Ordinal) || id.StartsWith(".", StringComparison.Ordinal)) continue;
                        string dir = Path.Combine(root, id);
                        if (!Directory.Exists(dir)) continue;
                        if (!File.Exists(Path.Combine(dir, "plugin.json"))) continue;
                        if (!seenDirs.Add(id)) continue;
                        ReadPluginFolder(dir, id, _appVersion);
                    }
                }
            }

            // 一个 id（不分大小写）只留一个；一个语种只有一个插件覆盖层（第一个插件文件夹赢）。
            CrossFindings();
            ApplyTrust();
            Index = BuildPackIndexOf();
            LogLine = "[packs] " + (_kept.Count(p => p.Supported) == 0
                ? "none"
                : string.Join(", ", _kept.Where(p => p.Supported).Select(p =>
                    p.Type + " " + (p.Type == "lang" ? Wire.Str(p.Manifest.TryGetValue("lang", out var l) ? l : null) : p.Id)
                    + " (" + Wire.Str(p.Manifest.TryGetValue("name", out var n) ? n : null) + ")")));
            var pluginEntries = _kept.Where(p => p.Source == "plugins").ToList();
            PluginsLogLine = pluginEntries.Count == 0
                ? null
                : "[plugins] " + string.Join(", ", pluginEntries.Select(p =>
                    p.Id + " " + Wire.Str(p.Manifest.TryGetValue("version", out var v) ? v : null)
                    + " (" + p.Class + ", " + p.Status + ")"));
            RequiresWarnings();
            _sig = sig;   // 扫完才记：一次抛错的扫描会在下一次重新试
            _stateBuilt = true;
            // `visualSet.js checkStale`（它挂在 registry.onScan 上）：持有中的视觉集里，插件的字节变了就告知一次。
            CheckVisualStale();
            // `registry.onScan`：真正换过一次扫描之后（无变化时上面已经返回）。
            foreach (var fn in _scanListeners.ToList())
                try { fn(); } catch { /* 监听器自己的失败不影响扫描 */ }
        }

        /// <summary>一个被服务的文件变了（`/p/`）：下一次取索引 / 文件时重扫（JS 的 `noteChanged`，节流在请求方）。</summary>
        public void NoteChanged()
        {
            lock (_gate) _dirty = true;
        }

        /// <summary>扫描完成后的监听（JS 的 `registry.onScan`）；挂上的回调在每次真正重扫之后被调用。</summary>
        public Action OnScan(Action listener)
        {
            lock (_gate) _scanListeners.Add(listener);
            return () => { lock (_gate) _scanListeners.Remove(listener); };
        }

        readonly List<Action> _scanListeners = new();

        public string AppDir => _appDir;
        public string AppVersionText => _appVersion;
        public string DataDir => _dataDir;

        /// <summary>`registry.plugin(id)`：一个加载了 / 跳过的条目（按 id 精确匹配）。</summary>
        public PluginInfo Plugin(string id)
        {
            lock (_gate)
            {
                RefreshLocked(false);
                var p = _kept.FirstOrDefault(x => x.Id == id);
                return p == null ? null : new PluginInfo
                {
                    Id = p.Id, Class = p.Class, Status = p.Status, Source = p.Source, Manifest = p.Manifest,
                    Content = p.Content, Visual = p.Visual, Offers = p.Offers, Ui = p.Ui,
                    Bytes = p.Bytes, Count = p.Count, Script = p.Script,
                    NativeKits = p.NativeKits, NativeInstallers = p.NativeInstallers,
                    NativeMetas = p.NativeMetas, NativeError = p.NativeError,
                };
            }
        }

        /// <summary>`registry.plugins()`：所有留下的条目。</summary>
        public List<PluginInfo> PluginList()
        {
            lock (_gate)
            {
                RefreshLocked(false);
                return _kept.Select(p => new PluginInfo
                {
                    Id = p.Id, Class = p.Class, Status = p.Status, Source = p.Source, Manifest = p.Manifest,
                    Content = p.Content, Visual = p.Visual, Offers = p.Offers, Ui = p.Ui,
                    Bytes = p.Bytes, Count = p.Count, Script = p.Script,
                    NativeKits = p.NativeKits, NativeInstallers = p.NativeInstallers,
                    NativeMetas = p.NativeMetas, NativeError = p.NativeError,
                }).ToList();
            }
        }

        /// <summary>
        /// `signature(dirs)`：扫描读到的那些文件的名字、大小与时间（插件文件夹用整份身份：大小 + mtime；
        /// 没有 inode / ctime 可用 —— 改回旧大小与 mtime 的文件不会被这条发现，与 JS 的差异仅此一点）。
        /// </summary>
        string Signature()
        {
            var parts = new List<string>();
            void Add(string dir, int depth, string tag, bool namesOnly = false, bool identity = false)
            {
                foreach (var name in SortedNames(dir))
                {
                    string abs = Path.Combine(dir, name);
                    FileSystemInfo info;
                    try
                    {
                        info = Directory.Exists(abs) ? new DirectoryInfo(abs) : new FileInfo(abs);
                        if (!info.Exists && !(info is DirectoryInfo)) continue;
                    }
                    catch { continue; }
                    if (info is DirectoryInfo)
                    {
                        if (depth > 0) { parts.Add(tag + name + "/"); Add(abs, depth - 1, tag + name + "/", namesOnly, identity); }
                        continue;
                    }
                    var file = (FileInfo)info;
                    string stamp = namesOnly ? "" : ":" + file.Length + ":" + Ms(file.LastWriteTimeUtc);
                    parts.Add(tag + name + stamp);
                }
            }
            Add(Path.Combine(_appDir, "public", "i18n"), 0, "u:");
            Add(Path.Combine(_dataDir, "i18n"), 0, "d:", namesOnly: true);
            Add(Path.Combine(_appDir, "packs"), 3, "p:");
            // 原生 mod 包（`<app>/mods/<id>/`）：dll / mod.json / 锁一变，下一次取索引就重扫并重新加载（热重载）。
            Add(Path.Combine(_appDir, "mods"), 3, "m:");
            string pluginsDir = Path.Combine(_appDir, "plugins");
            if (Directory.Exists(pluginsDir))
            {
                foreach (var name in SortedNames(pluginsDir))
                {
                    string abs = Path.Combine(pluginsDir, name);
                    if (Directory.Exists(abs))
                    {
                        parts.Add("x:" + name + "/");
                        Add(abs, 5, "x:" + name + "/", false, true);
                    }
                    else
                    {
                        try
                        {
                            var f = new FileInfo(abs);
                            parts.Add("x:" + name + ":" + f.Length + ":" + Ms(f.LastWriteTimeUtc));
                        }
                        catch { }
                    }
                }
                foreach (var art in new[] { "assets.json", "local-assets.json" })
                {
                    try
                    {
                        var f = new FileInfo(Path.Combine(_dataDir, art));
                        if (f.Exists) parts.Add("a:" + art + ":" + f.Length + ":" + Ms(f.LastWriteTimeUtc));
                    }
                    catch { }
                }
            }
            return string.Join("\n", parts);
        }

        static string Ms(DateTime utc) => (utc - DateTime.UnixEpoch).TotalMilliseconds.ToString("R", System.Globalization.CultureInfo.InvariantCulture);

        static IEnumerable<string> SortedNames(string dir)
        {
            try
            {
                return Directory.EnumerateFileSystemEntries(dir)
                    .Select(Path.GetFileName)
                    .Where(n => !n.StartsWith(".", StringComparison.Ordinal))
                    .OrderBy(n => n, StringComparer.Ordinal)
                    .ToList();
            }
            catch { return Array.Empty<string>(); }
        }

        /// <summary>`readLangFile`：`public/i18n/&lt;code&gt;.json`（清单是文件里的 `_meta`）。</summary>
        void ReadLangFile(string uiDir, string dataDir, string name, string appVersion)
        {
            string where = "public/i18n/" + name;
            string code = name.Substring(0, name.Length - 5);
            if (!I18nPacks.IsLangCode(code))
            {
                Skip(where, "\"" + code + "\" is not a language code in its usual case (en, ja, zh-TW, pt-BR …)");
                return;
            }
            if (code == I18nPacks.SOURCE_LANG)
            {
                Skip(where, "\"zh\" is the source language (the msgids), never a pack");
                return;
            }
            string abs = Path.Combine(uiDir, name);
            var read = ReadJson(abs, out string error, out _);
            if (read == null) { Skip(where, error); return; }
            if (!(read is Dictionary<string, object> json)) { Skip(where, "not a JSON object of msgid → translation"); return; }

            var ctx = KitShared.M("id", code, "type", "lang", "lang", code, "app", appVersion);
            var res = Manifests.ReadPackManifest(
                json.TryGetValue("_meta", out var meta) ? meta : null, json.ContainsKey("_meta"), ctx);
            Warn(where, res);
            if (res["manifest"] is not Dictionary<string, object> manifest)
            {
                Skip(where, string.Join("; ", ((List<object>)(res["problems"] ?? new List<object>())).Select(p => p.ToString())));
                return;
            }

            var loaded = new Loaded
            {
                Id = code, Type = "lang", Class = "lang", Where = where, Source = "i18n",
                Folder = false, Supported = true, Manifest = manifest,
            };
            loaded.Files["ui"] = new PackFile { Rel = name, Abs = abs, Url = "/i18n/" + name };
            string dataAbs = Path.Combine(dataDir, name);
            if (File.Exists(dataAbs))
                loaded.Files["data"] = new PackFile { Rel = name, Abs = dataAbs, Url = "/data/i18n/" + name };
            loaded.Strings = I18nPacks.CountStrings(json);
            _loaded.Add(loaded);
        }

        /// <summary>`readPackFolder`：`packs/&lt;id&gt;/pack.json`（manifest 1，`files` 是角色 → 包内路径）。</summary>
        void ReadPackFolder(string dir, string id, string appVersion)
        {
            string where = "packs/" + id + "/";
            string manFile = Path.Combine(dir, "pack.json");
            if (!File.Exists(manFile))
            {
                string hint = File.Exists(Path.Combine(dir, "plugin.json"))
                    ? " (plugin.json belongs in plugins/" + id + "/)" : "";
                Skip(where, "no pack.json" + hint);
                return;
            }
            var read = ReadJson(manFile, out string error, out _);
            if (read == null) { Skip(where, "pack.json: " + error); return; }

            var ctx = KitShared.M("id", id, "folder", true, "app", appVersion);
            var res = Manifests.ReadPackManifest(read, true, ctx);
            Warn(where, res);
            if (res["manifest"] is not Dictionary<string, object> manifest)
            {
                Skip(where, string.Join("; ", ((List<object>)(res["problems"] ?? new List<object>())).Select(p => p.ToString())));
                return;
            }

            string type = Wire.Str(manifest.TryGetValue("type", out var t) ? t : null);
            if (!Manifests.PACK_TYPES.TryGetValue(type, out var kindObj)
                || !Equals(kindObj is Dictionary<string, object> kind ? kind["status"] : null, "supported"))
            {
                Skip(where, "type \"" + type + "\" is planned, not loaded by this version");
                return;
            }

            var files = new Dictionary<string, PackFile>(StringComparer.Ordinal);
            var missing = new List<string>();
            if (manifest.TryGetValue("files", out var rawFiles) && rawFiles is Dictionary<string, object> roles)
            {
                foreach (var kv in roles)
                {
                    string rel = kv.Value as string;
                    if (rel == null) { missing.Add("files." + kv.Key + ": not a path"); continue; }
                    string abs = Path.Combine(new[] { dir }.Concat(rel.Split('/')).ToArray());
                    if (!File.Exists(abs)) missing.Add("files." + kv.Key + ": " + rel + " is missing");
                    else if (!IsUnder(dir, abs)) missing.Add("files." + kv.Key + ": " + rel + " leads out of the pack folder");
                    else files[kv.Key] = new PackFile { Rel = rel, Abs = abs, Url = FileUrl(id, rel) };
                }
            }
            if (missing.Count > 0) { Skip(where, string.Join("; ", missing)); return; }

            var loaded = new Loaded
            {
                Id = id, Type = type, Class = Wire.Str(manifest.TryGetValue("class", out var c) ? c : null),
                Where = where, Source = "packs", Folder = true, Supported = true, Manifest = manifest,
            };
            foreach (var kv in files) loaded.Files[kv.Key] = kv.Value;
            if (type == "lang")
            {
                if (!files.TryGetValue("ui", out var ui))
                {
                    Skip(where, "files.ui: a language pack needs its ui file");
                    return;
                }
                var uiRead = ReadJson(ui.Abs, out string uiError, out _);
                if (uiRead == null) { Skip(where, "files.ui: " + uiError); return; }
                if (!(uiRead is Dictionary<string, object> uiJson)) { Skip(where, "files.ui: not a JSON object of msgid → translation"); return; }
                loaded.Strings = I18nPacks.CountStrings(uiJson);
            }
            _loaded.Add(loaded);
        }

        /// <summary>
        /// `readPluginFolder`：`plugins/&lt;id&gt;/plugin.json`（manifest 2）。清单 → 文件规则 → 清单点名的路径，
        /// 再按类读载荷。本层只读 **lang** 类；其它类的载荷层（素材覆盖 / frame / 数据补丁）未移植，跳过并点名。
        /// </summary>
        void ReadPluginFolder(string dir, string id, string appVersion)
        {
            string where = "plugins/" + id + "/";
            string manFile = Path.Combine(dir, "plugin.json");
            if (!File.Exists(manFile))
            {
                string hint = File.Exists(Path.Combine(dir, "pack.json"))
                    ? " (pack.json is the manifest 1 of a pack folder in packs/; a plugin has plugin.json, \"manifest\": 2)" : "";
                Skip(where, "no plugin.json" + hint,
                    new List<object> { PluginErrors.MakeIssue("problem", "PLUGIN_NO_MANIFEST", "no plugin.json" + hint,
                        KitShared.M("file", "plugin.json")) });
                return;
            }
            var read = ReadJson(manFile, out string error, out string readCode);
            if (read == null)
            {
                Skip(where, "plugin.json: " + error, new List<object>
                {
                    PluginErrors.MakeIssue("problem", readCode, "plugin.json: " + error,
                        KitShared.M("file", "plugin.json", "detail", error)),
                });
                return;
            }

            // `readFxManifest`（fxAssets.js）：`assets.fx` 不是素材文件表里的一项 —— 先把 fx 摘掉再读清单，
            // 读完再把 fx 放回 `parts.assets.inline`，并把 `fx.index` / 翻页图加进 `parts.assets.files`
            // （清单点名的文件因此仍然要求存在）。
            object manifestInput = read;
            Dictionary<string, object> fxPart = null;
            if (read is Dictionary<string, object> rawDoc && rawDoc.TryGetValue("assets", out var rawAssets)
                && rawAssets is Dictionary<string, object> rawAssetsObj && rawAssetsObj.TryGetValue("fx", out var fxRawIn))
            {
                fxPart = fxRawIn as Dictionary<string, object>;
                var strippedAssets = new Dictionary<string, object>(rawAssetsObj, StringComparer.Ordinal);
                strippedAssets.Remove("fx");
                var clone = new Dictionary<string, object>(rawDoc, StringComparer.Ordinal) { ["assets"] = strippedAssets };
                manifestInput = clone;
            }
            var res = Manifests.ReadPluginManifest(manifestInput, KitShared.M("id", id, "app", appVersion));
            var manifest = res.TryGetValue("manifest", out var mv) ? mv as Dictionary<string, object> : null;
            var draft = res.TryGetValue("draft", out var dv) ? dv as Dictionary<string, object> : null;
            // fx 放回去（清单读到的 parts.assets；fx 自己的形状问题留给 ReadVisual 的 `pluginFxProblems`）。
            var fxTarget = manifest ?? draft;
            if (fxPart != null && fxTarget != null && Wire.Get(fxTarget, "parts") is Dictionary<string, object> fxParts
                && fxParts.TryGetValue("assets", out var assetsPartRaw) && assetsPartRaw is Dictionary<string, object> assetsPart)
            {
                var inline = assetsPart.TryGetValue("inline", out var inlineRaw) && inlineRaw is Dictionary<string, object> inlineObj
                    ? new Dictionary<string, object>(inlineObj, StringComparer.Ordinal)
                    : new Dictionary<string, object>(StringComparer.Ordinal);
                inline["fx"] = fxPart;
                assetsPart["inline"] = inline;
                var partFiles = assetsPart.TryGetValue("files", out var filesRaw) && filesRaw is List<object> filesList
                    ? filesList : new List<object>();
                assetsPart["files"] = partFiles;
                void AddPartFile(object rel)
                {
                    if (rel is string s && s.Length > 0 && !partFiles.Contains(rel)) partFiles.Add(rel);
                }
                if (fxPart.TryGetValue("index", out var indexRel)) AddPartFile(indexRel);
                if (fxPart.TryGetValue("flipbooks", out var flipRaw) && flipRaw is Dictionary<string, object> flip)
                    foreach (var b in flip.Values)
                        if (b is Dictionary<string, object> bd && bd.TryGetValue("image", out var imageRel)) AddPartFile(imageRel);
            }
            var problems = ((List<object>)(res["problems"] ?? new List<object>())).Select(p => p.ToString()).ToList();
            var issueObjs = new List<object>();
            void TakeProblems(Dictionary<string, object> issuesRes)
            {
                if (!(issuesRes.TryGetValue("issues", out var raw) && raw is List<object> issues)) return;
                foreach (var iRaw in issues)
                    if (iRaw is Dictionary<string, object> issue
                        && (Capturing || Equals(Wire.Get(issue, "level"), "problem")))
                        issueObjs.Add(issue);
            }
            TakeProblems(res);
            var checkTarget = manifest ?? draft;
            if (checkTarget == null) { Skip(where, problems, issueObjs); return; }

            // 文件的规则按「能读到的清单」查（有问题也把一次报告说完），再查清单点名的路径是否留在文件夹内。
            var files = ListPluginFiles(dir, out string truncated);
            var check = Manifests.CheckPluginFiles(checkTarget, files);
            problems.AddRange(((List<object>)(check["problems"] ?? new List<object>())).Select(p => p.ToString()));
            TakeProblems(check);
            if (truncated != null)
            {
                problems.Add(WalkProblemText(truncated));
                string walkWhere = truncated == "dirs" ? "more than " + PluginFileWalk.WalkDirs + " folders"
                    : truncated == "depth" ? "folders deeper than " + PluginFileWalk.WalkDepth + " levels"
                    : "more than " + PluginFileWalk.WalkEntries + " entries in its folders";
                issueObjs.Add(PluginErrors.MakeIssue("problem", "PLUGIN_FILE_SIZE", WalkProblemText(truncated),
                    KitShared.M("where", walkWhere)));
            }
            foreach (var dRaw in Manifests.DeclaredPaths(checkTarget))
            {
                var d = (Dictionary<string, object>)dRaw;
                string rel = Wire.Str(d.TryGetValue("rel", out var rv) ? rv : null);
                string at = Wire.Str(d.TryGetValue("at", out var av) ? av : null);
                string abs = Path.Combine(new[] { dir }.Concat(rel.Split('/')).ToArray());
                if (File.Exists(abs) && !IsUnder(dir, abs))
                {
                    string text = "\"" + at + "\": " + rel + " leads out of the plugin folder";
                    problems.Add(text);
                    issueObjs.Add(PluginErrors.MakeIssue("problem", "PLUGIN_FILE_OUTSIDE", text,
                        KitShared.M("at", at.Split('.').Select(x => (object)x).ToList(), "file", rel)));
                }
            }
            if (manifest == null || problems.Count > 0) { Skip(where, problems, issueObjs); return; }

            // 清单的 `theme` 部分（一个 .json 文件；inline 的已在 ReadPluginManifest 里变成 `parts.theme.themeVars`）。
            if (manifest.TryGetValue("parts", out var partsRaw) && partsRaw is Dictionary<string, object> partsMap
                && partsMap.TryGetValue("theme", out var themeRaw) && themeRaw is Dictionary<string, object> themePart
                && !themePart.ContainsKey("inline"))
            {
                var themeFiles = Wire.Get(themePart, "files") as List<object> ?? new List<object>();
                if (themeFiles.Count != 1)
                {
                    string text = "\"theme\" names more than one file (one theme per plugin)";
                    problems.Add(text);
                    issueObjs.Add(PluginErrors.MakeIssue("problem", "PLUGIN_PART_SHAPE", text,
                        KitShared.M("at", KitShared.L("theme"))));
                }
                else
                {
                    string rel = Wire.Str(themeFiles[0]);
                    var themeRead = ReadJson(Path.Combine(new[] { dir }.Concat(rel.Split('/')).ToArray()), out string themeError, out string themeCode);
                    if (themeRead == null)
                    {
                        problems.Add(rel + ": " + themeError);
                        issueObjs.Add(PluginErrors.MakeIssue("problem", themeCode, rel + ": " + themeError,
                            KitShared.M("file", rel, "detail", themeError)));
                    }
                    else
                    {
                        string limit = Manifests.CheckJsonLimits(themeRead);
                        if (limit != null)
                        {
                            problems.Add(rel + ": " + limit);
                            issueObjs.Add(PluginErrors.MakeIssue("problem", "PLUGIN_JSON_LIMIT", rel + ": " + limit,
                                KitShared.M("file", rel, "detail", limit)));
                        }
                        else
                        {
                            var decl = Theme.ReadThemeDeclaration(themeRead);
                            foreach (var issueRaw in (List<object>)decl["problems"])
                                if (issueRaw is Dictionary<string, object> issue)
                                {
                                    string text = Wire.Str(Wire.Get(issue, "text"));
                                    problems.Add(text);
                                    issueObjs.Add(PluginErrors.MakeIssue("problem", Wire.Str(Wire.Get(issue, "code")), text,
                                        KitShared.M("at", Wire.Get(issue, "at"))));
                                }
                            if (decl["vars"] is Dictionary<string, object> vars && vars.Count > 0)
                                manifest["themeVars"] = vars;
                        }
                    }
                }
                if (problems.Count > 0) { Skip(where, problems, issueObjs); return; }
            }

            string cls = Wire.Str(manifest.TryGetValue("class", out var cv) ? cv : null);
            string status = Manifests.ClassStatus(cls);
            // 玩法类（content / script / trusted）的告警要等内容读完（记录 JSON 消耗的权限会让
            // `PLUGIN_PERMISSION_UNUSED` 消掉）以后再打。
            bool contentClass = cls == "content" || cls == "script" || cls == "trusted";
            if (!contentClass || status != "loaded") Warn(where, res);
            var loaded = new Loaded
            {
                Id = id, Type = Wire.Str(manifest.TryGetValue("type", out var tv) ? tv : null), Class = cls,
                Where = where, Source = "plugins", Folder = true,
                Supported = status == "loaded" && cls == "lang", Status = status, Manifest = manifest,
                Bytes = ToNumber(check.TryGetValue("bytes", out var bv) ? bv : null),
                Count = ToNumber(check.TryGetValue("count", out var cn) ? cn : null),
            };
            if (cls == "ui")
            {
                if (!ReadUiFrame(dir, manifest, read, files, loaded, problems)) { Skip(where, problems); return; }
                AddLoaded(loaded);
                return;
            }
            if (cls == "cosmetic")
            {
                if (!ReadVisual(dir, where, manifest, read, files, loaded, problems, issueObjs)) { Skip(where, problems, issueObjs); return; }
                AddLoaded(loaded);
                return;
            }
            if (contentClass)
            {
                // 内容插件自己的 `assets`（干员美术）先像 cosmetic 一样读成视觉快照；读不出来整条跳过。
                if (Wire.Get(manifest, "parts") is Dictionary<string, object> contentParts
                    && contentParts.ContainsKey("assets")
                    && !ReadVisual(dir, where, manifest, read, files, loaded, problems, issueObjs))
                {
                    Warn(where, res);
                    Skip(where, problems, issueObjs);
                    return;
                }
                var content = ContentData.Read(dir, manifest);
                if (content.Content == null)
                {
                    Warn(where, res);
                    Skip(where, content.Problems.Select(ContentProblemText).ToList(),
                        content.Problems.OfType<Dictionary<string, object>>().Select(p => (object)PluginErrors.MakeIssue(
                            "problem", Wire.Str(Wire.Get(p, "code")), ContentProblemText(p),
                            KitShared.M("where", Wire.Get(p, "path"), "detail", Wire.Get(p, "message")))).ToList());
                    return;
                }
                // 记录 JSON 消耗的 dsl / data.patch 会让清单的 `PLUGIN_PERMISSION_UNUSED` 消掉（与 JS 同一条）。
                Warn(where, res, PluginTraits.OperatorTraitPermissions(
                    KitShared.M("documents", content.Content.Documents), manifest));
                // `pluginStageWarnings`：只读的关卡切片诊断（Boss 中列可部署），作者告警，不改任何数据。
                foreach (var issueRaw in StageWarnings.PluginStageWarnings(id, manifest, content.Content, _dataDir))
                    if (issueRaw is Dictionary<string, object> issue)
                        WarnLine(where, Wire.Str(Wire.Get(issue, "text")));
                if (cls == "script" || cls == "trusted")
                {
                    // `readScripts`：入口字节也进内容快照（脚本文件的哈希与内容集 `cs` 一起变）；锁必须覆盖每一个字节。
                    var script = Trusted.ReadScripts(dir, manifest, files);
                    loaded.Script = script;
                    var scriptProblems = (script["problems"] as List<object> ?? new List<object>())
                        .OfType<Dictionary<string, object>>()
                        .Select(p => Wire.Str(Wire.Get(p, "message"))).ToList();
                    if (scriptProblems.Count > 0)
                    {
                        Skip(where, scriptProblems, (script["problems"] as List<object> ?? new List<object>())
                            .OfType<Dictionary<string, object>>().Select(p => (object)PluginErrors.MakeIssue(
                                "problem", Wire.Str(Wire.Get(p, "code")), Wire.Str(Wire.Get(p, "message")),
                                KitShared.M("where", Wire.Get(p, "path"), "detail", Wire.Get(p, "message")))).ToList());
                        return;
                    }
                    loaded.Content = content.Content;
                    Trusted.MergeScriptContent(content.Content, script, dir);
                    loaded.Status = "disabled";   // `applyTrust` 之后才可能是 loaded
                }
                else loaded.Content = content.Content;
                // PLUGIN API v2：这个插件声明的交互窗口（只读数据；坏掉一个就整条跳过）。
                var offerProblems = new List<string>();
                var offerWarnings = new List<string>();
                var offers = ReadOffers(Wire.Str(Wire.Get(manifest, "id")) ?? id, manifest, content.Content,
                    offerProblems, offerWarnings);
                foreach (var w in offerWarnings) WarnLine(where, w);
                if (offerProblems.Count > 0)
                {
                    Skip(where, offerProblems);
                    return;
                }
                loaded.Offers = offers;
                AddLoaded(loaded);
                return;
            }
            if (cls != "lang")
            {
                Skip(where, "a \"" + cls + "\" plugin is not read by this port yet (its payload layer is not ported)");
                return;
            }
            if (manifest.TryGetValue("files", out var roleRaw) && roleRaw is Dictionary<string, object> roles)
            {
                foreach (var kv in roles)
                {
                    string rel = kv.Value as string;
                    if (rel == null) continue;
                    loaded.Files[kv.Key] = new PackFile
                    {
                        Rel = rel,
                        Abs = Path.Combine(new[] { dir }.Concat(rel.Split('/')).ToArray()),
                        Url = FileUrl(id, rel),
                    };
                }
            }
            if (!loaded.Files.TryGetValue("ui", out var uiFile))
            {
                Skip(where, "files.ui: a language plugin needs its ui file");
                return;
            }
            var uiRead = ReadJson(uiFile.Abs, out string uiError, out _);
            if (uiRead == null) { Skip(where, "files.ui: " + uiError); return; }
            if (!(uiRead is Dictionary<string, object> uiJson)) { Skip(where, "files.ui: not a JSON object of msgid → translation"); return; }
            loaded.Strings = I18nPacks.CountStrings(uiJson);
            AddLoaded(loaded);
        }

        /// <summary>
        /// `readUiFrame`：ui 插件的 frame —— `entry.client` 所在文件夹下的 .html/.js/.css/.png 全部按字节哈希，
        /// 组合（plugin.json 去掉 notices/theme + 这些文件的哈希，`writes` = {entry, slots} 的规范哈希）给出
        /// 这个插件自己的 `vs`；字节数与每文件的 SHA-256 进目录的 `ui` 格。`plugin.json` 参与组合但**不**服务。
        /// </summary>
        bool ReadUiFrame(string dir, Dictionary<string, object> manifest, object rawDoc, List<object> listed,
            Loaded loaded, List<string> problems)
        {
            string entry = manifest.TryGetValue("entry", out var entryRaw) && entryRaw is Dictionary<string, object> entryMap
                ? entryMap.TryGetValue("client", out var clientRaw) ? clientRaw as string : null
                : null;
            if (entry == null)
            {
                problems.Add("\"entry.client\" is required for a ui plugin (an .html file)");
                return false;
            }
            int slash = entry.LastIndexOf('/');
            string clientDir = slash < 0 ? "" : entry.Substring(0, slash + 1);

            var frameRels = new List<string>();
            foreach (var fRaw in listed)
            {
                var f = fRaw as Dictionary<string, object>;
                if (Equals(Wire.Get(f, "link"), true)) continue;
                string rel = Wire.Str(Wire.Get(f, "rel"));
                if (!FrameExts.Contains(Manifests.ExtOf(rel))) continue;
                if (!rel.StartsWith(clientDir, StringComparison.Ordinal)) continue;
                frameRels.Add(rel);
            }
            if (!frameRels.Contains(entry)) problems.Add(entry + ": missing");

            var shaping = new List<string> { "plugin.json" };
            foreach (var rel in frameRels) if (!shaping.Contains(rel)) shaping.Add(rel);
            shaping.Sort(StringComparer.Ordinal);

            var hashed = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var rel in shaping)
            {
                string abs = Path.Combine(new[] { dir }.Concat(rel.Split('/')).ToArray());
                string sha = null;
                try
                {
                    if (File.Exists(abs) && !IsLink(abs) && IsUnder(dir, abs))
                        sha = Sha256.Sha256Hex(File.ReadAllBytes(abs));
                }
                catch { sha = null; }
                if (sha == null) problems.Add(rel + ": cannot be read inside the plugin folder");
                else hashed[rel] = sha;
            }
            if (problems.Count > 0) return false;

            var served = new Dictionary<string, ServedFile>(StringComparer.Ordinal);
            foreach (var rel in frameRels)
            {
                string abs = Path.Combine(new[] { dir }.Concat(rel.Split('/')).ToArray());
                string real = null;
                try { real = RealPath(abs); } catch { real = null; }
                if (real == null) { problems.Add(rel + ": cannot be read inside the plugin folder"); continue; }
                var file = new ServedFile { Abs = abs, Real = real, Sha256 = hashed[rel], Bytes = new FileInfo(abs).Length, Frame = true };
                file.UrlHashes.Add(hashed[rel].Substring(0, 8));
                served[rel] = file;
            }
            if (problems.Count > 0) return false;

            var slots = manifest.TryGetValue("slots", out var slotRaw) ? slotRaw as List<object> ?? new List<object>() : new List<object>();
            string writes = Sha256.Sha256Hex(Identity.CanonicalJson(KitShared.M("entry", entry, "slots", slots)));
            var filesMap = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var rel in shaping)
                filesMap[rel] = rel == "plugin.json"
                    ? Sha256.Sha256Hex(Stronghold.Sim.Notices.ManifestTextWithoutNotices(rawDoc) ?? "")
                    : hashed[rel];
            var composition = KitShared.M(
                "id", loaded.Id,
                "version", manifest.TryGetValue("version", out var verRaw) ? verRaw : "",
                "files", filesMap, "writes", writes);
            string vanilla = VanillaSha();
            string vs = vanilla != null
                ? Visual.VisualHashOf(KitShared.M("assets", vanilla, "overlays", new List<object> { composition }))
                : null;

            double bytes = 0;
            var frameFiles = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var rel in served.Keys.OrderBy(k => k, StringComparer.Ordinal))
            {
                frameFiles[rel] = served[rel].Sha256;
                bytes += served[rel].Bytes;
            }
            loaded.Served = served;
            loaded.Ui = KitShared.M("slots", slots, "entry", entry, "vs", vs, "bytes", bytes, "frameFiles", frameFiles);
            return true;
        }

        static readonly HashSet<string> FrameExts = new(StringComparer.Ordinal) { ".html", ".js", ".css", ".png" };

        /// <summary>
        /// `readVisual`：cosmetic 插件的素材覆盖（`shared/plugins/visual.js` 的 assets 部分）——清单的 assets 部分
        /// （inline 或一个 .json 文件）、`plugin.lock.json`、覆盖校验（引用对安装清单、权限对原版清单）、shaping 文件的
        /// 哈希、Spine 元数据，然后是这个插件自己的 `vs` 与它服务的文件。
        /// `assets.fx`（编译效果）走 `ReadFxAssets`：效果文件也进 shaping 与 `writes`；`theme` 部分由清单层折成
        /// `themeVars`（不服务文件）。
        /// </summary>
        bool ReadVisual(string dir, string where, Dictionary<string, object> manifest, object rawDoc,
            List<object> listed, Loaded loaded, List<string> problems, List<object> issues)
        {
            // 这一层的问题也带码（JS 的 issueList）：状态里的 check.issues 要逐字与 JS 相同。
            void Problem(string code, object text, object extra = null)
            {
                problems.Add(Wire.Str(text));
                issues.Add(PluginErrors.MakeIssue("problem", code, text, extra));
            }
            void TakeResult(Dictionary<string, object> r)
            {
                foreach (var iRaw in PluginErrors.IssuesOf(r))
                {
                    if (!(iRaw is Dictionary<string, object> issue)) continue;
                    if (Equals(Wire.Get(issue, "level"), "warning"))
                        WarnLine(where, Wire.Str(Wire.Get(issue, "text")));
                    else
                        problems.Add(Wire.Str(Wire.Get(issue, "text")));
                    issues.Add(issue);
                }
            }
            var parts = Wire.Get(manifest, "parts") as Dictionary<string, object>;
            var part = parts != null && parts.TryGetValue("assets", out var partRaw) ? partRaw as Dictionary<string, object> : null;
            object assets = new Dictionary<string, object>(StringComparer.Ordinal);
            string assetsFile = null;
            var partFiles = part != null ? Wire.Get(part, "files") as List<object> : null;
            if (part != null && Wire.Get(part, "inline") is Dictionary<string, object> inline)
            {
                assets = inline;
            }
            else if (part != null)
            {
                assetsFile = partFiles != null && partFiles.Count > 0 ? partFiles[0] as string : null;
                if (partFiles != null && partFiles.Count > 1)
                    Problem("PLUGIN_PART_SHAPE", "\"assets\" names more than one file (one overlay per plugin)",
                        KitShared.M("at", KitShared.L("assets")));
                if (assetsFile == null) { problems.Add("\"assets\" names no file"); return false; }
                var read = ReadJson(Path.Combine(new[] { dir }.Concat(assetsFile.Split('/')).ToArray()), out string error, out string readCode);
                if (read == null)
                    Problem(readCode, assetsFile + ": " + error,
                        KitShared.M("file", assetsFile, "detail", error));
                else
                {
                    string limit = Manifests.CheckJsonLimits(read);
                    if (limit != null) Problem("PLUGIN_JSON_LIMIT", assetsFile + ": " + limit, KitShared.M("file", assetsFile));
                    else assets = read;
                }
            }
            object effects = null;
            object plainAssets = assets;
            if (assets is Dictionary<string, object> assetObj && assetObj.TryGetValue("fx", out var fxRaw))
            {
                var owners = new List<string> { loaded.Id };
                if (manifest.TryGetValue("requires", out var reqRaw) && reqRaw is Dictionary<string, object> reqs)
                    owners.AddRange(reqs.Keys);
                try { effects = ReadFxAssets(dir, fxRaw, owners, listed); }
                catch (Exception ex)
                {
                    Problem("PLUGIN_PART_SHAPE", "fx: " + ex.Message,
                        KitShared.M("at", KitShared.L("assets", "fx"), "detail", ex.Message));
                    return false;
                }
                var stripped = new Dictionary<string, object>(assetObj, StringComparer.Ordinal);
                stripped.Remove("fx");
                plainAssets = stripped;
            }

            var fileSet = new HashSet<string>(StringComparer.Ordinal);
            foreach (var fRaw in listed)
            {
                var f = fRaw as Dictionary<string, object>;
                if (!Equals(Wire.Get(f, "link"), true)) fileSet.Add(Wire.Str(Wire.Get(f, "rel")));
            }
            Dictionary<string, object> lockObj = null;
            if (fileSet.Contains(Visual.LOCK_FILE))
            {
                var read = ReadJson(Path.Combine(dir, Visual.LOCK_FILE), out string error, out string readCode);
                if (read == null)
                    Problem(readCode == "PLUGIN_JSON" ? "PLUGIN_LOCK" : readCode,
                        Visual.LOCK_FILE + ": " + error,
                        KitShared.M("file", Visual.LOCK_FILE, "detail", error));
                else
                {
                    string limit = Manifests.CheckJsonLimits(read);
                    if (limit != null)
                        Problem("PLUGIN_LOCK", Visual.LOCK_FILE + ": " + limit, KitShared.M("file", Visual.LOCK_FILE));
                    else
                    {
                        var lr = Visual.ReadPluginLock(read);
                        TakeResult(lr);
                        lockObj = lr["lock"] as Dictionary<string, object>;
                    }
                }
                if (problems.Count > 0) return false;
            }

            ReadVanilla();
            var ov = ReadInstalledAssetOverlay(plainAssets, _vanillaBase, _vanillaMerged,
                Wire.Get(manifest, "permissions") as List<object>, rel => fileSet.Contains(rel));
            TakeResult(ov);
            if (problems.Count > 0) return false;
            // 效果文件也是这个插件服务的文件（`ov.files.push(...effects.files)`），进 shaping、进而进 vs。
            if (effects is FxRead fx)
            {
                var ovFiles = (List<object>)ov["files"];
                foreach (var relObj in fx.Files)
                    if (!ovFiles.Contains(relObj)) ovFiles.Add(relObj);
            }

            // 组成覆盖的文件（shared/plugins/visual.js：`files` 的 shaping 就是这些）
            var shaping = new List<string> { "plugin.json" };
            if (lockObj != null) shaping.Add(Visual.LOCK_FILE);
            if (assetsFile != null) shaping.Add(assetsFile);
            foreach (var relObj in (List<object>)ov["files"])
            {
                string rel = Wire.Str(relObj);
                if (!shaping.Contains(rel)) shaping.Add(rel);
            }
            var hashed = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var rel in shaping)
            {
                string abs = Path.Combine(new[] { dir }.Concat(rel.Split('/')).ToArray());
                string sha = null;
                try
                {
                    if (File.Exists(abs) && !IsLink(abs) && IsUnder(dir, abs))
                        sha = Sha256.Sha256Hex(File.ReadAllBytes(abs));
                }
                catch { sha = null; }
                if (sha == null) Problem("PLUGIN_FILE_OUTSIDE", rel + ": cannot be read inside the plugin folder", KitShared.M("file", rel));
                else hashed[rel] = sha;
            }
            if (problems.Count > 0) return false;

            var meta = Visual.AttachSpineMeta((List<object>)ov["ops"], lockObj,
                rel => hashed.TryGetValue(rel, out var h) ? h : null);
            TakeResult(meta);
            if (problems.Count > 0) return false;
            var ops = (List<object>)meta["ops"];
            // 效果是数据：一条 `{ at: ['fx', id], effects }` 的写（进 writes / 合并与 `vs`），与 JS 同一条。
            if (effects is FxRead fxData)
                ops.Add(KitShared.M("at", new List<object> { "fx", loaded.Id }, "effects", fxData.Value));

            var served = new Dictionary<string, ServedFile>(StringComparer.Ordinal);
            foreach (var relObj in (List<object>)ov["files"])
            {
                string rel = Wire.Str(relObj);
                if (!hashed.TryGetValue(rel, out var sha)) continue;
                string abs = Path.Combine(new[] { dir }.Concat(rel.Split('/')).ToArray());
                string real = null;
                try { real = RealPath(abs); } catch { real = null; }
                if (real == null) { Problem("PLUGIN_FILE_OUTSIDE", rel + ": cannot be read inside the plugin folder", KitShared.M("file", rel)); continue; }
                var file = new ServedFile { Abs = abs, Real = real, Sha256 = sha, Bytes = new FileInfo(abs).Length };
                file.UrlHashes.Add(sha.Substring(0, (int)Visual.FILE_URL_DIGITS));
                served[rel] = file;
            }
            if (problems.Count > 0) return false;
            // Spine 模型自己的哈希段（/p/ 的 URL 可以按模型点这些文件）
            foreach (var modelRaw in (List<object>)ov["models"])
            {
                var model = ((List<object>)modelRaw).Select(x => hashed.TryGetValue(Wire.Str(x), out var h) ? h : null).ToList();
                string modelHash = Visual.ModelHashOf(model).Substring(0, (int)Visual.FILE_URL_DIGITS);
                foreach (var relObj in (List<object>)modelRaw)
                {
                    string rel = Wire.Str(relObj);
                    if (served.TryGetValue(rel, out var f)) f.UrlHashes.Add(modelHash);
                }
            }

            var filesMap = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var rel in shaping.OrderBy(x => x, StringComparer.Ordinal))
            {
                if (rel == "plugin.json")
                    filesMap[rel] = Sha256.Sha256Hex(Stronghold.Sim.Notices.ManifestTextWithoutNotices(rawDoc) ?? "");
                else if (rel == Visual.LOCK_FILE)
                    filesMap[rel] = Sha256.Sha256Hex(Identity.CanonicalJson(
                        KitShared.M("spine", lockObj != null ? Wire.Get(lockObj, "spine") : new Dictionary<string, object>(StringComparer.Ordinal))));
                else filesMap[rel] = hashed[rel];
            }
            var composition = KitShared.M(
                "id", loaded.Id,
                "version", manifest.TryGetValue("version", out var verRaw) ? verRaw : "",
                "files", filesMap, "writes", Visual.WritesHashOf(ops));
            string vanillaSha = _vanillaSha;
            string vs = vanillaSha != null
                ? Visual.VisualHashOf(KitShared.M("assets", vanillaSha, "overlays", new List<object> { composition }))
                : null;

            double bytes = served.Values.Sum(f => (double)f.Bytes);
            loaded.Served = served;
            loaded.Composition = composition;
            loaded.Visual = KitShared.M(
                "ops", ops, "vs", vs, "bytes", bytes,
                "copyBytes", ov.TryGetValue("copyBytes", out var cb) ? cb : 0.0,
                "hash", Sha256.Sha256Hex(Identity.CanonicalJson(composition)).Substring(0, 16));
            return true;
        }

        /// <summary>`readFxAssets` 的结果：它读到的文件（服务的文件）与那条 `effects` 写里的值。</summary>
        sealed class FxRead
        {
            public List<object> Files;
            public Dictionary<string, object> Value;
        }

        /// <summary>
        /// `server/plugins/fxAssets.js readFxAssets`：`assets.fx` 先过 `pluginFxProblems`，翻页图的 PNG 逐张校验
        /// （IHDR、8-bit RGB/RGBA、≤2048、格子整除），编译效果表 `fx.index`（v3）与 prefab / texture / unit / skill
        /// 逐项校验（`VfxPluginValidate` 与客户端同一份实现），`bind` 点到的效果必须存在。
        /// </summary>
        static FxRead ReadFxAssets(string dir, object configRaw, List<string> owners, List<object> listed)
        {
            if (!(configRaw is Dictionary<string, object> config)) throw new Exception("fx is not an object");
            var errors = VfxPluginFormat.PluginFxProblems(config, owners);
            if (errors.Count > 0) throw new Exception(string.Join("; ", errors));
            var caps = VfxPluginFormat.PLUGIN_FX_LIMITS;
            var sizes = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var fRaw in listed)
            {
                var f = fRaw as Dictionary<string, object>;
                if (Equals(Wire.Get(f, "link"), true)) continue;
                sizes[Wire.Str(Wire.Get(f, "rel"))] = ToNumber(Wire.Get(f, "bytes")) ?? 0;
            }
            var used = new List<string>();
            double bytes = 0;
            byte[] Read(string rel)
            {
                if (!VfxPluginFormat.FxPath(rel) || !sizes.ContainsKey(rel))
                    throw new Exception("missing or unsafe effect file " + rel);
                string abs = dir;
                foreach (var part in rel.Split('/'))
                {
                    abs = Path.Combine(abs, part);
                    if (IsLink(abs)) throw new Exception("effect symlink refused");
                }
                if (!used.Contains(rel)) { used.Add(rel); bytes += sizes[rel]; }
                if (used.Count > (int)caps["files"] || bytes > caps["bytes"]
                    || (rel.EndsWith(".json", StringComparison.Ordinal) && sizes[rel] > caps["jsonBytes"]))
                    throw new Exception("effect file/byte limit");
                return File.ReadAllBytes(abs);
            }
            var images = new Dictionary<string, object>(StringComparer.Ordinal);
            double jsonBytes = 0;
            object JsonFile(string rel)
            {
                var b = Read(rel);
                jsonBytes += b.Length;
                if (jsonBytes > 4 * 1024 * 1024) throw new Exception("compiled effect JSON exceeds 4 MB");
                var parsed = Stronghold.Sim.Json.Parse(Encoding.UTF8.GetString(b));
                VfxPluginValidate.BoundedFxJson(parsed);
                return parsed;
            }
            Dictionary<string, object> Image(string rel)
            {
                if (images.TryGetValue(rel, out var hit)) return (Dictionary<string, object>)hit;
                byte[] b = Read(rel);
                bool png = rel.EndsWith(".png", StringComparison.Ordinal) && b.Length >= 33
                    && b[0] == 137 && b[1] == 80 && b[2] == 78 && b[3] == 71 && b[4] == 13 && b[5] == 10 && b[6] == 26 && b[7] == 10
                    && Encoding.ASCII.GetString(b, 12, 4) == "IHDR";
                if (!png) throw new Exception("effect texture must be PNG");
                double w = ((uint)b[16] << 24) | ((uint)b[17] << 16) | ((uint)b[18] << 8) | b[19];
                double h = ((uint)b[20] << 24) | ((uint)b[21] << 16) | ((uint)b[22] << 8) | b[23];
                if (!(w > 0 && h > 0 && w <= caps["textureSize"] && h <= caps["textureSize"]
                    && b[24] == 8 && (b[25] == 2 || b[25] == 6)))
                    throw new Exception("effect texture: 8-bit RGB/RGBA PNG, at most 2048 square");
                var image = KitShared.M("w", w, "h", h);
                images[rel] = image;
                return image;
            }
            var flipbooks = config.TryGetValue("flipbooks", out var fbRaw) ? fbRaw as Dictionary<string, object> : null;
            if (flipbooks != null)
            {
                foreach (var kv in flipbooks)
                {
                    var b = kv.Value as Dictionary<string, object>;
                    var image = Image(Wire.Str(Wire.Get(b, "image")));
                    double w = (double)image["w"], h = (double)image["h"];
                    double cols = ToNumber(Wire.Get(b, "cols")) ?? 0;
                    double frames = ToNumber(Wire.Get(b, "frames")) ?? 0;
                    if (cols <= 0 || frames <= 0 || w % cols != 0 || h % Math.Ceiling(frames / cols) != 0)
                        throw new Exception("flipbook cells must divide the image");
                }
            }
            // `fx.index`（编译效果表）：units / skills / prefabs / textures 逐项校验，prefab 交给
            // `VfxPluginValidate.ValidateFxPrefab`（与客户端同一份实现）。
            object index = null;
            var prefabs = new Dictionary<string, object>(StringComparer.Ordinal);
            var textures = new Dictionary<string, object>(StringComparer.Ordinal);
            Dictionary<string, object> indexUnits = null, indexSkills = null;
            if (config.TryGetValue("index", out var idxRaw) && idxRaw is string idxRel)
            {
                void Need(bool ok, string message) { if (!ok) throw new Exception(message); }
                index = JsonFile(idxRel);
                var idx = index as Dictionary<string, object>;
                Need(Allowed(idx, new[] { "format", "version", "units", "skills", "prefabs", "textures", "projectiles" })
                    && Equals(Wire.Get(idx, "format"), "fx-index") && ToNumber(Wire.Get(idx, "version")) == 3,
                    "fx-index version 3 required");
                foreach (var (name, cap) in new[]
                {
                    ("units", "units"), ("skills", "effects"), ("prefabs", "effects"), ("textures", "effects"),
                })
                    Need(Table(Wire.Get(idx, name), caps[cap]), "invalid index " + name);
                if (idx.ContainsKey("projectiles"))
                    Need(idx["projectiles"] is Dictionary<string, object> pj && pj.Count == 0,
                        "use fx.bind.projectile for plugin projectiles");
                indexUnits = Wire.Get(idx, "units") as Dictionary<string, object>;
                if (indexUnits != null)
                    foreach (var id in indexUnits.Keys)
                        Need(VfxPluginFormat.OwnsFxUnit(id, owners),
                            "compiled units must belong to the plugin or a declared dependency");
                if (Wire.Get(idx, "textures") is Dictionary<string, object> texIn)
                    foreach (var kv in texIn)
                    {
                        var t = kv.Value as Dictionary<string, object>;
                        Need(Allowed(t, new[] { "file" }) && VfxPluginFormat.FxPath(Wire.Get(t, "file")), "invalid texture entry");
                        var image = Image(Wire.Str(Wire.Get(t, "file")));
                        textures[kv.Key] = KitShared.M("path", Wire.Get(t, "file"), "w", image["w"], "h", image["h"]);
                    }
                if (Wire.Get(idx, "prefabs") is Dictionary<string, object> prefabsIn)
                    foreach (var kv in prefabsIn)
                    {
                        var p = kv.Value as Dictionary<string, object>;
                        string file = Wire.Str(Wire.Get(p, "file"));
                        Need(Allowed(p, new[] { "file", "looping", "spawn", "follow" }) && VfxPluginFormat.FxPath(file)
                            && file.EndsWith(".json", StringComparison.Ordinal), "invalid prefab entry");
                        Need(!(flipbooks != null && flipbooks.ContainsKey(kv.Key)), "prefab and flipbook ids must differ");
                        var d = VfxPluginValidate.ValidateFxPrefab(JsonFile(file), textures);
                        Need(d is Dictionary<string, object> dd && Equals(Wire.Get(dd, "key"), kv.Key), "prefab key differs from index");
                        prefabs[kv.Key] = d;
                    }
                bool Use(object uRaw)
                {
                    var u = uRaw as Dictionary<string, object>;
                    return Allowed(uRaw, new[] { "keys", "role", "from", "ability", "oneshot" })
                        && Wire.Get(u, "keys") is List<object> keys && keys.Count <= 16
                        && keys.All(k => prefabs.ContainsKey(Wire.Str(k)))
                        && new[] { "start", "loop", "end", "hit", "cast" }.Contains(Wire.Str(Wire.Get(u, "role")));
                }
                indexSkills = Wire.Get(idx, "skills") as Dictionary<string, object>;
                if (indexSkills != null)
                    foreach (var sRaw in indexSkills.Values)
                    {
                        var sd = sRaw as Dictionary<string, object>;
                        Need(Allowed(sRaw, new[] { "uses", "mode", "rootClass" })
                            && Wire.Get(sd, "uses") is List<object> uses && uses.Count <= 128 && uses.All(Use),
                            "invalid skill uses");
                    }
                if (indexUnits != null)
                    foreach (var uRaw in indexUnits.Values)
                    {
                        var u = uRaw as Dictionary<string, object>;
                        var us = Wire.Get(u, "skills") as Dictionary<string, object>;
                        var modes = Wire.Get(u, "modes") as List<object>;
                        Need(Allowed(uRaw, new[] { "kind", "skills", "modes", "startEffect", "deadEffect" })
                            && Equals(Wire.Get(u, "kind"), "char")
                            && us != null && us.Count <= 10 && modes != null && modes.Count <= 10, "invalid unit");
                        foreach (var kv in us)
                            Need(indexSkills != null && indexSkills.ContainsKey(kv.Key)
                                && Wire.Stringify(kv.Value) == Wire.Stringify(indexSkills[kv.Key]),
                                "unit skills must match index skills");
                        foreach (var mRaw in modes)
                        {
                            var m = mRaw as Dictionary<string, object>;
                            Need(Allowed(mRaw, new[] { "name", "attack" }) && Wire.Get(m, "name") is string
                                && Allowed(Wire.Get(m, "attack"), new[] { "cast", "hit" }), "invalid attack mode");
                            var atk = (Dictionary<string, object>)Wire.Get(m, "attack");
                            foreach (var k in new[] { "cast", "hit" })
                                Need(Wire.Get(atk, k) is List<object> rows && rows.Count <= 32 && rows.All(row =>
                                {
                                    var rd = row as Dictionary<string, object>;
                                    return Allowed(row, new[] { "effects", "oneshot", "startEvent", "endEvent" })
                                        && Wire.Get(rd, "effects") is List<object> eff && eff.Count <= 16
                                        && eff.All(x => prefabs.ContainsKey(Wire.Str(x)));
                                }), "invalid attack effect uses");
                        }
                        foreach (var k in new[] { "startEffect", "deadEffect" })
                            Need(!u.ContainsKey(k) || prefabs.ContainsKey(Wire.Str(u[k])), "invalid unit effect");
                    }
            }
            if (config.TryGetValue("bind", out var bindRaw) && bindRaw is Dictionary<string, object> bind)
            {
                foreach (var skillsObj in bind.Values)
                {
                    if (!(skillsObj is Dictionary<string, object> skills)) continue;
                    foreach (var phasesObj in skills.Values)
                    {
                        if (!(phasesObj is Dictionary<string, object> phases)) continue;
                        foreach (var idObj in phases.Values)
                        {
                            string id = Wire.Str(idObj);
                            if (!prefabs.ContainsKey(id) && !(flipbooks != null && flipbooks.ContainsKey(id)))
                                throw new Exception("missing bound effect " + id);
                        }
                    }
                }
            }
            return new FxRead
            {
                Files = used.Cast<object>().ToList(),
                Value = KitShared.M(
                    "config", config, "index", index, "prefabs", prefabs,
                    "textures", textures, "images", images,
                    "owners", owners.Cast<object>().ToList()),
            };
        }

        /// <summary>`allowed(v, names)`：对象且键都在白名单里。</summary>
        static bool Allowed(object v, string[] names)
            => v is Dictionary<string, object> d && d.Keys.All(k => Array.IndexOf(names, k) >= 0);

        /// <summary>`table(v, cap)`：对象、键数 ≤ cap、每个键都是效果 id。</summary>
        static bool Table(object v, double cap)
            => v is Dictionary<string, object> d && d.Count <= cap && d.Keys.All(VfxPluginFormat.FxId);

        /// <summary>
        /// `readInstalledAssetOverlay`（server/plugins/artReferences.js）：引用对**合并后**的安装清单校验；
        /// 合并体与原版不同时，再按原版清单逐条判 override / add 的权限（本地素材的条目算新增）。
        /// </summary>
        internal static Dictionary<string, object> ReadInstalledAssetOverlay(object assets, object baseDoc, object mergedDoc,
            List<object> permissions, Func<string, bool> has)
        {            if (baseDoc == null || ReferenceEquals(baseDoc, mergedDoc))
            {
                var ctx = KitShared.M("vanilla", mergedDoc, "has", has);
                if (permissions != null) ctx["permissions"] = permissions;
                return Visual.ReadAssetOverlay(assets, ctx);
            }
            var ov = Visual.ReadAssetOverlay(assets, KitShared.M("vanilla", mergedDoc, "has", has));
            var extra = new List<object>();
            var told = new HashSet<string>(StringComparer.Ordinal);
            foreach (var opRaw in (List<object>)ov["ops"])
            {
                var op = (Dictionary<string, object>)opRaw;
                if (Equals(Wire.Get(op, "implied"), true)) continue;
                var at = Wire.Get(op, "at") as List<object> ?? new List<object>();
                int depth = 1;
                foreach (var c in Visual.ASSET_CONTAINERS)
                {
                    if (c.path.Length > at.Count) continue;
                    bool prefix = true;
                    for (int i = 0; i < c.path.Length && prefix; i++) prefix = Equals(at[i], c.path[i]);
                    if (prefix) { depth = c.path.Length; break; }
                }
                bool exists = !ReferenceEquals(Visual.GetPath(baseDoc, at.Take(depth + 1).ToList()), Visual.Undefined);
                string need = exists ? "assets.override" : "assets.add";
                if (permissions != null && permissions.Any(p => Equals(p, need))) continue;
                if (!told.Add(need)) continue;
                extra.Add("assets." + string.Join(".", at) + ": "
                    + (exists ? "changes an entry of this installation's manifest" : "adds an entry")
                    + " — needs the permission \"" + need + "\"");
            }
            var outp = new Dictionary<string, object>(ov, StringComparer.Ordinal);
            outp["problems"] = ((List<object>)ov["problems"]).Concat(extra).ToList();
            return outp;
        }

        /// <summary>`GET /vs/&lt;vs16&gt;/overlay.json` 的正文：房间 / 玩家用过的那个集，或一个 loaded cosmetic 插件自己那一集。</summary>
        public byte[] VisualDoc(string vs16)
        {
            lock (_gate)
            {
                RefreshLocked(false);
                if (_vanillaSha == null) return null;
                List<object> overlays;
                string vs;
                IEnumerable<Loaded> plugins;
                if (_sets.TryGetValue(vs16, out var known))
                {
                    vs = known.Vs;
                    overlays = known.Overlays;
                    plugins = known.Plugins;
                }
                else
                {
                    var p = _kept.FirstOrDefault(x => x.Class == "cosmetic" && x.Status == "loaded" && x.Visual != null
                        && x.Visual.TryGetValue("vs", out var vsRaw) && vsRaw is string single
                        && single.StartsWith(vs16, StringComparison.Ordinal));
                    if (p == null) return null;
                    vs = (string)p.Visual["vs"];
                    overlays = new List<object> { p.Composition };
                    plugins = new[] { p };
                }
                var visual = KitShared.M(
                    "v", Visual.VISUAL_HASH_VERSION, "vs", vs, "assets", _vanillaSha, "overlays", overlays);
                var writes = plugins.Select(p => (object)KitShared.M("id", p.Id, "ops", p.Visual["ops"])).ToList();
                return Encoding.UTF8.GetBytes(Wire.Stringify(KitShared.M("visual", visual, "writes", writes)));
            }
        }

        /// <summary>`visualSet.resolve` 记住的集（`vs16` → 组成与每个插件的 writes）。</summary>
        sealed class KnownSet
        {
            public string Vs;
            public List<object> Overlays;
            public List<Loaded> Plugins;
        }

        readonly Dictionary<string, KnownSet> _sets = new(StringComparer.Ordinal);
        /// <summary>`visualSet.js held`：vs16 → 多少个房间持有它（持有期间永不丢弃）。</summary>
        readonly Dictionary<string, int> _heldSets = new(StringComparer.Ordinal);
        /// <summary>`visualSet.js staleTold`：已经告知过「变了的」持有集合（释放后忘掉）。</summary>
        readonly HashSet<string> _staleTold = new(StringComparer.Ordinal);
        /// <summary>`visualSet.js staleListeners`：持有的集合变了的监听器（大厅据此提醒房主）。</summary>
        readonly List<Action<string, List<string>>> _staleListeners = new();

        /// <summary>`visualSet.js hold(vs)`：一个房间开始使用这个视觉集。</summary>
        public void HoldVisual(string vs)
        {
            if (string.IsNullOrEmpty(vs) || vs.Length < 16) return;
            lock (_gate)
            {
                string k = vs.Substring(0, 16);
                _heldSets[k] = (_heldSets.TryGetValue(k, out var n) ? n : 0) + 1;
            }
        }

        /// <summary>`visualSet.js release(vs)`。</summary>
        public void ReleaseVisual(string vs)
        {
            if (string.IsNullOrEmpty(vs) || vs.Length < 16) return;
            lock (_gate)
            {
                string k = vs.Substring(0, 16);
                int n = (_heldSets.TryGetValue(k, out var held) ? held : 0) - 1;
                if (n > 0) _heldSets[k] = n;
                else { _heldSets.Remove(k); _staleTold.Remove(k); }
            }
        }

        /// <summary>`visualSet.js onStale(fn)`：`fn(vs, ids)`，每次真正变了的持有集合只叫一次。</summary>
        public Action OnVisualStale(Action<string, List<string>> fn)
        {
            lock (_gate) _staleListeners.Add(fn);
            return () => { lock (_gate) _staleListeners.Remove(fn); };
        }

        /// <summary>`visualSet.js checkStale`：持有的集合里，插件的视觉哈希已不是磁盘上那一份（或插件没了 / 不再 loaded）
        /// ⇒ 每个集合只告知一次，并打一行 `[plugins] set <vs16> in use: …`。</summary>
        void CheckVisualStale()
        {
            bool Usable(Loaded p) => p != null && p.Status == "loaded" && p.Visual != null
                && (p.Class == "cosmetic" || p.Class == "content" || p.Class == "script" || p.Class == "trusted");
            foreach (var k in _heldSets.Keys.ToList())
            {
                if (!_sets.TryGetValue(k, out var set) || _staleTold.Contains(k)) continue;
                var changed = new List<string>();
                foreach (var p in set.Plugins)
                {
                    var now = _kept.FirstOrDefault(x => x.Id == p.Id);
                    if (!Usable(now) || !Equals(Wire.Get(now.Visual, "hash"), Wire.Get(p.Visual, "hash")))
                        changed.Add(p.Id);
                }
                if (changed.Count == 0) continue;
                _staleTold.Add(k);
                Console.WriteLine("[plugins] set " + k + " in use: " + string.Join(", ", changed)
                    + " changed on disk — its rooms are asked to apply their plugins again");
                foreach (var fn in _staleListeners.ToList())
                    try { fn(set.Vs, changed); }
                    catch (Exception e) { Console.Error.WriteLine("[plugins] stale listener failed " + e.Message); }
            }
        }

        /// <summary>`visualSet.unofficial()`：这个服务器上非官方（除语言以外的类）插件的数量。</summary>
        public int UnofficialCount()
        {
            lock (_gate)
            {
                RefreshLocked(false);
                return _kept.Count(p => Manifests.PLUGIN_CLASSES.TryGetValue(p.Class, out var kind)
                    && kind is Dictionary<string, object> km && Equals(Wire.Get(km, "unofficial"), true));
            }
        }

        /// <summary>`visualSet.hasNotices()`：有没有 loaded 的插件发布公告（`welcome.content.notices` 的提示位）。</summary>
        public bool HasNotices()
        {
            lock (_gate)
            {
                RefreshLocked(false);
                return _kept.Any(p => p.Status == "loaded"
                    && p.Manifest.TryGetValue("notices", out var raw) && raw is List<object> notices && notices.Count > 0);
            }
        }

        /// <summary>
        /// `roomSets.resolve(ids, {scope:'room'})` 的 cosmetic 那一半（`visualSet.resolve` 一起）：
        /// 每个 id 必须是 loaded、带视觉、scope 含 `room` 的 cosmetic 插件；补 requires 闭包、排好序、
        /// 查体积上限、合并 ops 得 warnings，算出 `vs`。返回 `{ok:true, content:{cs,vanilla,vs,plugins,warnings,bytes}}`
        /// 或 `{error, detail}`（`PLUGIN_UNKNOWN` / `PLUGIN_BLOCKED` / `PLUGIN_DEPENDENCY` / `PLUGIN_CONFLICT` /
        /// `PLUGIN_LIMIT`）。
        /// </summary>
        public Dictionary<string, object> ResolveRoomSet(List<string> ids, string vanillaCs, bool includeContentArt = false)
        {
            lock (_gate)
            {
                RefreshLocked(false);
                bool ContentClass(Loaded p) => p != null && (p.Class == "content" || p.Class == "script" || p.Class == "trusted");
                bool Usable(Loaded p) => p != null && p.Status == "loaded" && p.Visual != null
                    && (p.Class == "cosmetic" || (includeContentArt && ContentClass(p)))
                    && p.Manifest.TryGetValue("scope", out var scopeRaw) && scopeRaw is List<object> scope
                    && scope.Any(x => Equals(x, "room"));
                foreach (var id in ids)
                {
                    var p = _kept.FirstOrDefault(x => x.Id == id);
                    if (p == null)
                        return KitShared.M("error", "PLUGIN_UNKNOWN", "detail",
                            (id.Length > 40 ? id.Substring(0, 40) : id) + " is not installed");
                    if (!Usable(p))
                        return KitShared.M("error", "PLUGIN_BLOCKED", "detail",
                            id + " is not a cosmetic" + (includeContentArt ? " or content" : "")
                            + " plugin of scope room this version loads");
                }
                var order = PluginOrder.ResolvePluginOrder(
                    ids.Select(x => (object)x).ToList(),
                    id => _kept.FirstOrDefault(x => x.Id == id) is Loaded p && Usable(p) ? p.Manifest : null);
                if (order.ContainsKey("error")) return order;

                var entries = ((List<object>)order["order"]).Select(id => _kept.First(x => x.Id == Wire.Str(id))).ToList();
                // `visualSet.resolve`：没有安装的素材清单就没有 vs（JS 同一句，排在存在性 / 类 / scope 判据之后）。
                if (_vanillaSha == null)
                    return KitShared.M("error", "PLUGIN_UNKNOWN", "detail", "this server has no art manifest (data/assets.json)");
                double bytes = entries.Sum(p => ToNumber(p.Visual["bytes"]) ?? 0);
                double setBytes = Convert.ToDouble(Visual.VISUAL_LIMITS["setBytes"]);
                if (bytes > setBytes)
                    return KitShared.M("error", "PLUGIN_LIMIT", "detail",
                        GameLogicShared.JsNum(Math.Ceiling(bytes / 1048576)) + " MB of art, more than "
                        + GameLogicShared.JsNum(Math.Floor(setBytes / 1048576)) + " MB");
                double copied = entries.Sum(p => ToNumber(p.Visual["copyBytes"]) ?? 0);
                double setCopy = Convert.ToDouble(Visual.VISUAL_LIMITS["setCopyBytes"]);
                if (copied > setCopy)
                    return KitShared.M("error", "PLUGIN_LIMIT", "detail",
                        "its references copy " + (copied / 1048576).ToString("F1", System.Globalization.CultureInfo.InvariantCulture)
                        + " MB of the art manifest, more than "
                        + GameLogicShared.JsNum(setCopy / 1048576) + " MB");

                var merged = Visual.MergePluginOps(entries
                    .Select(p => (object)KitShared.M("id", p.Id, "ops", p.Visual["ops"])).ToList());
                double warnCap = Convert.ToDouble(Visual.VISUAL_LIMITS["warnings"]);
                var warnings = new List<object>();
                foreach (var p in entries)
                {
                    if (Equals(Wire.Get(p.Manifest, "compatible"), false))
                        warnings.Add(KitShared.M("code", "app", "params",
                            KitShared.M("id", p.Id, "app", Wire.Get(p.Manifest, "app"))));
                }
                warnings.AddRange((List<object>)merged["warnings"]);
                if (warnings.Count > warnCap) warnings = warnings.Take((int)warnCap).ToList();

                var overlays = entries.Select(p => (object)p.Composition).ToList();
                string vs = Visual.VisualHashOf(KitShared.M("assets", _vanillaSha, "overlays", overlays));
                var auto = new HashSet<string>(((List<object>)order["auto"]).Select(Wire.Str), StringComparer.Ordinal);
                var plugins = new List<object>();
                foreach (var p in entries)
                {
                    var entry = KitShared.M(
                        "id", p.Id,
                        "version", Wire.Str(Wire.Get(p.Manifest, "version")),
                        "class", p.Class,
                        "hash", p.Visual["hash"]);
                    if (auto.Contains(p.Id)) entry["auto"] = true;
                    plugins.Add(entry);
                }
                if (!double.IsNaN(bytes) && !double.IsInfinity(bytes)) { /* bytes 已算好 */ }
                var content = KitShared.M(
                    "cs", vanillaCs, "vanilla", true, "vs", vs, "plugins", plugins, "warnings", warnings, "bytes", bytes);
                _sets[vs.Substring(0, 16)] = new KnownSet { Vs = vs, Overlays = overlays, Plugins = entries };
                return KitShared.M("ok", true, "content", content);
            }
        }

        /// <summary>
        /// `visualSet.resolve(ids, { scope })`（原工程 server/plugins/visualSet.js 108–142）：forge 导入的 visual set 复核。
        /// 每个 id 必须是该 scope 下 loaded、带视觉的插件；补 requires 闭包、排好序、查体积，合并 ops 得 warnings，算出 `vs`。
        /// 返回 `{ ok:true, set:{vs,plugins,warnings,bytes} }` 或 `{ ok:false, error, detail }`。
        /// </summary>
        public Dictionary<string, object> ResolveVisualSet(List<string> ids, string scope)
        {
            lock (_gate)
            {
                RefreshLocked(false);
                ReadVanilla();
                bool ContentClass(Loaded p) => p != null && (p.Class == "content" || p.Class == "script" || p.Class == "trusted");
                bool Usable(Loaded p) => p != null && (p.Class == "cosmetic" || (ContentClass(p) && scope != "personal"))
                    && p.Status == "loaded" && p.Visual != null
                    && p.Manifest.TryGetValue("scope", out var scopeRaw) && scopeRaw is List<object> scopeList
                    && scopeList.Any(x => Equals(x, scope));
                if (_vanillaSha == null)
                    return KitShared.M("ok", false, "error", "PLUGIN_UNKNOWN",
                        "detail", "this server has no art manifest (data/assets.json)");
                foreach (var id in ids)
                {
                    var p = _kept.FirstOrDefault(x => x.Id == id);
                    if (p == null)
                        return KitShared.M("ok", false, "error", "PLUGIN_UNKNOWN",
                            "detail", (id.Length > 40 ? id.Substring(0, 40) : id) + " is not installed");
                    if (!Usable(p))
                        return KitShared.M("ok", false, "error", "PLUGIN_BLOCKED", "detail",
                            id + " is not a cosmetic plugin of scope " + scope + " this version loads"
                            + (p.Class == "content" ? " (a content plugin's art is a room's only)" : ""));
                }
                var order = PluginOrder.ResolvePluginOrder(
                    ids.Select(x => (object)x).ToList(),
                    id => _kept.FirstOrDefault(x => x.Id == id) is Loaded p && Usable(p) ? p.Manifest : null);
                if (order.ContainsKey("error"))
                    return KitShared.M("ok", false, "error", order["error"], "detail", order["detail"]);

                var entries = ((List<object>)order["order"]).Select(id => _kept.First(x => x.Id == Wire.Str(id))).ToList();
                double bytes = entries.Sum(p => ToNumber(p.Visual["bytes"]) ?? 0);
                double setBytes = Convert.ToDouble(Visual.VISUAL_LIMITS["setBytes"]);
                if (bytes > setBytes)
                    return KitShared.M("ok", false, "error", "PLUGIN_LIMIT", "detail",
                        GameLogicShared.JsNum(Math.Ceiling(bytes / 1048576)) + " MB of art, more than "
                        + GameLogicShared.JsNum(Math.Floor(setBytes / 1048576)) + " MB");
                double copied = entries.Sum(p => ToNumber(p.Visual["copyBytes"]) ?? 0);
                double setCopy = Convert.ToDouble(Visual.VISUAL_LIMITS["setCopyBytes"]);
                if (copied > setCopy)
                    return KitShared.M("ok", false, "error", "PLUGIN_LIMIT", "detail",
                        "its references copy " + (copied / 1048576).ToString("F1", System.Globalization.CultureInfo.InvariantCulture)
                        + " MB of the art manifest, more than "
                        + GameLogicShared.JsNum(setCopy / 1048576) + " MB");

                var merged = Visual.MergePluginOps(entries
                    .Select(p => (object)KitShared.M("id", p.Id, "ops", p.Visual["ops"])).ToList());
                double warnCap = Convert.ToDouble(Visual.VISUAL_LIMITS["warnings"]);
                var warnings = new List<object>();
                foreach (var p in entries)
                    if (Equals(Wire.Get(p.Manifest, "compatible"), false))
                        warnings.Add(KitShared.M("code", "app", "params",
                            KitShared.M("id", p.Id, "app", Wire.Get(p.Manifest, "app"))));
                warnings.AddRange((List<object>)merged["warnings"]);
                if (warnings.Count > warnCap) warnings = warnings.Take((int)warnCap).ToList();

                var overlays = entries.Select(p => (object)p.Composition).ToList();
                string vs = Visual.VisualHashOf(KitShared.M("assets", _vanillaSha, "overlays", overlays));
                var auto = new HashSet<string>(((List<object>)order["auto"]).Select(Wire.Str), StringComparer.Ordinal);
                var plugins = new List<object>();
                foreach (var p in entries)
                {
                    var entry = KitShared.M(
                        "id", p.Id, "version", Wire.Str(Wire.Get(p.Manifest, "version")),
                        "class", p.Class, "hash", p.Visual["hash"]);
                    if (auto.Contains(p.Id)) entry["auto"] = true;
                    plugins.Add(entry);
                }
                return KitShared.M("ok", true, "set", KitShared.M(
                    "vs", vs, "plugins", plugins, "warnings", warnings, "bytes", bytes));
            }
        }

        /// <summary>`data/assets.json` 的 SHA-256（`readVanillaAssets().sha256`）；没有 / 读不到时 null（⇒ 没有 vs）。</summary>
        string VanillaSha()
        {
            ReadVanilla();
            return _vanillaSha;
        }

        /// <summary>`readVanillaAssets`：原版清单（base）与合并了 `local-assets.json` 的那一份；哈希只取原版字节。</summary>
        void ReadVanilla()
        {
            if (_vanillaRead) return;
            _vanillaRead = true;
            try
            {
                string abs = Path.Combine(_dataDir, "assets.json");
                byte[] bytes = File.ReadAllBytes(abs);
                _vanillaSha = Sha256.Sha256Hex(bytes);
                _vanillaBase = Json.Parse(Encoding.UTF8.GetString(bytes));
                _vanillaMerged = _vanillaBase;
                string local = Path.Combine(_dataDir, "local-assets.json");
                if (File.Exists(local))
                {
                    try { _vanillaMerged = AssetViews.MergeLocalChars(_vanillaBase, Json.Parse(File.ReadAllText(local))); }
                    catch { /* 可选的本地素材：坏了就当没有 */ }
                }
            }
            catch
            {
                _vanillaSha = null;
                _vanillaBase = null;
                _vanillaMerged = null;
            }
        }

        /// <summary>`HashSet` 之外的一格：扫描时那个文件的真实路径（符号链接在请求时会被比对出来 ⇒ 404）。</summary>
        static string RealPath(string abs)
        {
            string full = Path.GetFullPath(abs);
            var target = File.ResolveLinkTarget(full, true);
            return Path.GetFullPath(target != null ? target.FullName : full);
        }

        static bool IsLink(string abs)
        {
            try { return (File.GetAttributes(abs) & FileAttributes.ReparsePoint) != 0; }
            catch { return true; }
        }

        /// <summary>`registry.pluginFile(id, rel)`：loaded 条目点名的那个文件（cosmetic 的素材 / ui 的 frame）。</summary>
        public ServedFile PluginFile(string id, string rel)
        {
            lock (_gate)
            {
                RefreshLocked(false);
                var p = _kept.FirstOrDefault(x => x.Id == id && x.Status == "loaded");
                return p != null && p.Served.TryGetValue(rel, out var file) ? file : null;
            }
        }

        /// <summary>`crossPluginFindings` 的 id 与语种两条：一个 id（不分大小写）只留一个；一个语种一个插件覆盖层。</summary>
        void CrossFindings()
        {
            var kept = new List<Loaded>();
            var ids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var langs = new Dictionary<string, Loaded>(StringComparer.Ordinal);
            var overlaid = new Dictionary<string, Loaded>(StringComparer.Ordinal);
            foreach (var p in _loaded)
            {
                string idKey = p.Id.ToLowerInvariant();
                if (ids.TryGetValue(idKey, out var takenBy))
                {
                    Skip(p.Where, "the id \"" + p.Id + "\" is taken by " + takenBy);
                    continue;
                }
                string lang = null;
                if (p.Class == "lang")
                {
                    lang = Wire.Str(p.Manifest.TryGetValue("lang", out var lv) ? lv : null);
                    if (langs.TryGetValue(lang, out var basePack))
                    {
                        overlaid.TryGetValue(lang, out var won);
                        // 第一个插件文件夹覆盖内置语言文件；后来的插件文件夹输给它，而不是输给文件。
                        if (p.Source == "plugins" && basePack.Source == "i18n" && won == null)
                        {
                            overlaid[lang] = p;
                        }
                        else
                        {
                            var other = won ?? (basePack.Source == "plugins" ? basePack : null);
                            if (p.Source == "plugins" && other != null)
                                Skip(p.Where, "the language " + lang + " already has an overlay from " + other.Id + " (" + other.Where
                                    + "); one overlay per language, and the first plugin folder in sorted order wins");
                            else
                                Skip(p.Where, "the language " + lang + " is already provided by " + basePack.Where);
                            continue;
                        }
                    }
                }
                ids[idKey] = p.Where;
                if (lang != null && !langs.ContainsKey(lang)) langs[lang] = p;
                kept.Add(p);
            }
            // 两个 ui 插件抢同一个 slot：警告（对局两个都留着，一次只显示一个，玩家切换）。
            var bySlot = new Dictionary<string, List<Loaded>>(StringComparer.Ordinal);
            foreach (var p in kept)
            {
                var slots = p.Ui != null
                    ? p.Ui.TryGetValue("slots", out var uiSlots) ? uiSlots as List<object> : null
                    : p.Class == "ui" && p.Manifest.TryGetValue("slots", out var rawSlots) ? rawSlots as List<object> : null;
                if (slots == null) continue;
                foreach (var s in slots)
                {
                    if (!(s is string slot)) continue;
                    if (!bySlot.TryGetValue(slot, out var list)) { list = new List<Loaded>(); bySlot[slot] = list; }
                    list.Add(p);
                }
            }
            foreach (var kv in bySlot)
            {
                if (kv.Value.Count < 2) continue;
                string names = string.Join(", ", kv.Value.Select(p => p.Id));
                string text = "slot " + kv.Key + " is also requested by " + names
                    + "; the match shows one at a time and the player switches";
                foreach (var p in kv.Value) WarnLine(p.Where, text);
            }
            _kept = kept;
        }

        /// <summary>
        /// `trusted.js applyTrust`：在跨插件裁决之后，按 `SP_PLUGIN_SCRIPTS` + 监听地址 + `plugins/config.json` 的
        /// `trusted` 哈希表，给每个脚本类插件定 `status`（loaded / disabled）、`disabled: { code }` 与 `execution`；
        /// 有一行 `[plugins] scripts: id: …[; id: …]`。本端口**不执行**插件代码，房间那一层另行拒绝。
        /// </summary>
        void ApplyTrust()
        {
            var pins = Trusted.ReadPins(Path.Combine(_appDir, "plugins"));
            var lines = new List<string>();
            // 这一轮重新加载原生 mod；上一轮的那些上下文在扫描末尾卸载（已在用的对局靠引用继续持有程序集）。
            var previousNative = new Dictionary<string, AssemblyLoadContext>(_nativeContexts, StringComparer.Ordinal);
            _nativeContexts.Clear();
            foreach (var p in _kept)
            {
                if (!Trusted.IsScriptClass(p.Class)) continue;
                var refusal = Trusted.TrustDecision(p.Class, p.Script, p.Id, _scriptMode, _scriptHost, pins);
                p.Status = refusal == null ? "loaded" : "disabled";
                p.Disabled = refusal;
                if (p.Script != null)
                    p.Script["execution"] = _scriptMode == "sandbox" && p.Class == "script" ? "sandbox" : "trusted";
                // 放行后尝试加载原生 mod（`<app>/mods/<id>`）：没有原生包的脚本插件仍然是“不执行”，房间层会拒绝。
                if (refusal == null)
                {
                    var defaults = Patch.NormalizeSettings(
                        Wire.Get(p.Manifest, "settings") as Dictionary<string, object>, null);
                    var mod = NativeMods.Load(_appDir, p.Id, defaults,
                        (Wire.Get(p.Manifest, "overrides") as List<object>)?.OfType<string>().ToList());
                    p.NativeError = mod.Error;
                    p.NativeKits = mod.Error == null && mod.Kits.Count > 0 ? mod.Kits : null;
                    p.NativeInstallers = mod.Error == null && mod.Installers.Count > 0 ? mod.Installers : null;
                    p.NativeMetas = mod.Error == null && mod.Metas.Count > 0 ? mod.Metas : null;
                    if (mod.Error == null && mod.Context != null) _nativeContexts[p.Id] = mod.Context;
                    _nativeLoaded[p.Id] = mod;
                }
                lines.Add(p.Id + ": " + (refusal == null
                    ? "loaded"
                    : Trusted.RefusalMessage(Wire.Str(Wire.Get(refusal, "code")))));
            }
            if (lines.Count > 0) Console.WriteLine("[plugins] scripts: " + string.Join("; ", lines));
            // 原生 mod 是本端口自己的承载：单独一行，别改 `[plugins] scripts:` 的逐字格式（它与 JS 对拍）。
            var nativeLines = new List<string>();
            foreach (var p in _kept)
            {
                if (!Trusted.IsScriptClass(p.Class) || p.Disabled != null) continue;
                if (p.NativeError != null) nativeLines.Add(p.Id + ": refused — " + p.NativeError);
                else if (p.NativeKits != null) nativeLines.Add(p.Id + ": " + p.NativeKits.Count + " kits");
            }
            if (nativeLines.Count > 0)
                Console.WriteLine("[plugins] native: " + string.Join("; ", nativeLines));
            // 被换掉 / 已移除的原生 mod：旧的 AssemblyLoadContext 卸载（还拿着它的对局继续跑，引用释放后回收）。
            foreach (var kv in previousNative)
            {
                if (_nativeContexts.TryGetValue(kv.Key, out var now) && ReferenceEquals(now, kv.Value)) continue;
                try { kv.Value.Unload(); } catch { /* 卸载失败不影响服务 */ }
            }
        }

        /// <summary>
        /// 按**房间级设置**取这个插件的原生 mod（`sp.settings` 与原版一致地看到该内容集的设置）。
        /// 设置与清单默认值相同 ⇒ 复用 `ApplyTrust` 那一份；否则按设置规范 JSON 缓存并加载一份新的，
        /// 被替换的旧实例卸载（在用的对局靠引用继续持有程序集）。
        /// </summary>
        public NativeMods.Loaded NativeFor(string pluginId, Dictionary<string, object> settings)
        {
            lock (_gate)
            {
                RefreshLocked(false);
                var p = _kept.FirstOrDefault(x => x.Id == pluginId);
                if (p == null) return null;
                var defaults = Patch.NormalizeSettings(
                    Wire.Get(p.Manifest, "settings") as Dictionary<string, object>, null);
                var want = settings ?? defaults;
                string key = Identity.CanonicalJson(want);
                if (string.Equals(key, Identity.CanonicalJson(defaults), StringComparison.Ordinal)
                    && _nativeLoaded.TryGetValue(pluginId, out var def)) return def;
                if (_nativeBySettings.TryGetValue(pluginId, out var cached) && cached.key == key) return cached.loaded;
                var loaded = NativeMods.Load(_appDir, pluginId, want,
                    (Wire.Get(p.Manifest, "overrides") as List<object>)?.OfType<string>().ToList());
                if (cached.loaded?.Context != null && !ReferenceEquals(cached.loaded.Context, loaded.Context))
                    try { cached.loaded.Context.Unload(); } catch { /* 卸载失败不影响服务 */ }
                _nativeBySettings[pluginId] = (key, loaded);
                return loaded;
            }
        }

        /// <summary>`packIndexOf`：语言条目（内置文件 + 文件夹包 + lang 插件），插件覆盖层挂到同一个语种上。</summary>
        Dictionary<string, object> BuildPackIndexOf()
        {
            var builtin = new Dictionary<string, Loaded>(StringComparer.Ordinal);
            foreach (var p in _kept)
                if (p.Source == "i18n") builtin[LangOf(p)] = p;
            var overlays = new Dictionary<string, Loaded>(StringComparer.Ordinal);
            foreach (var p in _kept)
                if (p.Supported && p.Source == "plugins" && builtin.ContainsKey(LangOf(p)))
                    overlays[LangOf(p)] = p;

            var entries = new List<object>();
            var owners = new List<Loaded>();
            foreach (var p in _kept)
            {
                if (!p.Supported) continue;
                if (overlays.TryGetValue(LangOf(p), out var overlay) && ReferenceEquals(overlay, p)) continue;
                entries.Add(Packs.PackIndexEntry(p.Manifest, KitShared.M(
                    "strings", p.Strings,
                    "files", p.Files.ToDictionary(kv => kv.Key, kv => (object)kv.Value.Url))));
                owners.Add(p);
            }
            for (int i = 0; i < entries.Count; i++)
            {
                if (!overlays.TryGetValue(LangOf(owners[i]), out var overlay)) continue;
                var files = (Dictionary<string, object>)((Dictionary<string, object>)entries[i])["files"];
                files["uiOverlay"] = overlay.Files["ui"].Url;
                if (overlay.Files.TryGetValue("data", out var data))
                    files[files.ContainsKey("data") ? "dataOverlay" : "data"] = data.Url;
            }
            return Packs.BuildPackIndex(entries, KitShared.M("app", _appVersion));
        }

        /// <summary>`refresh` 末尾的 requires 警告：依赖没装、或装了但版本不在范围内。</summary>
        void RequiresWarnings()
        {
            var byId = new Dictionary<string, Loaded>(StringComparer.Ordinal);
            foreach (var p in _kept) byId[p.Id] = p;
            foreach (var p in _kept)
            {
                if (!(p.Manifest.TryGetValue("requires", out var raw) && raw is Dictionary<string, object> requires)) continue;
                foreach (var kv in requires)
                {
                    byId.TryGetValue(kv.Key, out var dep);
                    string range = kv.Value as string ?? "";
                    string text;
                    if (dep == null) text = "requires \"" + kv.Key + "\" " + range + ", which is not installed";
                    else
                    {
                        var version = Wire.Str(dep.Manifest.TryGetValue("version", out var vv) ? vv : null);
                        if (Manifests.AppVersionMatches(range, version)) continue;
                        text = "requires \"" + kv.Key + "\" " + range + "; the installed one is "
                            + (version.Length > 0 ? version : "unversioned");
                    }
                    WarnLine(p.Where, text);
                }
            }
        }

        static string LangOf(Loaded p) => Wire.Str(p.Manifest.TryGetValue("lang", out var l) ? l : null);

        /// <summary>`pluginIndexEntry` 的输入：扫描器知道的那个插件 / 包（files 换成 URL）。</summary>
        static Dictionary<string, object> EntryOf(Loaded p)
        {
            var e = KitShared.M(
                "id", p.Id, "type", p.Type, "class", p.Class, "status", p.Status, "source", p.Source,
                "manifest", p.Manifest,
                "files", p.Files.ToDictionary(kv => kv.Key, kv => (object)kv.Value.Url));
            if (p.Bytes.HasValue) e["bytes"] = p.Bytes.Value;
            if (p.Count.HasValue) e["count"] = p.Count.Value;
            if (p.Ui != null) e["ui"] = p.Ui;
            if (p.Visual != null) e["visual"] = p.Visual;
            if (p.Script != null) e["script"] = p.Script;
            if (p.Disabled != null) e["disabled"] = p.Disabled;
            return e;
        }

        /// <summary>`servable(id, rel)`：只有**文件夹**条目（包 / lang 插件）清单点名的那个文件。</summary>
        public string Servable(string id, string rel)
        {
            lock (_gate)
            {
                RefreshLocked(false);
                var pack = _kept.FirstOrDefault(p => p.Supported && p.Folder && p.Id == id);
                if (pack == null) return null;
                return pack.Files.Values.FirstOrDefault(f => f.Rel == rel)?.Abs;
            }
        }

        static List<object> ListPluginFiles(string dir, out string truncated)
            => PluginFileWalk.List(dir, out truncated);

        /// <summary>`walkProblem`：遍历停在上限时的那句话。</summary>
        static string WalkProblemText(string truncated) => PluginFileWalk.ProblemText(truncated);

        static double? ToNumber(object v)
        {
            if (v is double d && !double.IsNaN(d) && !double.IsInfinity(d)) return d;
            if (v is int i) return i;
            return null;
        }

        /// <summary>`fileUrl`：`/packs/<id>/<rel>`，两段都按 `encodeURIComponent` 的字符集编码。</summary>
        static string FileUrl(string id, string rel)
            => "/packs/" + Encode(id) + "/" + string.Join("/", rel.Split('/').Select(Encode));

        /// <summary>`encodeURIComponent`：字母数字与 `-_.!~*'()` 之外一律百分号编码。</summary>
        static string Encode(string text)
        {
            const string safe = "-_.!~*'()";
            var sb = new StringBuilder();
            foreach (byte b in Encoding.UTF8.GetBytes(text))
            {
                char c = (char)b;
                if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || safe.IndexOf(c) >= 0)
                    sb.Append(c);
                else sb.Append('%').Append(b.ToString("X2"));
            }
            return sb.ToString();
        }

        /// <summary>跳过行的标签：`plugins/` 开头的条目属 `[plugins]`，其余 `[packs]`（JS 的 `tag`）。</summary>
        static string Tag(string where) => where.StartsWith("plugins/", StringComparison.Ordinal) ? "[plugins]" : "[packs]";

        void Skip(string where, string problems) => Skip(where, new List<string> { problems });
        void Skip(string where, string problems, List<object> issues) => Skip(where, new List<string> { problems }, issues);

        /// <summary>同一条跳过行只打一次（JS `refresh` 的 `tell`）；重扫后仍坏着的条目不会刷屏。</summary>
        void Skip(string where, List<string> problems, List<object> issues = null)
        {
            if (Capturing)
            {
                foreach (var p in problems) _capProblems.Add(p);
                if (issues != null)
                    foreach (var iRaw in issues)
                    {
                        _capIssues.Add(iRaw);
                        if (iRaw is Dictionary<string, object> issue && Equals(Wire.Get(issue, "level"), "warning"))
                            _capWarnings.Add(Wire.Str(Wire.Get(issue, "text")));
                    }
                return;
            }
            _skipped.Add(new SkipRecord
            {
                Where = where,
                Problems = problems,
                Issues = issues ?? new List<object>(),
            });
            string line = Tag(where) + " " + where + " skipped: " + string.Join("; ", problems);
            if (_told.Add(line)) Console.Error.WriteLine(line);
        }

        void WarnLine(string where, string warning)
        {
            if (Capturing) { _capWarnings.Add(warning); return; }
            _warningWheres.Add((where, warning));
            string line = Tag(where) + " " + where + ": " + warning;
            if (_told.Add(line)) Console.Error.WriteLine(line);
        }

        void Warn(string where, Dictionary<string, object> res, HashSet<string> suppressedPermissions = null)
        {
            // `res.issues` 带错误码（JS 的 `warnIssues`）；只有 `warnings` 时按原文打。
            if (res.TryGetValue("issues", out var rawIssues) && rawIssues is List<object> issues)
            {
                foreach (var iRaw in issues)
                {
                    if (!(iRaw is Dictionary<string, object> issue)) continue;
                    if (!Equals(Wire.Get(issue, "level"), "warning")) continue;
                    if (suppressedPermissions != null && Equals(Wire.Get(issue, "code"), "PLUGIN_PERMISSION_UNUSED"))
                    {
                        string permission = KitShared.Get(KitShared.Get(issue, "params"), "permission") as string;
                        if (permission != null && suppressedPermissions.Contains(permission)) continue;
                    }
                    if (Capturing)
                    {
                        if (!_capIssues.Contains(issue))
                        {
                            _capIssues.Add(issue);
                            _capWarnings.Add(Wire.Str(Wire.Get(issue, "text")));
                        }
                        continue;
                    }
                    WarnLine(where, Wire.Str(Wire.Get(issue, "text")));
                }
                return;
            }
            if (res.TryGetValue("warnings", out var raw) && raw is List<object> warnings)
                foreach (var w in warnings)
                    if (w is Dictionary<string, object> issue)
                        WarnLine(where, Wire.Str(Wire.Get(issue, "text")));
        }

        /// <summary>`${code} ${path}: ${message}`（跳过行里的一种问题）。</summary>
        static string ContentProblemText(Dictionary<string, object> p)
            => Wire.Str(Wire.Get(p, "code")) + " " + JsText(Wire.Get(p, "path")) + ": " + Wire.Str(Wire.Get(p, "message"));

        /// <summary>`registry.js readOffers`：清单 `parts.offers.files` 里的每个窗口，按清单顺序；只读数据。
        /// 返回可用的窗口（带 `cards`），没有声明时是 null；问题 / 告警按 JS 的同一行文本追加进两张表。</summary>
        List<object> ReadOffers(string pluginId, Dictionary<string, object> manifest, ContentData.Snapshot content,
            List<string> problems, List<string> warnings)
        {
            var rels = KitShared.Get(KitShared.Get(KitShared.Get(manifest, "parts"), "offers"), "files") as List<object>
                ?? new List<object>();
            if (rels.Count == 0) return null;
            const int perPlugin = 32;   // shared/plugins/limits.js PLUGIN_OFFERS_PER_PLUGIN
            if (rels.Count > perPlugin) problems.Add("more than " + perPlugin + " offers files");
            var offers = new List<object>();
            foreach (var relRaw in rels.Take(perPlugin))
            {
                if (!(relRaw is string rel)) continue;
                content.Documents.TryGetValue(rel, out var doc);
                var read = Offers.ReadOfferFile(doc, pluginId, rel);
                foreach (var pRaw in (List<object>)read["problems"])
                    if (pRaw is Dictionary<string, object> p)
                        problems.Add(rel + " " + JsText(Wire.Get(p, "path")) + ": " + Wire.Str(Wire.Get(p, "message")));
                foreach (var wRaw in (List<object>)read["warnings"])
                    if (wRaw is Dictionary<string, object> w)
                        warnings.Add(rel + " " + JsText(Wire.Get(w, "path")) + ": " + Wire.Str(Wire.Get(w, "message")));
                if (read["offer"] is Dictionary<string, object> offer)
                {
                    object poolDoc = null;
                    if (KitShared.Get(offer, "options") is Dictionary<string, object> options
                        && options.TryGetValue("source", out var src) && src is string srcRel)
                        content.Documents.TryGetValue(srcRel, out poolDoc);
                    var pool = Offers.ReadOfferCards(poolDoc, offer);
                    foreach (var pRaw in (List<object>)pool["problems"])
                        if (pRaw is Dictionary<string, object> p)
                            problems.Add(rel + ": " + Wire.Str(Wire.Get(p, "message")));
                    var copy = new Dictionary<string, object>(offer, StringComparer.Ordinal) { ["cards"] = pool["cards"] };
                    offers.Add(copy);
                }
            }
            var ids = offers.OfType<Dictionary<string, object>>()
                .Select(o => Wire.Str(Wire.Get(o, "id"))).ToList();
            if (ids.Distinct().Count() != ids.Count)
                problems.Add("\"id\" is the same in two offers files of this plugin (a window is named once)");
            if (problems.Count == 0)
                foreach (var pRaw in OfferData.OfferReferenceProblems(offers, manifest, content.Documents, _officialData))
                    if (pRaw is Dictionary<string, object> p)
                        problems.Add(Wire.Str(Wire.Get(p, "message")));
            return problems.Count > 0 ? null : offers;
        }

        static string JsText(object v) => v as string ?? (v == null ? "null" : v.ToString());

        /// <summary>`registry.js readOffers`（带码的那一份，工坊的严格检查用）：`{ offers, problems, warnings, issues }`。</summary>
        public Dictionary<string, object> ReadOffersForCheck(string pluginId, Dictionary<string, object> manifest,
            ContentData.Snapshot content)
        {
            var list = PluginErrors.NewIssueList();
            var rels = KitShared.Get(KitShared.Get(KitShared.Get(manifest, "parts"), "offers"), "files") as List<object>
                ?? new List<object>();
            if (rels.Count == 0)
                return KitShared.M("offers", null, "problems", list.problems, "warnings", list.warnings, "issues", list.issues);
            const int perPlugin = 32;   // shared/plugins/limits.js PLUGIN_OFFERS_PER_PLUGIN
            if (rels.Count > perPlugin)
                list.Problem("PLUGIN_OFFER_SHAPE", "more than " + perPlugin + " offers files",
                    KitShared.M("at", KitShared.L("offers")));
            var offers = new List<object>();
            foreach (var relRaw in rels.Take(perPlugin))
            {
                if (!(relRaw is string rel)) continue;
                content.Documents.TryGetValue(rel, out var doc);
                var read = Offers.ReadOfferFile(doc, pluginId, rel);
                foreach (var pRaw in (List<object>)read["problems"])
                    if (pRaw is Dictionary<string, object> p)
                        list.Problem(Wire.Str(Wire.Get(p, "code")),
                            rel + " " + JsText(Wire.Get(p, "path")) + ": " + Wire.Str(Wire.Get(p, "message")),
                            KitShared.M("file", rel, "where", Wire.Get(p, "path"), "detail", Wire.Get(p, "message")));
                foreach (var wRaw in (List<object>)read["warnings"])
                    if (wRaw is Dictionary<string, object> w)
                        list.Warning(Wire.Str(Wire.Get(w, "code")),
                            rel + " " + JsText(Wire.Get(w, "path")) + ": " + Wire.Str(Wire.Get(w, "message")),
                            KitShared.M("file", rel, "where", Wire.Get(w, "path"), "detail", Wire.Get(w, "message")));
                if (read["offer"] is Dictionary<string, object> offer)
                {
                    object poolDoc = null;
                    if (KitShared.Get(offer, "options") is Dictionary<string, object> options
                        && options.TryGetValue("source", out var src) && src is string srcRel)
                        content.Documents.TryGetValue(srcRel, out poolDoc);
                    var pool = Offers.ReadOfferCards(poolDoc, offer);
                    foreach (var pRaw in (List<object>)pool["problems"])
                        if (pRaw is Dictionary<string, object> p)
                            list.Problem(Wire.Str(Wire.Get(p, "code")),
                                rel + ": " + Wire.Str(Wire.Get(p, "message")),
                                KitShared.M("file", rel, "where", Wire.Get(p, "path"), "detail", Wire.Get(p, "message")));
                    var copy = new Dictionary<string, object>(offer, StringComparer.Ordinal) { ["cards"] = pool["cards"] };
                    offers.Add(copy);
                }
            }
            var ids = offers.OfType<Dictionary<string, object>>()
                .Select(o => Wire.Str(Wire.Get(o, "id"))).ToList();
            if (ids.Distinct().Count() != ids.Count)
                list.Problem("PLUGIN_OFFER_SHAPE",
                    "\"id\" is the same in two offers files of this plugin (a window is named once)",
                    KitShared.M("at", KitShared.L("offers")));
            if (list.problems.Count == 0)
                foreach (var pRaw in OfferData.OfferReferenceProblems(offers, manifest, content.Documents,
                    _officialData ?? new Dictionary<string, object>(StringComparer.Ordinal)))
                    if (pRaw is Dictionary<string, object> p)
                        list.Problem(Wire.Str(Wire.Get(p, "code")), Wire.Str(Wire.Get(p, "message")),
                            KitShared.M("where", Wire.Get(p, "path"), "detail", Wire.Get(p, "message")));
            return KitShared.M("offers", list.problems.Count == 0 ? offers : null,
                "problems", list.problems, "warnings", list.warnings, "issues", list.issues);
        }

        /// <summary>`readJson`：至多 8 MB 的 JSON；失败时 `error` 给同一条说明，`code` 给目录里的错误码。</summary>
        static object ReadJson(string abs, out string error, out string code)
        {
            error = null;
            code = "PLUGIN_JSON";
            FileInfo info;
            try
            {
                info = new FileInfo(abs);
                if (!info.Exists) { error = "not a file"; code = "PLUGIN_UNREADABLE"; return null; }
                if (info.Length > MaxJsonBytes) { error = "larger than " + (MaxJsonBytes >> 20) + " MB"; return null; }
            }
            catch (Exception) { error = "not a file"; code = "PLUGIN_UNREADABLE"; return null; }
            try { return Json.Parse(File.ReadAllText(abs)); }
            catch (FormatException e) { error = "not valid JSON (" + e.Message + ")"; return null; }
            catch (System.Text.Json.JsonException e) { error = "not valid JSON (" + e.Message + ")"; return null; }
            catch (Exception e) { error = e.GetType().Name; code = "PLUGIN_UNREADABLE"; return null; }
        }

        static bool IsUnder(string root, string path)
        {
            string rel;
            try { rel = Path.GetRelativePath(Path.GetFullPath(root), Path.GetFullPath(path)); }
            catch { return false; }
            return rel.Length > 0 && rel != "." && !rel.StartsWith("..", StringComparison.Ordinal) && !Path.IsPathRooted(rel);
        }
    }
}

