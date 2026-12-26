using System.Text.RegularExpressions;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/studio/targets.js`：工坊的目标选择器索引 —— 从这台安装的游戏数据与美术清单建一张表，作者打「德克萨斯」
    /// 而不必知道内部 id。只读：八个数据文件变了（大小 + mtime）就重建。
    /// </summary>
    internal static class StudioTargets
    {
        /// <summary>`targets.js TARGET_KINDS` 的键，按选择器的顺序。</summary>
        public static readonly string[] KindOrder =
        {
            "operator", "token", "enemy", "item", "bond", "band", "ui", "music", "sound",
        };

        static readonly string[] BgmKeys = { "lobby", "prep", "combat", "unite", "boss" };
        static readonly Dictionary<string, string> BgmWords = new(StringComparer.Ordinal)
        {
            ["lobby"] = "大厅音乐 lobby music",
            ["prep"] = "准备阶段音乐 preparation music",
            ["combat"] = "战斗音乐 battle music",
            ["unite"] = "联防音乐 joint defence music",
            ["boss"] = "最终攻势音乐 final assault music",
        };
        const string BossWords = "首领音乐 boss music";
        static readonly Dictionary<string, string> SoundWords = new(StringComparer.Ordinal)
        {
            ["ui"] = "界面音效 interface sound",
            ["battle"] = "战斗音效 battle sound",
        };

        /// <summary>索引读的数据文件（`data/&lt;name&gt;.json`）。</summary>
        static readonly string[] Files = { "chess", "tokens", "enemies", "items", "bonds", "bands", "backups", "assets" };

        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;
        static string Str(object v) => v is string s && s.Length > 0 ? s : null;
        static object Get(Dictionary<string, object> o, string k)
            => o != null && o.TryGetValue(k, out var v) ? v : null;

        /// <summary>JS 的真值：null / false / 0 / "" / NaN 是假，其余是真。</summary>
        static bool Truthy(object v)
        {
            switch (v)
            {
                case null: return false;
                case bool b: return b;
                case string s: return s.Length > 0;
                case double d: return !double.IsNaN(d) && d != 0;
                default: return true;
            }
        }

        /// <summary>`Iterable.prototype.join(' ')` 那一半：真值才留，`String(v)` 之后用空格连接。</summary>
        static string JoinTruthy(params object[] parts)
            => string.Join(" ", parts.Where(Truthy).Select(String));

        static string String(object v)
            => v switch
            {
                null => "",
                string s => s,
                bool b => b ? "true" : "false",
                double d => GameLogicShared.JsNum(d),
                _ => v.ToString(),
            };

        /// <summary>`targets.js buildTargets`：整张表（顺序就是原函数的顺序）。</summary>
        public static List<Dictionary<string, object>> Build(Dictionary<string, object> data, Dictionary<string, object> manifest)
        {
            var outp = new List<Dictionary<string, object>>();
            var seen = new HashSet<string>(StringComparer.Ordinal);

            void Add(Dictionary<string, object> t)
            {
                string key = t["kind"] + "|" + string.Join(".", ((List<object>)t["container"]).Cast<string>()) + "|" + t["key"];
                if (seen.Add(key)) outp.Add(t);
            }
            Dictionary<string, object> NewTarget(string kind, string key, string[] container, string name, string alt, string icon, string group = null)
            {
                var t = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["kind"] = kind,
                    ["key"] = key,
                    ["container"] = container.Cast<object>().ToList(),
                };
                if (group != null) t["group"] = group;
                t["name"] = name;
                t["alt"] = alt;
                t["icon"] = icon;
                return t;
            }

            var chars = Obj(Get(manifest, "chars"));
            string AvatarOf(string charId) => Str(Get(Obj(Get(chars, charId)), "avatar"));

            foreach (var c in (Obj(Get(data, "chess")) ?? new Dictionary<string, object>()).Values)
            {
                var chess = Obj(c);
                if (chess == null || Truthy(Get(chess, "isGolden")) || Truthy(Get(chess, "isHidden"))
                    || (Get(chess, "visible") is bool vis && !vis)
                    || Str(Get(chess, "charId")) == null || Str(Get(chess, "name")) == null) continue;
                string charId = Str(Get(chess, "charId"));
                Add(NewTarget("operator", charId, new[] { "chars" }, Str(Get(chess, "name")),
                    JoinTruthy(Get(chess, "appellation"), charId), AvatarOf(charId)));
            }
            foreach (var kv in Obj(Get(Obj(Get(data, "backups")), "units")) ?? new Dictionary<string, object>())
            {
                var u = Obj(kv.Value);
                if (u == null || Str(Get(u, "name")) == null) continue;
                string id = Str(Get(u, "charId")) ?? kv.Key;
                Add(NewTarget("operator", id, new[] { "chars" }, Str(Get(u, "name")),
                    JoinTruthy(Get(u, "appellation"), id), AvatarOf(id)));
            }

            var tokens = Obj(Get(manifest, "tokens"));
            string TokenIcon(string id)
                => Str(Get(Obj(Get(tokens, id)), "avatar"))
                    ?? AvatarOf(Str(Get(Obj(Get(tokens, id)), "owner")) ?? "");

            foreach (var src in new[] { Obj(Get(data, "tokens")), Obj(Get(Obj(Get(data, "backups")), "tokens")) })
            {
                foreach (var kv in src ?? new Dictionary<string, object>())
                {
                    var t = Obj(kv.Value);
                    if (t == null || Str(Get(t, "name")) == null) continue;
                    string key = Str(Get(t, "tokenId")) ?? kv.Key;
                    Add(NewTarget("token", key, new[] { "tokens" }, Str(Get(t, "name")),
                        JoinTruthy(Get(t, "appellation"), key), TokenIcon(key)));
                }
            }

            var enemyManifest = Obj(Get(manifest, "enemies"));
            foreach (var kv in Obj(Get(data, "enemies")) ?? new Dictionary<string, object>())
            {
                var e = Obj(kv.Value);
                if (e == null || Str(Get(e, "name")) == null) continue;
                string key = Str(Get(e, "key")) ?? kv.Key;
                Add(NewTarget("enemy", key, new[] { "enemies" }, Str(Get(e, "name")), key,
                    Str(Get(Obj(Get(enemyManifest, key)), "icon"))));
            }

            var itemManifest = Obj(Get(manifest, "items"));
            foreach (var v in (Obj(Get(data, "items")) ?? new Dictionary<string, object>()).Values)
            {
                var it = Obj(v);
                if (it == null || Truthy(Get(it, "isGolden")) || Str(Get(it, "name")) == null) continue;
                string iconId = Str(Get(it, "iconId")), trapId = Str(Get(it, "trapId"));
                string key = new[] { iconId, trapId }.FirstOrDefault(k => k != null && Get(itemManifest, k) != null)
                    ?? iconId ?? trapId;
                if (key == null) continue;
                Add(NewTarget("item", key, new[] { "items" }, Str(Get(it, "name")),
                    JoinTruthy(Get(it, "id"), key), Str(Get(itemManifest, key))));
            }

            var bondManifest = Obj(Get(manifest, "bonds"));
            foreach (var kv in Obj(Get(data, "bonds")) ?? new Dictionary<string, object>())
            {
                var b = Obj(kv.Value);
                if (b == null || Str(Get(b, "name")) == null) continue;
                string key = Str(Get(b, "bondId")) ?? kv.Key;
                Add(NewTarget("bond", key, new[] { "bonds" }, Str(Get(b, "name")), key, Str(Get(bondManifest, key))));
            }

            var bandManifest = Obj(Get(manifest, "bands"));
            foreach (var kv in Obj(Get(data, "bands")) ?? new Dictionary<string, object>())
            {
                var b = Obj(kv.Value);
                if (b == null || Str(Get(b, "name")) == null) continue;
                string key = Str(Get(b, "bandId")) ?? kv.Key;
                Add(NewTarget("band", key, new[] { "bands" }, Str(Get(b, "name")), key, Str(Get(bandManifest, key))));
            }

            var ui = Obj(Get(manifest, "ui"));
            foreach (var kv in ui ?? new Dictionary<string, object>())
            {
                if (kv.Value is string url) Add(NewTarget("ui", kv.Key, new[] { "ui" }, kv.Key, kv.Key, url));
            }

            var audio = Obj(Get(manifest, "audio"));
            var bgm = Obj(Get(audio, "bgm"));
            foreach (var key in BgmKeys)
            {
                if (Obj(Get(bgm, key)) == null) continue;
                Add(NewTarget("music", key, new[] { "audio", "bgm" }, key, BgmWords[key], null, "bgm"));
            }
            foreach (var key in (Obj(Get(audio, "bossBgm")) ?? new Dictionary<string, object>()).Keys)
                Add(NewTarget("music", key, new[] { "audio", "bossBgm" }, key, BossWords, null, "bossBgm"));
            var sfx = Obj(Get(audio, "sfx"));
            foreach (var group in new[] { "ui", "battle" })
            {
                foreach (var key in (Obj(Get(sfx, group)) ?? new Dictionary<string, object>()).Keys)
                    Add(NewTarget("sound", key, new[] { "audio", "sfx", group }, key, SoundWords[group], null, group));
            }
            return outp;
        }

        static readonly Regex NormStrip = new("[\\s·・]+", RegexOptions.Compiled);
        static string Norm(string s) => NormStrip.Replace(s.ToLowerInvariant(), "");

        /// <summary>`targets.js searchTargets`：先精确、再前缀、再包含、再别的名字 / 键；同档按 kinds 顺序、名字短、键。</summary>
        public static List<Dictionary<string, object>> Search(List<Dictionary<string, object>> targets, string q,
            IReadOnlyCollection<string> kinds, int limit)
        {
            string n = Norm(q ?? "");
            var scored = new List<(Dictionary<string, object> T, int Rank)>();
            foreach (var t in targets)
            {
                string kind = (string)t["kind"];
                if (kinds != null && !kinds.Contains(kind)) continue;
                string name = Norm((string)t["name"]);
                int rank;
                if (n.Length == 0) rank = 5;
                else if (name == n || Norm((string)t["key"]) == n) rank = 0;
                else if (name.StartsWith(n, StringComparison.Ordinal)) rank = 1;
                else if (name.Contains(n, StringComparison.Ordinal)) rank = 2;
                else if (Norm((string)t["alt"]).Contains(n, StringComparison.Ordinal)
                    || Norm((string)t["key"]).Contains(n, StringComparison.Ordinal)) rank = 3;
                else continue;
                scored.Add((t, rank));
            }
            scored.Sort((a, b) =>
            {
                if (a.Rank != b.Rank) return a.Rank.CompareTo(b.Rank);
                int ko = System.Array.IndexOf(KindOrder, (string)a.T["kind"])
                    .CompareTo(System.Array.IndexOf(KindOrder, (string)b.T["kind"]));
                if (ko != 0) return ko;
                int len = ((string)a.T["name"]).Length.CompareTo(((string)b.T["name"]).Length);
                if (len != 0) return len;
                return string.CompareOrdinal((string)a.T["key"], (string)b.T["key"]);
            });
            int take = Math.Max(1, limit);
            return scored.Take(Math.Min(take, scored.Count)).Select(x => x.T).ToList();
        }

        /// <summary>`targets.js createTargetIndex`：八个文件的大小 + mtime 变了就重读（加锁）。</summary>
        internal sealed class Index
        {
            readonly string _dataDir;
            readonly object _lock = new();
            string _sig;
            List<Dictionary<string, object>> _targets = new();
            Dictionary<string, object> _manifest;

            public Index(string dataDir) { _dataDir = dataDir; }

            public (List<Dictionary<string, object>> Targets, Dictionary<string, object> Manifest) Get()
            {
                string sig = string.Join("|", Files.Select(f =>
                {
                    try
                    {
                        var info = new FileInfo(Path.Combine(_dataDir, f + ".json"));
                        if (!info.Exists) return f + ":-";
                        return f + ":" + info.Length + ":"
                            + new DateTimeOffset(info.LastWriteTimeUtc).ToUnixTimeMilliseconds();
                    }
                    catch { return f + ":-"; }
                }));
                lock (_lock)
                {
                    if (sig == _sig) return (_targets, _manifest);
                    var data = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var f in Files)
                    {
                        try { data[f] = Json.Parse(File.ReadAllText(Path.Combine(_dataDir, f + ".json"))); }
                        catch { data[f] = null; }
                    }
                    _manifest = Obj(data["assets"]);
                    _targets = Build(data, _manifest);
                    _sig = sig;
                    return (_targets, _manifest);
                }
            }
        }

        /// <summary>`targets.js targetOf`：`&lt;kind&gt;:&lt;key&gt;`（或裸键）点名的那个目标。</summary>
        public static Dictionary<string, object> TargetOf(List<Dictionary<string, object>> targets, string spec)
        {
            string s = spec ?? "";
            int i = s.IndexOf(':');
            string kind = i > 0 && System.Array.IndexOf(KindOrder, s.Substring(0, i)) >= 0 ? s.Substring(0, i) : null;
            string key = kind != null ? s.Substring(i + 1) : s;
            return targets.FirstOrDefault(t => (string)t["key"] == key && (kind == null || (string)t["kind"] == kind));
        }

        /// <summary>`targets.js targetSpec`。</summary>
        public static string TargetSpec(Dictionary<string, object> t) => t["kind"] + ":" + t["key"];
    }
}
