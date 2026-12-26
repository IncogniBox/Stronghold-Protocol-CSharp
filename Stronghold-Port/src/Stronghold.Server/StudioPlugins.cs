using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/studio/index.js` 的 `listPlugins()`：`GET /studio/api/plugins` 的那张表 —— `plugins/` 下每个插件文件夹
    /// （按 id 排序），各带名字 / 版本 / 类、注册表里的状态、与它的问题数 / 告警数 / 问题码。符号链接的文件夹也列出
    /// （只有 id 与注册表的说法，永不打开）。
    /// </summary>
    internal static class StudioPlugins
    {
        const string PluginManifest = "plugin.json";

        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;
        static object Get(Dictionary<string, object> o, string k)
            => o != null && o.TryGetValue(k, out var v) ? v : null;

        /// <summary>`files.js entries()`：`plugins/` 下名字是插件 id 的文件夹（真实目录）与符号链接，都按名字排序。</summary>
        static (List<string> Dirs, List<string> Links) Entries(string pluginsDir)
        {
            var dirs = new List<string>();
            var links = new List<string>();
            IEnumerable<string> names;
            try
            {
                names = Directory.EnumerateFileSystemEntries(pluginsDir)
                    .Select(Path.GetFileName)
                    .Where(n => Manifests.IsPluginId(n))
                    .OrderBy(n => n, StringComparer.Ordinal)
                    .ToList();
            }
            catch (Exception) { return (dirs, links); }
            foreach (var name in names)
            {
                string abs = Path.Combine(pluginsDir, name);
                try
                {
                    var attrs = File.GetAttributes(abs);
                    if ((attrs & FileAttributes.ReparsePoint) != 0) links.Add(name);
                    else if (Directory.Exists(abs)) dirs.Add(name);
                }
                catch (Exception) { /* 读不出来的条目跳过 */ }
            }
            return (dirs, links);
        }

        /// <summary>
        /// `listPlugins` 里逐个文件夹读的那三格：`plugin.json` → `readPluginManifest` → `manifest || draft` 的
        /// name / version / class；读不出来就按 id 列（name = id，version / class 为 null）。
        /// </summary>
        static (object Name, object Version, object Class) ManifestFacts(string dir, string id, string appVersion)
        {
            try
            {
                string abs = Path.Combine(dir, PluginManifest);
                var info = new FileInfo(abs);
                if (!info.Exists) return (id, null, null);
                // `files.stat` 不走链接
                if ((File.GetAttributes(abs) & FileAttributes.ReparsePoint) != 0) return (id, null, null);
                var raw = Json.Parse(File.ReadAllText(abs));
                var res = Manifests.ReadPluginManifest(raw, KitShared.M("id", id, "app", appVersion));
                var d = Obj(Get(res, "manifest")) ?? Obj(Get(res, "draft"));
                if (d == null) return (id, null, null);
                object name = d.ContainsKey("name") ? d["name"] : id;
                object version = d.ContainsKey("version") && Json.Truthy(d["version"]) ? d["version"] : null;
                object cls = d.ContainsKey("class") ? d["class"] : null;
                return (name, version, cls);
            }
            catch (Exception) { return (id, null, null); }
        }

        /// <summary>报告里这个文件夹的跳过条目（`find(w => w.where === folder)`）。</summary>
        static Dictionary<string, object> SkippedFor(List<object> skipped, string where)
        {
            foreach (var raw in skipped)
                if (Obj(raw) is Dictionary<string, object> entry && Equals(Get(entry, "where"), where)) return entry;
            return null;
        }

        static List<object> CodesOf(Dictionary<string, object> skipped)
        {
            var codes = new List<object>();
            if (skipped == null || !(Get(skipped, "issues") is List<object> issues)) return codes;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var raw in issues)
            {
                object code = Get(Obj(raw), "code");
                string key = code as string ?? "\u0000";
                if (seen.Add(key)) codes.Add(code);
            }
            return codes;
        }

        static int WarningsFor(List<object> warnings, string where)
        {
            int n = 0;
            foreach (var raw in warnings)
                if (Obj(raw) is Dictionary<string, object> w && Equals(Get(w, "where"), where)) n++;
            return n;
        }

        /// <summary>`listPlugins()`：整张表（按 id 排序）。</summary>
        public static List<object> List(PackIndex registry, string pluginsDir, string appVersion)
        {
            var report = registry.Report();
            var skipped = Get(report, "skipped") as List<object> ?? new List<object>();
            var warnings = Get(report, "warnings") as List<object> ?? new List<object>();
            var (dirs, links) = Entries(pluginsDir);
            var outp = new List<object>();

            foreach (var id in dirs)
            {
                string where = "plugins/" + id + "/";
                string dir = Path.Combine(pluginsDir, id);
                var (name, version, cls) = ManifestFacts(dir, id, appVersion);
                var entry = registry.Plugin(id);
                var skippedEntry = SkippedFor(skipped, where);
                bool loaded = entry != null && entry.Source == "plugins";
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = id,
                    ["name"] = name,
                    ["version"] = version,
                    ["class"] = cls,
                    ["status"] = loaded ? entry.Status : "skipped",
                    ["problems"] = skippedEntry != null && Get(skippedEntry, "problems") is List<object> ps ? ps.Count : 0,
                    ["warnings"] = WarningsFor(warnings, where),
                    ["codes"] = CodesOf(skippedEntry),
                });
            }

            foreach (var id in links)
            {
                string where = "plugins/" + id + "/";
                var entry = registry.Plugin(id);
                var skippedEntry = SkippedFor(skipped, where);
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = id,
                    ["name"] = id,
                    ["version"] = null,
                    ["class"] = null,
                    ["linked"] = true,
                    ["status"] = entry != null && entry.Source == "plugins" ? entry.Status : "skipped",
                    ["problems"] = skippedEntry != null && Get(skippedEntry, "problems") is List<object> ps ? ps.Count : 0,
                    ["warnings"] = 0,
                    ["codes"] = CodesOf(skippedEntry),
                });
            }

            outp.Sort((a, b) => string.CompareOrdinal(
                (string)Obj(a)["id"], (string)Obj(b)["id"]));
            return outp;
        }
    }
}
