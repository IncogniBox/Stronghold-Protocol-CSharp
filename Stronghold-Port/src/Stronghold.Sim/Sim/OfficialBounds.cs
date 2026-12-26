// Stronghold.Sim / OfficialBounds.cs
//
// 逐行移植自原工程 shared/plugins/officialBounds.js（官方数值上限快照）。
// 服务端 getData() 会用原版数据 remember 一次；这里按数据对象引用缓存，语义一致。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static partial class OfficialBounds
    {
        public static readonly string[] BOUND_TABLES =
        {
            "chess", "backups", "enemies", "bands", "bonds", "effects", "items", "waves", "choices", "garrisons", "tokens",
        };

        static readonly string[] SKILL_FIELDS = { "spCost", "initSp", "maxChargeTime", "increment", "charges", "maxCharges" };
        static readonly string[] ENEMY_SP_FIELDS = { "maxSp", "initSp", "increment" };

        public sealed class Snapshot
        {
            public Dictionary<string, double> bb = new Dictionary<string, double>(StringComparer.Ordinal);
            public Dictionary<string, double> fields = new Dictionary<string, double>(StringComparer.Ordinal);
            public Dictionary<string, double> bbMin = new Dictionary<string, double>(StringComparer.Ordinal);
            public Dictionary<string, double> fieldMin = new Dictionary<string, double>(StringComparer.Ordinal);
            public Dictionary<string, double> text = new Dictionary<string, double>(StringComparer.Ordinal);
        }

        static readonly ConditionalWeakTable<object, Snapshot> CACHE = new ConditionalWeakTable<object, Snapshot>();
        static Snapshot _installed;

        static bool IsPlain(object v) => v is Dictionary<string, object>;

        static void Bump(Dictionary<string, double> map, string key, double abs)
        {
            if (map.TryGetValue(key, out var prev) && !(abs > prev)) return;
            map[key] = abs;
        }

        static void BumpMin(Dictionary<string, double> map, string key, double value)
        {
            if (!(value > 0)) return;
            if (map.TryGetValue(key, out var prev) && !(value < prev)) return;
            map[key] = value;
        }

        static void EmitBb(object bb, string path, Snapshot snap)
        {
            if (bb is List<object> rows)
            {
                foreach (var row in rows)
                {
                    if (row is Dictionary<string, object> r
                        && KitShared.Get(r, "key") is string key
                        && KitShared.Get(r, "value") is double v && !double.IsNaN(v) && !double.IsInfinity(v))
                    {
                        Bump(snap.bb, key, Math.Abs(v));
                        BumpMin(snap.bbMin, key, v);
                    }
                }
                return;
            }
            if (!(bb is Dictionary<string, object> d)) return;
            foreach (var kv in d)
            {
                if (kv.Value is double n && !double.IsNaN(n) && !double.IsInfinity(n))
                {
                    Bump(snap.bb, kv.Key, Math.Abs(n));
                    BumpMin(snap.bbMin, kv.Key, n);
                }
                else if (kv.Value is Dictionary<string, object> || kv.Value is List<object>)
                    EmitBb(kv.Value, path + "." + kv.Key, snap);
            }
        }

        static bool IsSkill(Dictionary<string, object> node)
            => node.TryGetValue("skillId", out var a) && a is string
               || node.TryGetValue("prefabKey", out var b) && b is string
               || node.TryGetValue("skillType", out var c) && c is string;

        static bool IsEnemySp(Dictionary<string, object> node, string table)
            => IsPlain(KitShared.Get(node, "sp"))
               && (table == "enemies" || table == "waves")
               && (IsPlain(KitShared.Get(node, "stats")) || table == "waves");

        static void Visit(object node, string table, string path, Snapshot snap)
        {
            if (node is List<object> list)
            {
                for (int i = 0; i < list.Count; i++) Visit(list[i], table, path + "[" + i + "]", snap);
                return;
            }
            if (!(node is Dictionary<string, object> d)) return;
            if (d.TryGetValue("bb", out var bb) && (bb is Dictionary<string, object> || bb is List<object>))
                EmitBb(bb, path + ".bb", snap);
            if (d.TryGetValue("blackboard", out var bl) && bl is List<object>) EmitBb(bl, path + ".blackboard", snap);
            if (IsSkill(d))
            {
                foreach (var k in SKILL_FIELDS)
                    if (d.TryGetValue(k, out var v) && v is double n && !double.IsNaN(n) && !double.IsInfinity(n))
                    {
                        string field = "skill." + k;
                        Bump(snap.fields, field, Math.Abs(n));
                        BumpMin(snap.fieldMin, field, n);
                    }
            }
            if (IsEnemySp(d, table) && d["sp"] is Dictionary<string, object> sp)
            {
                foreach (var k in ENEMY_SP_FIELDS)
                    if (sp.TryGetValue(k, out var v) && v is double n && !double.IsNaN(n) && !double.IsInfinity(n))
                    {
                        string field = "enemy.sp." + k;
                        Bump(snap.fields, field, Math.Abs(n));
                        BumpMin(snap.fieldMin, field, n);
                    }
            }
            foreach (var kv in d)
            {
                if (kv.Key == "bb" || kv.Key == "blackboard" || kv.Key == "sp") continue;
                if (kv.Value is Dictionary<string, object> || kv.Value is List<object>)
                    Visit(kv.Value, table, path + "." + kv.Key, snap);
            }
        }

        static readonly List<(string id, Regex re)> TEXT_COUNT_PATTERNS = TextPatterns.TEXT_COUNT_PATTERNS;

        static void WalkText(object node, Snapshot snap)
        {
            if (node is string s)
            {
                foreach (var p in TEXT_COUNT_PATTERNS)
                {
                    double n = Professions.TextFinite(s, p.re, double.NaN);
                    if (!double.IsNaN(n) && !double.IsInfinity(n) && n >= 0) Bump(snap.text, p.id, n);
                }
                return;
            }
            if (node is List<object> list)
            {
                foreach (var v in list) WalkText(v, snap);
                return;
            }
            if (node is Dictionary<string, object> d)
                foreach (var kv in d) WalkText(kv.Value, snap);
        }

        static Snapshot Scan(Dictionary<string, object> data)
        {
            var snap = new Snapshot();
            if (data != null)
            {
                foreach (var table in BOUND_TABLES)
                    if (data.TryGetValue(table, out var t) && t != null) Visit(t, table, table, snap);
                foreach (var table in BOUND_TABLES)
                    if (data.TryGetValue(table, out var t) && t != null) WalkText(t, snap);
            }
            return snap;
        }

        /// <summary>用原版数据缓存一次（同一对象不重复扫描）。</summary>
        public static Snapshot Remember(Dictionary<string, object> data)
        {
            if (data == null) return new Snapshot();
            if (CACHE.TryGetValue(data, out var hit)) return hit;
            var snap = Scan(data);
            CACHE.Add(data, snap);
            return snap;
        }

        /// <summary>安装一份快照（内容集自带的 bounds）。</summary>
        public static Snapshot Install(Snapshot snapshot)
        {
            _installed = snapshot ?? new Snapshot();
            return _installed;
        }

        public static bool Ready => Current() != null;

        static Snapshot Current() => _installed;

        /// <summary>从数据源读取缓存（DataSource 构造时调用）。多次调用取并集：先到的是部分表也不影响后到的完整表。</summary>
        public static void EnsureFrom(Dictionary<string, object> raw)
        {
            if (raw == null) return;
            var snap = Remember(raw);
            if (_installed == null) { _installed = snap; return; }
            MergeInto(_installed.bb, snap.bb, false);
            MergeInto(_installed.fields, snap.fields, false);
            MergeInto(_installed.bbMin, snap.bbMin, true);
            MergeInto(_installed.fieldMin, snap.fieldMin, true);
            MergeInto(_installed.text, snap.text, false);
        }

        static void MergeInto(Dictionary<string, double> target, Dictionary<string, double> add, bool keepMin)
        {
            foreach (var kv in add)
            {
                if (!target.TryGetValue(kv.Key, out var cur)) { target[kv.Key] = kv.Value; continue; }
                target[kv.Key] = keepMin ? Math.Min(cur, kv.Value) : Math.Max(cur, kv.Value);
            }
        }

        public static double? BbMax(string key)
            => Current()?.bb.TryGetValue(key, out var v) == true ? v : (double?)null;

        public static double? FieldMax(string name)
            => Current()?.fields.TryGetValue(name, out var v) == true ? v : (double?)null;

        public static double? TextMax(string id)
            => Current()?.text.TryGetValue(id, out var v) == true ? v : (double?)null;

        /// <summary>某个键的最小正值（先黑板后字段），没有则 0。</summary>
        public static double PositiveMin(string key)
        {
            var c = Current();
            if (c == null || string.IsNullOrEmpty(key)) return 0;
            if (c.bbMin.TryGetValue(key, out var v)) return v;
            if (c.fieldMin.TryGetValue(key, out var f)) return f;
            return 0;
        }

        /// <summary>dataBound：上限 = max(10 × 官方绝对值, 64)。</summary>
        public static double DataBound(double? officialMax)
        {
            if (!officialMax.HasValue || double.IsNaN(officialMax.Value) || double.IsInfinity(officialMax.Value) || officialMax.Value < 0)
                return Limits.PLUGIN_BOUND_FLOOR;
            return Math.Max(Limits.PLUGIN_BOUND_FACTOR * officialMax.Value, Limits.PLUGIN_BOUND_FLOOR);
        }
    }
}
