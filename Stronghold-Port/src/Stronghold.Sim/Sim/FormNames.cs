// Stronghold.Sim / FormNames.cs
//
// 逐行移植自原工程 shared/formNames.js：第一方形态名（`public/js/render/units.js` 的 FORMS）的只读快照。
// 这里只镜像**名字**，渲染器的 clip 集细节不进 ABI。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class FormNames
    {
        /// <summary>第一方 FORMS 的「spine id → 形态名列表」（已排序）。</summary>
        public static readonly Dictionary<string, List<string>> FIRST_PARTY_FORM_NAMES =
            new Dictionary<string, List<string>>(StringComparer.Ordinal)
            {
                ["char_1023_ghost2"] = new List<string> { "doll" },
                ["char_4016_kazema"] = new List<string> { "doll" },
                ["enemy_10081_mpplai"] = new List<string> { "translator_fuchou", "translator_shushi", "translator_youling" },
                ["enemy_1040_bombd"] = new List<string> { "bombed" },
                ["enemy_1116_liprr"] = new List<string> { "liberty", "warning" },
                ["enemy_1116_liprr_2"] = new List<string> { "liberty", "warning" },
                ["enemy_1118_lidbox_2"] = new List<string> { "liberty", "warning" },
                ["enemy_1119_vofsd"] = new List<string> { "liberty", "warning" },
                ["enemy_1121_lifbos"] = new List<string> { "liberty", "warning" },
                ["enemy_1121_lifbos_2"] = new List<string> { "liberty", "warning" },
                ["enemy_1172_dugago"] = new List<string> { "fly", "stone" },
                ["enemy_1172_dugago_2"] = new List<string> { "fly", "stone" },
                ["enemy_1288_duskls"] = new List<string> { "husk", "revived" },
                ["enemy_1288_duskls_2"] = new List<string> { "husk", "revived" },
                ["enemy_1292_duskld"] = new List<string> { "husk", "revived" },
                ["enemy_1512_mcmstr"] = new List<string> { "form2", "reborn" },
                ["enemy_1516_jakill"] = new List<string> { "form2", "reborn" },
                ["enemy_1517_xi"] = new List<string> { "form2", "reborn" },
                ["enemy_1525_blkswb"] = new List<string> { "form2", "reborn" },
                ["enemy_1535_wlfmster"] = new List<string> { "form2", "reborn" },
                ["enemy_1539_reid"] = new List<string> { "form2", "reborn" },
                ["enemy_2025_syufo"] = new List<string> { "crawl" },
                ["enemy_9008_acbunn"] = new List<string> { "revealed" },
                ["enemy_9010_acpupp"] = new List<string> { "husk", "revived" },
                ["enemy_9011_acrefr"] = new List<string> { "stopped" },
                ["token_10030_mlyss_wtrman"] = new List<string> { "Default", "Melee", "Range" },
            };

        /// <summary>一个 spine id 上第一方形态名的集合（没有时是空集，不是 null）。</summary>
        public static HashSet<string> FirstPartyFormNames(object spineId)
        {
            var key = spineId == null ? null : DataUtils.JsString(spineId);
            var set = new HashSet<string>(StringComparer.Ordinal);
            if (key != null && FIRST_PARTY_FORM_NAMES.TryGetValue(key, out var list))
                foreach (var k in list) set.Add(k);
            return set;
        }
    }
}
