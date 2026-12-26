// Stronghold.Sim / SkinPicker.cs
//
// 逐行移植自 ui/skinPicker.js 的纯判定：皮肤 section 的全局可见门、每行瓦片的画（1:2 立绘 + 1:1 头像）、
// 放大预览的取图、瓦片的选中态与点击动作。清单与存档由调用方传入（同 Skins.cs）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class SkinPicker
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>
        /// 某个干员的皮肤 section；null = 不画（没有 id / 清单未就绪 / 全局没有可穿外观 / 清单里没有这个干员）。
        /// 否则返回 `{ rows, chosen, count, previewOpen, previewId, previewArt }`：
        /// `rows` 每行在原记录上补 `art`（1:2：portrait || avatar || null）与 `face`（1:1：avatar || null）。
        /// </summary>
        public static Dictionary<string, object> Section(object manifest, object charId, object storedEntries,
            bool ready, object preview = null)
        {
            string id = charId is string s && s.Length > 0 ? s : null;
            if (id == null || !ready) return null;
            if (!Skins.HasAnySkinChoices(manifest)) return null;

            var rows = new List<Dictionary<string, object>>();
            foreach (var r in Skins.AvailableSkins(manifest, id))
            {
                if (!(r is Dictionary<string, object> d)) continue;
                if (Truthy(Get(d, "own")) || Truthy(Get(d, "playable"))) rows.Add(d);
            }
            if (rows.Count == 0) return null;

            string chosen = Skins.ChosenSkin(manifest, id, storedEntries);

            var shown = new List<object>();
            foreach (var d in rows)
            {
                var copy = new Dictionary<string, object>(d, StringComparer.Ordinal);
                object art = Get(d, "portrait");
                if (!Truthy(art)) art = Get(d, "avatar");
                copy["art"] = Truthy(art) ? art : null;
                object face = Get(d, "avatar");
                copy["face"] = Truthy(face) ? face : null;
                shown.Add(copy);
            }

            Dictionary<string, object> previewRow = null;
            if (Truthy(preview))
            {
                foreach (var d in rows)
                {
                    if (Truthy(Get(d, "own"))) continue;
                    if (!Equals(Get(d, "id"), preview)) continue;
                    previewRow = d;
                    break;
                }
            }
            object previewArt = null;
            if (previewRow != null)
            {
                previewArt = Get(previewRow, "illust");
                if (!Truthy(previewArt)) previewArt = Get(previewRow, "portrait");
                if (!Truthy(previewArt)) previewArt = Get(previewRow, "avatar");
            }

            return KitShared.M(
                "rows", shown,
                "chosen", chosen,
                "count", (double)(shown.Count - 1),
                "previewOpen", previewRow != null,
                "previewId", previewRow != null ? Get(previewRow, "id") : null,
                "previewArt", previewArt);
        }

        /// <summary>瓦片是否选中：默认行 = 没穿皮肤；皮肤行 = 存档选中的就是这个 id。</summary>
        public static bool TileChosen(Dictionary<string, object> row, string chosen)
            => Truthy(Get(row, "own"))
                ? chosen == null
                : chosen != null && Equals(chosen, Get(row, "id"));

        /// <summary>点瓦片做什么：已选的皮肤 → 放大预览；默认行 → 清掉选择；其它 → 选这套。</summary>
        public static string TileAction(Dictionary<string, object> row, bool tileChosen)
        {
            if (tileChosen && !Truthy(Get(row, "own"))) return "preview";
            if (Truthy(Get(row, "own"))) return "clear";
            return "pick";
        }
    }
}
