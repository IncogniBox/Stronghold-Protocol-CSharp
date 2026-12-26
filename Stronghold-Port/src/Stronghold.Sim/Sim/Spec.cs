// Stronghold.Sim / Spec.cs
//
// 逐行移植自原工程 server/sim/spec.js（BattleSpec 的构建 / 清洗 / 由 spec 造 Battle / LP 表 / 联防剩余 / 进度 / 结果摘要）。
// resultDigest / compactResult / fitResult 需要与 JS 逐字节一致的 JSON.stringify（键序、数字格式），留到序列化器落地后补
// （见文件末尾说明）。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public sealed class LpMeter
    {
        public double lp;
        public Action detach = () => { };
    }

    public static class Spec
    {
        public const int SPEC_VERSION = 1;

        static object Get(object o, string k) => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;
        static bool Has(Dictionary<string, object> d, string k) => d != null && d.ContainsKey(k);
        static double Num(object v, double d = 0) => SimData.Num(v, d);

        /// <summary>Node 侧的 isContentHash（shared/plugins/identity.js）：64 位小写十六进制。</summary>
        static readonly Regex RX_CONTENT_HASH = new Regex("^[0-9a-f]{64}$", RegexOptions.Compiled);
        static bool IsContentHash(object v) => v is string s && RX_CONTENT_HASH.IsMatch(s);

        /// <summary>JSON 往返（spec 过线后的形状）：函数键被丢弃，非有限数按 specReplacer 处理。</summary>
        public static object JsonClone(object v)
        {
            switch (v)
            {
                case null: return null;
                case double d:
                    if (double.IsNaN(d)) return null;
                    if (double.IsPositiveInfinity(d)) return 1e308;
                    if (double.IsNegativeInfinity(d)) return -1e308;
                    return d;
                case string s: return s;
                case bool b: return b;
                case Delegate: return null;      // JSON.stringify 会丢掉函数
                case Dictionary<string, object> dct:
                {
                    var o = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var kv in dct)
                    {
                        if (kv.Value is Delegate) continue;
                        o[kv.Key] = JsonClone(kv.Value);
                    }
                    return o;
                }
                case List<object> list:
                    return list.Select(JsonClone).ToList();
                default: return v;
            }
        }

        /// <summary>构建一场战斗的 JSON BattleSpec。</summary>
        public static Dictionary<string, object> BuildBattleSpec(Dictionary<string, object> o = null)
        {
            o = o ?? new Dictionary<string, object>(StringComparer.Ordinal);
            // 0.4：声明的版本必须登记过（未登记 ⇒ RangeError），非默认版本才写进 spec
            var version = Get(o, "version");
            if (version != null && VersionRegistry.VersionById(version) == null)
                throw new ArgumentOutOfRangeException(null, "Unknown battle version " + DataUtils.JsString(version));
            string kind = Get(o, "kind") as string ?? "normal";
            bool bossLike = kind == "boss" || kind == "hidden";
            double tl = Num(Get(o, "timeLimit"), double.NaN);
            var spec = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["v"] = (double)SPEC_VERSION,
                ["battleId"] = Get(o, "battleId"),
                ["fieldId"] = Get(o, "fieldId"),
                ["kind"] = kind,
                ["seed"] = SeedOf(Get(o, "seed")),
                ["modeId"] = Get(o, "modeId"),
                ["round"] = Get(o, "round") is double rd && rd == Math.Floor(rd) ? rd : 0.0,
                ["stageId"] = Get(o, "stageId"),
                ["rect"] = JsonClone(Get(o, "rect")),
                ["timeLimit"] = !bossLike && tl > 0 && !double.IsNaN(tl) && !double.IsInfinity(tl) ? tl : (object)null,
                ["players"] = Get(o, "players") as List<object> ?? new List<object>(),
            };
            // 0.4：大战场 / 工坊加载器 / 首领限伤都不再进 BattleSpec
            var spawns = Get(o, "spawns") as List<object> ?? new List<object>();
            // dump 基线用字符串 "Infinity" 表示 JSON 无法表达的 +∞（JS 侧是数字）
            spec["spawns"] = spawns.Where(x =>
            {
                object t = Get(x, "time");
                return !((t is string ts && ts == "Infinity") || Num(t, 0) == double.PositiveInfinity);
            }).ToList();
            spec["routes"] = Get(o, "routes") as List<object> ?? new List<object>();
            spec["flags"] = Get(o, "flags") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            spec["enemyOverrides"] = Get(o, "enemyOverrides") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            spec["waveId"] = Get(o, "waveId");
            spec["bossId"] = Get(o, "bossId");
            spec["content"] = Get(o, "content") ?? "full";
            var boss = Get(o, "boss");
            spec["boss"] = bossLike && boss != null
                ? new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["poolHp"] = Num(Get(boss, "poolHp"), 0),
                    ["poolMax"] = Num(Get(boss, "poolMax"), 0) == 0 ? 1.0 : Num(Get(boss, "poolMax"), 1),
                }
                : null;
            if (IsContentHash(Get(o, "cs"))) spec["cs"] = Get(o, "cs");
            if (IsContentHash(Get(o, "vs"))) spec["vs"] = Get(o, "vs");
            // `...(o.version && o.version !== DEFAULT_VERSION ? { version: o.version } : {})`
            if (version != null && !Equals(version, VersionRegistry.DEFAULT_VERSION)) spec["version"] = version;
            var mp = Get(o, "morphPairing") as string;
            if (mp == "plus") spec["morphPairing"] = "plus";

            var outp = (Dictionary<string, object>)JsonClone(spec);
            if (outp.TryGetValue("players", out var pv) && pv is List<object> players)
                foreach (var p in players)
                    if (Get(p, "units") is List<object> units)
                        foreach (var u in units)
                            if (u is Dictionary<string, object> ud) SanitizeUnitLoadout(ud);
            return outp;
        }

        static double SeedOf(object v)
        {
            uint s = unchecked((uint)(long)Math.Truncate(Num(v, 0)));
            return s == 0 ? 1 : s;
        }

        static readonly Regex RX_LOADOUT_ID = new Regex("^[A-Za-z0-9_\\-]{1,64}$", RegexOptions.Compiled);

        /// <summary>自选 pick `{ charId, skillIndex?, uniEquipId? }` 收敛到合法字段，非法返回 null。</summary>
        public static Dictionary<string, object> CleanDiyPick(object d)
        {
            if (!(d is Dictionary<string, object> dd) || Get(dd, "charId") is not string charId || !RX_LOADOUT_ID.IsMatch(charId))
                return null;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["charId"] = charId };
            object si = Get(dd, "skillIndex");
            if (si != null)
            {
                if (!(si is double sd && sd == Math.Floor(sd) && sd >= 0 && sd <= 9)) return null;
                outp["skillIndex"] = si;
            }
            object ue = Get(dd, "uniEquipId");
            if (ue != null)
            {
                if (!(ue is string us && RX_LOADOUT_ID.IsMatch(us))) return null;
                outp["uniEquipId"] = ue;
            }
            return outp;
        }

        /// <summary>只保留形状合法的 loadout 字段（就地修改并返回）。</summary>
        public static Dictionary<string, object> SanitizeUnitLoadout(Dictionary<string, object> u)
        {
            if (u == null) return null;
            if (u.TryGetValue("skillIndex", out var si)
                && !(si is double sd && sd == Math.Floor(sd) && sd >= 0 && sd <= 9)) u.Remove("skillIndex");
            if (u.TryGetValue("moduleId", out var mi) && !(mi is string ms && RX_LOADOUT_ID.IsMatch(ms))) u.Remove("moduleId");
            if (u.TryGetValue("standIn", out var st) && !(st is bool sb && sb)) u.Remove("standIn");
            if (u.TryGetValue("diy", out var diy))
            {
                var d = CleanDiyPick(diy);
                if (d != null) u["diy"] = d; else u.Remove("diy");
            }
            if (u.TryGetValue("potential", out var pot) && !(pot is double pd && Potential.IsPotential(pd))) u.Remove("potential");
            if (u.TryGetValue("cultivate", out var cul) && !(cul is double cd && Potential.IsCultivate(cd))) u.Remove("cultivate");
            if (Json.Truthy(Get(u, "standIn"))) { u.Remove("potential"); u.Remove("cultivate"); }
            if ((Get(u, "kind") as string) == "token")
            {
                u.Remove("skillIndex"); u.Remove("moduleId"); u.Remove("standIn");
                u.Remove("diy"); u.Remove("potential"); u.Remove("cultivate");
            }
            return u;
        }

        static Rect RectOf(object v)
        {
            if (!(v is Dictionary<string, object> d)) return null;
            double a = Num(Get(d, "r0"), double.NaN), b = Num(Get(d, "r1"), double.NaN);
            double c = Num(Get(d, "c0"), double.NaN), e = Num(Get(d, "c1"), double.NaN);
            if (double.IsNaN(a) || double.IsNaN(b) || double.IsNaN(c) || double.IsNaN(e)) return null;
            return new Rect((int)a, (int)b, (int)c, (int)e);
        }

        /// <summary>按 spec 造一场战斗（spec 会被深拷贝）。</summary>
        public static Battle CreateBattleFromSpec(Dictionary<string, object> spec, object dataSource,
            Dictionary<string, object> opts = null)
        {
            if (spec == null) throw new ArgumentException("createBattleFromSpec: spec required");
            opts = opts ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var s = (Dictionary<string, object>)JsonClone(spec);
            // `s.version != null`：版本必须登记过，且与载入的数据是同一版本
            var specVersion = Get(s, "version");
            if (specVersion != null)
            {
                var dsCheck = SimData.ToDataSource(dataSource);
                if (VersionRegistry.VersionById(specVersion) == null
                    || VersionRegistry.VersionOfData(dsCheck.source) != specVersion as string)
                    throw new ArgumentOutOfRangeException(null,
                        "Battle version " + DataUtils.JsString(specVersion) + " does not match loaded data");
            }
            string kind = Get(s, "kind") as string ?? "normal";
            bool bossLike = kind == "boss" || kind == "hidden";
            var sharedBoss = Get(opts, "sharedBoss") as IBossPool;
            if (sharedBoss == null && bossLike && Get(s, "boss") is Dictionary<string, object> boss)
                sharedBoss = new LocalBossPool(Num(Get(boss, "poolMax"), 1), Num(Get(boss, "poolHp"), 0));
            var players = (Get(s, "players") as List<object>)?.Select(x => x as Dictionary<string, object>)
                .Where(x => x != null).ToList() ?? new List<Dictionary<string, object>>();
            var ds = SimData.ToDataSource(dataSource);
            var o = new BattleOpts
            {
                seed = Num(Get(s, "seed"), 1),
                kind = kind,
                modeId = Get(s, "modeId") as string,
                stageId = Get(s, "stageId") as string,
                round = (int)Num(Get(s, "round"), 0),
                fieldId = Get(s, "fieldId") as string,
                rect = RectOf(Get(s, "rect")),
                timeLimit = Get(s, "timeLimit") is double tl ? tl : (double?)null,
                players = players,
                spawns = (Get(s, "spawns") as List<object>)?.Select(x => x as Dictionary<string, object>)
                    .Where(x => x != null).ToList() ?? new List<Dictionary<string, object>>(),
                routes = (Get(s, "routes") as List<object>)?.Select(x => x as Dictionary<string, object>)
                    .Where(x => x != null).ToList() ?? new List<Dictionary<string, object>>(),
                sharedBoss = sharedBoss,
                flags = Get(s, "flags") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal),
                enemyOverrides = (Get(s, "enemyOverrides") as Dictionary<string, object>)?
                    .Where(kv => kv.Value is Dictionary<string, object>)
                    .ToDictionary(kv => kv.Key, kv => (Dictionary<string, object>)kv.Value, StringComparer.Ordinal)
                    ?? new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal),
                waveId = Get(s, "waveId") as string,
                bossId = Get(s, "bossId") as string,
                data = SimData.DataSource.WithUnitLoadouts(ds, players),
                content = Get(opts, "content") as string ?? Get(s, "content") as string ?? "full",
                kits = Get(opts, "kits") as Dictionary<string, object>,
                tokenKits = Get(opts, "tokenKits") as Dictionary<string, object>,
                kitOwners = Get(opts, "kitOwners") as Dictionary<string, object>,
                tokenKitOwners = Get(opts, "tokenKitOwners") as Dictionary<string, object>,
                kitBudgets = Get(opts, "kitBudgets"),
                battleInstallers = Get(opts, "battleInstallers") as List<object>,
                operatorTraits = Get(opts, "operatorTraits") as List<object>,
                recordEvents = !(Get(opts, "recordEvents") is bool re && !re),
                autoFinish = !(Get(s, "autoFinish") is bool af && !af),
            };
            if (Has(s, "bossHitLimit"))
            {
                o.hasBossHitLimit = true;
                o.bossHitLimit = Get(s, "bossHitLimit") is double bhl ? bhl : (double?)null;
            }
            if (!Has(opts, "morphPairing") && Get(s, "morphPairing") is string mp && mp.Length > 0) o.morphPairing = mp;
            var b = new Battle(o);
            b.battleId = Get(s, "battleId") as string;
            return b;
        }

        /// <summary>本场的 LP 表：敌人漏怪按 lpr 计，leader 的「扣除目标生命」按 lpLoss 计。</summary>
        public static LpMeter AttachLpMeter(Battle battle)
        {
            var meter = new LpMeter();
            if (battle == null) return meter;
            static object LprOf(object e)
                => e is Dictionary<string, object> d && d.TryGetValue("lpr", out var v) ? v
                    : e is Unit u ? (object)u.lpr : null;
            var h1 = battle.On("enemyLeak", (ctxObj, _) =>
            {
                object e = Get(ctxObj, "enemy");
                if (e == null) return;
                double lpr = LprOf(e) is double d && !double.IsNaN(d) && !double.IsInfinity(d) && d >= 0 ? d : 1;
                meter.lp += lpr;
            }, -1000, "lpMeter");
            var h2 = battle.On("lpLoss", (ctxObj, _) =>
            {
                object amt = Get(ctxObj, "amount");
                double n = amt is double d ? d : double.NaN;
                if (!double.IsNaN(n) && !double.IsInfinity(n) && n > 0) meter.lp += n;
            }, -1000, "lpMeter");
            meter.detach = () => { battle.Off(h1); battle.Off(h2); };
            return meter;
        }

        /// <summary>联防：每位出怪玩家的敌人还剩多少（未出场 / 存活 / 已漏但计入）。</summary>
        public static Dictionary<string, object> UniteLeft(Battle battle)
        {
            if (battle == null) return null;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            void Add(object pid)
            {
                if (!(pid is string s) || s.Length == 0) return;
                outp.TryGetValue(s, out var cur);
                outp[s] = (cur is double d ? d : 0) + 1;
            }
            if (battle.finished)
            {
                var r = battle.Result();
                var per = Get(r, "perPlayer") as Dictionary<string, object>;
                if (per == null) return null;
                foreach (var kv in per)
                {
                    if (Get(kv.Value, "leaked") is List<object> leaked)
                        foreach (var l in leaked)
                            if (Json.Truthy(Get(l, "counted") ?? true) && !Json.Truthy(Get(l, "uniteRuntime")))
                                Add(Get(l, "sourcePlayerId"));
                }
                if (Get(r, "unspawned") is List<object> unspawned)
                    foreach (var u in unspawned) if (u != null) Add(Get(u, "sourcePlayerId"));
                return outp;
            }
            foreach (var p in battle._pending) Add(Get(p, "sourcePlayerId"));
            foreach (var e in battle.enemies)
                if (e != null && e.alive && e.counted && !e.uniteRuntime) Add(e.sourcePlayerId ?? e.ownerId);
            foreach (var kv in battle._perPlayer)
                foreach (var l in kv.Value.leaked ?? new List<object>())
                    if (!(Get(l, "counted") is bool cb && !cb) && !Json.Truthy(Get(l, "uniteRuntime")))
                        Add(Get(l, "sourcePlayerId"));
            return outp;
        }

        static object NumberOrNull(object v, double cap)
        {
            if (v == null) return null;
            double n = Num(v, double.NaN);
            if (double.IsNaN(n) || double.IsInfinity(n)) return null;
            return Math.Max(0, Math.Min(cap, Math.Truncate(n)));
        }

        static double Fnum(object v, double d = 0) => v is double dd && !double.IsNaN(dd) && !double.IsInfinity(dd) ? dd : d;
        static List<object> Cap(object list, int n) => list is List<object> l ? l.Take(n).ToList() : new List<object>();

        static bool IsKey(object v)
            => v is string s && s.Length >= 1 && s.Length <= 64 && Regex.IsMatch(s, "^[A-Za-z0-9_\\-.:]+$");

        static List<object> LeakEntries(object p)
            => Cap(Get(p, "leaked"), 400).Where(l => l != null && IsKey(Get(l, "enemyKey"))).ToList();

        static double LeakLpr(object l) => Math.Max(0, Math.Min(1000, Fnum(Get(l, "lpr"), 1)));

        /// <summary>一场战斗的进度数字（b.progress / 队友等待界面）。</summary>
        public static Dictionary<string, object> BattleProgress(Battle battle)
        {
            var r = battle != null && battle.finished ? battle.Result() : null;
            double leaks = 0;
            var pp = battle != null && battle._perPlayer != null
                ? battle._perPlayer.ToDictionary(kv => kv.Key, kv => (object)Battle.StatsView(kv.Value), StringComparer.Ordinal)
                : (Get(r, "perPlayer") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal));
            foreach (var kv in pp)
                foreach (var l in Get(kv.Value, "leaked") as List<object> ?? new List<object>())
                    if (!(Get(l, "counted") is bool cb && !cb)) leaks++;
            double gt = battle != null ? battle.time : 0;
            double total = Math.Max(0, Math.Truncate(battle != null ? battle.total : 0));
            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["gt"] = Math.Floor(gt * 1000 + 0.5) / 1000,
                ["killed"] = Math.Max(0, Math.Truncate(battle != null ? battle.killed : 0)),
                ["total"] = total,
                ["resolved"] = NumberOrNull(battle?.Resolved, total),
                ["leaks"] = leaks,
                ["bossDmg"] = battle?.sharedBoss is LocalBossPool lbp ? lbp.cum : 0,
                ["done"] = battle != null && battle.finished,
            };
            if (battle != null && battle.kind == "unite")
            {
                var left = UniteLeft(battle);
                if (left != null) outp["left"] = left;
            }
            if (battle != null && (battle.kind == "boss" || battle.kind == "hidden"))
            {
                var leaksBy = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var pid in pp.Keys.Take(4))
                {
                    double sum = 0;
                    foreach (var l in LeakEntries(Get(pp[pid], "leaked"))) sum += LeakLpr(l);
                    leaksBy[pid] = Math.Min(1e6, sum);
                }
                outp["leaksBy"] = leaksBy;
            }
            return outp;
        }

        /// <summary>实际计入某玩家的击杀数（旧报告的回退口径）。</summary>
        public static double CreditedKillsOf(Dictionary<string, object> player)
        {
            if (Get(player, "creditedKills") is double ck && ck == Math.Floor(ck) && ck >= 0) return ck;
            double n = 0;
            if (Get(player, "unitStats") is List<object> stats)
                foreach (var u in stats)
                {
                    object k = Get(u, "kills");
                    if (k is double kd && !double.IsNaN(kd) && !double.IsInfinity(kd)) n += Math.Max(0, Math.Truncate(kd));
                }
            return n;
        }

        // =============================================================================================================
        // resultDigest / compactResult / fitResult（spec.js 尾部；需要与 JS JSON.stringify 逐字节一致）

        public const double RESULT_FRAME_BUDGET = 60 * 1024;
        static readonly Regex RX_KEY = new Regex("^[A-Za-z0-9_\\-.:]+$", RegexOptions.Compiled);

        /// <summary>JS 的 Number(v)：null → 0、bool → 1/0、字符串解析、其余 NaN。</summary>
        static double NumberOf(object v)
        {
            switch (v)
            {
                case null: return 0;
                case double d: return d;
                case int i: return i;
                case long l: return l;
                case bool b: return b ? 1 : 0;
                case string s:
                    if (s.Trim().Length == 0) return 0;
                    return double.TryParse(s.Trim(), System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var p) ? p : double.NaN;
                default: return double.NaN;
            }
        }

        static bool Fin(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        /// <summary>JS 的 `x | 0`（ToInt32）。</summary>
        static double ToI32(object v)
        {
            double n = NumberOf(v);
            if (!Fin(n)) return 0;
            double t = Math.Truncate(n);
            double m = t % 4294967296.0;
            if (m < 0) m += 4294967296.0;
            return m >= 2147483648.0 ? m - 4294967296.0 : m;
        }

        /// <summary>JS 的 Math.round（.5 向 +∞）。</summary>
        static double JsRound(double v)
        {
            if (!Fin(v)) return v;
            double f = Math.Floor(v + 0.5);
            return f == 0 && v < 0 ? 0 : f;
        }

        static double R4(object v)
        {
            double n = NumberOf(v);
            if (!Fin(n)) n = 0;
            if (n == 0) n = 0;
            return JsRound(n * 1e4) / 1e4;
        }

        static object KeyOr(object v) => IsKey(v) ? v : null;
        static double? UidOr(object v)
        {
            if (v is double d && Fin(d) && Math.Floor(d) == d && d >= 1 && d <= 0x80000000) return d;
            return null;
        }

        /// <summary>JS 的 JSON.stringify（仅本文件用到的值：对象 / 数组 / 字符串 / 数字 / 布尔 / null）。</summary>
        public static string JsJson(object v)
        {
            var sb = new System.Text.StringBuilder();
            AppendJsJson(sb, v);
            return sb.ToString();
        }

        static void AppendJsJson(System.Text.StringBuilder sb, object v)
        {
            switch (v)
            {
                case null: sb.Append("null"); return;
                case bool b: sb.Append(b ? "true" : "false"); return;
                case string s: AppendJsString(sb, s); return;
                case double d: sb.Append(JsNumber(d)); return;
                case int i: sb.Append(i.ToString(System.Globalization.CultureInfo.InvariantCulture)); return;
                case long l: sb.Append(l.ToString(System.Globalization.CultureInfo.InvariantCulture)); return;
                case Dictionary<string, object> dct:
                {
                    sb.Append('{');
                    bool first = true;
                    foreach (var kv in dct)
                    {
                        if (kv.Value is Delegate) continue;
                        if (!first) sb.Append(',');
                        first = false;
                        AppendJsString(sb, kv.Key);
                        sb.Append(':');
                        AppendJsJson(sb, kv.Value);
                    }
                    sb.Append('}');
                    return;
                }
                case List<object> list:
                {
                    sb.Append('[');
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        AppendJsJson(sb, list[i]);
                    }
                    sb.Append(']');
                    return;
                }
                default: sb.Append("null"); return;
            }
        }

        static void AppendJsString(System.Text.StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (var ch in s)
            {
                switch (ch)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (ch < 0x20) sb.Append("\\u").Append(((int)ch).ToString("x4"));
                        else sb.Append(ch);
                        break;
                }
            }
            sb.Append('"');
        }

        /// <summary>JS Number.prototype.toString（十进制；|x| ≥ 1e21 或 &lt; 1e-6 用指数，指数不带前导零）。</summary>
        public static string JsNumber(double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) return "null";
            if (d == 0) return "0";
            string sign = d < 0 ? "-" : "";
            double abs = Math.Abs(d);
            string r = abs.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            int e = r.IndexOf('E');
            string mant = e >= 0 ? r.Substring(0, e) : r;
            int exp = e >= 0 ? int.Parse(r.Substring(e + 1), System.Globalization.CultureInfo.InvariantCulture) : 0;
            int dot = mant.IndexOf('.');
            string digits = dot >= 0 ? mant.Remove(dot, 1) : mant;
            int decPos = dot >= 0 ? dot : mant.Length;
            int newDec = decPos + exp;
            // 指数区间（以十进制指数判断）
            int dexp = newDec - 1;
            if (dexp >= 21 || dexp <= -7)
            {
                string m2 = digits.Substring(0, 1) + (digits.Length > 1 ? "." + digits.Substring(1) : "");
                return sign + m2 + "e" + (dexp >= 0 ? "+" : "-") + Math.Abs(dexp).ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            string outp;
            if (newDec <= 0) outp = "0." + new string('0', -newDec) + digits;
            else if (newDec >= digits.Length) outp = digits + new string('0', newDec - digits.Length);
            else outp = digits.Substring(0, newDec) + "." + digits.Substring(newDec);
            return sign + outp;
        }

        /// <summary>compactMods 的键串（resultDigest 的 leaked 一环）。</summary>
        static string ModsKey(object m)
        {
            if (!(m is Dictionary<string, object> d)) return "";
            var keys = d.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
            var pairs = keys.Select(k => (object)KitShared.L(k, d[k])).ToList();
            return JsJson(pairs);
        }

        static string StrOf(object v) => v == null ? "null" : Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture) ?? "";

        /// <summary>BattleResult 的规范摘要：{ json, hash }（match 的 SP_VERIFY 与确定性测试用）。</summary>
        public static Dictionary<string, object> ResultDigest(object result)
        {
            var res = result as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var per = Get(res, "perPlayer") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var players = new List<object>();
            foreach (var pid in per.Keys.OrderBy(k => k, StringComparer.Ordinal))
            {
                var p = per[pid] as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var lg = Get(p, "layerGains") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var gains = lg.Keys.OrderBy(k => k, StringComparer.Ordinal)
                    .Select(k => (object)KitShared.L(k, R4(lg[k]))).ToList();
                var leaks = new List<object>();
                if (Get(p, "leaked") is List<object> leaked)
                    foreach (var o in leaked)
                    {
                        object enemyKey = o is Dictionary<string, object> ld ? ld.TryGetValue("enemyKey", out var ek) ? ek : null : null;
                        bool counted = !(o is Dictionary<string, object> lc && lc.TryGetValue("counted", out var cv) && cv is bool cb && !cb);
                        bool unite = o is Dictionary<string, object> lu && Json.Truthy(lu.TryGetValue("uniteRuntime", out var uv) ? uv : null);
                        object src = o is Dictionary<string, object> ls ? ls.TryGetValue("sourcePlayerId", out var sv) ? sv : null : null;
                        object mods = o is Dictionary<string, object> lm ? lm.TryGetValue("mods", out var mv) ? mv : null : null;
                        leaks.Add(StrOf(enemyKey) + "|" + (counted ? "1" : "0") + "|" + (unite ? "x" : "") + "|"
                                   + (Json.Truthy(src) ? StrOf(src) : "") + "|" + ModsKey(mods));
                    }
                leaks.Sort((a, b) => string.CompareOrdinal((string)a, (string)b));
                var unitsEnd = new List<object>();
                if (Get(p, "unitsEnd") is List<object> ue)
                    foreach (var o in ue)
                        unitsEnd.Add(o is Dictionary<string, object> ud
                            ? KitShared.L(ud.TryGetValue("uid", out var uv) ? uv : null, R4(ud.TryGetValue("hpPct", out var hv) ? hv : null),
                                R4(ud.TryGetValue("sp", out var sv2) ? sv2 : null),
                                Json.Truthy(ud.TryGetValue("alive", out var av) ? av : null))
                            : KitShared.L(null, 0.0, 0.0, false));
                players.Add(KitShared.L(
                    pid, ToI32(Get(p, "killed")), ToI32(Get(p, "total")), Json.Truthy(Get(p, "perfect")), R4(Get(p, "coins")),
                    gains, leaks,
                    JsRound(NumberOf(Get(p, "damageDealt"))), JsRound(NumberOf(Get(p, "bossDamage"))),
                    unitsEnd));
            }
            string json = JsJson(KitShared.L(
                Get(res, "reason"), R4(Get(res, "time")), ToI32(Get(res, "killed")), ToI32(Get(res, "total")), players));
            uint h = 2166136261;
            foreach (var ch in json)
            {
                h ^= ch;
                h = unchecked(h * 16777619);
            }
            return KitShared.M("json", json, "hash", h.ToString("x8"));
        }

        static Dictionary<string, object> CompactMods(object m)
        {
            if (!(m is Dictionary<string, object> d)) return null;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            int n = 0;
            foreach (var kv in d)
            {
                if (n >= 16 || kv.Key.Length > 32) break;
                var v = kv.Value;
                bool ok = (v is double dv && Fin(dv)) || v is bool || (v is string sv && sv.Length <= 64) || v == null;
                if (!ok) continue;
                outp[kv.Key] = v;
                n++;
            }
            return outp;
        }

        /// <summary>b.result 线上形状（只留服务端读的字段，列表截断）。</summary>
        public static Dictionary<string, object> CompactResult(object result)
        {
            var r = result as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var perPlayer = new Dictionary<string, object>(StringComparer.Ordinal);
            var per = Get(r, "perPlayer") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var pid in per.Keys.Take(4))
            {
                var p = per[pid] as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var layerGains = new Dictionary<string, object>(StringComparer.Ordinal);
                var lgs = Get(p, "layerGains") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in lgs.Take(40))
                    if (IsKey(kv.Key) && Fnum(kv.Value) > 0) layerGains[kv.Key] = Math.Min(1e4, Fnum(kv.Value));
                double total = Math.Max(0, Math.Truncate(Fnum(Get(p, "total"))));
                var leaks = new List<object>();
                foreach (var lo in LeakEntries(p))
                {
                    if (!(lo is Dictionary<string, object> l)) continue;
                    object mmods = l.TryGetValue("mods", out var mv) ? mv : null;
                    object ltag = l.TryGetValue("tag", out var tv) ? tv : null;
                    var o = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["enemyKey"] = l.TryGetValue("enemyKey", out var ek) ? ek : null,
                        ["mods"] = CompactMods(mmods),
                        ["lpr"] = LeakLpr(l),
                        ["sourcePlayerId"] = KeyOr(l.TryGetValue("sourcePlayerId", out var sp) ? sp : null),
                        ["tag"] = ltag is string ts && ts.Length <= 16 ? ts : null,
                        ["counted"] = !(l.TryGetValue("counted", out var cv) && cv is bool cb && !cb),
                    };
                    if (Json.Truthy(l.TryGetValue("uniteRuntime", out var ur) ? ur : null)) o["uniteRuntime"] = true;
                    if (Json.Truthy(l.TryGetValue("boss", out var bo) ? bo : null)) o["boss"] = true;
                    if (Json.Truthy(l.TryGetValue("spawned", out var sw) ? sw : null)) o["spawned"] = true;
                    leaks.Add(o);
                }
                var unitsEnd = new List<object>();
                if (Get(p, "unitsEnd") is List<object> ue)
                    foreach (var o in ue.Take(64))
                    {
                        if (!(o is Dictionary<string, object> u)) continue;
                        unitsEnd.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["uid"] = UidOr(u.TryGetValue("uid", out var uv) ? uv : null),
                            ["defId"] = KeyOr(u.TryGetValue("defId", out var dv) ? dv : null),
                            ["hpPct"] = Math.Max(0, Math.Min(1, Fnum(u.TryGetValue("hpPct", out var hv) ? hv : null))),
                            ["sp"] = Math.Max(0, Math.Min(1e5, Fnum(u.TryGetValue("sp", out var sv) ? sv : null))),
                            ["skillActive"] = Json.Truthy(u.TryGetValue("skillActive", out var sa) ? sa : null),
                            ["alive"] = Json.Truthy(u.TryGetValue("alive", out var al) ? al : null),
                        });
                    }
                var unitStats = new List<object>();
                if (Get(p, "unitStats") is List<object> us)
                    foreach (var o in us.Take(160))
                    {
                        if (!(o is Dictionary<string, object> u)) continue;
                        object kind = u.TryGetValue("kind", out var kv2) ? kv2 : null;
                        unitStats.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["uid"] = UidOr(u.TryGetValue("uid", out var uv) ? uv : null),
                            ["defId"] = KeyOr(u.TryGetValue("defId", out var dv) ? dv : null),
                            ["kind"] = kind is string ks && ks.Length <= 16 ? ks : "op",
                            ["dmg"] = Math.Max(0, JsRound(Fnum(u.TryGetValue("dmg", out var dm) ? dm : null))),
                            ["kills"] = Math.Max(0, Math.Truncate(Fnum(u.TryGetValue("kills", out var kl) ? kl : null))),
                            ["heal"] = Math.Max(0, JsRound(Fnum(u.TryGetValue("heal", out var hl) ? hl : null))),
                            ["taken"] = Math.Max(0, JsRound(Fnum(u.TryGetValue("taken", out var tk) ? tk : null))),
                            ["attacks"] = Math.Max(0, Math.Truncate(Fnum(u.TryGetValue("attacks", out var at) ? at : null))),
                        });
                    }
                var pp = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["killed"] = Math.Max(0, Math.Truncate(Fnum(Get(p, "killed")))),
                    ["creditedKills"] = CreditedKillsOf(p),
                    ["total"] = total,
                    ["leaked"] = leaks,
                    ["perfect"] = Json.Truthy(Get(p, "perfect")),
                    ["layerGains"] = layerGains,
                    ["coins"] = Math.Max(0, Fnum(Get(p, "coins"))),
                    ["damageDealt"] = Math.Max(0, JsRound(Fnum(Get(p, "damageDealt")))),
                    ["bossDamage"] = Math.Max(0, JsRound(Fnum(Get(p, "bossDamage")))),
                    ["healingDone"] = Math.Max(0, JsRound(Fnum(Get(p, "healingDone")))),
                    ["deaths"] = Math.Max(0, Math.Truncate(Fnum(Get(p, "deaths")))),
                };
                pp["unitsEnd"] = unitsEnd;
                pp["unitStats"] = unitStats;
                if (Get(p, "resolved") is double rd && Fin(rd))
                    pp["resolved"] = Math.Max(0, Math.Min(total, Math.Truncate(rd)));
                perPlayer[pid] = pp;
            }
            string[] reasons = { "cleared", "timeout", "forced" };
            string reason = Get(r, "reason") as string;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["reason"] = reason != null && reasons.Contains(reason) ? reason : "forced",
                ["time"] = Math.Max(0, Math.Min(1e5, Fnum(Get(r, "time")))),
                ["killed"] = Math.Max(0, Math.Truncate(Fnum(Get(r, "killed")))),
                ["total"] = Math.Max(0, Math.Truncate(Fnum(Get(r, "total")))),
                ["perPlayer"] = perPlayer,
                ["errors"] = Math.Max(0, Math.Min(1e9, Math.Truncate(Fnum(Get(r, "errors"))))),
            };
            if (Get(r, "resolved") is double rr && Fin(rr))
                outp["resolved"] = Math.Max(0, Math.Min(Math.Max(0, Math.Truncate(Fnum(Get(r, "total")))), Math.Truncate(rr)));
            if (Get(r, "unspawned") is List<object> uns && uns.Count > 0)
            {
                var list = new List<object>();
                foreach (var o in uns.Take(400))
                {
                    if (!(o is Dictionary<string, object> u) || !IsKey(u.TryGetValue("enemyKey", out var ek) ? ek : null)) continue;
                    object tag = u.TryGetValue("tag", out var tv) ? tv : null;
                    list.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["enemyKey"] = ek,
                        ["sourcePlayerId"] = KeyOr(u.TryGetValue("sourcePlayerId", out var sp) ? sp : null),
                        ["tag"] = tag is string ts && ts.Length <= 16 ? ts : null,
                        ["time"] = Math.Max(0, Math.Min(1e6, Fnum(u.TryGetValue("time", out var tm) ? tm : null))),
                    });
                }
                outp["unspawned"] = list;
            }
            return outp;
        }

        /// <summary>把 b.result 压到帧预算内（先丢逐单位统计，再丢 leak 的 mods，首领场再丢 leak 条目）。</summary>
        public static Dictionary<string, object> FitResult(Dictionary<string, object> result, bool bossLike = false,
            double budget = RESULT_FRAME_BUDGET, string battleId = "")
        {
            int Size(Dictionary<string, object> r) => JsJson(KitShared.M(
                "t", "b.result", "battleId", battleId, "result", r, "rid", 2147483647.0)).Length;
            if (result == null || Size(result) <= budget) return result;
            var r2 = new Dictionary<string, object>(result, StringComparer.Ordinal)
            {
                ["perPlayer"] = new Dictionary<string, object>(StringComparer.Ordinal),
            };
            var per = new Dictionary<string, object>(StringComparer.Ordinal);
            r2["perPlayer"] = per;
            if (result.TryGetValue("perPlayer", out var pv) && pv is Dictionary<string, object> pps)
                foreach (var kv in pps)
                {
                    var p = kv.Value as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
                    per[kv.Key] = new Dictionary<string, object>(p, StringComparer.Ordinal) { ["unitStats"] = new List<object>() };
                }
            if (Size(r2) <= budget) return r2;
            foreach (var p in per.Values.Cast<Dictionary<string, object>>())
            {
                var src = p.TryGetValue("leaked", out var lv) && lv is List<object> ll ? ll : new List<object>();
                p["leaked"] = src.Select(l =>
                {
                    if (l is Dictionary<string, object> ld)
                        return (object)new Dictionary<string, object>(ld, StringComparer.Ordinal) { ["mods"] = null };
                    return l;
                }).ToList();
            }
            if (Size(r2) <= budget || !bossLike) return r2;
            foreach (var p in per.Values.Cast<Dictionary<string, object>>()) p["leaked"] = new List<object>();
            if (r2.TryGetValue("unspawned", out var un) && un is List<object>) r2["unspawned"] = new List<object>();
            return r2;
        }
    }
}
