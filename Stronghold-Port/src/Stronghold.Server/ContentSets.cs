using System;
using System.Collections.Generic;
using System.Linq;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/plugins/contentSets.js`：这台服务器的内容集（P1c）——一层按 `cs16` 记住的、被房间持有的不可变集合，
    /// 以及它们的 `/cs/` 文件、合并数据、自选干员与模式。构建器是 C1（`ContentSetBuilder`）。
    /// </summary>
    internal sealed class ContentSets
    {
        /// <summary>没有房间持有时还留多久的集合数（`MAX_KEPT`）。[ASSUMED]</summary>
        public const int MAX_KEPT = 8;
        /// <summary>有玩法插件的房间同时可持有的集合数（`plugins/config.json limits.maxSets`）。[ASSUMED]</summary>
        public const int DEFAULT_MAX_SETS = 4;
        const int MEMO_MAX = 32;

        readonly ContentSetBuilder _build;
        readonly PackIndex _registry;
        readonly Func<int> _maxSets;
        readonly int _maxKept;
        /// <summary>cs16 → 集合，最近使用的在最后。</summary>
        readonly Dictionary<string, ContentSet> _sets = new(StringComparer.Ordinal);
        readonly List<string> _setOrder = new();
        /// <summary>cs16 → 持有它的房间数。</summary>
        readonly Dictionary<string, int> _held = new(StringComparer.Ordinal);
        readonly HashSet<string> _stale = new(StringComparer.Ordinal);
        readonly List<Action<string, List<string>>> _staleListeners = new();
        /// <summary>memoKey → cs16（最近使用的在最后）。</summary>
        readonly Dictionary<string, string> _memo = new(StringComparer.Ordinal);
        readonly List<string> _memoOrder = new();
        readonly Action _offScan;
        int _builds;

        public ContentSets(ContentSetBuilder build, PackIndex registry,
            Func<int> maxSets = null, int maxKept = MAX_KEPT)
        {
            _build = build;
            _registry = registry;
            _maxSets = maxSets ?? (() => DEFAULT_MAX_SETS);
            _maxKept = maxKept;
            _offScan = registry.OnScan(() =>
            {
                foreach (var key in _setOrder.ToList())
                {
                    if (!_sets.TryGetValue(key, out var set) || !_held.ContainsKey(key) || _stale.Contains(key)) continue;
                    var changed = new List<string>();
                    foreach (var pRaw in set.Plugins)
                    {
                        string id = Wire.Str(Wire.Get(pRaw as Dictionary<string, object>, "id"));
                        var now = _registry.Plugin(id);
                        if (now == null || now.Status != "loaded" || now.Content == null
                            || !Equals(now.Content.Hash, Wire.Get(pRaw as Dictionary<string, object>, "hash")))
                            changed.Add(id);
                    }
                    if (changed.Count == 0) continue;
                    _stale.Add(key);
                    foreach (var fn in _staleListeners.ToList())
                        try { fn(set.Cs, changed); }
                        catch (Exception e) { Console.Error.WriteLine("[plugins] content stale listener failed " + e.Message); }
                }
            });
        }

        public void Close() { _offScan?.Invoke(); _staleListeners.Clear(); }
        public Action OnStale(Action<string, List<string>> fn) { _staleListeners.Add(fn); return () => _staleListeners.Remove(fn); }

        /// <summary>每个插件按构建器读到的设置（未声明的键丢掉、坏值用缺省）。</summary>
        Dictionary<string, object> Normalized(List<string> ids, Dictionary<string, object> settings)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var id in ids)
            {
                var p = _registry.Plugin(id);
                var defs = p != null ? Wire.Get(p.Manifest, "settings") as Dictionary<string, object> : null;
                var input = settings != null && settings.TryGetValue(id, out var own) ? own as Dictionary<string, object> : null;
                var s = Patch.NormalizeSettings(defs, input);
                if (s.Count > 0) outp[id] = s;
            }
            return outp;
        }

        /// <summary>一次构建由什么决定：每个插件的清单与内容文件哈希（按顺序），配它规范化后的设置。</summary>
        string MemoKey(List<string> ids, Dictionary<string, object> norm, string version)
        {
            var parts = new List<object>();
            if (!string.IsNullOrEmpty(version) && version != OfficialVersions.DefaultVersion) parts.Add(version);
            foreach (var id in ids)
            {
                var p = _registry.Plugin(id);
                if (p == null || p.Content == null || p.Content.Hash == null) return null;
                var manifest = p.Manifest != null
                    ? new Dictionary<string, object>(p.Manifest, StringComparer.Ordinal) : null;
                manifest?.Remove("notices");
                parts.Add(new List<object>
                {
                    id, p.Content.Hash, null, p.Status, manifest,
                    norm.TryGetValue(id, out var s) ? s : null,
                });
            }
            try { return JsJson.Stringify(parts); }
            catch { return null; }
        }

        void Remember(string mk, string key)
        {
            _memo.Remove(mk);
            _memo[mk] = key;
            _memoOrder.Remove(mk);
            _memoOrder.Add(mk);
            while (_memoOrder.Count > MEMO_MAX)
            {
                string oldest = _memoOrder[0];
                _memoOrder.RemoveAt(0);
                if (!_memo.TryGetValue(oldest, out var cs16) || !_held.ContainsKey(cs16) || !_sets.ContainsKey(cs16))
                    _memo.Remove(oldest);
            }
        }

        void Keep(string key, ContentSet set)
        {
            if (_sets.Remove(key)) _setOrder.Remove(key);
            _sets[key] = set;
            _setOrder.Add(key);
            int free = _setOrder.Count(k => !_held.ContainsKey(k));
            for (int i = 0; i < _setOrder.Count && free > _maxKept;)
            {
                string k = _setOrder[i];
                if (k == key || _held.ContainsKey(k)) { i++; continue; }
                _setOrder.RemoveAt(i);
                _sets.Remove(k);
                _stale.Remove(k);
                free--;
            }
        }

        /// <summary>
        /// `resolve(ids, { settings, replacing })`：同一批插件（同一状态、同一设置）不重复构建；达到上限时在构建任何东西
        /// 之前就用 PLUGIN_BUSY 拒绝（房间已经持有的集合是免费的）。
        /// </summary>
        public Dictionary<string, object> Resolve(List<string> ids, Dictionary<string, object> settings = null,
            string replacing = null, string version = null)
        {
            ids = ids ?? new List<string>();
            settings = settings ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var norm = Normalized(ids, settings);
            string mk = MemoKey(ids, norm, version);
            ContentSet remembered = null;
            if (mk != null && _memo.TryGetValue(mk, out var memoCs) && _sets.TryGetValue(memoCs, out var memoSet)) remembered = memoSet;
            int limit = Math.Max(0, _maxSets());
            int freed = replacing != null && Identity.IsContentHash(replacing)
                && _held.TryGetValue(Identity.CsUrlPart(replacing), out var n) && n == 1 ? 1 : 0;
            bool full = _held.Count - freed >= limit;
            Dictionary<string, object> Busy() => KitShared.M("error", "PLUGIN_BUSY", "detail",
                _held.Count + " content sets in use (limit " + limit + ")");

            var set = remembered;
            if (set == null)
            {
                if (full) return Busy();
                _builds++;
                var selected = ids.Select(id => norm.TryGetValue(id, out var s)
                    ? (object)KitShared.M("id", id, "settings", s) : id).ToList();
                ContentBuild built;
                try { built = _build.Build(selected, false, null, version); }
                catch (Exception e)
                {
                    Console.Error.WriteLine("[plugins] content set failed to build " + e.Message);
                    return KitShared.M("error", "INTERNAL", "detail", "the content set failed to build");
                }
                if (built.Set == null)
                {
                    var list = built.Problems;
                    string why = list.Count > 0
                        ? string.Join("; ", list.Take(4).Select(ProblemText))
                        : "no content set";
                    Console.Error.WriteLine("[plugins] content set of " + string.Join(", ", ids) + " refused: " + why);
                    // 加载顺序的问题保留自己的码（PLUGIN_DEPENDENCY / PLUGIN_CONFLICT）；其余数据问题是这个服务器造不出的集合。
                    string code = list.Select(p => Wire.Str(Wire.Get(p as Dictionary<string, object>, "code")))
                        .FirstOrDefault(c => c != null && (c.StartsWith("PLUGIN_", StringComparison.Ordinal)
                            || c == "VERSION_UNSUPPORTED"));
                    return KitShared.M("error", code ?? "PLUGIN_BLOCKED", "detail",
                        why.Length > 200 ? why.Substring(0, 200) : why);
                }
                set = built.Set;
            }
            string key = Identity.CsUrlPart(set.Cs);
            if (!_held.ContainsKey(key) && full) return Busy();
            Keep(key, set);
            if (mk != null && remembered == null) Remember(mk, key);
            return KitShared.M("ok", true, "set", set);
        }

        static string ProblemText(object p)
            => p is Dictionary<string, object> d
                ? (Wire.Str(Wire.Get(d, "code")) ?? "PLUGIN")
                    + (Wire.Get(d, "plugin") != null ? " " + Wire.Str(Wire.Get(d, "plugin")) : "")
                    + " " + (Wire.Str(Wire.Get(d, "path")) ?? "")
                    + ": " + (Wire.Str(Wire.Get(d, "message")) ?? "")
                : Convert.ToString(p);

        ContentSet ByCs(string cs)
            => Identity.IsContentHash(cs) && _sets.TryGetValue(Identity.CsUrlPart(cs), out var set) && set.Cs == cs ? set : null;

        /// <summary>一个房间开始使用 `cs`：每个持有者释放之前永不丢弃。</summary>
        public void Hold(string cs)
        {
            if (!Identity.IsContentHash(cs)) return;
            string k = Identity.CsUrlPart(cs);
            _held[k] = (_held.TryGetValue(k, out var n) ? n : 0) + 1;
        }

        public void Release(string cs)
        {
            if (!Identity.IsContentHash(cs)) return;
            string k = Identity.CsUrlPart(cs);
            int n = (_held.TryGetValue(k, out var held) ? held : 0) - 1;
            if (n > 0) _held[k] = n;
            else { _held.Remove(k); _stale.Remove(k); }
        }

        public ContentSet Get(string cs) => ByCs(cs);
        public Dictionary<string, object> DataOf(string cs) => ByCs(cs)?.Data;
        public List<object> KittedOf(string cs) => ByCs(cs)?.Kitted;
        public List<object> ModesOf(string cs) => ByCs(cs)?.Modes ?? new List<object>();

        /// <summary>`/cs/&lt;cs16&gt;/&lt;rel&gt;` 送出的一个文件（`index.json`、`data/…`、`i18n/…`、`bounds/…`）。</summary>
        public (byte[] body, string sha256, string type)? File(string cs16, string rel)
        {
            if (!_sets.TryGetValue(cs16, out var set)) return null;
            if (!set.Served.TryGetValue(rel, out var body)) return null;
            string type = rel.StartsWith("scripts/", StringComparison.Ordinal) && rel.IndexOf('/', "scripts/".Length) > 0
                ? "text/javascript; charset=utf-8" : "application/json; charset=utf-8";
            return (body, rel == "index.json" ? null : Sha256.Sha256Hex(body), type);
        }

        /// <summary>集合每个数据文件的真实送出字节（比赛宿主按 hashInput 的键名取）。</summary>
        public Dictionary<string, byte[]> DataBytes(string cs)
        {
            var set = ByCs(cs);
            if (set == null) return null;
            var outp = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            var names = set.HashInput.TryGetValue("data", out var d) && d is Dictionary<string, object> dm
                ? dm.Keys.ToList() : new List<string>();
            foreach (var name in names)
            {
                if (set.Served.TryGetValue("data/" + name + ".json", out var body)) outp[name] = body;
                else Console.Error.WriteLine("[plugins] content set " + cs.Substring(0, 8) + " serves no data/" + name + ".json");
            }
            return outp;
        }

        public int InUse => _held.Count;
        public Dictionary<string, object> Stats() => KitShared.M("sets", (double)_sets.Count, "held", (double)_held.Count, "builds", (double)_builds);
    }
}
