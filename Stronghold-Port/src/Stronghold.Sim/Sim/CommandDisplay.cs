// Stronghold.Sim / CommandDisplay.cs
//
// 逐行移植自上游 0.4 `shared/commandDisplay.js` 的纯逻辑：当前规程指令行、被替换的盟约效果行
// （`effectOverrides` 指向的效果记录）与保留的起始被动行。规则本体留在 match/sim；这里只把每行
// 指到持有文案的记录（`descRef`），并决定准备计数（`progress`）是否挂在这一行上。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class CommandDisplay
    {
        static readonly HashSet<string> RETAINED_BUFFS = new HashSet<string>(StringComparer.Ordinal)
        {
            "gain_band_skill_from_pool_in_prep",
        };
        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>JS 的 `v && typeof v === 'object'`：数组与对象都算（null 不算）。</summary>
        static bool Record(object v) => v is Dictionary<string, object> || v is List<object>;

        static List<object> RowsOf(object bands)
        {
            if (bands is List<object> list) return list;
            if (bands is Dictionary<string, object> dict) return new List<object>(dict.Values);
            return new List<object>();
        }

        static List<object> Arr(object d, string k) => Get(d, k) as List<object>;

        /// <summary>`a || b || c` 的字面语义（空串 / 0 / false 都继续往后找）。</summary>
        static object Or(params object[] values)
        {
            foreach (var v in values) if (Truthy(v)) return v;
            return values.Length > 0 ? values[values.Length - 1] : null;
        }

        /// <summary>
        /// `commandDisplayEffects(...)`：返回当前指令行 + 每个被替换的盟约效果行 + 保留的起始被动行；
        /// 不是指令链视图时返回 null（空列表永不返回）。
        /// </summary>
        public static List<object> Effects(object bands, string originalBandId, string commandEffectId,
            Func<string, object> effectOf, object progress, string commandType,
            object bonds, object bondStates, object effectOverrides)
        {
            if (originalBandId == null || commandEffectId == null) return null;
            var allBands = new List<Dictionary<string, object>>();
            foreach (var raw in RowsOf(bands))
                if (raw is Dictionary<string, object> rec) allBands.Add(rec);
            var originalBand = allBands.Find(b => Equals(Get(b, "bandId"), originalBandId));
            var originalSkills = Arr(originalBand, "skills");
            if (originalSkills == null || originalSkills.Count == 0) return null;
            var commandBand = allBands.Find(b =>
            {
                var skills = Arr(b, "skills");
                return skills != null && skills.Exists(raw =>
                    raw is Dictionary<string, object> row && Equals(Get(row, "effectId"), commandEffectId));
            });
            var skill = commandBand == null ? null : (Arr(commandBand, "skills") ?? new List<object>())
                .Find(raw => raw is Dictionary<string, object> row && Equals(Get(row, "effectId"), commandEffectId))
                as Dictionary<string, object>;
            if (commandBand == null || skill == null) return null;

            var commandEffect = effectOf != null ? effectOf(commandEffectId) as Dictionary<string, object> : null;
            string bandId = Get(commandBand, "bandId") as string ?? commandEffectId;
            var current = KitShared.M(
                "viewKey", "command:" + commandEffectId,
                "id", commandEffectId,
                "name", Or(Get(commandEffect, "name"), Get(commandBand, "effectName"), Get(commandBand, "name"), commandEffectId),
                "desc", Or(Get(skill, "descRaw"), Get(skill, "desc"),
                    Get(commandEffect, "descRaw"), Get(commandEffect, "desc"), ""),
                "descRef", KitShared.M("kind", "bandSkill", "bandId", bandId, "effectId", commandEffectId),
                "iconKind", "band",
                "iconId", Or(Get(commandBand, "iconId"), bandId),
                "command", true,
                "commandType", Or(commandType, Get(skill, "type"), null));
            // 0.4.2：准备阶段进度由服务器按当前技能解析，不再按起始盟约 buff 的写入者过滤。
            if (progress is Dictionary<string, object> progressObj)
                foreach (var kv in progressObj) current[kv.Key] = kv.Value;
            var outp = new List<object> { current };

            if (effectOverrides is Dictionary<string, object> overrides)
            {
                foreach (var kv in overrides)
                {
                    if (!(kv.Value is string effectId) || effectId.Length == 0) continue;
                    Dictionary<string, object> baseBond = null;
                    string bondKey = null;
                    if (bonds is Dictionary<string, object> bondDict)
                    {
                        foreach (var bkv in bondDict)
                        {
                            if (bkv.Value is Dictionary<string, object> bd && Equals(Get(bd, "effectId"), kv.Key))
                            {
                                baseBond = bd; bondKey = bkv.Key; break;
                            }
                        }
                    }
                    if (baseBond == null) continue;
                    string bondId = Get(baseBond, "bondId") as string ?? bondKey;
                    var state = bondStates is Dictionary<string, object> states && states.TryGetValue(bondId, out var st)
                        ? st as Dictionary<string, object> : null;
                    double rawLayers = Num(Get(state, "layers"));
                    double layers = double.IsNaN(rawLayers) || double.IsInfinity(rawLayers) ? 0 : Math.Max(0, Math.Truncate(rawLayers));
                    var effect = effectOf != null ? effectOf(effectId) as Dictionary<string, object> : null;
                    if (effect == null || !Equals(Get(effect, "effectType"), "BOND")) continue;
                    outp.Add(KitShared.M(
                        "viewKey", "bond:" + bondId + ":" + effectId,
                        "id", effectId,
                        "name", Or(Get(baseBond, "name"), Get(effect, "name"), effectId),
                        "desc", Or(Get(effect, "desc"), Get(effect, "descRaw"), ""),
                        "descRef", KitShared.M("kind", "bondEffect", "bondId", bondId, "effectId", effectId, "layers", layers),
                        "iconKind", "band",
                        "iconId", Or(Get(originalBand, "iconId"), originalBandId),
                        "command", false,
                        "layers", layers));
                }
            }

            bool keepsPrepDraft = (Arr(originalBand, "buffs") ?? new List<object>()).Exists(raw =>
                raw is Dictionary<string, object> b && RETAINED_BUFFS.Contains(Get(b, "key") as string));
            string retainedId = Get(originalBand, "effectId") as string;
            // 第一次草稿之前，保留的被动本身就是当前行，不要画两遍。
            if (keepsPrepDraft && retainedId != null && retainedId != commandEffectId)
            {
                var retained = effectOf != null ? effectOf(retainedId) as Dictionary<string, object> : null;
                if (retained != null)
                    outp.Add(KitShared.M(
                        "viewKey", "retained:" + originalBandId + ":" + retainedId,
                        "id", retainedId,
                        "name", Or(Get(retained, "name"), Get(originalBand, "effectName"), Get(originalBand, "name"), retainedId),
                        "desc", Or(Get(retained, "descRaw"), Get(retained, "desc"), ""),
                        "descRef", KitShared.M("kind", "effect", "effectId", retainedId),
                        "iconKind", "band",
                        "iconId", Or(Get(originalBand, "iconId"), originalBandId),
                        "command", false));
            }
            return outp;
        }

        /// <summary>`commandDisplayText(desc)`：去掉只给指令 HUD 用的占位符。</summary>
        public static string Text(object desc)
            => desc is string s ? s.Replace("{@tag}", "").Replace("{@unlock}", "") : "";

        static double Num(object v) => KitShared.Num(v, double.NaN);
    }
}
