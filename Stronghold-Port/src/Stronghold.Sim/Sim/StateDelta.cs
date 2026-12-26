// Stronghold.Sim / StateDelta.cs
//
// 逐行移植自上游 0.4 `shared/stateDelta.js` 的纯函数部分：
//   * `isStateKind` / `STATE_DELTA_VERSION`；
//   * `diffState(before, after)`：JSON 值差异，null = 改用整帧；op 为 [path, value] 设值或 [path] 删除；
//   * `applyStatePatch(base, ops)`：应用补丁（copy-on-write 语义由调用方保证）。
// 浏览器端 `StateReceiver` 不需要在 C# 里重写（C# 服务器只发帧）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class StateDelta
    {
        public const int Version = 1;
        public const int MAX_OPS = 4096;
        public const int MAX_DEPTH = 64;

        static readonly string[] UNSAFE_KEYS = { "__proto__", "prototype", "constructor" };

        public static bool IsStateKind(object kind)
            => Equals(kind, "m.public") || Equals(kind, "m.private");

        static bool Record(object v) => v is Dictionary<string, object>;
        static bool SafeKey(string k) => k != null && !UNSAFE_KEYS.Contains(k);

        static bool Same(object a, object b)
        {
            if (a == null || b == null) return a == null && b == null;
            if (a is string sa || b is string sb) return a is string s1 && b is string s2 && s1 == s2;
            if (IsNumber(a) || IsNumber(b)) return IsNumber(a) && IsNumber(b) && Num(a) == Num(b);
            if (a is bool ba || b is bool bb) return a is bool b1 && b is bool b2 && b1 == b2;
            return ReferenceEquals(a, b);
        }

        static bool IsNumber(object v) => v is double || v is int || v is long || v is float;
        static double Num(object v) => v is double d ? d : v is int i ? i : v is long l ? l : v is float f ? f : 0;

        /// <summary>`diffState(before, after)`：null = 改用整帧。</summary>
        public static List<object> Diff(object before, object after)
        {
            var ops = new List<object>();
            var path = new List<object>();
            bool overflow = false;
            void Emit(object value, bool remove = false)
            {
                if (ops.Count >= MAX_OPS || path.Count > MAX_DEPTH) { overflow = true; return; }
                ops.Add(remove
                    ? new List<object> { path.ToList() }
                    : new List<object> { path.ToList(), value });
            }
            void Walk(object a, object b)
            {
                if (overflow || Same(a, b)) return;
                if (path.Count > MAX_DEPTH) { overflow = true; return; }
                if (a is List<object> la && b is List<object> lb && la.Count == lb.Count)
                {
                    for (int i = 0; i < lb.Count && !overflow; i++)
                    {
                        path.Add((double)i);
                        Walk(la[i], lb[i]);
                        path.RemoveAt(path.Count - 1);
                    }
                }
                else if (Record(a) && Record(b))
                {
                    var da = (Dictionary<string, object>)a;
                    var db = (Dictionary<string, object>)b;
                    foreach (var key in da.Keys.ToList())
                    {
                        if (!db.ContainsKey(key))
                        {
                            if (!SafeKey(key)) { overflow = true; return; }
                            path.Add(key);
                            Emit(null, true);
                            path.RemoveAt(path.Count - 1);
                        }
                        if (overflow) return;
                    }
                    foreach (var key in db.Keys.ToList())
                    {
                        if (!SafeKey(key)) { overflow = true; return; }
                        if (da.ContainsKey(key))
                        {
                            path.Add(key);
                            Walk(da[key], db[key]);
                            path.RemoveAt(path.Count - 1);
                        }
                        else
                        {
                            path.Add(key);
                            Emit(db[key]);
                            path.RemoveAt(path.Count - 1);
                        }
                        if (overflow) return;
                    }
                }
                else Emit(b);
            }
            Walk(before, after);
            return overflow ? null : ops;
        }

        /// <summary>`applyStatePatch(base, ops)`：路径 / op 非法时抛错。</summary>
        public static object Apply(object baseVal, List<object> ops)
        {
            if (ops == null || ops.Count > MAX_OPS) throw new Exception("bad patch");
            object next = baseVal;
            foreach (var opRaw in ops)
            {
                if (!(opRaw is List<object> op) || (op.Count != 1 && op.Count != 2)
                    || !(op[0] is List<object> path) || path.Count == 0 || path.Count > MAX_DEPTH
                    || Equals(path[0], "t"))
                    throw new Exception("bad op");
                next = Update(next, path, 0, op);
            }
            return next;
        }

        static object Update(object node, List<object> path, int index, List<object> op)
        {
            object key = path[index];
            bool array = node is List<object>;
            if (array)
            {
                if (!(key is double d) || d != Math.Floor(d) || d < 0 || d >= ((List<object>)node).Count)
                    throw new Exception("bad path");
            }
            else if (!Record(node) || !(key is string ks) || !SafeKey(ks)) throw new Exception("bad path");
            object copy;
            if (array) copy = new List<object>((List<object>)node);
            else copy = new Dictionary<string, object>((Dictionary<string, object>)node, StringComparer.Ordinal);
            if (index + 1 < path.Count)
            {
                object child;
                if (array)
                {
                    int i = (int)(double)key;
                    child = ((List<object>)node)[i];
                    ((List<object>)copy)[i] = Update(child, path, index + 1, op);
                }
                else
                {
                    var dict = (Dictionary<string, object>)node;
                    if (!dict.ContainsKey((string)key)) throw new Exception("missing path");
                    child = dict[(string)key];
                    ((Dictionary<string, object>)copy)[(string)key] = Update(child, path, index + 1, op);
                }
            }
            else if (op.Count == 1)
            {
                if (array) throw new Exception("bad delete");
                var del = (Dictionary<string, object>)copy;
                if (!del.ContainsKey((string)key)) throw new Exception("bad delete");
                del.Remove((string)key);
            }
            else if (array) ((List<object>)copy)[(int)(double)key] = op[1];
            else ((Dictionary<string, object>)copy)[(string)key] = op[1];
            return copy;
        }
    }
}
