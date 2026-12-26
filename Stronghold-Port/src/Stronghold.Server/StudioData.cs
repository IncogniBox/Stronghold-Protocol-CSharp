using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/plugins/identity.js gameplayDataFiles` + `server/studio/gameData.js readStudioData`：工坊读的是这台安装
    /// 的官方数据表（顶层 `data/*.json`，去掉表现数据），不是进程里正在用的那份。
    /// </summary>
    internal static class StudioData
    {
        /// <summary>`identity.js PRESENTATION_DATA`：不算游戏数据的四个文件。</summary>
        static readonly string[] Presentation = { "assets", "local-assets", "local-fx", "emotes" };

        /// <summary>`gameplayDataFiles`：顶层的 `*.json`（名字去掉 `.json`），按名字排序。</summary>
        public static List<(string Name, string Abs)> Files(string dataDir)
        {
            var outp = new List<(string, string)>();
            string[] entries;
            try { entries = Directory.GetFiles(dataDir); }
            catch (Exception) { return outp; }
            foreach (var abs in entries)
            {
                string file = Path.GetFileName(abs);
                if (!file.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) continue;
                string name = file.Substring(0, file.Length - ".json".Length);
                if (Array.IndexOf(Presentation, name) >= 0) continue;
                outp.Add((name, abs));
            }
            outp.Sort((a, b) => string.CompareOrdinal(a.Item1, b.Item1));
            return outp;
        }

        /// <summary>`readStudioData`：`Object.fromEntries(gameplayDataFiles(...).map(f => [f.name, JSON.parse(...)]))`。</summary>
        public static Dictionary<string, object> Read(string dataDir)
        {
            var data = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var (name, abs) in Files(dataDir)) data[name] = Json.Parse(File.ReadAllText(abs));
            return data;
        }
    }

    /// <summary>
    /// `server/studio/trialOptions.js`：试玩的选项 —— 普通干员与普通波次（发行包里另加 golden 语料）。
    /// 结果按 dataDir 缓存一次（原版 `if (cached && cachedDir === dataDir) return cached`）。
    /// </summary>
    internal static class StudioTrialOptions
    {
        static readonly object Lock = new();
        static string _cachedDir;
        static Dictionary<string, object> _cached;

        static object Get(Dictionary<string, object> o, string k)
            => o != null && o.TryGetValue(k, out var v) ? v : null;

        public static Dictionary<string, object> Get(string appDir)
        {
            string dataDir = Path.Combine(appDir, "data");
            lock (Lock)
            {
                if (_cached != null && _cachedDir == dataDir) return _cached;
                var data = StudioData.Read(dataDir);
                var golden = new List<object>();
                // 源码检出带 golden 对战语料；没有 tools/test 的发行包跳过这一组。
                if (File.Exists(Path.Combine(appDir, "tools", "golden.mjs")))
                {
                    foreach (var family in new[] { "roster", "bonds", "fields", "standins", "diy" })
                    {
                        try
                        {
                            var doc = Json.Parse(File.ReadAllText(Path.Combine(appDir, "test", "golden", family + ".json")))
                                as Dictionary<string, object>;
                            var scenarios = Get(doc, "scenarios") as Dictionary<string, object>;
                            if (scenarios == null) continue;
                            foreach (var id in scenarios.Keys)
                                golden.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                                {
                                    ["id"] = "golden:" + family + ":" + id,
                                    ["name"] = family + " / " + id,
                                });
                        }
                        catch (Exception) { /* 发行包里没有语料 */ }
                    }
                }

                var operators = new List<object>();
                foreach (var v in (Get(data, "chess") as Dictionary<string, object> ?? new Dictionary<string, object>()).Values)
                {
                    var r = v as Dictionary<string, object>;
                    if (r == null || Json.Truthy(Get(r, "isGolden")) || Json.Truthy(Get(r, "isDiy"))
                        || Json.Truthy(Get(r, "isHidden"))) continue;
                    var o = new Dictionary<string, object>(StringComparer.Ordinal);
                    if (r.TryGetValue("chessId", out var cid)) o["id"] = cid;
                    if (r.TryGetValue("name", out var nm)) o["name"] = nm;
                    operators.Add(o);
                }

                var waves = new List<object>();
                foreach (var kv in Get(data, "waves") as Dictionary<string, object> ?? new Dictionary<string, object>())
                {
                    var w = kv.Value as Dictionary<string, object>;
                    if (w == null || !Equals(Get(w, "kind"), "normal")) continue;
                    object name = Get(w, "name");
                    waves.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["id"] = kv.Key,
                        ["name"] = Json.Truthy(name) ? name : kv.Key,
                    });
                }

                _cachedDir = dataDir;
                _cached = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["operators"] = operators,
                    ["waves"] = waves,
                    ["golden"] = golden,
                };
                return _cached;
            }
        }
    }
}
