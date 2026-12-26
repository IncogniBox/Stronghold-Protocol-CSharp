// Stronghold.Sim / StudioScenario.cs
//
// 逐行移植自原工程 shared/studio/scenario.js：Studio 沙盒场景格式（与普通房间无关）的形状校验与受限 JSON 解析。
// [ASSUMED] 工作/尺寸上限是作者层的限制；语义校验在服务端。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    /// <summary>场景形状错误（路径 + 原因；消息格式 `path: reason`）。</summary>
    public sealed class ScenarioError : Exception
    {
        public readonly string path;
        public readonly string reason;
        public ScenarioError(string path, string reason) : base(path + ": " + reason)
        {
            this.path = path;
            this.reason = reason;
        }
    }

    public static class StudioScenario
    {
        public const int SCENARIO_VERSION = 1;
        public const int SCENARIO_BYTES = 512 * 1024;
        public const string LAST_SCENARIO = "sp.studio.console.v1";
        public static readonly List<object> SPEEDS = new List<object> { 0.25, 0.5, 1.0, 2.0, 4.0, 8.0 };

        static readonly Regex ID_RE = new Regex("^[A-Za-z0-9_-]{1,100}$", RegexOptions.CultureInvariant);
        static readonly Regex DIGITS_RE = new Regex("^[0-9]+$", RegexOptions.CultureInvariant);
        static readonly HashSet<string> FORBIDDEN_KEYS = new HashSet<string>(StringComparer.Ordinal)
        {
            "__proto__", "prototype", "constructor",
        };

        static object Get(object o, string k) => o is Dictionary<string, object> d ? Json.Get(d, k) : null;
        static bool Has(Dictionary<string, object> d, string k) => d.ContainsKey(k);

        public static object CloneScenario(object value) => Json.Parse(RecordDiff.Stringify(value));

        public static Dictionary<string, object> EmptyPlayer() => KitShared.M(
            "units", new List<object>(), "bonds", new Dictionary<string, object>(StringComparer.Ordinal),
            "bandId", null, "choices", new List<object>(),
            "deviceOverrides", new Dictionary<string, object>(StringComparer.Ordinal), "handUnits", 0.0);

        /// <summary>属于所选战场/阵营的设备别名（炮台可以正好在战斗矩形之外）。</summary>
        public static List<object> ScenarioDevices(object stage, object scenario, object side)
        {
            bool boss = Get(scenario, "kind") is string kind && (kind == "boss" || kind == "hidden");
            var devs = Get(stage, "devices") is List<object> dl ? dl : new List<object>();
            int playerCount = Get(scenario, "players") is List<object> pl ? pl.Count : 0;
            var outp = new List<object>();
            foreach (var d in devs)
            {
                if (!(d is Dictionary<string, object> dd)) continue;
                if (!Json.Truthy(Json.Get(dd, "alias"))) continue;
                var pos = Json.Get(dd, "pos") as List<object>;
                if (pos == null || pos.Count < 2) continue;
                double r = pos[0] is double rd ? rd : double.NaN;
                double c = pos[1] is double cd ? cd : double.NaN;
                bool inBand = boss ? r < 6 : r >= 7 && r <= 12;
                if (!inBand) continue;
                bool sideOk = boss && playerCount == 1 ? true
                    : side is double sd && sd == 1 ? c >= 11 : c <= 10;
                if (sideOk) outp.Add(d);
            }
            return outp;
        }

        public static Dictionary<string, object> NewScenario() => KitShared.M(
            "v", (double)SCENARIO_VERSION, "name", "", "stageId", "act1autochess_m01", "kind", "normal",
            "modeId", "mode_single_normal", "round", 1.0, "seed", 1.0, "seconds", 240.0, "waveId", null,
            "bossId", null, "enemyMode", "official", "enemies", new List<object>(), "bounties", new List<object>(),
            "players", new List<object> { EmptyPlayer() }, "flags", new Dictionary<string, object>(StringComparer.Ordinal));

        public static void Fail(string path, string reason) => throw new ScenarioError(path, reason);

        // ---- 形状原语 ----

        public static Dictionary<string, object> Object(object o, string path)
        {
            if (!(o is Dictionary<string, object> d)) { Fail(path, "object"); return null; }
            foreach (var k in d.Keys)
                if (FORBIDDEN_KEYS.Contains(k)) Fail(path, "key");
            return d;
        }

        public static void Keys(object o, List<string> allowed, string path)
        {
            var d = Object(o, path);
            foreach (var k in d.Keys)
                if (!allowed.Contains(k)) Fail(path + "." + k, "unsupported");
        }

        public static double Number(object v, double lo, double hi, string path, bool integer = false)
        {
            if (!(v is double d) || double.IsNaN(d) || double.IsInfinity(d) || d < lo || d > hi || (integer && Math.Floor(d) != d))
                Fail(path, "number");
            return (double)v;
        }

        public static List<object> Array(object v, double max, string path)
        {
            if (!(v is List<object> l) || l.Count > max) Fail(path, "array");
            return (List<object>)v;
        }

        public static object OneOf(object v, List<object> choices, string path)
        {
            if (!choices.Any(c => JsSame(c, v))) Fail(path, "value");
            return v;
        }

        static bool JsSame(object a, object b)
        {
            if (a == null || b == null) return a == null && b == null;
            if (a is string sa && b is string sb) return sa == sb;
            if (a is double da && b is double db) return !double.IsNaN(da) && da.Equals(db);
            if (a is bool ba && b is bool bb) return ba == bb;
            return ReferenceEquals(a, b);
        }

        public static string Identifier(object v, string path)
        {
            if (!(v is string s) || !ID_RE.IsMatch(s)) Fail(path, "id");
            return (string)v;
        }

        public static bool Bool(object v, string path)
        {
            if (!(v is bool b)) Fail(path, "boolean");
            return (bool)v;
        }

        // ---- 解析 ----

        /// <summary>受限 JSON 解析（不改动上一份好场景）；语义校验在服务端。</summary>
        public static object ParseScenario(object text)
        {
            if (!(text is string s)) { Fail("scenario", "size"); return null; }
            if (s.Length > SCENARIO_BYTES) Fail("scenario", "size");
            long bytes = 0;
            for (int i = 0; i < s.Length; i++)
            {
                int n;
                if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                {
                    n = char.ConvertToUtf32(s[i], s[i + 1]);
                    i++;
                }
                else n = s[i];
                bytes += n < 128 ? 1 : n < 2048 ? 2 : n < 65536 ? 3 : 4;
            }
            if (bytes > SCENARIO_BYTES) Fail("scenario", "size");
            object value;
            try { value = Json.Parse(s); }
            catch { Fail("scenario", "json"); return null; }
            return ValidateShape(value);
        }

        // ---- 整图校验 ----

        public static Dictionary<string, object> ValidateShape(object s)
        {
            var d = (Dictionary<string, object>)Object(s, "scenario");
            Keys(d, new List<string>
            {
                "v", "name", "stageId", "kind", "modeId", "round", "seed", "seconds", "waveId", "bossId",
                "enemyMode", "enemies", "bounties", "players", "flags",
            }, "scenario");
            if (!(Json.Get(d, "v") is double ver) || ver != SCENARIO_VERSION) Fail("v", "version");
            if (!(Json.Get(d, "name") is string name) || name.Length > 120) Fail("name", "size");
            Identifier(Json.Get(d, "stageId"), "stageId");
            Identifier(Json.Get(d, "modeId"), "modeId");
            var kind = (string)OneOf(Json.Get(d, "kind"), new List<object> { "normal", "boss", "hidden", "unite" }, "kind");
            OneOf(Json.Get(d, "enemyMode"), new List<object> { "official", "custom" }, "enemyMode");
            Number(Json.Get(d, "round"), 1, 15, "round", true);
            Number(Json.Get(d, "seed"), 1, 0xffffffff, "seed", true);
            Number(Json.Get(d, "seconds"), 1, 1200, "seconds");
            if (!Has(d, "waveId") || Json.Get(d, "waveId") != null) Identifier(Json.Get(d, "waveId"), "waveId");
            if (!Has(d, "bossId") || Json.Get(d, "bossId") != null) Identifier(Json.Get(d, "bossId"), "bossId");
            var players = Array(Json.Get(d, "players"), kind == "normal" ? 1 : 2, "players");
            if (players.Count == 0) Fail("players", "empty");
            var uids = new HashSet<double>();
            for (int pi = 0; pi < players.Count; pi++)
            {
                var path = "players[" + pi + "]";
                var p = (Dictionary<string, object>)Object(players[pi], path);
                Keys(p, new List<string>
                {
                    "units", "bonds", "bandId", "choices", "deviceOverrides", "handUnits", "facts",
                }, path);
                double handUnits = Number(Json.Get(p, "handUnits"), 0, 15, path + ".handUnits", true);
                if (Has(p, "facts"))
                {
                    var facts = (Dictionary<string, object>)Object(Json.Get(p, "facts"), path + ".facts");
                    Keys(facts, new List<string> { "shopLevel", "funds", "handChess", "roundStats", "extraBands" }, path + ".facts");
                    if (Has(facts, "shopLevel")) Number(Json.Get(facts, "shopLevel"), 1, 6, "facts.shopLevel", true);
                    if (Has(facts, "funds")) Number(Json.Get(facts, "funds"), 0, 9999, "facts.funds", true);
                    if (Has(facts, "handChess")) Number(Json.Get(facts, "handChess"), 0, handUnits, "facts.handChess", true);
                    if (Has(facts, "extraBands"))
                        foreach (var id in Array(Json.Get(facts, "extraBands"), 4, "facts.extraBands"))
                            Identifier(id, "facts.extraBands");
                    if (Has(facts, "roundStats"))
                    {
                        var rs = (Dictionary<string, object>)Object(Json.Get(facts, "roundStats"), "facts.roundStats");
                        Keys(rs, new List<string> { "refreshes", "buys", "sells", "spent", "gainedChess", "arts" }, "facts.roundStats");
                        foreach (var kv in rs) Number(kv.Value, 0, 10000, "facts.roundStats." + kv.Key, true);
                    }
                }
                if (!Has(p, "bandId") || Json.Get(p, "bandId") != null) Identifier(Json.Get(p, "bandId"), path + ".bandId");
                var bonds = (Dictionary<string, object>)Object(Json.Get(p, "bonds"), path + ".bonds");
                var overrides = (Dictionary<string, object>)Object(Json.Get(p, "deviceOverrides"), path + ".deviceOverrides");
                if (bonds.Count > 32 || overrides.Count > 256) Fail(path, "size");
                foreach (var kv in bonds)
                {
                    Identifier(kv.Key, path + ".bonds");
                    var b = (Dictionary<string, object>)Object(kv.Value, path + ".bonds." + kv.Key);
                    Keys(b, new List<string> { "tier", "layers" }, path + ".bonds." + kv.Key);
                    Number(Json.Get(b, "tier"), 0, 10, path + ".bonds." + kv.Key + ".tier", true);
                    Number(Json.Get(b, "layers"), 0, 999, path + ".bonds." + kv.Key + ".layers", true);
                }
                foreach (var kv in overrides)
                {
                    if (kv.Key.Length > 150) Fail(path + ".deviceOverrides", "size");
                    Bool(kv.Value, path + ".deviceOverrides." + kv.Key);
                }
                foreach (var id in Array(Json.Get(p, "choices"), 32, path + ".choices"))
                    Identifier(id, path + ".choices");

                foreach (var uObj in Array(Json.Get(p, "units"), 36, path + ".units"))
                {
                    var u = (Dictionary<string, object>)Object(uObj, path + ".unit");
                    Keys(u, new List<string>
                    {
                        "uid", "kind", "chessId", "tokenId", "ownerUid", "row", "col", "dir", "items",
                        "skillIndex", "moduleId", "potential", "cultivate", "carryState", "standIn", "diy",
                    }, path + ".unit");
                    double uid = Number(Json.Get(u, "uid"), 1, 10000, "uid", true);
                    if (!uids.Add(uid)) Fail("uid", "duplicate");
                    var uk = (string)OneOf(Json.Get(u, "kind"), new List<object> { "chess", "token" }, "unit.kind");
                    Number(Json.Get(u, "row"), 9, 12, "unit.row", true);
                    Number(Json.Get(u, "col"), 2, 10, "unit.col", true);
                    OneOf(Json.Get(u, "dir"), new List<object> { "UP", "RIGHT", "DOWN", "LEFT" }, "unit.dir");
                    if (uk == "token")
                    {
                        Identifier(Json.Get(u, "tokenId"), "unit.tokenId");
                        Number(Json.Get(u, "ownerUid"), 1, 10000, "unit.ownerUid", true);
                        foreach (var k in new[] { "chessId", "items", "skillIndex", "moduleId", "potential", "cultivate", "standIn", "diy" })
                            if (Has(u, k)) Fail("unit." + k, "unsupported");
                    }
                    else
                    {
                        Identifier(Json.Get(u, "chessId"), "unit.chessId");
                        if (Has(u, "tokenId") || Has(u, "ownerUid")) Fail("unit", "unsupported");
                        foreach (var id in Array(Json.Get(u, "items"), 2, "unit.items"))
                            Identifier(id, "unit.items");
                        if (Has(u, "skillIndex")) Number(Json.Get(u, "skillIndex"), 0, 9, "unit.skillIndex", true);
                        if (Has(u, "moduleId")) Identifier(Json.Get(u, "moduleId"), "unit.moduleId");
                        if (Has(u, "potential")) Number(Json.Get(u, "potential"), 1, 6, "unit.potential", true);
                        if (Has(u, "cultivate")) Number(Json.Get(u, "cultivate"), 0, 3, "unit.cultivate", true);
                        if (Has(u, "standIn")) OneOf(Json.Get(u, "standIn"), new List<object> { true }, "unit.standIn");
                        if (Has(u, "diy"))
                        {
                            var diy = (Dictionary<string, object>)Object(Json.Get(u, "diy"), "unit.diy");
                            Keys(diy, new List<string> { "charId", "skillIndex", "uniEquipId" }, "unit.diy");
                            Identifier(Json.Get(diy, "charId"), "unit.diy.charId");
                            if (Json.Get(diy, "skillIndex") != null) Number(Json.Get(diy, "skillIndex"), 0, 9, "unit.diy.skillIndex", true);
                            if (Json.Get(diy, "uniEquipId") != null) Identifier(Json.Get(diy, "uniEquipId"), "unit.diy.uniEquipId");
                        }
                    }
                    if (Has(u, "carryState"))
                    {
                        var cs = (Dictionary<string, object>)Object(Json.Get(u, "carryState"), "unit.carryState");
                        Keys(cs, new List<string> { "hpPct", "sp", "down" }, "unit.carryState");
                        if (Has(cs, "hpPct")) Number(Json.Get(cs, "hpPct"), 0, 1, "unit.carryState.hpPct");
                        if (Has(cs, "sp")) Number(Json.Get(cs, "sp"), 0, 10000, "unit.carryState.sp");
                        if (Has(cs, "down")) Bool(Json.Get(cs, "down"), "unit.carryState.down");
                    }
                }
            }

            double total = 0;
            foreach (var eObj in Array(Json.Get(d, "enemies"), 100, "enemies"))
            {
                var e = (Dictionary<string, object>)Object(eObj, "enemy");
                Keys(e, new List<string> { "enemyKey", "count", "routeIndex", "time", "interval" }, "enemy");
                Identifier(Json.Get(e, "enemyKey"), "enemy.enemyKey");
                double count = Number(Json.Get(e, "count"), 1, 100, "enemy.count", true);
                Number(Json.Get(e, "routeIndex"), 0, 255, "enemy.routeIndex", true);
                Number(Json.Get(e, "time"), 0, 1200, "enemy.time");
                Number(Json.Get(e, "interval"), 0, 120, "enemy.interval");
                total += count;
            }
            if (total > 500) Fail("enemies", "size");
            foreach (var id in Array(Json.Get(d, "bounties"), 16, "bounties"))
                Identifier(id, "bounties");
            var flags = (Dictionary<string, object>)Object(Json.Get(d, "flags"), "flags");
            Keys(flags, new List<string> { "dpInit", "dpPerSec", "dpMax", "layerGainsEnabled", "startOpCooldown" }, "flags");
            foreach (var kv in flags)
            {
                if (kv.Key == "layerGainsEnabled") Bool(kv.Value, "flags." + kv.Key);
                else Number(kv.Value, 0, kv.Key == "startOpCooldown" ? 120 : 99, "flags." + kv.Key);
            }
            return (Dictionary<string, object>)CloneScenario(d);
        }
    }
}
