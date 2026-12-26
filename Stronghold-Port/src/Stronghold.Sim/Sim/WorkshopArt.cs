// Stronghold.Sim / WorkshopArt.cs
//
// 逐行移植自原工程 shared/workshop.js：包自带外观素材的索引 `workshopArtIndex` 及其两个形状转换
// （`artEntryUrls` / `spineUrls`）。URL 指向 /workshop-assets 那条唯一素材路由；同表同 id 按包 id 字典序先到先得。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class WorkshopArt
    {
        static object Get(object o, string k) => o is Dictionary<string, object> d ? Json.Get(d, k) : null;
        static bool IsPlainObj(object v) => v is Dictionary<string, object>;
        static string JsStr(object v) => v == null ? "null" : DataUtils.JsString(v);

        static Dictionary<string, object> Shape(string table)
            => WorkshopDecls.ART_TABLES.TryGetValue(table, out var s) ? s as Dictionary<string, object> : null;

        static bool ListHas(object listObj, string key)
            => listObj is List<object> l && l.Any(x => Equals(x, key));

        /// <summary>`{ <表>: { <id>: <条目，路径已换成绝对 URL> } }`（按包 id 排序后首个声明者赢）。</summary>
        public static Dictionary<string, object> WorkshopArtIndex(object packs,
            string prefix = WorkshopI18nVoice.WORKSHOP_MEDIA_PREFIX)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            var list = (packs as List<object> ?? new List<object>())
                .OrderBy(p => JsStr(Get(p, "id")), StringComparer.Ordinal)
                .ToList();
            foreach (var pack in list)
            {
                if (!(Get(pack, "art") is Dictionary<string, object> art)) continue;
                var packId = JsStr(Get(pack, "id"));
                Func<object, object> toUrl = rel => WorkshopExtras.WorkshopAssetUrl(packId, rel, prefix);
                foreach (var tableKv in art)
                {
                    var shape = Shape(tableKv.Key);
                    if (shape == null || !(tableKv.Value is Dictionary<string, object> entries)) continue;
                    if (!outp.TryGetValue(tableKv.Key, out var bucketObj))
                    {
                        bucketObj = new Dictionary<string, object>(StringComparer.Ordinal);
                        outp[tableKv.Key] = bucketObj;
                    }
                    var bucket = (Dictionary<string, object>)bucketObj;
                    foreach (var entryKv in entries)
                    {
                        if (bucket.ContainsKey(entryKv.Key)) continue;
                        if (Json.Truthy(Get(shape, "flat")))
                        {
                            if (entryKv.Value is string path && path.Length > 0) bucket[entryKv.Key] = toUrl(path);
                            continue;
                        }
                        if (!IsPlainObj(entryKv.Value)) continue;
                        bucket[entryKv.Key] = ArtEntryUrls(entryKv.Value, shape, toUrl);
                    }
                }
            }
            return outp;
        }

        /// <summary>一个条目里路径字段换成 URL；`spine` 按表嵌套（chars 的 front/back）或扁平（enemies/tokens）。</summary>
        public static Dictionary<string, object> ArtEntryUrls(object entry, Dictionary<string, object> shape, Func<object, object> toUrl)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (!(entry is Dictionary<string, object> e)) return outp;
            var maps = Get(shape, "maps");
            var objects = Get(shape, "objects");
            foreach (var kv in e)
            {
                var key = kv.Key;
                var value = kv.Value;
                if (ListHas(Get(shape, "urls"), key)) outp[key] = toUrl(value);
                else if (ListHas(Get(shape, "strings"), key)) outp[key] = value;
                else if (ListHas(maps, key) && IsPlainObj(value))
                {
                    var mapped = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var m in (Dictionary<string, object>)value) mapped[m.Key] = toUrl(m.Value);
                    outp[key] = mapped;
                }
                else if (ListHas(objects, key)) outp[key] = value;
                else if (key == "spine" && IsPlainObj(value))
                {
                    if (Equals(Get(shape, "spine"), "flat"))
                    {
                        outp["spine"] = SpineUrls(value, toUrl);
                    }
                    else
                    {
                        var sides = new Dictionary<string, object>(StringComparer.Ordinal);
                        foreach (var s in (Dictionary<string, object>)value) sides[s.Key] = SpineUrls(s.Value, toUrl);
                        outp["spine"] = sides;
                    }
                }
            }
            return outp;
        }

        /// <summary>一个 spine 对象里的路径字段换成 URL，其余（`anims`/`events`/`pma`…）原样抄。</summary>
        public static Dictionary<string, object> SpineUrls(object spine, Func<object, object> toUrl)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (!(spine is Dictionary<string, object> s)) return outp;
            foreach (var kv in s)
            {
                if (WorkshopExtras.ART_SPINE_URLS.Contains(kv.Key)) outp[kv.Key] = toUrl(kv.Value);
                else if (WorkshopExtras.ART_SPINE_LISTS.Contains(kv.Key))
                    outp[kv.Key] = (kv.Value as List<object> ?? new List<object>()).Select(toUrl).ToList();
                else outp[kv.Key] = kv.Value;
            }
            return outp;
        }
    }
}
