// Stronghold.Sim / OfficialBounds.Snapshot.cs
//
// 逐行移植自原工程 shared/plugins/officialBounds.js 的快照出入口（**边界**那一半）：
//   * `forgetOfficialBounds()` —— 丢掉安装过的快照；
//   * `exportOfficialBounds(bounds)` —— `{ v: 1, bb, fields, bbMin, fieldMin, text }`，键**排序**（服务文件稳定）；
//   * `installOfficialBounds(snapshot)` —— 只认 `v === 1`；其余一律装一份**空**快照（插件不能借这个口抬自己的上限）；
//   * `applyContentBounds(set)` —— 内容集自带 `bounds.v === 1` 时安装它，否则沿用当前。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static partial class OfficialBounds
    {
        /// <summary>`forgetOfficialBounds()`。</summary>
        public static void Forget() => _installed = null;

        /// <summary>`exportOfficialBounds(bounds)`：五张表按**键排序**摊平成对象，`v: 1`。</summary>
        public static Dictionary<string, object> Export(Snapshot bounds)
        {
            var src = bounds ?? new Snapshot();
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["v"] = 1.0,
                ["bb"] = ObjOf(src.bb),
                ["fields"] = ObjOf(src.fields),
                ["bbMin"] = ObjOf(src.bbMin),
                ["fieldMin"] = ObjOf(src.fieldMin),
                ["text"] = ObjOf(src.text),
            };
        }

        /// <summary>`installOfficialBounds(snapshot)`。</summary>
        public static Snapshot InstallFromObject(object snapshot)
        {
            var d = snapshot as Dictionary<string, object>;
            bool ok = d != null && d.TryGetValue("v", out var v) && v is double n && n == 1;
            if (!ok)
            {
                _installed = new Snapshot();
                return _installed;
            }
            _installed = new Snapshot
            {
                bb = MapOf(Get(d, "bb")),
                fields = MapOf(Get(d, "fields")),
                bbMin = MapOf(Get(d, "bbMin")),
                fieldMin = MapOf(Get(d, "fieldMin")),
                text = MapOf(Get(d, "text")),
            };
            return _installed;
        }

        /// <summary>`applyContentBounds(set)`：`set.bounds.v === 1` 时安装，否则沿用当前。</summary>
        public static Snapshot ApplyContentBounds(object set)
        {
            var d = set as Dictionary<string, object>;
            var bounds = d != null ? Get(d, "bounds") as Dictionary<string, object> : null;
            if (bounds != null && bounds.TryGetValue("v", out var v) && v is double n && n == 1)
                return InstallFromObject(bounds);
            return Current();
        }

        static Dictionary<string, object> ObjOf(Dictionary<string, double> map)
        {
            var keys = new List<string>(map.Keys);
            keys.Sort(StringComparer.Ordinal);
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var k in keys) outp[k] = map[k];
            return outp;
        }

        /// <summary>`mapOf(obj)`：只收有限且 ≥ 0 的数字。</summary>
        static Dictionary<string, double> MapOf(object obj)
        {
            var outp = new Dictionary<string, double>(StringComparer.Ordinal);
            if (!(obj is Dictionary<string, object> d)) return outp;
            foreach (var kv in d)
                if (kv.Value is double n && !double.IsNaN(n) && !double.IsInfinity(n) && n >= 0)
                    outp[kv.Key] = n;
            return outp;
        }

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;
    }
}
