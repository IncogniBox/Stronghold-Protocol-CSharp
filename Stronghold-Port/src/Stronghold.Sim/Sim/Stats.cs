// Stronghold.Sim / Stats.cs
//
// 逐行移植自 public/js/ui/stats.js 的**记录侧**：本地对局历史（`sp.pref.stats`）的记录形状 —— 内容集 / 视觉集、
// 去重 id（fnv1a）、单行与整条记录的严格归一化、版本迁移链、压缩、存储预算、以及聚合要用的取行 / 计入判定。
// 存储读写（loadStats / saveStats / 导入导出）留给下一批；本文件只碰内存里的信封。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>`{ v, records }` 信封（v 保留原值：新版本数据原样返回时可能是任意 JSON 值）。</summary>
    public sealed class StatsEnvelope
    {
        public object v;
        public List<object> records = new List<object>();
        /// <summary>数据由更新的版本写过：SaveStats 不得覆盖（loadStats 会带上它）。</summary>
        public bool newer;

        public Dictionary<string, object> ToDict()
            => new Dictionary<string, object>(StringComparer.Ordinal) { ["v"] = v, ["records"] = records };
    }

    /// <summary>`migrateStats` 的结果。</summary>
    public sealed class StatsMigration
    {
        public StatsEnvelope stats;
        public bool changed;
        public bool newer;
        public double dropped;
    }

    /// <summary>`highestBondRecord` 的 peak（记录 / 自己那一行 / 那条盟约）。</summary>
    public sealed class BondPeak
    {
        public Dictionary<string, object> record;
        public Dictionary<string, object> player;
        public Dictionary<string, object> bond;
    }

    public static class Stats
    {
        public const double STATS_VERSION = 3;
        public const string STATS_PREF_KEY = "stats";
        public const double MAX_RECORDS = 1000;
        public const double FULL_KEEP = 30;
        public const double MAX_CHARS = 800000;
        public const double IMPORT_MAX_CHARS = 8000000;

        public const string FULL_KEY = "sp.pref.stats";
        public const string DAMAGED_KEY = "sp.pref.stats.damaged";

        // 单条记录的上界（导入文件是外来数据：任何一行都不能无界增长）
        const int MAX_PLAYERS = 6;
        const int MAX_LINEUP = 12;
        const int MAX_ITEMS = 4;
        const int MAX_BONDS = 24;
        const int MAX_STAT_KEYS = 24;
        const int MAX_NAME = 24;

        static readonly string[] COMPACT_FRAME =
        {
            "id", "v", "t", "end", "victory", "roundsPassed", "lastRound", "hiddenReached", "hiddenCleared", "reason",
            "modeId", "difficulty", "roomMode", "durationMs", "selfId", "vs", "content", "version", "test", "testActions",
        };

        static readonly string[] SELF_STATS =
        {
            "dmgDealt", "kills", "bossDamage", "activatedLayers", "merges", "itemsEquipped", "gold", "perfectRounds",
            "refreshes", "leaks", "lpLost",
        };

        public static StatsEnvelope EmptyStats() => new StatsEnvelope { v = STATS_VERSION, records = new List<object>() };

        // ---- JS 小工具 ----

        static bool IsObj(object v) => v is Dictionary<string, object>;

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>JS 的 Number(v)（null → NaN）。</summary>
        static double JsNumber(object v)
        {
            if (v == null) return double.NaN;
            if (v is bool b) return b ? 1 : 0;
            if (v is double d) return d;
            if (v is string s)
            {
                if (s.Trim().Length == 0) return 0;
                return double.TryParse(s, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var p) ? p : double.NaN;
            }
            if (v is List<object> l)
            {
                if (l.Count == 0) return 0;
                if (l.Count == 1) return JsNumber(l[0]);
                return double.NaN;
            }
            return double.NaN;
        }

        static bool IsFinite(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d);

        /// <summary>JS 的 `Number.isInteger`。</summary>
        static bool IsInteger(object v)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;

        /// <summary>`int(v, d)`：有限数四舍五入（Math.round），否则 d。</summary>
        static double IntOf(object v, double d)
            => IsFinite(v) ? Math.Floor((double)v + 0.5) : d;

        /// <summary>`num(v)`：有限数原样，否则 null。</summary>
        static object NumOf(object v) => IsFinite(v) ? v : null;

        static bool BoolOf(object v, bool d = false) => v is bool b ? b : d;

        /// <summary>`str(v, max)`：非空字符串截到 max，否则 null。</summary>
        static string StrOf(object v, int max = 64)
            => v is string s && s.Length > 0 ? (s.Length > max ? s.Substring(0, max) : s) : null;

        /// <summary>`vsOf`：64 位小写十六进制的视觉集哈希，否则 null。</summary>
        static string VsOf(object v)
        {
            if (!(v is string s) || s.Length != 64) return null;
            foreach (char ch in s) if (!((ch >= '0' && ch <= '9') || (ch >= 'a' && ch <= 'f'))) return null;
            return s;
        }

        // ---- 内容集 ----

        /// <summary>记录命名的内容集（`{ cs, plugins: ['id@version' …] }`），原版对局 → null。</summary>
        public static Dictionary<string, object> ContentOf(object c)
        {
            if (!IsObj(c)) return null;
            var o = (Dictionary<string, object>)c;
            if (Equals(Get(o, "vanilla"), true) || VsOf(Get(o, "cs")) == null) return null;
            var list = new List<object>();
            var rawPlugins = Get(o, "plugins") as List<object> ?? new List<object>();
            foreach (var p in rawPlugins)
            {
                string item = null;
                if (p is string ps) item = ps;
                else if (IsObj(p))
                {
                    var pd = (Dictionary<string, object>)p;
                    if (pd.TryGetValue("id", out var id) && id is string ids)
                        item = ids + "@" + (Get(pd, "version") is string ver ? ver : "?");
                }
                if (item != null && item.Length <= 80) list.Add(item);
            }
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["cs"] = Get(o, "cs"),
                ["plugins"] = list.Count > 32 ? list.GetRange(0, 32) : list,
            };
        }

        /// <summary>这条记录的对局是否跑了玩法插件（非官方）。</summary>
        public static bool IsModdedRecord(object rec)
            => IsObj(rec) && Get((Dictionary<string, object>)rec, "content") != null;

        /// <summary>`versionOf(v)`：登记过的、不是第二期下半的官方版本 id，否则 null。</summary>
        public static string VersionOf(object v)
            => v is string s && s != VersionRegistry.DEFAULT_VERSION && VersionRegistry.VersionById(s) != null ? s : null;

        /// <summary>`recordVersion(rec)`：这条记录打的官方版本（没有 = 第二期下半）。</summary>
        public static string RecordVersion(object rec)
            => VersionOf(Get(rec as Dictionary<string, object>, "version")) ?? VersionRegistry.DEFAULT_VERSION;

        /// <summary>`recordsOfVersion(records, version)`：某个官方版本的记录（'all' / null = 全部）。</summary>
        public static List<object> RecordsOfVersion(List<object> records, string version)
        {
            var list = records ?? new List<object>();
            if (string.IsNullOrEmpty(version) || version == "all") return list;
            return list.Where(r => RecordVersion(r) == version).ToList();
        }

        /// <summary>`recordsOfSeason(records, season)`：某一期（版本的 season）的记录（null = 全部）。</summary>
        public static List<object> RecordsOfSeason(List<object> records, string season)
        {
            var list = records ?? new List<object>();
            if (string.IsNullOrEmpty(season)) return list;
            return list.Where(r =>
                (VersionRegistry.VersionById(RecordVersion(r))?.season ?? VersionRegistry.DEFAULT_VERSION) == season).ToList();
        }

        // ---- fnv1a / 去重 id ----

        /// <summary>FNV-1a 32 位，十六进制（跨会话稳定即可，不需要加密）。</summary>
        public static string Fnv1a(string s)
        {
            uint h = 0x811c9dc5u;
            foreach (char ch in s)
            {
                h ^= ch;
                h = unchecked(h + ((h << 1) + (h << 4) + (h << 7) + (h << 8) + (h << 24)));
            }
            return h.ToString("x8", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>记录的去重 id：seed + 时长 + 模式 + 回合 + 结果 + 我是谁（重放的 m.result 命中同一个 id）。</summary>
        public static string RecordId(object res, string myId)
        {
            var r = IsObj(res) ? (Dictionary<string, object>)res : new Dictionary<string, object>(StringComparer.Ordinal);
            object Part(string k) => r.TryGetValue(k, out var v) && v != null ? v : null;
            string Js(object v) => v == null ? "-" : v is double d ? GameLogicShared.JsNum(d)
                : v is string s ? s : v is bool b ? (b ? "true" : "false") : "";
            var parts = new List<string>
            {
                Js(Part("seed")), Js(Part("durationMs")), Js(Part("modeId")), Js(Part("roundsPassed")),
                JsonTruthy(Part("victory")) ? "1" : "0", myId ?? "-",
            };
            if (Equals(Get(r, "test"), true)) parts.Add("test");
            return "r1." + Fnv1a(string.Join("|", parts));
        }

        static bool JsonTruthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is string s) return s.Length > 0;
            return true;
        }

        // ---- 归一化 ----

        /// <summary>只复制统计块里的有限数字键（本版本不认识的数字键也保留，最多 24 个）。</summary>
        public static Dictionary<string, object> NormalizeStatBlock(object raw)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (!IsObj(raw)) return outp;
            int n = 0;
            foreach (var kv in (Dictionary<string, object>)raw)
            {
                if (!IsFinite(kv.Value) || kv.Key.Length > 32) continue;
                outp[kv.Key] = kv.Value;
                if (++n >= MAX_STAT_KEYS) break;
            }
            return outp;
        }

        /// <summary>归一化一个玩家行：已知字段补默认 / 加上界，未知字段丢弃。</summary>
        public static Dictionary<string, object> NormalizePlayerRow(object raw, bool quit = false)
        {
            var p = IsObj(raw) ? (Dictionary<string, object>)raw : new Dictionary<string, object>(StringComparer.Ordinal);
            object title = null;
            if (Get(p, "title") is Dictionary<string, object> tr && StrOf(Get(tr, "id")) is string tid)
                title = new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = tid };

            var lineup = new List<object>();
            var rawLineup = Get(p, "lineup") as List<object> ?? new List<object>();
            foreach (var uRaw in rawLineup.Where(IsObj).Take(MAX_LINEUP))
            {
                var u = (Dictionary<string, object>)uRaw;
                var e = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = StrOf(Get(u, "id")) ?? "",
                    ["golden"] = BoolOf(Get(u, "golden")),
                    ["tier"] = IntOf(Get(u, "tier"), 0),
                };
                var items = new List<object>();
                var rawItems = Get(u, "items") as List<object>;
                foreach (var i in rawItems ?? new List<object>())
                    if (i is string item && item.Length > 0 && items.Count < MAX_ITEMS)
                        items.Add(item.Length > 64 ? item.Substring(0, 64) : item);
                e["items"] = items;
                if (Get(u, "kind") as string == "token") e["kind"] = "token";
                if (Get(u, "diy") is Dictionary<string, object> diy && StrOf(Get(diy, "charId")) is string charId)
                    e["diy"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["charId"] = charId,
                        ["skillIndex"] = IsInteger(Get(diy, "skillIndex")) ? Get(diy, "skillIndex") : 0.0,
                        ["uniEquipId"] = StrOf(Get(diy, "uniEquipId")),
                    };
                if (StrOf(Get(u, "standInFor")) is string standInFor) e["standInFor"] = standInFor;
                if (((string)e["id"]).Length > 0) lineup.Add(e);
            }

            var bonds = new List<object>();
            var rawBonds = Get(p, "bonds") as List<object> ?? new List<object>();
            foreach (var bRaw in rawBonds.Where(IsObj).Take(MAX_BONDS))
            {
                var b = (Dictionary<string, object>)bRaw;
                string bondId = StrOf(Get(b, "bondId")) ?? StrOf(Get(b, "id")) ?? "";
                if (bondId.Length == 0) continue;
                bonds.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["bondId"] = bondId,
                    ["layers"] = IntOf(Get(b, "layers"), 0),
                    ["active"] = BoolOf(Get(b, "active")),
                });
            }

            var row = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["playerId"] = StrOf(Get(p, "playerId")) ?? "",
                ["seat"] = IntOf(Get(p, "seat"), 0),
                ["name"] = StrOf(Get(p, "name"), MAX_NAME) ?? "",
                ["isBot"] = BoolOf(Get(p, "isBot")),
                ["left"] = BoolOf(Get(p, "left")),
                ["alive"] = BoolOf(Get(p, "alive"), true),
                ["victory"] = BoolOf(Get(p, "victory")),
                ["roundsPassed"] = quit ? NumOf(Get(p, "roundsPassed")) : IntOf(Get(p, "roundsPassed"), 0),
            };
            if (IsInteger(Get(p, "creditedKills")) && (double)Get(p, "creditedKills") >= 0
                && (double)Get(p, "creditedKills") <= 1e9)
                row["creditedKills"] = Get(p, "creditedKills");
            row["eliminatedRound"] = NumOf(Get(p, "eliminatedRound"));
            row["lp"] = NumOf(Get(p, "lp"));
            row["bandId"] = StrOf(Get(p, "bandId"));
            row["title"] = title;
            row["trophies"] = IntOf(Get(p, "trophies"), 0);
            row["reward"] = IntOf(Get(p, "reward"), 0);
            row["lineup"] = lineup;
            row["bonds"] = bonds;
            if (Get(p, "usedBondIds") is List<object>)
                row["usedBondIds"] = UsedBondIdsOf(p).Cast<object>().ToList();
            row["stats"] = NormalizeStatBlock(Get(p, "stats"));
            return row;
        }

        /// <summary>归一化一条对局记录；没有可用玩家行 → null。</summary>
        public static Dictionary<string, object> NormalizeRecord(object raw)
        {
            var r = IsObj(raw) ? (Dictionary<string, object>)raw : new Dictionary<string, object>(StringComparer.Ordinal);
            if (!(Get(r, "players") is List<object> rawPlayers)) return null;
            bool quit = Get(r, "end") as string == "quit";
            var players = rawPlayers.Where(IsObj).Take(MAX_PLAYERS)
                .Select(x => (object)NormalizePlayerRow(x, quit)).ToList();
            if (players.Count == 0) return null;

            var rec = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = StrOf(Get(r, "id")),
                ["v"] = STATS_VERSION,
                ["t"] = IntOf(Get(r, "t"), 0),
                ["end"] = quit ? "quit" : "settled",
                ["victory"] = BoolOf(Get(r, "victory")),
                ["roundsPassed"] = quit ? NumOf(Get(r, "roundsPassed")) : IntOf(Get(r, "roundsPassed"), 0),
                ["lastRound"] = NumOf(Get(r, "lastRound")),
                ["hiddenReached"] = BoolOf(Get(r, "hiddenReached")),
                ["hiddenCleared"] = BoolOf(Get(r, "hiddenCleared")),
                ["reason"] = StrOf(Get(r, "reason"), 32),
                ["modeId"] = StrOf(Get(r, "modeId")),
                ["difficulty"] = StrOf(Get(r, "difficulty"), 24),
                ["stageId"] = StrOf(Get(r, "stageId")),
                ["bossId"] = StrOf(Get(r, "bossId")),
                ["hiddenBossId"] = StrOf(Get(r, "hiddenBossId")),
                ["seed"] = NumOf(Get(r, "seed")),
                ["durationMs"] = NumOf(Get(r, "durationMs")),
                ["teamLp"] = NumOf(Get(r, "teamLp")),
                ["roomMode"] = Get(r, "roomMode") as string == "solo" || Get(r, "roomMode") as string == "coop"
                    ? Get(r, "roomMode") : null,
                ["selfId"] = StrOf(Get(r, "selfId")),
                ["vs"] = VsOf(Get(r, "vs")),
                ["content"] = ContentOf(Get(r, "content")),
                ["players"] = players,
            };
            // 这条记录打的官方版本（登记过且非默认才写）
            string ver = VersionOf(Get(r, "version"));
            if (ver != null) rec["version"] = ver;
            if (Equals(Get(r, "test"), true)) rec["test"] = true;
            if (Equals(Get(rec, "test"), true) && IsInteger(Get(r, "testActions"))
                && (double)Get(r, "testActions") >= 0 && (double)Get(r, "testActions") <= 1e6)
                rec["testActions"] = Get(r, "testActions");
            if (Equals(Get(r, "compact"), true)) rec["compact"] = true;
            if (rec["id"] == null)
            {
                // 手工记录没有 id：按内容算一个（vs / content 不参与）
                var copy = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in rec)
                {
                    if (kv.Key == "vs" || kv.Key == "content" || kv.Key == "version") continue;
                    copy[kv.Key] = kv.Value;
                }
                rec["id"] = "c." + Fnv1a(JsJson.Stringify(copy));
            }
            return rec;
        }

        // ---- 迁移 ----

        static Dictionary<string, object> MigrateStep1(Dictionary<string, object> stats)
        {
            var outp = new List<object>();
            foreach (var r in Get(stats, "records") as List<object> ?? new List<object>())
            {
                if (IsObj(r))
                {
                    var copy = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var kv in (Dictionary<string, object>)r) copy[kv.Key] = kv.Value;
                    copy["content"] = null;
                    outp.Add(copy);
                }
                else outp.Add(r);
            }
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["v"] = 2.0, ["records"] = outp };
        }

        /// <summary>把任意存储 / 导入信封带到当前版本（新版本数据原样返回）。</summary>
        public static StatsMigration MigrateStats(object raw)
        {
            if (!IsObj(raw) || !(Get((Dictionary<string, object>)raw, "records") is List<object> rawRecords))
                return new StatsMigration { stats = EmptyStats(), changed = false, newer = false, dropped = 0 };
            var r = (Dictionary<string, object>)raw;
            double rawV = Get(r, "v") == null ? 0 : JsNumber(Get(r, "v"));
            if (rawV > STATS_VERSION)
                return new StatsMigration
                {
                    stats = new StatsEnvelope { v = Get(r, "v"), records = rawRecords },
                    changed = false, newer = true, dropped = 0,
                };
            double v = IsFinite(Get(r, "v")) ? (double)Get(r, "v") : 0;
            var records = rawRecords;
            bool changed = v != STATS_VERSION;
            while (v < STATS_VERSION)
            {
                if (v == 1)
                    records = MigrateStep1(new Dictionary<string, object>(StringComparer.Ordinal)
                    { ["v"] = v, ["records"] = records })["records"] as List<object>;
                // 2 → 3（0.3.2）：记录带官方版本 `version`；没有的就是第二期下半，不需要改写
                v++;
            }

            var normalized = new List<Dictionary<string, object>>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var row in records)
            {
                var rec = NormalizeRecord(row);
                if (rec == null || Equals(Get(rec, "test"), true)) continue;
                string id = (string)rec["id"];
                if (id == null || seen.Contains(id)) continue;
                seen.Add(id);
                normalized.Add(rec);
            }
            normalized.Sort(NewestFirst);
            var kept = normalized.Take((int)MAX_RECORDS).ToList();
            double dropped = records.Count - kept.Count;
            for (int i = 0; i < kept.Count && !changed; i++)
                if (i >= records.Count || !IsObj(records[i]) || !Equals(Get(kept[i], "id"), Get((Dictionary<string, object>)records[i], "id")))
                    changed = true;
            if (dropped > 0) changed = true;

            return new StatsMigration
            {
                stats = new StatsEnvelope { v = STATS_VERSION, records = kept.Cast<object>().ToList() },
                changed = changed, newer = false, dropped = dropped,
            };
        }

        /// <summary>存储顺序：新的在前（先时间，再 id）。</summary>
        static int NewestFirst(Dictionary<string, object> a, Dictionary<string, object> b)
        {
            double at = Get(a, "t") is double ta ? ta : 0;
            double bt = Get(b, "t") is double tb ? tb : 0;
            double diff = bt - at;
            if (!double.IsNaN(diff) && diff != 0) return diff > 0 ? 1 : -1;
            string aid = Get(a, "id") as string ?? "";
            string bid = Get(b, "id") as string ?? "";
            return string.CompareOrdinal(aid, bid);
        }

        // ---- 压缩 / 预算 ----

        /// <summary>记录的紧凑形式：帧 + 自己那一行（没有阵容 / 盟约 / 名字），幂等。</summary>
        public static Dictionary<string, object> CompactRecord(Dictionary<string, object> rec)
        {
            var self = SelfRowOf(rec);
            var usedBondIds = UsedBondIdsOf(self);
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var k in COMPACT_FRAME)
                if (Get(rec, k) != null) outp[k] = Get(rec, k);
            outp["compact"] = true;
            var players = new List<object>();
            if (self != null)
            {
                var row = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["playerId"] = Get(self, "playerId"),
                    ["seat"] = Get(self, "seat"),
                    ["alive"] = Get(self, "alive"),
                    ["victory"] = Get(self, "victory"),
                    ["roundsPassed"] = Get(self, "roundsPassed"),
                    ["eliminatedRound"] = Get(self, "eliminatedRound"),
                    ["bandId"] = Get(self, "bandId"),
                    ["title"] = Get(self, "title"),
                    ["left"] = Get(self, "left"),
                    ["stats"] = Get(self, "stats"),
                    ["trophies"] = Get(self, "trophies"),
                    ["reward"] = Get(self, "reward"),
                };
                if (usedBondIds.Count > 0) row["usedBondIds"] = usedBondIds.Cast<object>().ToList();
                if (Get(self, "creditedKills") != null) row["creditedKills"] = Get(self, "creditedKills");
                players.Add(row);
            }
            outp["players"] = players;
            return outp;
        }

        /// <summary>进存储的内容：最新 FULL_KEEP 与最高盟约层那一条原样，其余压缩，再按字符预算丢最旧的。</summary>
        public static List<object> FitToBudget(List<object> records, double maxChars = MAX_CHARS)
        {
            var kept = new List<object>();
            double used = 40; // 信封本身
            var head = records.Take((int)MAX_RECORDS).ToList();
            var peak = HighestBondRecord(head);
            string peakId = peak?.record != null ? Get(peak.record, "id") as string : null;
            for (int i = 0; i < head.Count; i++)
            {
                var r = head[i] as Dictionary<string, object>;
                if (r == null) continue;
                object rec = i < FULL_KEEP || (peakId != null && Equals(Get(r, "id"), peakId))
                    ? r : CompactRecord(r);
                double n = JsJson.Stringify(rec).Length + 1;
                if (kept.Count > 0 && used + n > maxChars) break;
                used += n;
                kept.Add(rec);
            }
            return kept;
        }

        /// <summary>自己那一行里层数最高的生效盟约（只在不退出、未压缩、非测试的记录里找）。</summary>
        public static BondPeak HighestBondRecord(List<object> records)
        {
            BondPeak best = null;
            foreach (var raw in records)
            {
                if (!(raw is Dictionary<string, object> record)) continue;
                if (Get(record, "end") as string == "quit" || Equals(Get(record, "compact"), true)
                    || Equals(Get(record, "test"), true)) continue;
                var player = SelfRowOf(record);
                foreach (var bRaw in Get(player, "bonds") as List<object> ?? new List<object>())
                {
                    if (!(bRaw is Dictionary<string, object> bond)) continue;
                    if (!Equals(Get(bond, "active"), true) || !IsFinite(Get(bond, "layers"))
                        || (double)Get(bond, "layers") <= 0) continue;
                    double layers = (double)Get(bond, "layers");
                    if (best == null || layers > (double)Get(best.bond, "layers"))
                        best = new BondPeak { record = record, player = player, bond = bond };
                }
            }
            return best;
        }

        // ---- 聚合用的取行 ----

        /// <summary>记录里「我」那一行：selfId，否则唯一真人，否则 0 号座。</summary>
        public static Dictionary<string, object> SelfRowOf(Dictionary<string, object> rec)
        {
            var ps = rec != null && rec.TryGetValue("players", out var raw) && raw is List<object> l
                ? l.Where(IsObj).Select(x => (Dictionary<string, object>)x).ToList()
                : new List<Dictionary<string, object>>();
            string selfId = Get(rec, "selfId") as string;
            var hit = ps.FirstOrDefault(p => (Get(p, "playerId") as string) != null && (Get(p, "playerId") as string) == selfId);
            if (hit != null) return hit;
            hit = ps.FirstOrDefault(p => !JsonTruthy(Get(p, "isBot")));
            return hit ?? (ps.Count > 0 ? ps[0] : null);
        }

        /// <summary>这条记录里玩家通过的回合数（自己那一行优先，否则队伍的；不知道 → 0）。</summary>
        public static double RoundsOf(Dictionary<string, object> rec)
        {
            var self = SelfRowOf(rec);
            object v = self != null && IsFinite(Get(self, "roundsPassed")) ? Get(self, "roundsPassed") : Get(rec, "roundsPassed");
            return IsFinite(v) ? (double)v : 0;
        }

        /// <summary>这条记录是否进入聚合：结算记录总是进入；退出记录要打完过至少一场战斗。</summary>
        public static bool CountsTowardStats(object rec)
        {
            if (!IsObj(rec)) return false;
            var r = (Dictionary<string, object>)rec;
            if (Equals(Get(r, "test"), true)) return false;
            if (Get(r, "end") as string != "quit") return true;
            var self = SelfRowOf(r);
            if (self == null) return false;
            return Equals(Get(self, "alive"), false)
                || (IsFinite(Get(self, "roundsPassed")) && (double)Get(self, "roundsPassed") >= 1);
        }

        /// <summary>生效的结算盟约 id：自己去重、每条截 64、最多 24 条。</summary>
        public static List<string> UsedBondIdsOf(Dictionary<string, object> player)
        {
            List<object> ids;
            if (player != null && player.TryGetValue("usedBondIds", out var rawIds) && rawIds is List<object> list)
                ids = list;
            else
            {
                ids = new List<object>();
                foreach (var bRaw in Get(player, "bonds") as List<object> ?? new List<object>())
                    if (bRaw is Dictionary<string, object> b && Get(b, "active") != null && Equals(Get(b, "active"), true))
                        ids.Add(Get(b, "bondId"));
            }
            var outp = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var idRaw in ids)
            {
                if (!(idRaw is string id) || id.Length == 0) continue;
                string cut = id.Length > 64 ? id.Substring(0, 64) : id;
                if (seen.Add(cut)) outp.Add(cut);
                if (outp.Count >= MAX_BONDS) break;
            }
            return outp;
        }

        /// <summary>房间形态（'solo' | 'coop'），按 constants.js modeIdFor 的命名规则。</summary>
        public static string RoomModeOf(object modeId, object roomMode)
        {
            if (roomMode as string == "solo" || roomMode as string == "coop") return (string)roomMode;
            if (!(modeId is string m)) return null;
            if (m.Contains("_single_")) return "solo";
            if (m.Contains("_multi_")) return "coop";
            return null;
        }

        // ==== 存储 / 记录流程 / 聚合（第二批） ============================================================

        /// <summary>宿主注入的存储口（localStorage 等价物）；缺项按 JS 的可选链处理。</summary>
        public sealed class StatsStorage
        {
            public Func<string, string> getItem;
            public Action<string, string> setItem;
            public Action<string> removeItem;
        }

        /// <summary>`importStats` 的坏文件 / 新版本错误（JS 抛带 code 的 Error）。</summary>
        public sealed class StatsException : Exception
        {
            public readonly string Code;
            public StatsException(string code) : base(code) { Code = code; }
        }

        /// <summary>`loadStats` 的结果。</summary>
        public sealed class StatsLoad
        {
            public StatsEnvelope stats;
            public bool newer;
            public double dropped;
            public bool damaged;

            public Dictionary<string, object> ToDict() => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["v"] = stats.v, ["records"] = stats.records,
                ["newer"] = newer, ["dropped"] = dropped, ["damaged"] = damaged,
            };
        }

        /// <summary>`appendRecord` 的结果。</summary>
        public sealed class StatsAppend
        {
            public StatsEnvelope stats;
            public bool added;
        }

        /// <summary>`importStats` 的结果。</summary>
        public sealed class StatsImport
        {
            public StatsEnvelope stats;
            public double added, skipped, dropped;
            public string name;
        }

        /// <summary>`m.quit` / 结算共用的上下文。</summary>
        public sealed class StatsCtx
        {
            public string myId, roomMode, vs;
            public object content;
            /// <summary>`ctx.version`：这条记录打的官方版本（null / 第二期下半：不写）。</summary>
            public string version;
            public double? now;
            public LiveMatch live;
        }

        /// <summary>`createLiveMatch()` 的追踪器。</summary>
        public sealed class LiveMatch
        {
            public bool active, test, sawStart;
            public double startedAt;
            public double? aliveRound;

            public Dictionary<string, object> ToDict() => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["active"] = active, ["test"] = test, ["startedAt"] = startedAt,
                ["sawStart"] = sawStart, ["aliveRound"] = aliveRound,
            };
        }

        /// <summary>模块自己的追踪器（installStatsRecorder 喂它，recordQuit 读它）。</summary>
        public static readonly LiveMatch Live = new LiveMatch();

        static double NowMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        static Dictionary<string, object> StateNode(Dictionary<string, object> d, string key)
            => Get(d, key) is Dictionary<string, object> o ? o : null;

        // ---- 读 / 写 ----

        /// <summary>读 + 迁移持久化的信封；旧形状会自愈写回，坏值挪到 `.damaged`。</summary>
        public static StatsLoad LoadStats(StatsStorage storage)
        {
            string raw = null;
            try { raw = storage?.getItem?.Invoke(FULL_KEY); } catch { raw = null; }
            if (raw == null)
                return new StatsLoad { stats = EmptyStats(), newer = false, dropped = 0, damaged = false };
            object parsed = null;
            try { parsed = Json.Parse(raw); } catch { parsed = null; }
            if (!IsObj(parsed) || !(Get((Dictionary<string, object>)parsed, "records") is List<object>))
            {
                try
                {
                    storage?.setItem?.Invoke(DAMAGED_KEY, raw);
                    storage?.removeItem?.Invoke(FULL_KEY);
                }
                catch { /* 写不进去就留在原地 */ }
                return new StatsLoad { stats = EmptyStats(), newer = false, dropped = 0, damaged = true };
            }
            var m = MigrateStats(parsed);
            if (!m.newer && m.changed) SaveStats(m.stats, storage);
            m.stats.newer = m.newer;
            return new StatsLoad { stats = m.stats, newer = m.newer, dropped = m.dropped, damaged = false };
        }

        /// <summary>写回信封：先压缩裁预算；浏览器拒绝（配额）时把历史减半再试。</summary>
        public static bool SaveStats(StatsEnvelope stats, StatsStorage storage)
        {
            if (stats == null || stats.newer) return false;
            var recs = FitToBudget(stats.records.Where(r => !(r is Dictionary<string, object> d) || !Equals(Get(d, "test"), true)).ToList());
            while (true)
            {
                try
                {
                    if (storage == null || storage.setItem == null) return false;
                    storage.setItem(FULL_KEY, JsJson.Stringify(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["v"] = STATS_VERSION, ["records"] = recs,
                    }));
                    return true;
                }
                catch { /* 配额或存储被禁用 —— 缩小再试 */ }
                if (recs.Count <= 8) return false;
                recs = recs.Take((int)Math.Max(8, Math.Ceiling(recs.Count / 2.0))).ToList();
            }
        }

        // ---- 单条记录 ----

        /// <summary>结算记录反推成 m.result 形状的载荷；退出 / 压缩记录 → null。</summary>
        public static Dictionary<string, object> RecordToResult(Dictionary<string, object> rec)
        {
            var r = NormalizeRecord(rec);
            if (r == null || Get(r, "end") as string == "quit" || Equals(Get(r, "compact"), true)) return null;
            var res = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["victory"] = Get(r, "victory"),
                ["roundsPassed"] = Get(r, "roundsPassed"),
                ["hiddenReached"] = Get(r, "hiddenReached"),
                ["hiddenCleared"] = Get(r, "hiddenCleared"),
                ["reason"] = Get(r, "reason"),
                ["modeId"] = Get(r, "modeId"),
                ["difficulty"] = Get(r, "difficulty"),
                ["bossId"] = Get(r, "bossId"),
                ["hiddenBossId"] = Get(r, "hiddenBossId"),
                ["seed"] = Get(r, "seed"),
                ["durationMs"] = Get(r, "durationMs"),
                ["teamLp"] = Get(r, "teamLp"),
                ["players"] = Get(r, "players"),
            };
            if (IsFinite(Get(r, "lastRound"))) res["lastRound"] = Get(r, "lastRound");
            if (Equals(Get(r, "test"), true)) res["test"] = true;
            if (IsInteger(Get(r, "testActions"))) res["testActions"] = Get(r, "testActions");
            return res;
        }

        /// <summary>追加一条记录：同 id（重放）丢弃，新的在前，最多 MAX_RECORDS。</summary>
        public static StatsAppend AppendRecord(StatsEnvelope stats, Dictionary<string, object> record)
        {
            if (record == null || Equals(Get(record, "test"), true) || !JsonTruthy(Get(record, "id")))
                return new StatsAppend { stats = stats, added = false };
            if (stats.records.OfType<Dictionary<string, object>>().Any(r => Equals(Get(r, "id"), Get(record, "id"))))
                return new StatsAppend { stats = stats, added = false };
            var records = new List<object> { record };
            records.AddRange(stats.records);
            return new StatsAppend
            {
                stats = new StatsEnvelope { v = STATS_VERSION, records = records.Take((int)MAX_RECORDS).ToList() },
                added = true,
            };
        }

        /// <summary>结算记录构造（不是我参与的对局 / 测试对局 / 没有玩家 → null）。</summary>
        public static Dictionary<string, object> BuildRecord(object res, StatsCtx ctx = null)
        {
            ctx = ctx ?? new StatsCtx();
            var r = IsObj(res) ? (Dictionary<string, object>)res : new Dictionary<string, object>(StringComparer.Ordinal);
            if (Equals(Get(r, "test"), true) || !(Get(r, "players") is List<object> players) || players.Count == 0)
                return null;
            string myId = StrOf(ctx.myId);
            var selfRow = players.OfType<Dictionary<string, object>>()
                .FirstOrDefault(p => Equals(Get(p, "playerId"), myId));
            if (selfRow == null) return null; // 观战者：不是我的对局
            return NormalizeRecord(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["v"] = STATS_VERSION,
                ["t"] = IntOf(ctx.now, 0),
                ["id"] = RecordId(r, myId),
                ["end"] = "settled",
                ["victory"] = BoolOf(Get(r, "victory")),
                ["roundsPassed"] = IntOf(Get(r, "roundsPassed"), 0),
                ["lastRound"] = NumOf(Get(r, "lastRound")),
                ["hiddenReached"] = BoolOf(Get(r, "hiddenReached")),
                ["hiddenCleared"] = BoolOf(Get(r, "hiddenCleared")),
                ["reason"] = StrOf(Get(r, "reason")),
                ["modeId"] = StrOf(Get(r, "modeId")),
                ["difficulty"] = StrOf(Get(r, "difficulty")),
                ["stageId"] = StrOf(Get(r, "stageId")),
                ["bossId"] = StrOf(Get(r, "bossId")),
                ["hiddenBossId"] = StrOf(Get(r, "hiddenBossId")),
                ["seed"] = NumOf(Get(r, "seed")),
                ["durationMs"] = NumOf(Get(r, "durationMs")),
                ["teamLp"] = NumOf(Get(r, "teamLp")),
                ["roomMode"] = RoomModeOf(StrOf(Get(r, "modeId")), ctx.roomMode),
                ["selfId"] = myId,
                ["vs"] = VsOf(ctx.vs),
                ["content"] = ContentOf(ctx.content),
                ["version"] = ctx.version,
                ["players"] = players,
            });
        }

        /// <summary>喂追踪器一个 app 状态（每次 store 变化都调）。</summary>
        public static LiveMatch ObserveMatch(LiveMatch live, Dictionary<string, object> state, double? now = null)
        {
            var match = StateNode(state, "match");
            var pub = StateNode(match, "public");
            string phase = Get(pub, "phase") as string;
            bool inMatch = pub != null && JsonTruthy(Get(pub, "phase"))
                && phase != Phase.LOBBY && phase != Phase.RESULT && !JsonTruthy(Get(match, "result"));
            if (!inMatch)
            {
                live.active = false;
                if (pub == null && !Equals(Get(StateNode(state, "room"), "test"), true)) live.test = false;
                return live;
            }
            double round = NumOrZero(Get(pub, "round"));
            if (!live.active)
            {
                live.active = true;
                live.startedAt = now ?? NowMs();
                live.sawStart = round <= 1;
                live.aliveRound = null;
                live.test = false;
            }
            if (Equals(Get(pub, "test"), true) || Equals(Get(StateNode(state, "room"), "test"), true)) live.test = true;
            var me = (Get(pub, "players") as List<object>)?.OfType<Dictionary<string, object>>()
                .FirstOrDefault(p => Equals(Get(p, "playerId"), Get(StateNode(state, "me"), "playerId")));
            if (me != null && !Equals(Get(me, "alive"), false))
                live.aliveRound = Math.Max(live.aliveRound ?? 0, round);
            return live;
        }

        /// <summary>开始跟随 store：先喂一次当前状态，再订阅后续变化；返回退订函数。</summary>
        public static Action InstallStatsRecorder(Func<Dictionary<string, object>> get,
            Func<Action<Dictionary<string, object>>, Action> subscribe)
        {
            ObserveMatch(Live, get());
            return subscribe(s => ObserveMatch(Live, s));
        }

        static double NumOrZero(object v)
        {
            double n = JsNumber(v);
            return double.IsNaN(n) || double.IsInfinity(n) ? 0 : n;
        }

        /// <summary>玩家在 `phase` 阶段的第 `round` 回合离开时已通过的回合数（服务端的规则）。</summary>
        public static double ClearedRounds(string phase, object round)
        {
            double r = IsFinite(round) ? (double)round : 0;
            return Math.Max(0, phase == Phase.SETTLE ? r : r - 1);
        }

        /// <summary>放弃模拟 / m.quit 的记录（没有我的行 / 已结算 / 观战 → null）。</summary>
        public static Dictionary<string, object> BuildQuitRecord(Dictionary<string, object> state, StatsCtx ctx = null)
        {
            ctx = ctx ?? new StatsCtx();
            var live = ctx.live ?? Live;
            double now = IntOf(ctx.now, NowMs());
            var match = StateNode(state, "match");
            var pub = StateNode(match, "public");
            string myId = StrOf(Get(StateNode(state, "me"), "playerId"));
            if (Equals(Get(pub, "test"), true) || Equals(Get(StateNode(state, "room"), "test"), true)
                || live.test || pub == null || myId == null || JsonTruthy(Get(match, "result")) || !live.active)
                return null;
            var row = (Get(pub, "players") as List<object>)?.OfType<Dictionary<string, object>>()
                .FirstOrDefault(p => Equals(Get(p, "playerId"), myId));
            if (row == null) return null; // 观战席不是这名对局的玩家
            bool alive = !Equals(Get(row, "alive"), false);
            double round = NumOrZero(Get(pub, "round"));
            object roundsPassed = alive
                ? (object)ClearedRounds(Get(pub, "phase") as string, round)
                : (live.aliveRound != null ? (object)Math.Max(0, (double)live.aliveRound - 1) : null);
            var idParts = new List<string>
            {
                myId, GameLogicShared.JsNum(live.startedAt), Get(pub, "modeId") as string ?? "-",
                Get(StateNode(state, "room"), "code") as string ?? "-",
            };
            if (Equals(Get(pub, "test"), true)) idParts.Add("test");
            return NormalizeRecord(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["v"] = STATS_VERSION,
                ["t"] = now,
                ["id"] = "q." + Fnv1a(string.Join("|", idParts)),
                ["end"] = "quit",
                ["victory"] = false,
                ["roundsPassed"] = roundsPassed,
                ["lastRound"] = NumOf(Get(pub, "lastRound")),
                ["hiddenReached"] = Get(pub, "phase") as string == Phase.HIDDEN_CORE,
                ["hiddenCleared"] = false,
                ["reason"] = "quit",
                ["modeId"] = StrOf(Get(pub, "modeId")),
                ["difficulty"] = StrOf(Get(pub, "difficulty")),
                ["stageId"] = StrOf(Get(pub, "stageId")),
                ["bossId"] = StrOf(Get(pub, "bossId")),
                ["hiddenBossId"] = StrOf(Get(pub, "hiddenBossId")),
                ["seed"] = null,
                ["durationMs"] = live.sawStart ? (object)Math.Max(0, now - live.startedAt) : null,
                ["teamLp"] = NumOf(Get(pub, "teamLp")),
                ["roomMode"] = RoomModeOf(StrOf(Get(pub, "modeId")), Get(StateNode(state, "room"), "mode")),
                ["selfId"] = myId,
                ["vs"] = VsOf(Member(StateNode(StateNode(state, "room"), "content"), "vs")),
                ["content"] = ContentOf(Get(StateNode(state, "room"), "content")),
                // 房间的版本，否则帧里的（`m.public.version`；缺席 = 第二期下半）
                ["version"] = StateNode(state, "room") != null
                    ? Get(StateNode(state, "room"), "version") : StrOf(Get(pub, "version")),
                ["players"] = new List<object>
                {
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["playerId"] = myId, ["seat"] = Get(row, "seat"), ["name"] = Get(row, "name"),
                        ["isBot"] = false, ["left"] = true, ["alive"] = alive, ["victory"] = false,
                        ["roundsPassed"] = roundsPassed,
                        ["eliminatedRound"] = alive ? null : live.aliveRound,
                        ["lp"] = Get(row, "lp"), ["bandId"] = Get(row, "bandId"),
                    },
                },
            });
        }

        /// <summary>键存在时取值（`state.room.content.vs` 之类）。</summary>
        static object Member(Dictionary<string, object> d, string k) => Get(d, k);

        static Dictionary<string, object> StoreRecord(Dictionary<string, object> rec, StatsStorage storage)
        {
            if (rec == null) return null;
            var stats = LoadStats(storage);
            if (stats.newer) return null;
            var next = AppendRecord(stats.stats, rec);
            if (next.added) SaveStats(next.stats, storage);
            return next.added ? rec : null;
        }

        /// <summary>端到端记录一场结算（load → append → save）。</summary>
        public static Dictionary<string, object> RecordResult(object res, StatsCtx ctx, StatsStorage storage)
        {
            if (Live.test) return null;
            return StoreRecord(BuildRecord(res, ctx), storage);
        }

        /// <summary>记录玩家放弃的对局；一场对局只记一次。</summary>
        public static Dictionary<string, object> RecordQuit(Dictionary<string, object> state, StatsCtx ctx, StatsStorage storage)
        {
            var live = ctx?.live ?? Live;
            var rec = StoreRecord(BuildQuitRecord(state, ctx), storage);
            live.active = false;
            return rec;
        }

        /// <summary>合并两个信封：按记录 id 取并集，新的在前，最多 MAX_RECORDS。</summary>
        public static StatsEnvelope MergeStats(object a, object b)
        {
            var byId = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            var order = new List<string>();
            void Feed(object src)
            {
                List<object> list = src is StatsEnvelope env ? env.records
                    : src is Dictionary<string, object> d && Get(d, "records") is List<object> l ? l : null;
                if (list == null) return;
                foreach (var raw in list)
                {
                    var rec = NormalizeRecord(raw);
                    if (rec == null || Equals(Get(rec, "test"), true)) continue;
                    var id = rec["id"] as string;
                    if (id == null) continue;
                    if (!byId.ContainsKey(id)) order.Add(id);
                    byId[id] = rec;
                }
            }
            Feed(b);
            Feed(a);
            var records = order.Select(id => byId[id]).ToList();
            records.Sort(NewestFirst);
            return new StatsEnvelope { v = STATS_VERSION, records = records.Take((int)MAX_RECORDS).Cast<object>().ToList() };
        }

        /// <summary>解析 + 迁移 + 合并一个导出文件。</summary>
        public static StatsImport ImportStats(object raw, object current)
        {
            if (IsObj(raw) && Get((Dictionary<string, object>)raw, "kind") != null
                && !Equals(Get((Dictionary<string, object>)raw, "kind"), "local-stats"))
                throw new StatsException("stats-bad-file");
            if (!IsObj(raw) || !(Get((Dictionary<string, object>)raw, "records") is List<object>))
                throw new StatsException("stats-bad-file");
            var m = MigrateStats(raw);
            if (m.newer) throw new StatsException("stats-newer-version");
            var have = new HashSet<string>(StringComparer.Ordinal);
            if (current is Dictionary<string, object> cur && Get(cur, "records") is List<object> curRecords)
                foreach (var r in curRecords.OfType<Dictionary<string, object>>())
                    if (Get(r, "id") is string id) have.Add(id);
            var merged = MergeStats(current, m.stats);
            double added = m.stats.records.OfType<Dictionary<string, object>>()
                .Count(r => !have.Contains(Get(r, "id") as string ?? ""));

            string name = "";
            foreach (var rec in m.stats.records.OfType<Dictionary<string, object>>())
            {
                string candidate = PlayerName.SanitizeName(Get(SelfRowOf(rec), "name"));
                if (candidate.Length > 0) { name = candidate; break; }
            }
            return new StatsImport
            {
                stats = merged, added = added, skipped = m.stats.records.Count - added, dropped = m.dropped, name = name,
            };
        }

        /// <summary>导出按钮下载的载荷（信封 + 一点来源信息）。</summary>
        public static Dictionary<string, object> ExportStats(object stats, string exportedAtIso)
        {
            var records = stats is Dictionary<string, object> d && Get(d, "records") is List<object> list
                ? list : new List<object>();
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["app"] = "stronghold-protocol",
                ["kind"] = "local-stats",
                ["v"] = STATS_VERSION,
                ["exportedAt"] = exportedAtIso,
                ["records"] = FitToBudget(records),
            };
        }

        // ---- 徽章 / 聚合 ----

        static bool SelfWon(Dictionary<string, object> rec, Dictionary<string, object> self)
            => self != null ? JsonTruthy(Get(self, "victory")) : JsonTruthy(Get(rec, "victory"));

        /// <summary>策略角的徽章：按官方 band victorCount 门槛；训练不计进度。</summary>
        public static List<string> StrategyBadgeIds(List<object> records, Dictionary<string, object> bands)
        {
            var clears = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var raw in records)
            {
                if (!(raw is Dictionary<string, object> rec)) continue;
                if (Get(rec, "end") as string == "quit" || Equals(Get(rec, "test"), true)
                    || Get(rec, "difficulty") as string == "TRAINING" || Get(rec, "modeId") as string == "mode_training_1")
                    continue;
                var self = SelfRowOf(rec);
                string bandId = Get(self, "bandId") as string;
                if (bandId == null || !SelfWon(rec, self)) continue;
                clears[bandId] = (clears.TryGetValue(bandId, out var c) ? c : 0) + 1;
            }
            var outp = new List<string>();
            foreach (var kv in bands ?? new Dictionary<string, object>(StringComparer.Ordinal))
            {
                if (!(kv.Value is Dictionary<string, object> band)) continue;
                if (!IsInteger(Get(band, "victorCount")) || (double)Get(band, "victorCount") <= 0) continue;
                string bandId = Get(band, "bandId") as string;
                if (bandId == null) continue;
                if ((clears.TryGetValue(bandId, out var n) ? n : 0) < (double)Get(band, "victorCount")) continue;
                outp.Add(bandId);
            }
            outp.Sort((x, y) =>
            {
                var bx = bands[x] as Dictionary<string, object>;
                var by = bands[y] as Dictionary<string, object>;
                double sx = NumOrZero(Get(bx, "sortId")), sy = NumOrZero(Get(by, "sortId"));
                if (sx != sy) return sx < sy ? -1 : 1;
                return string.CompareOrdinal(x, y);
            });
            return outp;
        }

        /// <summary>统计页的聚合（只算计入的记录；插件对局默认排除）。</summary>
        public static Dictionary<string, object> AggregateStats(List<object> records, bool withModded = false)
        {
            var all = records ?? new List<object>();
            double testN = all.Count(r => r is Dictionary<string, object> d && Equals(Get(d, "test"), true));
            var countable = all.Where(r => !(r is Dictionary<string, object> d && Equals(Get(d, "test"), true)))
                .Cast<Dictionary<string, object>>().ToList();
            var official = withModded ? countable : countable.Where(r => !IsModdedRecord(r)).ToList();
            var rs = official.Where(CountsTowardStats).ToList();

            var byDifficulty = new Dictionary<string, object>(StringComparer.Ordinal);
            var byMode = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["solo"] = ModeTally(), ["coop"] = ModeTally(),
            };
            var titles = new Dictionary<string, object>(StringComparer.Ordinal);
            var bands = new Dictionary<string, object>(StringComparer.Ordinal);
            var sums = new Dictionary<string, object>(StringComparer.Ordinal);
            var bonds = new Dictionary<string, object>(StringComparer.Ordinal);
            var maxima = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["gold"] = null, ["merges"] = null, ["kills"] = null,
            };
            var outStats = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["total"] = (double)all.Count, ["count"] = (double)rs.Count,
                ["excluded"] = (double)(official.Count - rs.Count),
                ["modded"] = (double)(countable.Count - official.Count), ["test"] = testN, ["wins"] = 0.0,
                ["rounds"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["total"] = 0.0, ["max"] = 0.0 },
                ["duration"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["totalMs"] = 0.0 },
                ["hidden"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["reached"] = 0.0, ["cleared"] = 0.0 },
                ["trophies"] = 0.0, ["byDifficulty"] = byDifficulty, ["byMode"] = byMode,
                ["titles"] = titles, ["bands"] = bands, ["sums"] = sums, ["bonds"] = bonds, ["maxima"] = maxima,
            };
            double wins = 0, roundsTotal = 0, roundsMax = 0, durTotal = 0, hiddenReached = 0, hiddenCleared = 0, trophies = 0;
            foreach (var rec in rs)
            {
                var self = SelfRowOf(rec);
                if (Get(rec, "end") as string != "quit" && self != null)
                {
                    var values = new List<KeyValuePair<string, object>>
                    {
                        new KeyValuePair<string, object>("gold", Get(Get(self, "stats") as Dictionary<string, object>, "gold")),
                        new KeyValuePair<string, object>("merges", Get(Get(self, "stats") as Dictionary<string, object>, "merges")),
                        new KeyValuePair<string, object>("kills", Get(self, "creditedKills")),
                    };
                    foreach (var kv in values)
                    {
                        if (!IsFinite(kv.Value) || (double)kv.Value < 0) continue;
                        double prev = maxima[kv.Key] is double p ? p : 0;
                        maxima[kv.Key] = Math.Max(prev, (double)kv.Value);
                    }
                }
                bool won = SelfWon(rec, self);
                if (won) wins++;
                double rounds = RoundsOf(rec);
                roundsTotal += rounds;
                roundsMax = Math.Max(roundsMax, rounds);
                durTotal += IsFinite(Get(rec, "durationMs")) ? (double)Get(rec, "durationMs") : 0;
                if (JsonTruthy(Get(rec, "hiddenReached"))) hiddenReached++;
                if (JsonTruthy(Get(rec, "hiddenCleared"))) hiddenCleared++;
                if (Get(rec, "end") as string != "quit" && Get(rec, "roomMode") as string == "coop"
                    && IsFinite(Get(self, "trophies")))
                    trophies += Math.Max(0, (double)Get(self, "trophies"));

                string d = JsonTruthy(Get(rec, "difficulty")) ? Get(rec, "difficulty") as string : "UNKNOWN";
                if (!byDifficulty.TryGetValue(d, out var bdRaw))
                {
                    bdRaw = new Dictionary<string, object>(StringComparer.Ordinal)
                    { ["games"] = 0.0, ["wins"] = 0.0, ["hiddenCleared"] = 0.0 };
                    byDifficulty[d] = bdRaw;
                }
                var bd = (Dictionary<string, object>)bdRaw;
                bd["games"] = (double)bd["games"] + 1;
                if (won) bd["wins"] = (double)bd["wins"] + 1;
                if (JsonTruthy(Get(rec, "hiddenCleared"))) bd["hiddenCleared"] = (double)bd["hiddenCleared"] + 1;

                string roomMode = Get(rec, "roomMode") as string;
                if (roomMode == "solo" || roomMode == "coop")
                {
                    var mode = (Dictionary<string, object>)byMode[roomMode];
                    mode["games"] = (double)mode["games"] + 1;
                    if (won) mode["wins"] = (double)mode["wins"] + 1;
                    if (won && JsonTruthy(Get(rec, "hiddenCleared")))
                        mode["hiddenCleared"] = (double)mode["hiddenCleared"] + 1;
                }

                string titleId = Get(Get(self, "title") as Dictionary<string, object>, "id") as string;
                if (titleId != null)
                {
                    if (!titles.TryGetValue(titleId, out var tRaw))
                    {
                        tRaw = new Dictionary<string, object>(StringComparer.Ordinal) { ["count"] = 0.0 };
                        titles[titleId] = tRaw;
                    }
                    var tv = (Dictionary<string, object>)tRaw;
                    tv["count"] = (double)tv["count"] + 1;
                }

                string bandId = Get(self, "bandId") as string;
                if (bandId != null)
                {
                    if (!bands.TryGetValue(bandId, out var bRaw))
                    {
                        bRaw = new Dictionary<string, object>(StringComparer.Ordinal) { ["games"] = 0.0, ["wins"] = 0.0 };
                        bands[bandId] = bRaw;
                    }
                    var bv = (Dictionary<string, object>)bRaw;
                    bv["games"] = (double)bv["games"] + 1;
                    if (won) bv["wins"] = (double)bv["wins"] + 1;
                }

                if (Get(rec, "end") as string != "quit")
                    foreach (var id in UsedBondIdsOf(self))
                    {
                        if (!bonds.TryGetValue(id, out var bondRaw))
                        {
                            bondRaw = new Dictionary<string, object>(StringComparer.Ordinal) { ["games"] = 0.0 };
                            bonds[id] = bondRaw;
                        }
                        var bv = (Dictionary<string, object>)bondRaw;
                        bv["games"] = (double)bv["games"] + 1;
                    }

                if (Get(rec, "end") as string != "quit" && self != null && IsObj(Get(self, "stats")))
                {
                    var block = (Dictionary<string, object>)Get(self, "stats");
                    foreach (var k in SELF_STATS)
                    {
                        if (!IsFinite(Get(block, k))) continue;
                        sums[k] = (sums.TryGetValue(k, out var sv) ? (double)sv : 0) + (double)Get(block, k);
                    }
                }
            }
            outStats["wins"] = wins;
            ((Dictionary<string, object>)outStats["rounds"])["total"] = roundsTotal;
            ((Dictionary<string, object>)outStats["rounds"])["max"] = roundsMax;
            ((Dictionary<string, object>)outStats["duration"])["totalMs"] = durTotal;
            ((Dictionary<string, object>)outStats["hidden"])["reached"] = hiddenReached;
            ((Dictionary<string, object>)outStats["hidden"])["cleared"] = hiddenCleared;
            outStats["trophies"] = trophies;
            return outStats;
        }

        static Dictionary<string, object> ModeTally()
            => new Dictionary<string, object>(StringComparer.Ordinal)
            { ["games"] = 0.0, ["wins"] = 0.0, ["hiddenCleared"] = 0.0 };

        /// <summary>官方奖杯配置里能拿到的最高一档（与奖牌行的顺序无关）。</summary>
        public static Dictionary<string, object> TrophyMedalOf(object total, object medals)
        {
            double count = IsFinite(total) ? Math.Max(0, (double)total) : 0;
            Dictionary<string, object> best = null;
            foreach (var raw in (medals as List<object>) ?? new List<object>())
            {
                if (!(raw is Dictionary<string, object> medal)) continue;
                if (IsFinite(Get(medal, "count")) && (double)Get(medal, "count") >= 0
                    && (double)Get(medal, "count") <= count
                    && (best == null || (double)Get(medal, "count") > (double)Get(best, "count")))
                    best = medal;
            }
            return best;
        }

        /// <summary>冠军榜（TOP1）的全部赛季成员，与玩家的招募历史无关。</summary>
        public static List<object> BondMemberChess(object chess, string bondId)
        {
            if (string.IsNullOrEmpty(bondId)) return new List<object>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var outp = new List<Dictionary<string, object>>();
            foreach (var raw in (chess as List<object>) ?? new List<object>())
            {
                if (!(raw is Dictionary<string, object> c)) continue;
                if (JsonTruthy(Get(c, "isGolden")) || JsonTruthy(Get(c, "isHidden")) || JsonTruthy(Get(c, "isDiy"))
                    || Equals(Get(c, "visible"), false)) continue;
                var bondList = Get(c, "bonds") as List<object>;
                if (bondList == null || !bondList.Any(b => Equals(b, bondId))) continue;
                string key = (Get(c, "charId") as string ?? "") + "#" + GameLogicShared.JsNum(NumOrZero(Get(c, "tier")));
                if (!seen.Add(key)) continue;
                outp.Add(c);
            }
            outp.Sort((a, b) =>
            {
                double at = NumOrZero(Get(a, "tier")), bt = NumOrZero(Get(b, "tier"));
                if (at != bt) return at < bt ? -1 : 1;
                double asort = NumOrZero(Get(a, "shopSortId")), bsort = NumOrZero(Get(b, "shopSortId"));
                if (asort != bsort) return asort < bsort ? -1 : 1;
                return string.CompareOrdinal(Get(a, "chessId") as string ?? "", Get(b, "chessId") as string ?? "");
            });
            return outp.Cast<object>().ToList();
        }
    }
}
