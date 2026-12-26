// Stronghold.Sim / TestMode.cs
//
// 逐行移植自原工程 shared/testMode.js：对局测试控制台（g.test）的命令目录与严格解析。
//
// 边界是绝对的（越界是错误，不是夹到边界）：资金 0..99999、LP 0..999、队伍 LP 0..9999、盟约层数
// 0..BOND_LAYER_CAP、商店 1..12 格、回合 1..99。目录里没有的形状是 BAD_MSG；字段类型或范围不对是 BAD_TARGET。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class TestMode
    {
        public static readonly double TEST_FUNDS_MAX = 99999;
        public static readonly double TEST_LP_MAX = 999;
        public static readonly double TEST_TEAM_LP_MAX = 9999;
        public static readonly double TEST_LAYERS_MAX = Constants.BOND_LAYER_CAP;
        public static readonly double TEST_SHOP_SLOTS_MAX = 12;
        public static readonly double TEST_ROUND_MAX = 99;
        public static readonly double TEST_RATE_COUNT = 8;
        public static readonly double TEST_RATE_WINDOW_MS = 10000;
        public static readonly double TEST_LOG_CAP = 200;
        public static readonly double TEST_PUBLIC_LOG = 12;

        public static readonly List<string> TEST_COMMANDS = new List<string>
        {
            "funds", "chess", "item", "token", "lp", "hp", "teamLp", "round", "phase",
            "shop", "timers", "bond", "strategy", "level", "bounty", "choice",
            // 「全量模拟」：往本回合的出怪表里现场加敌人（只在 dev 房间接受）
            "spawnEnemy",
        };

        public static readonly List<string> TEST_PHASES = new List<string>
        {
            "advance", "battleCheck", "prep", "sp", "combat",
        };

        static readonly HashSet<string> CMD = new HashSet<string>(TEST_COMMANDS, StringComparer.Ordinal);
        static readonly HashSet<string> PHASES = new HashSet<string>(TEST_PHASES, StringComparer.Ordinal);

        /// <summary>`args` 缺省的哨兵（undefined ≠ null：前者是 {}，后者是 BAD_MSG）。</summary>
        public static readonly object Undefined = new object();

        const double TEST_ARG_STR = 64;
        const double TEST_CMD_STR = 16;
        const double TEST_ARG_DEPTH = 4;
        const double TEST_ARG_KEYS = 8;
        const double TEST_ARG_ARRAY = 16;

        static readonly Regex ID_RE = new Regex("^[A-Za-z0-9_\\-.:]+$", RegexOptions.CultureInvariant);
        static readonly HashSet<string> FORBIDDEN_IDS = new HashSet<string>(StringComparer.Ordinal)
        {
            "__proto__", "prototype", "constructor",
        };

        static object Get(object o, string k) => o is Dictionary<string, object> d ? Json.Get(d, k) : null;
        static bool IsInt(object v, double lo, double hi)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d && d >= lo && d <= hi;
        static bool IsId(object v)
            => v is string s && s.Length > 0 && s.Length <= 64 && !FORBIDDEN_IDS.Contains(s) && ID_RE.IsMatch(s);
        static bool IsPlain(object v) => DataUtils.IsPlain(v);

        public static bool IsTestCommand(object v) => v is string s && CMD.Contains(s);

        /// <summary>拒绝过大的 g.test 体（在任何 journal 克隆之前）。</summary>
        public static object GuardTestMessage(object msg)
        {
            if (!(msg is Dictionary<string, object> m)) return msg;
            if (!(Json.Get(m, "t") is string t) || t != "g.test") return msg;

            var oversize = Json.Get(m, "oversize");
            if (oversize is string os && (os == "BAD_TARGET" || os == "BAD_MSG"))
                return KitShared.M("t", "g.test", "cmd", IsTestCommand(Json.Get(m, "cmd")) ? Json.Get(m, "cmd") : "invalid",
                    "oversize", os);

            bool cmdOk = IsTestCommand(Json.Get(m, "cmd"));
            string problem = null;
            var cmd = Json.Get(m, "cmd");
            if (cmd != null && !(cmd is string)) problem = "BAD_MSG";
            else if (cmd is string cs && cs.Length > TEST_CMD_STR) problem = "BAD_MSG";
            if (problem == null && m.ContainsKey("args")) problem = ScanTestValue(m["args"], 0);
            if (problem == null)
            {
                if (m.Count > TEST_ARG_KEYS) problem = "BAD_MSG";
                foreach (var k in m.Keys)
                {
                    if (problem != null) break;
                    if (k == "t" || k == "cmd" || k == "args" || k == "oversize" || k == "rid") continue;
                    problem = "BAD_MSG";
                }
            }
            if (problem == null) return msg;
            return KitShared.M("t", "g.test", "cmd", cmdOk ? cmd : "invalid", "oversize", problem);
        }

        static string ScanTestValue(object v, int depth)
        {
            if (v is string s) return s.Length > TEST_ARG_STR ? "BAD_TARGET" : null;
            if (v == null) return null;
            if (!(v is Dictionary<string, object>) && !(v is List<object>)) return null;
            if (depth > TEST_ARG_DEPTH) return "BAD_MSG";
            if (v is List<object> list)
            {
                if (list.Count > TEST_ARG_ARRAY) return "BAD_MSG";
                foreach (var x in list)
                {
                    var p = ScanTestValue(x, depth + 1);
                    if (p != null) return p;
                }
                return null;
            }
            var d = (Dictionary<string, object>)v;
            if (d.Count > TEST_ARG_KEYS) return "BAD_MSG";
            foreach (var kv in d)
            {
                if (kv.Key.Length > TEST_ARG_STR) return "BAD_TARGET";
                var p = ScanTestValue(kv.Value, depth + 1);
                if (p != null) return p;
            }
            return null;
        }

        static bool Exact(object args, List<string> keys, out Dictionary<string, object> outp)
        {
            outp = null;
            object a = ReferenceEquals(args, Undefined) ? new Dictionary<string, object>(StringComparer.Ordinal) : args;
            if (!IsPlain(a)) return false;
            var d = (Dictionary<string, object>)a;
            if (d.Count > 8) return false;
            foreach (var k in d.Keys) if (!keys.Contains(k)) return false;
            outp = d;
            return true;
        }

        static Dictionary<string, object> Err(string code) => KitShared.M("error", code);

        /// <summary>严格解析一条 g.test 体：{ error } 或 { args }（只含该命令接受的字段）。</summary>
        public static Dictionary<string, object> ParseTestArgs(object cmd, object args = null)
        {
            if (!IsTestCommand(cmd)) return Err("BAD_MSG");
            var c = (string)cmd;
            switch (c)
            {
                case "funds":
                {
                    if (!Exact(args, new List<string> { "amount" }, out var r)) return Err("BAD_MSG");
                    if (!IsInt(Get(r, "amount"), 0, TEST_FUNDS_MAX)) return Err("BAD_TARGET");
                    return KitShared.M("args", KitShared.M("amount", Get(r, "amount")));
                }
                case "chess":
                case "item":
                case "bounty":
                {
                    var key = c == "bounty" ? "enemyKey" : "id";
                    if (!Exact(args, new List<string> { key }, out var r)) return Err("BAD_MSG");
                    if (!IsId(Get(r, key))) return Err("BAD_TARGET");
                    return KitShared.M("args", KitShared.M(key, Get(r, key)));
                }
                case "token":
                {
                    if (!Exact(args, new List<string> { "id", "ownerUid" }, out var r)) return Err("BAD_MSG");
                    if (!IsId(Get(r, "id")) || !IsInt(Get(r, "ownerUid"), 1, 2147483648.0)) return Err("BAD_TARGET");
                    return KitShared.M("args", KitShared.M("id", Get(r, "id"), "ownerUid", Get(r, "ownerUid")));
                }
                case "lp":
                case "hp":
                case "teamLp":
                {
                    double hi = c == "lp" ? TEST_LP_MAX : c == "teamLp" ? TEST_TEAM_LP_MAX : 1e9;
                    if (!Exact(args, new List<string> { "value" }, out var r)) return Err("BAD_MSG");
                    if (!IsInt(Get(r, "value"), 0, hi)) return Err("BAD_TARGET");
                    return KitShared.M("args", KitShared.M("value", Get(r, "value")));
                }
                case "round":
                {
                    if (!Exact(args, new List<string> { "round" }, out var r)) return Err("BAD_MSG");
                    if (!IsInt(Get(r, "round"), 1, TEST_ROUND_MAX)) return Err("BAD_TARGET");
                    return KitShared.M("args", KitShared.M("round", Get(r, "round")));
                }
                case "phase":
                {
                    if (!Exact(args, new List<string> { "name" }, out var r)) return Err("BAD_MSG");
                    if (!(Get(r, "name") is string n && PHASES.Contains(n))) return Err("BAD_TARGET");
                    return KitShared.M("args", KitShared.M("name", Get(r, "name")));
                }
                case "shop":
                {
                    if (!Exact(args, new List<string> { "slots" }, out var r)) return Err("BAD_MSG");
                    var slots = Get(r, "slots");
                    if (!(slots is List<object> slotList) || slotList.Count < 1 || slotList.Count > TEST_SHOP_SLOTS_MAX)
                        return Err("BAD_TARGET");
                    var outp = new List<object>();
                    foreach (var s in slotList)
                    {
                        if (!(s is Dictionary<string, object> sd) || sd.Count != 2 || !sd.ContainsKey("kind") || !sd.ContainsKey("id"))
                            return Err("BAD_MSG");
                        var kind = Json.Get(sd, "kind");
                        if (!(kind is string ks && (ks == "chess" || ks == "item"))) return Err("BAD_TARGET");
                        if (!IsId(Json.Get(sd, "id"))) return Err("BAD_TARGET");
                        outp.Add(KitShared.M("kind", kind, "id", Json.Get(sd, "id")));
                    }
                    return KitShared.M("args", KitShared.M("slots", outp));
                }
                case "timers":
                {
                    if (!Exact(args, new List<string> { "on" }, out var r)) return Err("BAD_MSG");
                    if (!(Get(r, "on") is bool)) return Err("BAD_TARGET");
                    return KitShared.M("args", KitShared.M("on", Get(r, "on")));
                }
                case "bond":
                {
                    if (!Exact(args, new List<string> { "id", "layers", "count" }, out var r)) return Err("BAD_MSG");
                    if (!IsId(Get(r, "id")) || !IsInt(Get(r, "layers"), 0, TEST_LAYERS_MAX)) return Err("BAD_TARGET");
                    if (r.ContainsKey("count") && !IsInt(Get(r, "count"), 0, 99)) return Err("BAD_TARGET");
                    var o = KitShared.M("id", Get(r, "id"), "layers", Get(r, "layers"));
                    if (r.ContainsKey("count")) o["count"] = Get(r, "count");
                    return KitShared.M("args", o);
                }
                case "strategy":
                {
                    if (!Exact(args, new List<string> { "id", "resetLp" }, out var r)) return Err("BAD_MSG");
                    if (!IsId(Get(r, "id"))) return Err("BAD_TARGET");
                    var o = KitShared.M("id", Get(r, "id"));
                    if (r.ContainsKey("resetLp"))
                    {
                        if (!(Get(r, "resetLp") is bool)) return Err("BAD_TARGET");
                        o["resetLp"] = Get(r, "resetLp");
                    }
                    return KitShared.M("args", o);
                }
                case "level":
                {
                    if (!Exact(args, new List<string>(), out _)) return Err("BAD_MSG");
                    return KitShared.M("args", new Dictionary<string, object>(StringComparer.Ordinal));
                }
                case "choice":
                {
                    if (!Exact(args, new List<string> { "idx", "choiceId" }, out var r)) return Err("BAD_MSG");
                    if (!IsInt(Get(r, "idx"), 0, 5)) return Err("BAD_TARGET");
                    var o = KitShared.M("idx", Get(r, "idx"));
                    if (r.ContainsKey("choiceId"))
                    {
                        if (!IsId(Get(r, "choiceId"))) return Err("BAD_TARGET");
                        o["choiceId"] = Get(r, "choiceId");
                    }
                    return KitShared.M("args", o);
                }
                case "spawnEnemy":
                {
                    if (!Exact(args, new List<string> { "enemyKey", "count", "routeIndex" }, out var r)) return Err("BAD_MSG");
                    if (!IsId(Get(r, "enemyKey"))) return Err("BAD_TARGET");
                    var o = KitShared.M("enemyKey", Get(r, "enemyKey"));
                    if (r.ContainsKey("count"))
                    {
                        if (!IsInt(Get(r, "count"), 1, 50)) return Err("BAD_TARGET");
                        o["count"] = Get(r, "count");
                    }
                    if (r.ContainsKey("routeIndex"))
                    {
                        if (!IsInt(Get(r, "routeIndex"), 0, 7)) return Err("BAD_TARGET");
                        o["routeIndex"] = Get(r, "routeIndex");
                    }
                    return KitShared.M("args", o);
                }
                default:
                    return Err("BAD_MSG");
            }
        }
    }
}
