// Stronghold.Sim / DiyBring.cs
//
// 逐行移植自上游 0.4 的 shared/diyBring.js —— 规程「选择自编」的带入选拔：
// 每档上限表、严格校验、未选择时的默认带入、以及机器人按盟约覆盖度排序的带入。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class DiyBring
    {
        static object Get(object o, string k) => KitShared.Get(o, k);

        /// <summary>`diyBringLimitsOf(config)`：没有 `CUSTOM_CHECK` 进入步或没有上限表时返回 null。</summary>
        public static Dictionary<int, double> LimitsOf(Dictionary<string, object> config)
        {
            var steps = Get(Get(config, "timers"), "enterSteps") as List<object>;
            if (steps == null || !steps.Any(s => s is Dictionary<string, object> d
                    && Equals(Get(d, "step"), "CUSTOM_CHECK")))
                return null;
            var raw = Get(config, "diyBringLimits") as Dictionary<string, object>;
            if (raw == null) return null;
            var outp = new Dictionary<int, double>();
            foreach (var kv in raw)
            {
                if (kv.Key.Length == 0 || !kv.Key.All(ch => ch >= '0' && ch <= '9')) continue;
                if (!(kv.Value is double v) || double.IsNaN(v) || double.IsInfinity(v)) continue;
                if (Math.Floor(v) != v || v < 0 || v > 12) continue;
                if (!int.TryParse(kv.Key, out var tier)) continue;
                outp[tier] = v;
            }
            return outp.Count > 0 ? outp : null;
        }

        /// <summary>`diyBringCap(limits, tier)`：该档的上限；表里没写这一档返回 null。</summary>
        public static double? Cap(Dictionary<int, double> limits, double? tier)
        {
            if (limits == null || !tier.HasValue || double.IsNaN(tier.Value) || double.IsInfinity(tier.Value)) return null;
            if (Math.Floor(tier.Value) != tier.Value) return null;
            return limits.TryGetValue((int)tier.Value, out var cap) ? cap : (double?)null;
        }

        public sealed class CheckResult
        {
            public bool ok;
            public List<string> slots;
            public string error;
            public string detail;
        }

        /// <summary>`checkDiyBring(slots, ctx)`：非法槽 / 重复 / 被禁盟约 / 未知档 / 超档都拒绝整张清单。</summary>
        public static CheckResult Check(List<object> slots, Dictionary<string, object> roster,
            HashSet<string> banned, Dictionary<int, double> limits, Func<string, double?> tierOf)
        {
            if (slots == null || slots.Count > 12)
                return new CheckResult { error = "BAD_MSG", detail = "bad diy bring" };
            var bad = banned ?? new HashSet<string>(StringComparer.Ordinal);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var counts = new Dictionary<int, int>();
            var kept = new List<string>();
            foreach (var raw in slots)
            {
                if (!(raw is string id) || roster == null || !roster.ContainsKey(id))
                    return new CheckResult { error = "BAD_TARGET", detail = "not in roster" };
                if (seen.Contains(id)) return new CheckResult { error = "BAD_TARGET", detail = "duplicate" };
                if (bad.Contains(id)) return new CheckResult { error = "BAD_TARGET", detail = "banned bond" };
                double? tier = tierOf(id);
                double? cap = Cap(limits, tier);
                if (!cap.HasValue) return new CheckResult { error = "BAD_TARGET", detail = "tier" };
                int t = (int)tier.Value;
                counts[t] = counts.TryGetValue(t, out var n) ? n + 1 : 1;
                if (counts[t] > cap.Value) return new CheckResult { error = "BAD_TARGET", detail = "cap" };
                seen.Add(id);
                kept.Add(id);
            }
            return new CheckResult { ok = true, slots = kept };
        }

        /// <summary>`defaultDiyBring(slotIds, ctx)`：按清单顺序带到每档上限为止（未选择时的默认）。</summary>
        public static List<string> Default(List<string> slotIds, Dictionary<string, object> roster,
            HashSet<string> banned, Dictionary<int, double> limits, Func<string, double?> tierOf)
        {
            var bad = banned ?? new HashSet<string>(StringComparer.Ordinal);
            var counts = new Dictionary<int, int>();
            var outp = new List<string>();
            foreach (var id in slotIds ?? new List<string>())
            {
                if (roster == null || !roster.ContainsKey(id) || bad.Contains(id)) continue;
                double? tier = tierOf(id);
                double? cap = Cap(limits, tier);
                if (!cap.HasValue) continue;
                int t = (int)tier.Value;
                counts[t] = counts.TryGetValue(t, out var n) ? n : 0;
                if (counts[t] >= cap.Value) continue;
                counts[t]++;
                outp.Add(id);
            }
            return outp;
        }

        /// <summary>`botPickDiy(slotIds, ctx)`：合法槽按盟约覆盖度、charId、槽 id 排序后带到上限。</summary>
        public static List<string> BotPick(List<string> slotIds, Dictionary<string, object> roster,
            HashSet<string> banned, Dictionary<int, double> limits, Func<string, double?> tierOf,
            Func<string, (int count, string charId)> rank)
        {
            var bad = banned ?? new HashSet<string>(StringComparer.Ordinal);
            var legal = new List<string>();
            foreach (var id in slotIds ?? new List<string>())
            {
                if (roster == null || !roster.ContainsKey(id) || bad.Contains(id)) continue;
                if (!Cap(limits, tierOf(id)).HasValue) continue;
                legal.Add(id);
            }
            legal.Sort((a, b) =>
            {
                var ra = rank != null ? rank(a) : (count: 0, charId: "");
                var rb = rank != null ? rank(b) : (count: 0, charId: "");
                int c = rb.count.CompareTo(ra.count);
                if (c != 0) return c;
                c = string.CompareOrdinal(ra.charId, rb.charId);
                if (c != 0) return c;
                return string.CompareOrdinal(a, b);
            });
            var counts = new Dictionary<int, int>();
            var outp = new List<string>();
            foreach (var id in legal)
            {
                double? tier = tierOf(id);
                double? cap = Cap(limits, tier);
                int t = (int)tier.Value;
                counts[t] = counts.TryGetValue(t, out var n) ? n : 0;
                if (counts[t] >= cap.Value) continue;
                counts[t]++;
                outp.Add(id);
            }
            return outp;
        }
    }
}
