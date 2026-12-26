// Stronghold.Sim / BattleUtil.cs
//
// 逐行移植自原工程 server/sim/battle/util.js。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class BattleUtil
    {
        /// <summary>有限数字或默认值（内容可能传 undefined/NaN/Infinity/字符串）。</summary>
        public static double Fin(object v, double d)
        {
            if (v == null) return d;
            if (v is double dd) return double.IsNaN(dd) || double.IsInfinity(dd) ? d : dd;
            if (v is int i) return i;
            if (v is long l) return l;
            if (v is float f) return float.IsNaN(f) || float.IsInfinity(f) ? d : f;
            if (v is decimal m) return (double)m;
            if (v is bool bo) return bo ? 1 : 0;
            if (v is string s)
            {
                if (s.Length == 0) return d;
                return double.TryParse(s, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out double r) && !double.IsNaN(r) && !double.IsInfinity(r) ? r : d;
            }
            return d;
        }

        public static object Clone(object v)
        {
            if (v == null || !(v is Dictionary<string, object> || v is List<object>)) return v;
            if (v is List<object> arr)
            {
                var outp = new List<object>();
                foreach (var x in arr) outp.Add(Clone(x));
                return outp;
            }
            var src = (Dictionary<string, object>)v;
            var o = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in src) o[kv.Key] = Clone(kv.Value);
            return o;
        }
    }
}
