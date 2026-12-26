using System.Text.RegularExpressions;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/studio/watch.js`：工坊在用时的热重载 —— 递归看 `plugins/`，事件去抖 300 ms，重扫注册表，
    /// 把状态有变化的插件 id 交给监听（`index.js` 的 `send(ids)` 再推给页面的 SSE）。
    /// 以点开头的文件 / 目录、以及 `_` 开头的文件夹（模板、移走的旧目录）不算变化。
    /// </summary>
    internal sealed class StudioWatcher : IDisposable
    {
        public const int DEBOUNCE_MS = 300;
        public const int WATCH_MAX_ENTRIES = 100000;

        readonly string _pluginsDir;
        readonly PackIndex _registry;
        readonly Action<List<string>> _onChange;
        readonly Action<string> _info;
        readonly Action<string> _warn;
        readonly int _debounceMs;
        readonly int _maxEntries;

        readonly object _gate = new();
        FileSystemWatcher _watcher;
        Timer _timer;
        Dictionary<string, string> _states;
        bool _started;
        bool _disposed;

        public StudioWatcher(string pluginsDir, PackIndex registry, Action<List<string>> onChange,
            Action<string> info = null, Action<string> warn = null, int debounceMs = DEBOUNCE_MS,
            int maxEntries = WATCH_MAX_ENTRIES)
        {
            _pluginsDir = pluginsDir;
            _registry = registry;
            _onChange = onChange ?? (_ => { });
            _info = info ?? (_ => { });
            _warn = warn ?? (_ => { });
            _debounceMs = debounceMs;
            _maxEntries = maxEntries;
        }

        public bool Active { get { lock (_gate) return _watcher != null; } }

        /// <summary>`watch.js treeWithin`：抽看文件夹树是否不超过 max 条（不跟随链接）。</summary>
        static bool TreeWithin(string dir, int max)
        {
            int left = max;
            bool Walk(string abs)
            {
                IEnumerable<string> entries;
                try { entries = Directory.EnumerateFileSystemEntries(abs); }
                catch (Exception) { return true; }
                var folders = new List<string>();
                try
                {
                    foreach (var path in entries)
                    {
                        if (--left < 0) return false;
                        FileAttributes attrs;
                        try { attrs = File.GetAttributes(path); } catch (Exception) { continue; }
                        if ((attrs & FileAttributes.ReparsePoint) != 0) continue;
                        if ((attrs & FileAttributes.Directory) != 0) folders.Add(path);
                    }
                }
                catch (Exception) { /* 读得到的部分 */ }
                foreach (var f in folders) if (!Walk(f)) return false;
                return true;
            }
            return Walk(dir);
        }

        /// <summary>`watch.js pluginStates`：每个插件的状态串（有变化 = 页面要刷新）。</summary>
        public static Dictionary<string, string> States(PackIndex registry)
        {
            var outp = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var p in registry.PluginList())
            {
                if (p.Source != "plugins") continue;
                string version = p.Manifest != null && p.Manifest.TryGetValue("version", out var v)
                    ? JsText(v) : "undefined";
                outp[p.Id] = "ok|" + version + "|" + p.Status + "|"
                    + HashOf(p.Visual, "hash") + "|" + HashOf(p.Ui, "vs") + "|"
                    + (p.Content?.Hash ?? "") + "|" + (p.Script != null && p.Script.TryGetValue("lockHash", out var lh) ? Nullish(lh) : "")
                    + "|" + (p.Bytes.HasValue ? GameLogicShared.JsNum(p.Bytes.Value) : "")
                    + "|" + (p.Count.HasValue ? GameLogicShared.JsNum(p.Count.Value) : "");
            }
            var report = registry.Report();
            if (report.TryGetValue("skipped", out var skRaw) && skRaw is List<object> skipped)
                foreach (var item in skipped)
                {
                    if (!(item is Dictionary<string, object> s)) continue;
                    string id = WhereId(Wire.Str(Wire.Get(s, "where")));
                    if (id == null) continue;
                    var problems = (Wire.Get(s, "problems") as List<object> ?? new List<object>())
                        .Select(Wire.Str).Where(x => x != null).ToList();
                    outp[id] = "skipped|" + string.Join("|", problems);
                }
            if (report.TryGetValue("warnings", out var wrRaw) && wrRaw is List<object> warnings)
                foreach (var item in warnings)
                {
                    if (!(item is Dictionary<string, object> w)) continue;
                    string id = WhereId(Wire.Str(Wire.Get(w, "where")));
                    if (id == null || !outp.ContainsKey(id)) continue;
                    outp[id] += "|w:" + (Wire.Str(Wire.Get(w, "warning")) ?? "");
                }
            return outp;
        }

        static readonly Regex WherePlugin = new("^plugins/([^/]+)/$", RegexOptions.Compiled);

        static string WhereId(string where)
        {
            var m = WherePlugin.Match(where ?? "");
            return m.Success ? m.Groups[1].Value : null;
        }

        static string JsText(object v)
            => v is string s ? s : v is double d ? GameLogicShared.JsNum(d)
                : v is bool b ? (b ? "true" : "false") : v == null ? "undefined" : v.ToString();

        static string Nullish(object v) => v == null ? "" : JsText(v);

        static string HashOf(Dictionary<string, object> d, string key)
            => d != null && d.TryGetValue(key, out var v) ? Nullish(v) : "";

        /// <summary>`watcher.start()`：幂等；能不能看（plugins/ 太大时只看自己的写）。</summary>
        public bool Start()
        {
            lock (_gate)
            {
                if (_started) return _watcher != null;
                _started = true;
                _states = States(_registry);
                try
                {
                    Directory.CreateDirectory(_pluginsDir);
                    if (!TreeWithin(_pluginsDir, _maxEntries))
                    {
                        _warn("[studio] " + _pluginsDir + " holds more than " + _maxEntries
                            + " entries: not watched (the studio's own changes still show at once)");
                        return false;
                    }
                    _watcher = new FileSystemWatcher(_pluginsDir)
                    {
                        IncludeSubdirectories = true,
                        NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName
                            | NotifyFilters.LastWrite | NotifyFilters.Size,
                        InternalBufferSize = 64 * 1024,
                    };
                    _watcher.Changed += OnEvent;
                    _watcher.Created += OnEvent;
                    _watcher.Deleted += OnEvent;
                    _watcher.Renamed += OnEvent;
                    _watcher.Error += (s, e) =>
                    {
                        _warn("[studio] watching " + _pluginsDir + " stopped: " + e.GetException()?.Message);
                        try { _watcher?.Dispose(); } catch (Exception) { /* 已关 */ }
                        _watcher = null;
                    };
                    _watcher.EnableRaisingEvents = true;
                    _info("[studio] watching " + _pluginsDir + " for changes (hot reload)");
                    return true;
                }
                catch (Exception e)
                {
                    _watcher = null;
                    _warn("[studio] cannot watch " + _pluginsDir + " (" + e.GetType().Name + "); changes show on the next page load");
                    return false;
                }
            }
        }

        void OnEvent(object sender, FileSystemEventArgs e)
        {
            string rel = (e.Name ?? "").Replace('\\', '/');
            if (rel.Length == 0) return;
            foreach (var seg in rel.Split('/'))
                if (seg.StartsWith(".", StringComparison.Ordinal) || seg.StartsWith("_", StringComparison.Ordinal)) return;
            lock (_gate)
            {
                if (_disposed) return;
                if (_timer == null) _timer = new Timer(_ => Rescan(), null, _debounceMs, Timeout.Infinite);
                else _timer.Change(_debounceMs, Timeout.Infinite);
            }
        }

        /// <summary>`watcher.rescan()`：立刻重读，返回状态变了的 id（排序；没有变化 = 空表）。</summary>
        public List<string> Rescan()
        {
            List<string> ids;
            lock (_gate)
            {
                _timer?.Change(Timeout.Infinite, Timeout.Infinite);
                var before = _states ?? States(_registry);
                _registry.NoteChanged();
                Dictionary<string, string> after;
                try { after = States(_registry); }
                catch (Exception e)
                {
                    _warn("[studio] rescan failed: " + e.Message);
                    after = States(_registry);
                }
                _states = after;
                ids = before.Keys.Union(after.Keys, StringComparer.Ordinal)
                    .Where(id => !before.TryGetValue(id, out var a) || !after.TryGetValue(id, out var b) || a != b)
                    .OrderBy(id => id, StringComparer.Ordinal).ToList();
            }
            if (ids.Count > 0)
            {
                try { _onChange(ids); }
                catch (Exception e) { _warn("[studio] change listener failed: " + e.Message); }
            }
            return ids;
        }

        public void Dispose()
        {
            lock (_gate)
            {
                _disposed = true;
                _timer?.Dispose();
                _timer = null;
                try { _watcher?.Dispose(); } catch (Exception) { /* 已关 */ }
                _watcher = null;
            }
        }
    }
}
