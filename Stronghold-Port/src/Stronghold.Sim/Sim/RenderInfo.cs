// Stronghold.Sim / RenderInfo.cs
//
// 逐行移植自原工程 public/js/render/app/info.js：
//   * `showsDeathFx(info, consumed, reason)` —— 死亡粒子：装置 / 被自身特效消耗掉的召唤物 / 强退的干员都不放；
//   * `renderInfo(u)` —— 把服务端的 UnitInfo（m.field / fieldMeta.units / spawn 事件 / snapshot.js）**清洗**成
//     视图用的那一份：缺省值、`??` / `||` / `===` 的逐格口径，以及 `dir` / `form` / `skillIndex` / `tokenSkill` /
//     `ammoSkill` / `moduleId` / `area` / `items` / `standInFor` / `diy` 这些「不全就丢掉」的字段。
// 注意：JS 里这些字段缺省时**仍然建键**（值为 undefined），所以这里也一律建键、用 null 表示 undefined。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class RenderInfo
    {
        static object Get(object d, string k)
            => d is Dictionary<string, object> m && m.TryGetValue(k, out var v) ? v : null;

        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>JS `Number()`（含 bool → 1 / 0，字符串按数字解析）。</summary>
        static double JsNumber(object v)
        {
            if (v == null) return 0;
            if (v is double d) return d;
            if (v is bool b) return b ? 1 : 0;
            if (v is string s)
            {
                if (s.Trim().Length == 0) return 0;
                return double.TryParse(s, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out double r) ? r : double.NaN;
            }
            return double.NaN;
        }

        /// <summary>`Number(x) || dflt`：NaN 与 0 都回退。</summary>
        static double NumOr(object v, double dflt)
        {
            double n = JsNumber(v);
            return n != 0 && !double.IsNaN(n) ? n : dflt;
        }

        /// <summary>`Number.isInteger`。</summary>
        static bool IsInteger(object v)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && d == Math.Floor(d);

        /// <summary>`typeof x === 'string'`。</summary>
        static object StrOrNull(object v) => v is string s ? s : null;

        /// <summary>`typeof x === 'string' && x ? x : null`（非空串）。</summary>
        static object NonEmptyStr(object v) => v is string s && s.Length > 0 ? s : null;

        /// <summary>`a ?? b ?? null`。</summary>
        static object Nullish(object a, object b) => a != null ? a : b;

        /// <summary>死亡粒子门：装置 / 被自身特效消耗 / 强退的干员都不放。</summary>
        public static bool ShowsDeathFx(Dictionary<string, object> info, bool consumed = false, object reason = null)
            => !consumed
               && !(reason is string r && r == Constants.FORCED_EXIT)
               && !(Get(info, "kind") is string k && k == "device");

        public static Dictionary<string, object> Render(Dictionary<string, object> u)
        {
            if (u == null) return null;
            object id = Get(u, "id");
            if (!(id is double) && !(id is string)) return null;

            object defId = Get(u, "defId");
            object spine = Nullish(Get(u, "spine"), defId);
            object avatar = Nullish(Get(u, "avatar"), defId);

            object items = null;
            if (Get(u, "items") is List<object> rawItems)
            {
                var kept = new List<object>();
                foreach (var it in rawItems) if (it is string s) kept.Add(s);
                items = kept;
            }

            object diy = null;
            if (Get(u, "diy") is Dictionary<string, object> diyD && Get(diyD, "charId") is string diyChar)
            {
                diy = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["charId"] = diyChar,
                    ["skillIndex"] = IsInteger(Get(diyD, "skillIndex")) ? Get(diyD, "skillIndex") : null,
                    ["uniEquipId"] = StrOrNull(Get(diyD, "uniEquipId")),
                };
            }

            object itemProgress = null;
            if (Get(u, "itemProgress") is List<object> ipRaw)
            {
                var rows = new List<object>();
                foreach (var p in ipRaw)
                    rows.Add(p is Dictionary<string, object> pd
                        ? new Dictionary<string, object>(pd, StringComparer.Ordinal)
                        : new Dictionary<string, object>(StringComparer.Ordinal));
                itemProgress = rows;
            }
            // 0.4 `u.progress ? { ...u.progress } : undefined`：真值即展开（数组展开成空表；数字等价空表）。
            object progress = null;
            object progRaw = Get(u, "progress");
            if (Json.Truthy(progRaw))
                progress = progRaw is Dictionary<string, object> prd
                    ? new Dictionary<string, object>(prd, StringComparer.Ordinal)
                    : new Dictionary<string, object>(StringComparer.Ordinal);
            // 0.4.1：structurally clone 的特质标记 / 装备 showtag 列表
            object garrisonTags = Get(u, "garrisonTags") is Dictionary<string, object> gtRaw
                ? DataUtils.Clone(gtRaw) : null;
            object showTag = Get(u, "showTag") is List<object> stRaw ? new List<object>(stRaw) : null;

            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = id,
                ["uid"] = Get(u, "uid"),
                ["kind"] = Truthy(Get(u, "kind")) ? Get(u, "kind") : "enemy",
                ["side"] = Get(u, "side") is string side && side == "ally" ? "ally" : "enemy",
                ["ownerId"] = Get(u, "ownerId"),
                ["defId"] = defId,
                ["name"] = Nullish(Get(u, "name"), ""),
                ["tier"] = Nullish(Get(u, "tier"), 1.0),
                ["golden"] = Truthy(Get(u, "golden")),
                ["spine"] = spine,
                ["avatar"] = avatar,
                ["x"] = NumOr(Get(u, "x"), 0),
                ["y"] = NumOr(Get(u, "y"), 0),
                ["facing"] = Get(u, "facing") is double f && f == -1 ? -1.0 : 1.0,
                ["maxHp"] = NumOr(Get(u, "maxHp"), 1),
                ["boss"] = Truthy(Get(u, "boss")),
                ["motion"] = Get(u, "motion"),
                ["atkInterval"] = Get(u, "atkInterval") is double ai && !double.IsNaN(ai) && !double.IsInfinity(ai) && ai > 0
                    ? (object)ai : null,
                ["dir"] = StrOrNull(Get(u, "dir")),
                ["form"] = StrOrNull(Get(u, "form")),
                ["skillIndex"] = IsInteger(Get(u, "skillIndex")) ? Get(u, "skillIndex") : null,
                ["ammoSkill"] = Get(u, "ammoSkill") is bool ammo && ammo ? (object)true : null,
                ["moduleId"] = StrOrNull(Get(u, "moduleId")),
                ["area"] = StrOrNull(Get(u, "area")),
                ["items"] = items,
                ["itemProgress"] = itemProgress,
                ["progress"] = progress,
                ["garrisonTags"] = garrisonTags,
                ["showTag"] = showTag,
                ["standInFor"] = NonEmptyStr(Get(u, "standInFor")),
                ["diy"] = diy,
                ["skin"] = NonEmptyStr(Get(u, "skin")),
                ["ownerCharId"] = NonEmptyStr(Get(u, "ownerCharId")),
            };
        }
    }
}
