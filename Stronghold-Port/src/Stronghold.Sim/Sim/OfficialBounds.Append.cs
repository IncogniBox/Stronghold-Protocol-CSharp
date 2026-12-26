// Stronghold.Sim / OfficialBounds.Append.cs
//
// 逐行移植自原工程 shared/plugins/officialBounds.js 的写入面：appendOfficialBounds / officialBbRange。
// 上限只来自 vanilla（炸弹不能抬高自己的上限）；PLUGIN_DATA_BOUND 的说明文是作者文案，保持中文原文。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class OfficialBounds
    {
        public const double STEP_TICK = 1.0 / 30.0;

        public sealed class BoundEvent
        {
            public string kind;   // "bb" | "field"
            public string key;
            public string field;
            public double value;
            public string path;
        }

        static bool Finite(double d) => !double.IsNaN(d) && !double.IsInfinity(d);

        static void EmitBbEvents(object bb, string path, Action<BoundEvent> fn)
        {
            if (bb is List<object> arr)
            {
                for (int i = 0; i < arr.Count; i++)
                {
                    if (arr[i] is Dictionary<string, object> row
                        && row.TryGetValue("key", out var k) && k is string ks
                        && row.TryGetValue("value", out var v) && v is double d && Finite(d))
                        fn(new BoundEvent { kind = "bb", key = ks, value = d, path = path + "[" + i + "].value" });
                }
                return;
            }
            if (!(bb is Dictionary<string, object> dict)) return;
            foreach (var kv in dict)
            {
                if (kv.Value is double d && Finite(d))
                    fn(new BoundEvent { kind = "bb", key = kv.Key, value = d, path = path + "." + kv.Key });
                else if (kv.Value is Dictionary<string, object> || kv.Value is List<object>)
                    EmitBbEvents(kv.Value, path + "." + kv.Key, fn);
            }
        }

        /// <summary>与 officialBounds.js 的 visit 相同：只产出事件，不做聚合。</summary>
        static void EmitVisit(object node, string table, string path, Action<BoundEvent> fn)
        {
            if (node == null) return;
            if (node is List<object> list)
            {
                for (int i = 0; i < list.Count; i++) EmitVisit(list[i], table, path + "[" + i + "]", fn);
                return;
            }
            if (!(node is Dictionary<string, object> d)) return;
            if (d.TryGetValue("bb", out var bb) && (bb is Dictionary<string, object> || bb is List<object>))
                EmitBbEvents(bb, path + ".bb", fn);
            if (d.TryGetValue("blackboard", out var bl) && bl is List<object>)
                EmitBbEvents(bl, path + ".blackboard", fn);
            if (IsSkill(d))
                foreach (var k in SKILL_FIELDS)
                    if (d.TryGetValue(k, out var v) && v is double n && Finite(n))
                        fn(new BoundEvent { kind = "field", field = "skill." + k, value = n, path = path + "." + k });
            if (IsEnemySp(d, table) && d["sp"] is Dictionary<string, object> sp)
                foreach (var k in ENEMY_SP_FIELDS)
                    if (sp.TryGetValue(k, out var v) && v is double n && Finite(n))
                        fn(new BoundEvent { kind = "field", field = "enemy.sp." + k, value = n, path = path + ".sp." + k });
            foreach (var kv in d)
            {
                if (kv.Key == "bb" || kv.Key == "blackboard" || kv.Key == "sp") continue;
                if (kv.Value is Dictionary<string, object> || kv.Value is List<object>)
                    EmitVisit(kv.Value, table, path + "." + kv.Key, fn);
            }
        }

        static string Num(double d) => GameLogicShared.JsNum(d);

        static string Str(object v)
        {
            if (v is string s) return s;
            if (v is double d) return GameLogicShared.JsNum(d);
            if (v is bool b) return b ? "true" : "false";
            return v == null ? "null" : DataUtils.JsString(v);
        }

        static string BoundMessage(string label, string key, double value, double cap, bool known, double? officialMax)
        {
            var tail = known ? "原版最大 " + Num(officialMax ?? 0) : "原版没有这个键";
            return label + " " + key + " 的值 " + Num(value) + " 超过上限 " + Num(cap) + "（" + tail + "）";
        }

        static double MinimumStep(double officialMin) => officialMin > 0 ? officialMin / 10 : STEP_TICK / 10;

        static void Exceed(Action<string, string, string> bad, BoundEvent ev,
            Dictionary<string, double> map, Dictionary<string, double> minMap, string label, string key)
        {
            bool known = map.TryGetValue(key, out var officialMax);
            double cap = DataBound(known ? officialMax : (double?)null);
            if (Math.Abs(ev.value) > cap)
                bad(ev.path, BoundMessage(label, key, ev.value, cap, known, known ? officialMax : (double?)null),
                    "PLUGIN_DATA_BOUND");
            if (!(ev.value > 0) || !PluginLimits.IsStepKey(key)) return;
            double officialMin = minMap != null && minMap.TryGetValue(key, out var mn) ? mn : 0;
            double tenth = MinimumStep(officialMin);
            if (ev.value < tenth)
            {
                var tail = officialMin > 0 ? "原版最小正值 " + Num(officialMin) : "原版没有这个键的正值";
                bad(ev.path,
                    label + " " + key + " 的值 " + Num(ev.value) + " 低于最小步长 " + Num(tenth) + "（" + tail + "）",
                    "PLUGIN_DATA_BOUND");
            }
        }

        /// <summary>对数值黑板值与文档中的循环字段报告 PLUGIN_DATA_BOUND。上限只来自 vanilla。</summary>
        public static void AppendOfficialBounds(Dictionary<string, object> data, Dictionary<string, object> vanilla,
            Action<string, string, string> bad)
        {
            var snap = Remember(vanilla);
            _installed = snap;
            foreach (var table in BOUND_TABLES)
                EmitVisit(KitShared.Get(data, table), table, table, ev =>
                {
                    if (ev.kind == "bb") Exceed(bad, ev, snap.bb, snap.bbMin, "黑板", ev.key);
                    else Exceed(bad, ev, snap.fields, snap.fieldMin, "字段", ev.field);
                });
            AppendFactionBounds(data, vanilla, bad);
            AppendConfigBounds(data, bad);
        }

        /// <summary>config 里游戏当作计数的数字（DESIGN §34.5）：一次招募的 count 是 1 到 6 的整数。</summary>
        static void AppendConfigBounds(Dictionary<string, object> data, Action<string, string, string> bad)
        {
            var offer = KitShared.Get(KitShared.Get(KitShared.Get(data, "config"), "economy"), "rewardOffer")
                as Dictionary<string, object>;
            if (offer == null || !offer.ContainsKey("count")) return;
            var v = offer["count"];
            bool ok = v is double d && Finite(d) && Math.Floor(d) == d && d >= 1
                      && d <= PluginLimits.PLUGIN_OFFER_SLOTS;
            if (!ok)
                bad("config.economy.rewardOffer.count",
                    "字段 config.economy.rewardOffer.count 的值 " + Str(v) + " 不是 1 到 "
                    + Num(PluginLimits.PLUGIN_OFFER_SLOTS) + " 的整数（一次招募最多显示 "
                    + Num(PluginLimits.PLUGIN_OFFER_SLOTS) + " 个）",
                    "PLUGIN_DATA_BOUND");
        }

        /// <summary>factions 里波次生成器当作计数与权重的数字（integration note 11）。</summary>
        static void AppendFactionBounds(Dictionary<string, object> data, Dictionary<string, object> vanilla,
            Action<string, string, string> bad)
        {
            var f = KitShared.Get(data, "factions") as Dictionary<string, object>;
            if (f == null) return;
            var v = KitShared.Get(vanilla, "factions") as Dictionary<string, object>
                    ?? new Dictionary<string, object>(StringComparer.Ordinal);

            double? MaxOf(IEnumerable<object> values)
            {
                double? m = null;
                foreach (var x in values)
                    if (x is double d && Finite(d)) m = Math.Max(m ?? 0, Math.Abs(d));
                return m;
            }

            void Check(string path, string key, object value, double? official, double hard = double.PositiveInfinity)
            {
                if (!(value is double dv)) return;
                double cap = Math.Min(DataBound(official), hard);
                if (!Finite(dv) || Math.Abs(dv) > cap)
                    bad(path, BoundMessage("字段", key, dv, cap, official.HasValue, official), "PLUGIN_DATA_BOUND");
            }

            var g = KitShared.Get(f, "generation") as Dictionary<string, object>
                    ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var vg = KitShared.Get(v, "generation") as Dictionary<string, object>
                     ?? new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in g)
            {
                if (kv.Value is Dictionary<string, object> sub)
                {
                    var vs = KitShared.Get(vg, kv.Key) as Dictionary<string, object>
                             ?? new Dictionary<string, object>(StringComparer.Ordinal);
                    var official = MaxOf(vs.Values.Cast<object>());
                    foreach (var s2 in sub)
                        Check("factions.generation." + kv.Key + "." + s2.Key, "factions.generation." + kv.Key,
                            s2.Value, official);
                    continue;
                }
                double hard = kv.Key == "minReplacedEnemyCount" || kv.Key == "maxReplacedEnemyCount"
                    ? PluginLimits.PLUGIN_ACTION_UNITS
                    : double.PositiveInfinity;
                Check("factions.generation." + kv.Key, "factions.generation." + kv.Key, kv.Value,
                    MaxOf(new[] { (object)KitShared.Get(vg, kv.Key) }), hard);
            }

            var vTypes = (KitShared.Get(v, "types") as Dictionary<string, object>
                          ?? new Dictionary<string, object>(StringComparer.Ordinal))
                .Values.OfType<Dictionary<string, object>>().ToList();
            var vEntries = (KitShared.Get(v, "entries") as Dictionary<string, object>
                            ?? new Dictionary<string, object>(StringComparer.Ordinal))
                .Values.OfType<Dictionary<string, object>>().ToList();
            foreach (var field in new[] { "count", "weight" })
            {
                var official = MaxOf(vTypes.Select(t => KitShared.Get(t, field)));
                var types = KitShared.Get(f, "types") as Dictionary<string, object>
                            ?? new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in types)
                    if (kv.Value is Dictionary<string, object> t)
                        Check("factions.types." + kv.Key + "." + field, "factions.types." + field,
                            KitShared.Get(t, field), official);
            }
            var officialWeight = MaxOf(vEntries.Select(e => KitShared.Get(e, "weight")));
            var entries = KitShared.Get(f, "entries") as Dictionary<string, object>
                          ?? new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in entries)
                if (kv.Value is Dictionary<string, object> e)
                    Check("factions.entries." + kv.Key + ".weight", "factions.entries.weight",
                        KitShared.Get(e, "weight"), officialWeight);
        }

        /// <summary>同一份官方快照给出的一个黑板键的编辑 / 准入范围。</summary>
        public static Dictionary<string, object> OfficialBbRange(object key)
        {
            double? max = key is string ks ? BbMax(ks) : null;
            double cap = DataBound(max);
            double positiveMin = PluginLimits.IsStepKey(key)
                ? MinimumStep(PositiveMin(key as string ?? ""))
                : 0;
            return KitShared.M("max", cap, "min", -cap, "officialMax", max ?? 0.0, "positiveMin", positiveMin);
        }
    }
}
