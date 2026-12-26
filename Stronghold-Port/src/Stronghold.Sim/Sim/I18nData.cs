// Stronghold.Sim / I18nData.cs
//
// 逐行移植自原工程 shared/i18nData.js：本地化游戏数据覆盖层（data/i18n/<lang>.json）的格式 ——
// per-leaf 哈希（textHash2）、覆盖层遍历与取值、从叶子构建记录覆盖层、把覆盖层应用到中文记录 / 整个数据文件
// （写时复制，未触碰的分支与输入共享）。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Stronghold.Sim
{
    public static class I18nData
    {
        public const int OVERLAY_VERSION = 1;

        /// <summary>`undefined` 的哨兵（onto 缺省 / 数组空洞 / 缺键都靠它区分）。</summary>
        public static readonly object Undefined = new object();

        // ---- 小工具 ----

        static bool IsObj(object v) => v is Dictionary<string, object>;
        static bool IsArr(object v) => v is List<object>;

        /// <summary>JS 的 String(v)（null → "null"）。</summary>
        static string JsStr(object v)
        {
            if (ReferenceEquals(v, Undefined)) return "undefined";
            return v == null ? "null" : DataUtils.JsString(v);
        }

        // ---- 哈希 ----

        /// <summary>32 位 FNV-1a，取 2 位 36 进制（1296 桶）作为逐叶过期判据。</summary>
        public static string TextHash2(object s)
        {
            var str = JsStr(s);
            uint h = 0x811c9dc5u;
            foreach (var ch in str)
            {
                h ^= ch;
                h = unchecked(h * 0x01000193u);
            }
            int r = (int)(h % 1296u);
            const string DIGITS = "0123456789abcdefghijklmnopqrstuvwxyz";
            return new string(new[] { DIGITS[r / 36], DIGITS[r % 36] });
        }

        // ---- 遍历 / 取值 ----

        /// <summary>按遍历顺序访问覆盖层的每一个字符串叶子（顶层 `_h` 跳过）。</summary>
        public static void WalkOverlay(object ov, Action<List<object>, string> visit, List<object> path = null)
        {
            var p = path ?? new List<object>();
            if (ov is string s)
            {
                visit(p, s);
                return;
            }
            if (ov is List<object> arr)
            {
                for (int i = 0; i < arr.Count; i++)
                {
                    if (arr[i] == null) continue;
                    var child = new List<object>(p) { (double)i };
                    WalkOverlay(arr[i], visit, child);
                }
                return;
            }
            if (ov is Dictionary<string, object> d)
            {
                foreach (var kv in d.ToList())
                {
                    if (p.Count == 0 && kv.Key == "_h") continue;
                    var child = new List<object>(p) { kv.Key };
                    WalkOverlay(kv.Value, visit, child);
                }
            }
        }

        /// <summary>一条路径上的值；取不到时 null（JS 的 undefined）。</summary>
        public static object GetPath(object baseObj, object path)
        {
            var cur = baseObj;
            var list = path as List<object> ?? new List<object>();
            foreach (var k in list)
            {
                if (cur == null || (!IsObj(cur) && !IsArr(cur))) return null;
                if (cur is Dictionary<string, object> d)
                {
                    var key = JsStr(k);
                    if (!d.TryGetValue(key, out var v)) return null;
                    cur = v;
                }
                else
                {
                    var arr = (List<object>)cur;
                    if (!(k is double n) || n < 0 || n >= arr.Count || Math.Floor(n) != n) return null;
                    cur = arr[(int)n];
                }
            }
            return cur;
        }

        static string PathKey(List<object> path)
            => string.Join("\u0000", path.Select(JsStr));

        static object GetChild(object container, object key)
        {
            if (container is Dictionary<string, object> d)
                return d.TryGetValue(JsStr(key), out var v) ? v : Undefined;
            if (container is List<object> l && key is double n && n >= 0 && Math.Floor(n) == n && n < l.Count)
                return l[(int)n];
            return Undefined;
        }

        static void SetChild(object container, object key, object value)
        {
            if (container is Dictionary<string, object> d) d[JsStr(key)] = value;
            else if (container is List<object> l && key is double n && Math.Floor(n) == n && n >= 0)
            {
                int i = (int)n;
                while (l.Count <= i) l.Add(null);
                l[i] = value;
            }
        }

        // ---- 构建 ----

        /// <summary>从叶子构建记录覆盖层（没有叶子 → null）。</summary>
        public static object BuildRecordOverlay(object leaves)
        {
            var ls = leaves as List<object> ?? new List<object>();
            if (ls.Count == 0) return null;
            var first = ls[0] as Dictionary<string, object>;
            var firstPath = first != null && Json.Get(first, "path") is List<object> fp ? fp : new List<object>();
            if (ls.Count == 1 && firstPath.Count == 0)
                return KitShared.M("_s", Json.Get(first, "en"), "_h", TextHash2(Json.Get(first, "zh")));

            var root = new Dictionary<string, object>(StringComparer.Ordinal);
            var zhAt = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var leafObj in ls)
            {
                if (!(leafObj is Dictionary<string, object> leaf)) continue;
                var path = Json.Get(leaf, "path") as List<object> ?? new List<object>();
                if (path.Count == 0) continue;
                object cur = root;
                for (int i = 0; i < path.Count - 1; i++)
                {
                    var k = path[i];
                    bool nextIsIndex = path[i + 1] is double;
                    var existing = GetChild(cur, k);
                    if (existing == null || ReferenceEquals(existing, Undefined))
                    {
                        existing = nextIsIndex ? (object)new List<object>() : new Dictionary<string, object>(StringComparer.Ordinal);
                        SetChild(cur, k, existing);
                    }
                    cur = existing;
                }
                SetChild(cur, path[path.Count - 1], Json.Get(leaf, "en"));
                zhAt[PathKey(path)] = JsStr(Json.Get(leaf, "zh"));
            }
            Fill(root);
            var h = "";
            WalkOverlay(root, (path, _) =>
            {
                h += TextHash2(zhAt.TryGetValue(PathKey(path), out var zh) ? zh : "");
            });
            var outp = new Dictionary<string, object>(root, StringComparer.Ordinal) { ["_h"] = h };
            return outp;
        }

        static void Fill(object v)
        {
            if (v is List<object> l)
            {
                for (int i = 0; i < l.Count; i++)
                    l[i] = ReferenceEquals(l[i], Undefined) ? null : l[i];
                for (int i = 0; i < l.Count; i++) Fill(l[i]);
                return;
            }
            if (v is Dictionary<string, object> d)
            {
                foreach (var k in d.Keys.ToList()) Fill(d[k]);
            }
        }

        // ---- 应用 ----

        static bool JsEq(object a, object b)
        {
            if (ReferenceEquals(a, Undefined) || ReferenceEquals(b, Undefined)) return ReferenceEquals(a, b);
            if (a == null || b == null) return a == null && b == null;
            if (a is Dictionary<string, object> || b is Dictionary<string, object> || a is List<object> || b is List<object>)
                return ReferenceEquals(a, b);
            if (a is double da && b is double db) return !double.IsNaN(da) && da.Equals(db);
            if (a is string sa && b is string sb) return sa == sb;
            if (a is bool ba && b is bool bb) return ba == bb;
            return Equals(a, b);
        }

        static object ListAt(List<object> l, int k) => k >= 0 && k < l.Count ? l[k] : Undefined;

        static Dictionary<string, object> CopyDict(Dictionary<string, object> d)
            => new Dictionary<string, object>(d, StringComparer.Ordinal);

        static bool NumericKey(string k) => k.Length > 0 && k.All(ch => ch >= '0' && ch <= '9');

        /// <summary>把记录覆盖层应用到中文记录（写时复制；未触碰的分支与输入共享）。</summary>
        public static Dictionary<string, object> ApplyRecordOverlay(object baseObj, object ov)
            => ApplyRecordOverlay(baseObj, ov, Undefined);

        public static Dictionary<string, object> ApplyRecordOverlay(object baseObj, object ov, object onto)
        {
            var target = ReferenceEquals(onto, Undefined) ? baseObj : onto;
            if (IsObj(ov) && Json.Get((Dictionary<string, object>)ov, "_s") is string sStr)
            {
                bool ok = baseObj is string bs && TextHash2(bs) == JsStr(Json.Get((Dictionary<string, object>)ov, "_h"));
                return KitShared.M("value", ok ? sStr : target, "applied", ok ? 1.0 : 0.0, "stale", ok ? 0.0 : 1.0);
            }
            if (!IsObj(ov) || baseObj == null || (!IsObj(baseObj) && !IsArr(baseObj)))
                return KitShared.M("value", target, "applied", 0.0, "stale", 0.0);

            var ovDict = (Dictionary<string, object>)ov;
            var hashes = Json.Get(ovDict, "_h") is string hs ? hs : "";
            int i = 0, applied = 0, stale = 0;

            object Rec(object b, object t, object o, int depth)
            {
                if (o is string os)
                {
                    var want = i * 2 < hashes.Length ? hashes.Substring(i * 2, Math.Min(2, hashes.Length - i * 2)) : "";
                    i++;
                    if (b is string bstr && want.Length > 0 && TextHash2(bstr) == want)
                    {
                        applied++;
                        return os;
                    }
                    stale++;
                    return t;
                }
                if (o is List<object> ol)
                {
                    if (!(b is List<object> bl) || !(t is List<object> tl))
                    {
                        WalkOverlay(o, (_, __) => { i++; stale++; });
                        return t;
                    }
                    object outv = t;
                    for (int k = 0; k < ol.Count; k++)
                    {
                        if (ol[k] == null) continue;
                        var nv = Rec(ListAt(bl, k), ListAt(tl, k), ol[k], depth + 1);
                        var tcur = ListAt(tl, k);
                        if (!JsEq(nv, tcur))
                        {
                            if (ReferenceEquals(outv, t)) outv = new List<object>(tl);
                            ((List<object>)outv)[k] = nv;
                        }
                    }
                    return outv;
                }
                if (IsObj(o))
                {
                    if (b == null || (!IsObj(b) && !IsArr(b)) || t == null || (!IsObj(t) && !IsArr(t)))
                    {
                        WalkOverlay(o, (_, __) => { i++; stale++; });
                        return t;
                    }
                    var od = (Dictionary<string, object>)o;
                    bool arr = IsArr(b);
                    object outv = t;
                    foreach (var k in od.Keys.ToList())
                    {
                        if (depth == 0 && k == "_h") continue;
                        object at = arr ? (NumericKey(k) ? (object)double.Parse(k, CultureInfo.InvariantCulture) : -1.0) : k;
                        object cur = at is double ai && ai == -1 ? Undefined : GetChild(b, at);
                        object tcur = at is double ai2 && ai2 == -1 ? Undefined : GetChild(t, at);
                        var nv = Rec(cur, tcur, od[k], depth + 1);
                        if (!(at is double aiv && aiv == -1) && !JsEq(nv, tcur))
                        {
                            if (ReferenceEquals(outv, t))
                                outv = t is List<object> tl2 ? new List<object>(tl2) : CopyDict((Dictionary<string, object>)t);
                            SetChild(outv, at, nv);
                        }
                    }
                    return outv;
                }
                return t;
            }

            var value = Rec(baseObj, target, ov, 0);
            return KitShared.M("value", value, "applied", (double)applied, "stale", (double)stale);
        }

        /// <summary>把一个文件的覆盖层应用到整个数据文件（`{ id: record }` 映射）。</summary>
        public static Dictionary<string, object> ApplyFileOverlay(object json, object fileOverlay)
            => ApplyFileOverlay(json, fileOverlay, Undefined);

        public static Dictionary<string, object> ApplyFileOverlay(object json, object fileOverlay, object onto)
        {
            var target = ReferenceEquals(onto, Undefined) ? json : onto;
            if (!IsObj(json) || !IsObj(fileOverlay) || !IsObj(target))
                return KitShared.M("value", target, "applied", 0.0, "stale", 0.0);
            var jsonD = (Dictionary<string, object>)json;
            var fileD = (Dictionary<string, object>)fileOverlay;
            var targetD = (Dictionary<string, object>)target;
            object outv = target;
            int applied = 0, stale = 0;
            foreach (var kv in fileD.ToList())
            {
                if (!jsonD.ContainsKey(kv.Key)) continue;
                var tcur = targetD.TryGetValue(kv.Key, out var tv) ? tv : Undefined;
                var r = ApplyRecordOverlay(jsonD[kv.Key], kv.Value, tcur);
                applied += (int)(double)r["applied"];
                stale += (int)(double)r["stale"];
                var rv = r["value"];
                if (!ReferenceEquals(rv, tcur))
                {
                    if (ReferenceEquals(outv, target)) outv = CopyDict(targetD);
                    ((Dictionary<string, object>)outv)[kv.Key] = rv;
                }
            }
            return KitShared.M("value", outv, "applied", (double)applied, "stale", (double)stale);
        }
    }
}
