// Stronghold.Sim / Render/VfxPluginLibrary.cs
//
// 逐行移植自 public/js/render/vfx/pluginLibrary.js：经过校验、按哈希钉住的插件特效装载——
// 载荷校验（validPluginFx）、把已校验文档里的 fx 写入展开成待应用项（preparePluginFx）、
// 与官方 index 合并且不覆盖任何官方键（mergePluginFx，插件的键统一加 `plugin:<id>:` 前缀）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class VfxPluginLibrary
    {
        static readonly Regex SHA256_RE = new Regex("^[a-f0-9]{64}$", RegexOptions.CultureInvariant);

        static readonly string[] NO_REWRITE_KEYS = { "name", "class", "role", "kind", "from", "ability", "rootClass" };

        static bool IsObj(object v) => v is Dictionary<string, object>;

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is string s) return s.Length > 0;
            return true;
        }

        /// <summary>一个插件载荷是否可信（id、owners、config、index 归属、prefab 预算与逐个作者 prefab 校验）。</summary>
        public static bool ValidPluginFx(string id, object eObj)
        {
            try
            {
                if (!VfxPluginFormat.FxId(id) || !IsObj(eObj)) return false;
                var e = (Dictionary<string, object>)eObj;
                object ownersRaw = e.TryGetValue("owners", out var ow) ? ow : null;
                var owners = ownersRaw == null
                    ? new List<object> { id }
                    : ownersRaw as List<object>;
                if (owners == null || !owners.Contains(id) || !owners.All(x => VfxPluginFormat.FxId(x))) return false;
                var ownersS = owners.Select(x => (string)x).ToList();
                if (VfxPluginFormat.PluginFxProblems(Get(e, "config") as Dictionary<string, object>, ownersS).Count > 0)
                    return false;
                if (Truthy(Get(e, "index")))
                {
                    var indexObj = Get(e, "index");
                    VfxPluginValidate.BoundedFxJson(indexObj);
                    var units = Get(indexObj as Dictionary<string, object>, "units") as Dictionary<string, object>;
                    if (units == null || units.Count > (int)VfxPluginFormat.PLUGIN_FX_LIMITS["units"]
                        || units.Keys.Any(k => !VfxPluginFormat.OwnsFxUnit(k, ownersS))) return false;
                }
                var prefabsRaw = e.TryGetValue("prefabs", out var pf) ? pf : null;
                var prefabs = prefabsRaw == null ? new Dictionary<string, object>() : prefabsRaw as Dictionary<string, object>;
                if (prefabs == null || prefabs.Count > (int)VfxPluginFormat.PLUGIN_FX_LIMITS["effects"]) return false;
                var textures = Get(e, "textures") as Dictionary<string, object> ?? new Dictionary<string, object>();
                foreach (var kv in prefabs)
                {
                    var d = kv.Value as Dictionary<string, object>;
                    if (!VfxPluginFormat.FxId(kv.Key) || !(Get(d, "key") is string dk && dk == kv.Key)) return false;
                    VfxPluginValidate.ValidateFxPrefab(d, textures);
                }
                return true;
            }
            catch { return false; }
        }

        /// <summary>把已校验文档里带了 fx 的写入展开成待应用项（改写为 /p/&lt;id&gt;/&lt;hash8&gt;/&lt;rel&gt;）。</summary>
        public static List<object> PreparePluginFx(Dictionary<string, object> doc, Dictionary<string, object> visual,
            Func<Dictionary<string, object>, object, bool> checkVisualDoc)
        {
            var outp = new List<object>();
            var writes = new List<Dictionary<string, object>>();
            if (Get(doc, "writes") is List<object> ws)
                foreach (var wRaw in ws)
                {
                    var w = wRaw as Dictionary<string, object>;
                    if (!(Get(w, "ops") is List<object> ops)) continue;
                    foreach (var opRaw in ops)
                    {
                        var op = opRaw as Dictionary<string, object>;
                        if (Truthy(Get(op, "effects")))
                            writes.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = Get(w, "id"), ["op"] = op });
                    }
                }
            var docVisual = Get(doc, "visual") as Dictionary<string, object>;
            if (writes.Count == 0 || checkVisualDoc != null && checkVisualDoc(doc, Get(docVisual, "vs"))) return outp;
            foreach (var w in writes)
            {
                var id = w["id"];
                var op = (Dictionary<string, object>)w["op"];
                var at = Get(op, "at") as List<object>;
                if (at == null || at.Count != 2 || !(at[0] is string a0 && a0 == "fx") || !Equals(at[1], id)) continue;
                var overlays = Get(docVisual, "overlays") as List<object>;
                var overlay = overlays?.Select(x => x as Dictionary<string, object>).FirstOrDefault(o => Equals(Get(o, "id"), id));
                var files = Get(overlay, "files") as Dictionary<string, object> ?? new Dictionary<string, object>();
                var eObj = Get(op, "effects");
                if (!ValidPluginFx(id as string, eObj) || !Truthy(Get(eObj as Dictionary<string, object>, "images"))) continue;
                var e = (Dictionary<string, object>)eObj;
                var imagesSrc = (Dictionary<string, object>)e["images"];
                var images = new Dictionary<string, object>(StringComparer.Ordinal);
                var urls = new List<object>();
                bool bad = false;
                foreach (var rel in imagesSrc.Keys.ToList())
                {
                    var hash = Get(files, rel);
                    if (!VfxPluginFormat.FxPath(rel) || !(hash is string hs && SHA256_RE.IsMatch(hs))) { bad = true; break; }
                    var url = "/p/" + id + "/" + hs.Substring(0, 8) + "/" + rel;
                    var merged = new Dictionary<string, object>(imagesSrc[rel] as Dictionary<string, object> ?? new Dictionary<string, object>(),
                        StringComparer.Ordinal) { ["url"] = url };
                    images[rel] = merged;
                    urls.Add(url);
                }
                if (bad) continue;
                var value = new Dictionary<string, object>(e, StringComparer.Ordinal)
                {
                    ["id"] = id, ["images"] = images,
                };
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["at"] = new List<object> { "fx", id }, ["value"] = value, ["urls"] = urls,
                });
            }
            return outp;
        }

        /// <summary>把插件片段并进官方 index（不改官方键、不覆盖官方键）。</summary>
        public static Dictionary<string, object> MergePluginFx(Dictionary<string, object> index, Dictionary<string, object> effects)
        {
            var idx = index == null
                ? new Dictionary<string, object>(StringComparer.Ordinal) { ["format"] = "fx-index", ["version"] = 3.0 }
                : new Dictionary<string, object>(index, StringComparer.Ordinal);
            idx["units"] = Copy(index, "units"); idx["skills"] = Copy(index, "skills");
            idx["prefabs"] = Copy(index, "prefabs"); idx["skins"] = Copy(index, "skins");
            idx["projectiles"] = Copy(index, "projectiles");
            idx["pluginUnits"] = new Dictionary<string, object>(StringComparer.Ordinal);
            var descriptors = new Dictionary<string, object>(StringComparer.Ordinal);
            var textures = new Dictionary<string, object>(StringComparer.Ordinal);
            var books = new Dictionary<string, object>(StringComparer.Ordinal);
            var bindings = new Dictionary<string, object>(StringComparer.Ordinal);
            var silent = new List<object>();
            foreach (var kv in effects ?? new Dictionary<string, object>())
            {
                string id = kv.Key;
                var e = kv.Value as Dictionary<string, object>;
                if (!ValidPluginFx(id, kv.Value)) continue;
                var ns = VfxPluginFormat.FxNamespace(id);
                var ix = Get(e, "index") as Dictionary<string, object>;
                var names = new HashSet<string>(StringComparer.Ordinal);
                foreach (var k in (Get(ix, "prefabs") as Dictionary<string, object>)?.Keys ?? Enumerable.Empty<string>()) names.Add(k);
                foreach (var k in (Get(ix, "skills") as Dictionary<string, object>)?.Keys ?? Enumerable.Empty<string>()) names.Add(k);
                foreach (var k in (Get(e, "textures") as Dictionary<string, object>)?.Keys ?? Enumerable.Empty<string>()) names.Add(k);

                object Rewrite(object v, string key = "")
                {
                    if (v is string s)
                        return names.Contains(s) && Array.IndexOf(NO_REWRITE_KEYS, key) < 0 ? ns + s : v;
                    if (v is List<object> list) return list.Select(x => Rewrite(x, key)).ToList();
                    if (!IsObj(v)) return v;
                    var d = (Dictionary<string, object>)v;
                    var o = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var p in d) o[key == "skills" ? ns + p.Key : p.Key] = Rewrite(p.Value, p.Key);
                    return o;
                }

                var idxUnits = (Dictionary<string, object>)idx["units"];
                var pluginUnits = (Dictionary<string, object>)idx["pluginUnits"];
                if (Get(ix, "units") is Dictionary<string, object> units)
                    foreach (var u in units)
                    {
                        idxUnits[ns + u.Key] = Rewrite(u.Value);
                        pluginUnits[u.Key] = ns + u.Key;
                    }
                if (Get(ix, "skills") is Dictionary<string, object> ixSkills)
                    foreach (var s in ixSkills) ((Dictionary<string, object>)idx["skills"])[ns + s.Key] = Rewrite(s.Value);
                if (Get(ix, "prefabs") is Dictionary<string, object> ixPrefabs)
                    foreach (var p in ixPrefabs)
                        ((Dictionary<string, object>)idx["prefabs"])[ns + p.Key] =
                            new Dictionary<string, object>(p.Value as Dictionary<string, object> ?? new Dictionary<string, object>(), StringComparer.Ordinal);
                if (Get(e, "prefabs") is Dictionary<string, object> ePrefabs)
                    foreach (var p in ePrefabs) descriptors[ns + p.Key] = Rewrite(p.Value);
                var images = Get(e, "images") as Dictionary<string, object>;
                if (Get(e, "textures") is Dictionary<string, object> eTextures)
                    foreach (var t in eTextures)
                    {
                        var path = Get(t.Value as Dictionary<string, object>, "path");
                        if (path != null && images != null && images.TryGetValue(path as string ?? "", out var img))
                            textures[ns + t.Key] = new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["path"] = Get(img as Dictionary<string, object>, "url"),
                            };
                    }
                var config = Get(e, "config") as Dictionary<string, object>;
                if (Get(config, "flipbooks") is Dictionary<string, object> bookMap)
                    foreach (var b in bookMap)
                    {
                        var image = Get(b.Value as Dictionary<string, object>, "image");
                        if (image != null && images != null && images.TryGetValue(image as string ?? "", out var img))
                        {
                            var merged = new Dictionary<string, object>(b.Value as Dictionary<string, object> ?? new Dictionary<string, object>(), StringComparer.Ordinal);
                            foreach (var ip in (Dictionary<string, object>)img) merged[ip.Key] = ip.Value;
                            books[ns + b.Key] = merged;
                        }
                    }
                if (Get(config, "bind") is Dictionary<string, object> bind)
                    foreach (var unitKv in bind)
                    {
                        var phasesOut = new Dictionary<string, object>(StringComparer.Ordinal);
                        if (unitKv.Value is Dictionary<string, object> skills)
                            foreach (var sk in skills)
                            {
                                var phaseOut = new Dictionary<string, object>(StringComparer.Ordinal);
                                if (sk.Value is Dictionary<string, object> phases)
                                    foreach (var ph in phases) phaseOut[ph.Key] = ns + (ph.Value as string ?? "");
                                phasesOut[sk.Key] = phaseOut;
                            }
                        bindings[unitKv.Key] = phasesOut;
                    }
                if (Get(config, "silentPhases") is List<object> silentList)
                    foreach (var p in silentList) if (!silent.Contains(p)) silent.Add(p);
            }
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["index"] = idx, ["descriptors"] = descriptors, ["textures"] = textures,
                ["books"] = books, ["bindings"] = bindings, ["silent"] = silent,
            };
        }

        static Dictionary<string, object> Copy(Dictionary<string, object> index, string key)
            => new Dictionary<string, object>(Get(index, key) as Dictionary<string, object> ?? new Dictionary<string, object>(),
                StringComparer.Ordinal);
    }
}
