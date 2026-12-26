// Stronghold.Sim / Patch.cs
//
// 逐行移植自原工程 shared/plugins/patch.js：数据补丁（set / merge / add / append / remove）、设置解析与整体映射校验。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Stronghold.Sim
{
    public static class Patch
    {
        public static readonly List<object> PATCH_OPS = new List<object> { "set", "merge", "add", "append", "remove" };

        /// <summary>JS 的 undefined（与 null 区分：缺键 / 未赋值的路径元素）。</summary>
        static readonly object Undefined = new object();

        sealed class PatchError : Exception
        {
            public readonly Dictionary<string, object> problem;
            public PatchError(Dictionary<string, object> p) : base((string)p["message"]) { problem = p; }
        }

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => v is Dictionary<string, object>;
        static string JsString(object v) => DataUtils.JsString(v);

        static string Kind(object v)
            => v == null ? "null" : v is List<object> ? "array"
                : v is string ? "string" : v is double || v is int || v is long ? "number"
                : v is bool ? "boolean" : "object";

        static bool Compatible(object a, object b) => Kind(a) == Kind(b);

        static Dictionary<string, object> Problem(string code, string path, string message)
            => DataUtils.Problem(code, path, message);

        static PatchError Err(string code, string at, string message) => new PatchError(Problem(code, at, message));

        static bool OwnKey(object o, object k)
        {
            if (o is Dictionary<string, object> d) return d.ContainsKey(JsString(k));
            if (o is List<object> l) return IndexOf(k, l.Count, out _);
            return false;
        }

        static object GetKey(object o, object k)
        {
            if (o is Dictionary<string, object> d) return KitShared.Get(d, JsString(k));
            if (o is List<object> l) return IndexOf(k, l.Count, out var i) ? l[i] : null;
            return null;
        }

        static void SetKey(object o, object k, object v)
        {
            if (o is Dictionary<string, object> d) d[JsString(k)] = v;
            else if (o is List<object> l && IndexOf(k, l.Count, out var i)) l[i] = v;
        }

        static bool IndexOf(object k, int count, out int idx)
        {
            idx = -1;
            double n;
            if (k is double d) n = d;
            else if (k is int i2) n = i2;
            else if (k is long l2) n = l2;
            else if (k is string s && s.Trim().Length > 0
                     && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var p)) n = p;
            else n = double.NaN;
            if (double.IsNaN(n) || double.IsInfinity(n) || Math.Floor(n) != n || n < 0 || n >= count) return false;
            idx = (int)n;
            return true;
        }

        static bool IsInteger(object v)
        {
            if (v is int || v is long) return true;
            return v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;
        }

        static List<string> KeysOf(object o)
            => o is Dictionary<string, object> d ? d.Keys.ToList()
                : o is List<object> l ? Enumerable.Range(0, l.Count).Select(i => i.ToString(CultureInfo.InvariantCulture)).ToList()
                : new List<string>();

        static string AddPrefix(object file, List<object> path)
        {
            var f = JsString(file);
            if (DataUtils.RECORD_MAPS.TryGetValue(f, out var spec) && spec is List<object> l) return (string)l[0];
            if (f == "config" && string.Join(".", (path ?? new List<object>()).Select(JsString)) == "modes") return "mode_x";
            return null;
        }

        /// <summary>解析清单里带类型的设置；未知值不进哈希（坏值用缺省）。</summary>
        public static Dictionary<string, object> NormalizeSettings(Dictionary<string, object> defs = null,
            Dictionary<string, object> input = null)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in defs ?? new Dictionary<string, object>(StringComparer.Ordinal))
            {
                var d = (Dictionary<string, object>)kv.Value;
                var v = KitShared.Get(input, kv.Key);
                var type = Get(d, "type") as string;
                bool ok;
                if (type == "boolean") ok = v is bool;
                else if (type == "enum")
                    ok = Get(d, "options") is List<object> opts && opts.Any(o => Equals(o, v));
                else
                {
                    double mn = Get(d, "min") is double m1 ? m1 : double.NaN;
                    double mx = Get(d, "max") is double m2 ? m2 : double.NaN;
                    bool hasStep = Get(d, "step") is double st && Json.Truthy(st);
                    double step = Get(d, "step") is double st2 ? st2 : double.NaN;
                    ok = v is double dv && !double.IsNaN(dv) && !double.IsInfinity(dv)
                        && !double.IsNaN(mn) && !double.IsNaN(mx) && dv >= mn && dv <= mx
                        && (type != "integer" || Math.Floor(dv) == dv)
                        && (!hasStep || Math.Abs((dv - mn) / step - Math.Round((dv - mn) / step, MidpointRounding.AwayFromZero)) < 1e-9);
                }
                outp[kv.Key] = ok ? v : Get(d, "default");
            }
            return outp;
        }

        static object ResolveSettings(object v, Dictionary<string, object> settings)
        {
            if (IsObj(v) && OwnKey(v, "$setting"))
            {
                var d = (Dictionary<string, object>)v;
                if (d.Count != 1 || !(Get(d, "$setting") is string key) || !OwnKey(settings, key))
                    throw Err("PLUGIN_PATCH_SETTING", "", "unknown setting");
                return GetKey(settings, key);
            }
            if (v is List<object> list) return list.Select(x => ResolveSettings(x, settings)).ToList();
            if (IsObj(v))
            {
                var o = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in (Dictionary<string, object>)v) o[kv.Key] = ResolveSettings(kv.Value, settings);
                return o;
            }
            return v;
        }

        /// <summary>应用一组补丁：{ data, problems }（有问题时 data 是原数据）。</summary>
        public static Dictionary<string, object> ApplyPatches(object data, object ops, Dictionary<string, object> opts = null)
        {
            opts = opts ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var pluginId = opts.TryGetValue("pluginId", out var pid) ? pid : null;
            var settings = opts.TryGetValue("settings", out var st) ? st as Dictionary<string, object> : null;
            var problems = DataUtils.JsonProblems(ops, "ops");
            if (!(ops is List<object> opList))
            {
                problems.Add(Problem("PLUGIN_PATCH_TYPE", "ops", "ops must be an array"));
                return KitShared.M("data", data, "problems", problems);
            }
            if (problems.Count > 0) return KitShared.M("data", data, "problems", problems);
            var outObj = DataUtils.Clone(data);
            for (int i = 0; i < opList.Count; i++)
            {
                var at = "ops[" + i + "]";
                try
                {
                    if (!(opList[i] is Dictionary<string, object> op)
                        || !(Get(op, "op") is string opName && PATCH_OPS.Any(x => Equals(x, opName))))
                        throw Err("PLUGIN_PATCH_OP", at, "unknown patch operation");
                    var fileKey = Get(op, "file");
                    if (!OwnKey(outObj, fileKey) || !IsObj(GetKey(outObj, fileKey)))
                        throw Err("PLUGIN_PATCH_PATH", at, "unknown data file");
                    var pathRaw = op.ContainsKey("path") ? op["path"] : null;
                    var pathList = pathRaw == null ? new List<object>() : pathRaw as List<object>;
                    if (pathList == null || pathList.Any(k => !(k is string) && !IsInteger(k) || DataUtils.Forbidden(k)))
                        throw Err("PLUGIN_PATCH_PATH", at, "path must contain safe keys or array indexes");
                    bool idPresent = op.ContainsKey("id");
                    var idVal = idPresent ? op["id"] : Undefined;
                    if (idPresent && (!(idVal is string) || DataUtils.Forbidden(idVal)))
                        throw Err("PLUGIN_PATCH_PATH", at, "invalid record id");
                    var path = opName == "add"
                        ? pathList.Concat(new[] { idVal }).ToList()
                        : (idPresent ? new List<object> { idVal } : new List<object>()).Concat(pathList).ToList();
                    if (path.Count == 0 || path.Any(k => ReferenceEquals(k, Undefined) || DataUtils.Forbidden(k)))
                        throw Err("PLUGIN_PATCH_PATH", at, "a record or field path is required");
                    var target = GetKey(outObj, fileKey);
                    foreach (var k in path.Take(path.Count - 1))
                    {
                        var next = GetKey(target, k);
                        if (!OwnKey(target, k) || !Json.Truthy(next)
                            || !(next is Dictionary<string, object> || next is List<object>))
                            throw Err("PLUGIN_PATCH_PATH", at, "path does not exist");
                        target = next;
                    }
                    var key = path[path.Count - 1];
                    bool exists = OwnKey(target, key);
                    var old = GetKey(target, key);
                    if (target is List<object> tl && !IndexOf(key, tl.Count, out _))
                        throw Err("PLUGIN_PATCH_PATH", at, "array index does not exist");
                    object value = op.ContainsKey("value") ? ResolveSettings(op["value"], settings) : Undefined;
                    if (opName == "add")
                    {
                        var prefix = AddPrefix(fileKey, pathList);
                        if (prefix == null || !DataUtils.RecordId(idVal, pluginId, prefix)
                            || (!Equals(fileKey, "config") && pathList.Count > 0))
                            throw Err("PLUGIN_RECORD_ID", at, "add requires a new namespaced record id");
                        if (exists) throw Err("PLUGIN_RECORD_EXISTS", at, "record already exists; use a patch");
                        if (!IsObj(value)) throw Err("PLUGIN_PATCH_TYPE", at, "record must be an object");
                        SetKey(target, key, DataUtils.Clone(value));
                        continue;
                    }
                    if (!exists) throw Err("PLUGIN_PATCH_PATH", at, "path does not exist");
                    if (opName == "set")
                    {
                        if (ReferenceEquals(value, Undefined) || !Compatible(old, value))
                            throw Err("PLUGIN_PATCH_TYPE", at, "set must preserve the field type");
                        SetKey(target, key, DataUtils.Clone(value));
                    }
                    else if (opName == "merge")
                    {
                        if (!IsObj(old) || !IsObj(value)) throw Err("PLUGIN_PATCH_TYPE", at, "merge requires objects");
                        void CheckMerge(object a, object b)
                        {
                            foreach (var kv in (Dictionary<string, object>)b)
                            {
                                if (!OwnKey(a, kv.Key)) continue;
                                var av = GetKey(a, kv.Key);
                                if (!Compatible(av, kv.Value))
                                    throw Err("PLUGIN_PATCH_TYPE", at, "merge must preserve field types");
                                if (IsObj(av) && IsObj(kv.Value)) CheckMerge(av, kv.Value);
                            }
                        }
                        CheckMerge(old, value);
                        SetKey(target, key, DataUtils.MergeData(old, value));
                    }
                    else
                    {
                        if (!(old is List<object> oldList))
                            throw Err("PLUGIN_PATCH_TYPE", at, opName + " requires an array");
                        if (opName == "append")
                        {
                            if (!(value is List<object> addList)
                                || (oldList.Count > 0 && addList.Any(v => !Compatible(oldList[0], v))))
                                throw Err("PLUGIN_PATCH_TYPE", at, "append requires an array of the same element type");
                            var merged = oldList.ToList();
                            merged.AddRange((List<object>)DataUtils.Clone(addList));
                            SetKey(target, key, merged);
                        }
                        else
                        {
                            if (!op.ContainsKey("match"))
                                throw Err("PLUGIN_PATCH_TYPE", at, "remove requires match (array values only)");
                            var match = Identity.CanonicalJson(ResolveSettings(op["match"], settings));
                            var kept = oldList.Where(v => Identity.CanonicalJson(v) != match).ToList();
                            if (kept.Count == oldList.Count)
                                throw Err("PLUGIN_PATCH_PATH", at, "remove match does not exist");
                            SetKey(target, key, kept);
                        }
                    }
                }
                catch (PatchError e)
                {
                    var p = new Dictionary<string, object>(e.problem, StringComparer.Ordinal) { ["path"] = at };
                    problems.Add(p);
                }
                catch (Exception e)
                {
                    problems.Add(Problem("PLUGIN_PATCH_TYPE", at, e.Message));
                }
            }
            // 整体映射写入不能删记录，也不能绕过命名空间规则。
            Dictionary<string, object> Maps(object v)
            {
                var o = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var k in DataUtils.RECORD_MAPS.Keys) o[k] = GetKey(v, k);
                o["modes"] = GetKey(GetKey(v, "config"), "modes");
                return o;
            }
            var before = Maps(data);
            var after = Maps(outObj);
            foreach (var kv in before)
            {
                var file = kv.Key;
                var map = kv.Value;
                foreach (var id in KeysOf(map))
                {
                    var rec = GetKey(GetKey(after, file), id);
                    if (!OwnKey(GetKey(after, file), id) || !IsObj(rec))
                        problems.Add(Problem("PLUGIN_RECORD_DELETE", file + "." + id, "records cannot be deleted"));
                }
                foreach (var id in KeysOf(GetKey(after, file)))
                {
                    var prefix = file == "modes" ? "mode_x" : (string)((List<object>)DataUtils.RECORD_MAPS[file])[0];
                    if (!OwnKey(map, id) && !DataUtils.RecordId(id, pluginId, prefix))
                        problems.Add(Problem("PLUGIN_RECORD_ID", file + "." + id, "new records must be namespaced"));
                }
            }
            return KitShared.M("data", problems.Count > 0 ? data : outObj, "problems", problems);
        }
    }
}
