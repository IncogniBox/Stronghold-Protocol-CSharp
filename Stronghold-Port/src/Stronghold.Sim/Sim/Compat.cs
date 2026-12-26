// Stronghold.Sim / Compat.cs
//
// 逐行移植自 public/js/ui/compat.js 的 `cloneValue`（structuredClone 的子集）：普通数据、数组、Map / Set 的深拷贝，
// 保留共享引用与环。端口的集合类型是 List / Dictionary / HashSet；函数无法克隆。
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Stronghold.Sim
{
    public static class Compat
    {
        sealed class RefComparer : IEqualityComparer<object>
        {
            public new bool Equals(object a, object b) => ReferenceEquals(a, b);
            public int GetHashCode(object o) => RuntimeHelpers.GetHashCode(o);
        }

        /// <summary>深拷贝一个纯数据值；共享引用与环保持同一份副本。函数 / 未知类型抛错。</summary>
        public static object CloneValue(object v) => Clone(v, new Dictionary<object, object>(new RefComparer()));

        static object Clone(object v, Dictionary<object, object> seen)
        {
            if (v == null || v is double || v is string || v is bool) return v;
            if (v is Delegate) throw new InvalidOperationException("structuredClone: value could not be cloned");
            if (seen.TryGetValue(v, out var hit)) return hit;

            if (v is List<object> list)
            {
                var outList = new List<object>(list.Count);
                seen[v] = outList;
                foreach (var x in list) outList.Add(Clone(x, seen));
                return outList;
            }
            if (v is Dictionary<string, object> dict)
            {
                var outDict = new Dictionary<string, object>(dict.Count, StringComparer.Ordinal);
                seen[v] = outDict;
                foreach (var kv in dict) outDict[kv.Key] = Clone(kv.Value, seen);
                return outDict;
            }
            if (v is HashSet<string> setS)
            {
                var outSet = new HashSet<string>(StringComparer.Ordinal);
                seen[v] = outSet;
                foreach (var x in setS) outSet.Add(x);
                return outSet;
            }
            if (v is HashSet<object> setO)
            {
                var outSet = new HashSet<object>();
                seen[v] = outSet;
                foreach (var x in setO) outSet.Add(Clone(x, seen));
                return outSet;
            }
            throw new InvalidOperationException("structuredClone: value could not be cloned");
        }
    }
}
