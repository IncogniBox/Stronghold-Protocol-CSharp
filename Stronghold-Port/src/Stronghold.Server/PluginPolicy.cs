using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/plugins/policy.js`：服主对插件的策略（DESIGN §34.6）——`plugins/config.json` 的 `rooms` / `default` /
    /// `allow` / `classes` / `limits.maxSets` / `allowIncompatible`，环境变量 `SP_PLUGINS` 覆盖 `rooms`，
    /// `SP_PLUGIN_SCRIPTS` 决定 script / trusted 类的缺省开关。
    ///
    /// 文件按大小 + mtime 在房间询问时重读（最多每秒一次）；坏字段保留缺省并在日志里点名一次。
    /// </summary>
    internal sealed class PluginPolicy
    {
        public sealed class Settings
        {
            public string Rooms = "host";
            public List<string> Default = new();
            public List<string> Allow = new() { "*" };
            public Dictionary<string, bool> Classes = new(StringComparer.Ordinal)
            {
                ["cosmetic"] = true, ["content"] = true,
            };
            public int MaxSets = ContentSets.DEFAULT_MAX_SETS;
            public bool AllowIncompatible;
        }

        public const string POLICY_FILE = "config.json";
        static readonly string[] ROOMS = { "host", "fixed", "off" };

        readonly string _file;
        readonly string _envPlugins;
        readonly string _envScripts;
        readonly HashSet<string> _told = new(StringComparer.Ordinal);
        string _sig;
        double _at = double.NegativeInfinity;
        Settings _current;

        public PluginPolicy(string appDir)
        {
            _file = Path.Combine(appDir, "plugins", POLICY_FILE);
            _envPlugins = Environment.GetEnvironmentVariable("SP_PLUGINS");
            _envScripts = Environment.GetEnvironmentVariable("SP_PLUGIN_SCRIPTS");
            _current = ReadPolicy(null);
        }

        /// <summary>现在的策略（最多每秒看一次文件）。</summary>
        public Settings Get()
        {
            double now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if (now - _at < 1000 && _sig != null) return _current;
            _at = now;
            FileInfo info = null;
            try { info = new FileInfo(_file); if (!info.Exists) info = null; } catch { info = null; }
            string sig = info != null ? info.Length + ":" + info.LastWriteTimeUtc.Ticks : "none";
            if (_sig != null && sig == _sig) return _current;
            _sig = sig;
            object json = null;
            var problems = new List<string>();
            if (info != null)
            {
                try { json = Json.Parse(File.ReadAllText(_file)); }
                catch (Exception e) { problems.Add("not JSON (" + e.Message + ")"); }
            }
            var settings = ReadPolicy(json, problems);
            _current = settings;
            foreach (var pr in problems)
            {
                string line = "[plugins] plugins/" + POLICY_FILE + ": " + pr;
                if (_told.Add(line)) Console.Error.WriteLine(line);
            }
            if (info != null || settings.Rooms != "host")
                Console.WriteLine("[plugins] policy: rooms " + settings.Rooms
                    + ", default [" + string.Join(", ", settings.Default) + "]"
                    + ", allow [" + string.Join(", ", settings.Allow) + "]"
                    + ", at most " + settings.MaxSets + " content sets"
                    + (settings.AllowIncompatible ? ", incompatible plugins allowed" : ""));
            return settings;
        }

        /// <summary>`policy.allows(id, cls)`：`rooms: off` 一律否；类没开否；`allow` 里没有也否。</summary>
        public bool Allows(string id, string cls)
        {
            var p = Get();
            if (p.Rooms == "off") return false;
            if (!p.Classes.TryGetValue(cls ?? "", out var on) || !on) return false;
            return p.Allow.Contains("*") || (id != null && p.Allow.Contains(id));
        }

        Settings ReadPolicy(object json, List<string> problems = null)
        {
            problems = problems ?? new List<string>();
            var p = new Settings();
            if (_envScripts == "trusted" || _envScripts == "trusted-force")
            {
                p.Classes["script"] = true;
                p.Classes["trusted"] = true;
            }
            else if (_envScripts == "sandbox") p.Classes["script"] = true;

            var o = json as Dictionary<string, object>;
            if (json != null && o == null) problems.Add("not a JSON object");
            o = o ?? new Dictionary<string, object>(StringComparer.Ordinal);
            if (o.TryGetValue("rooms", out var roomsRaw))
            {
                if (roomsRaw is string rooms && ROOMS.Contains(rooms)) p.Rooms = rooms;
                else problems.Add("\"rooms\" must be one of " + string.Join(", ", ROOMS));
            }
            if (o.TryGetValue("default", out var defaultRaw))
            {
                var list = defaultRaw as List<object>;
                if (list != null && list.Count <= 32 && list.All(x => x is string s && Manifests.IsPluginId(s)))
                {
                    p.Default = list.Select(x => (string)x).Distinct().ToList();
                }
                else problems.Add("\"default\" must be a list of plugin ids");
            }
            if (o.TryGetValue("allow", out var allowRaw))
            {
                var list = allowRaw as List<object>;
                if (list != null && list.All(x => Equals(x, "*") || x is string s && Manifests.IsPluginId(s)))
                    p.Allow = list.Select(x => (string)x).ToList();
                else problems.Add("\"allow\" must be [\"*\"] or a list of plugin ids");
            }
            if (o.TryGetValue("classes", out var classesRaw))
            {
                if (classesRaw is Dictionary<string, object> classes)
                {
                    foreach (var kv in classes)
                    {
                        if (kv.Value is bool on) p.Classes[kv.Key] = on;
                        else problems.Add("\"classes." + kv.Key + "\" must be true or false");
                    }
                }
                else problems.Add("\"classes\" must be { \"<class>\": true | false }");
            }
            if (o.TryGetValue("limits", out var limitsRaw))
            {
                var limits = limitsRaw as Dictionary<string, object>;
                object maxSets = limits != null && limits.TryGetValue("maxSets", out var v) ? v : null;
                if (maxSets == null) { /* 其它上限属于插件自己 */ }
                else if (maxSets is double n && !double.IsNaN(n) && !double.IsInfinity(n)
                    && n == Math.Floor(n) && n >= 0 && n <= 64) p.MaxSets = (int)n;
                else problems.Add("\"limits.maxSets\" must be an integer 0–64");
            }
            if (o.TryGetValue("allowIncompatible", out var allowIncompat))
            {
                if (allowIncompat is bool flag) p.AllowIncompatible = flag;
                else problems.Add("\"allowIncompatible\" must be true or false");
            }
            string env = (_envPlugins ?? "").Trim().ToLowerInvariant();
            if (env.Length > 0)
            {
                if (ROOMS.Contains(env)) p.Rooms = env;
                else problems.Add("SP_PLUGINS=" + env + " is not one of " + string.Join(", ", ROOMS));
            }
            return p;
        }
    }
}
