using System;
using System.Collections.Generic;

namespace Stronghold.Server
{
    /// <summary>JS 值形状的小工具（`isPlain` / `Number()` / `truthy` 这几条口径与引擎一致）。</summary>
    internal static class AccountUtil
    {
        public static Dictionary<string, object> D(object v) => v as Dictionary<string, object>;
        public static List<object> A(object v) => v as List<object>;
        public static bool Plain(object v) => v is Dictionary<string, object>;

        public static string S(Dictionary<string, object> d, string key)
            => d != null && d.TryGetValue(key, out var v) ? v as string : null;

        public static bool IsTrue(Dictionary<string, object> d, string key)
            => d != null && d.TryGetValue(key, out var v) && v is bool b && b;

        public static double Num(object v) => v switch
        {
            double d => d,
            int i => i,
            long l => l,
            _ => double.NaN,
        };

        public static double Num(Dictionary<string, object> d, string key)
            => d != null && d.TryGetValue(key, out var v) ? Num(v) : double.NaN;

        public static double Floor(double v) => v >= 0 ? Math.Floor(v) : -Math.Floor(-v);

        public static string Hex(byte[] bytes) => Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
