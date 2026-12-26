// Stronghold.Sim / StatReference.cs
//
// 逐行移植自 shared/statReference.js：数值参照（同类内容的 min / 中位 / max）与刻度位置。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class StatReference
    {
        static bool IsFin(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d);

        /// <summary>一组数的 min / 中位 / max；一个有效值都没有时 null。</summary>
        public static Dictionary<string, object> StatSummary(List<object> values)
        {
            var nums = (values ?? new List<object>()).Where(IsFin).Select(v => (double)v).OrderBy(v => v).ToList();
            if (nums.Count == 0) return null;
            int mid = nums.Count >> 1;
            double p50 = nums.Count % 2 == 1 ? nums[mid] : (nums[mid - 1] + nums[mid]) / 2;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["min"] = nums[0], ["p50"] = p50, ["max"] = nums[nums.Count - 1], ["count"] = (double)nums.Count,
            };
        }

        /// <summary>按分组统计若干数值字段的区间。</summary>
        public static Dictionary<string, object> StatReferenceOf(List<object> items,
            Func<object, string> groupOf, Func<object, string, object> valueOf, string[] fields, string otherGroup = null)
        {
            var buckets = new Dictionary<string, Dictionary<string, List<object>>>(StringComparer.Ordinal);
            var order = new List<string>();
            foreach (var item in items ?? new List<object>())
            {
                var group = groupOf != null ? groupOf(item) : null;
                if (!Truthy(group)) group = otherGroup;
                if (!Truthy(group)) continue;
                if (!buckets.TryGetValue(group, out var bucket))
                {
                    bucket = new Dictionary<string, List<object>>(StringComparer.Ordinal);
                    buckets[group] = bucket;
                    order.Add(group);
                }
                foreach (var field in fields ?? new string[0])
                {
                    var v = valueOf != null ? valueOf(item, field) : null;
                    if (!IsFin(v)) continue;
                    if (!bucket.TryGetValue(field, out var vals))
                    {
                        vals = new List<object>();
                        bucket[field] = vals;
                    }
                    vals.Add(v);
                }
            }
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var group in order)
            {
                var bucket = buckets[group];
                var done = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in bucket)
                {
                    var s = StatSummary(kv.Value);
                    if (s != null) done[kv.Key] = s;
                }
                outp[group] = done;
            }
            return outp;
        }

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is string s) return s.Length > 0;
            return true;
        }

        /// <summary>一个数值落在参照区间里的位置（0 = 最小，1 = 最大）。</summary>
        public static Dictionary<string, object> StatPosition(object value, Dictionary<string, object> refr)
        {
            if (!IsFin(value) || refr == null) return null;
            var min = KitShared.Get(refr, "min");
            var max = KitShared.Get(refr, "max");
            if (!IsFin(min) || !IsFin(max)) return null;
            double v = (double)value, lo = (double)min, hi = (double)max;
            if (hi == lo)
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["ratio"] = 0.5, ["aboveMax"] = v > hi, ["belowMin"] = v < lo,
                };
            double ratio = Math.Min(1, Math.Max(0, (v - lo) / (hi - lo)));
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ratio"] = ratio, ["aboveMax"] = v > hi, ["belowMin"] = v < lo,
            };
        }
    }
}
