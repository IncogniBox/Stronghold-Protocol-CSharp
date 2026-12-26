// Stronghold.Sim / WorkshopIndexes.cs
//
// 逐行移植自原工程 shared/workshop.js：包自带图标的 URL 表（bondIcons / itemIcons）。两条通道同一套规则 ——
// 按包 id 字典序排序后「第一个声明者赢」，每段路径百分号编码，URL 指向 /workshop-assets 那条唯一素材路由。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class WorkshopIndexes
    {
        static object Get(object o, string k) => o is Dictionary<string, object> d ? Json.Get(d, k) : null;

        static string JsStr(object v) => v == null ? "null" : DataUtils.JsString(v);

        public static Dictionary<string, object> WorkshopBondIconIndex(object packs,
            string prefix = WorkshopI18nVoice.WORKSHOP_MEDIA_PREFIX)
            => IconIndex(packs, "bondIcons", prefix);

        public static Dictionary<string, object> WorkshopItemIconIndex(object packs,
            string prefix = WorkshopI18nVoice.WORKSHOP_MEDIA_PREFIX)
            => IconIndex(packs, "itemIcons", prefix);

        static Dictionary<string, object> IconIndex(object packs, string field, string prefix)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            var list = (packs as List<object> ?? new List<object>())
                .OrderBy(p => JsStr(Get(p, "id")), StringComparer.Ordinal)
                .ToList();
            foreach (var pack in list)
            {
                if (!(Get(pack, field) is Dictionary<string, object> icons)) continue;
                var packId = JsStr(Get(pack, "id"));
                foreach (var kv in icons)
                {
                    if (outp.ContainsKey(kv.Key)) continue;
                    var file = kv.Value == null ? "null" : DataUtils.JsString(kv.Value);
                    var path = string.Join("/", file.Split('/').Select(WorkshopExtras.EncodeUriComponent));
                    outp[kv.Key] = prefix + packId + "/" + path;
                }
            }
            return outp;
        }
    }
}
