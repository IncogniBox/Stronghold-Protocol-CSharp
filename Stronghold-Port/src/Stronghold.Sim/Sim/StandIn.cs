// Stronghold.Sim / StandIn.cs
//
// 逐行移植自原工程 shared/standIn.js（补位干员 / 自选位：用另一名角色的躯体组成一条棋子记录）。
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Stronghold.Sim
{
    public static class StandIn
    {
        /// <summary>形态键：`${phase ?? 0}/${level ?? 1}/${skillLevel ?? 1}/${equipLevel ?? 0}`。</summary>
        public static string StatusKey(Dictionary<string, object> status)
        {
            var s = status ?? new Dictionary<string, object>();
            return JsNum(Get(s, "phase") ?? 0.0) + "/" + JsNum(Get(s, "level") ?? 1.0) + "/"
                 + JsNum(Get(s, "skillLevel") ?? 1.0) + "/" + JsNum(Get(s, "equipLevel") ?? 0.0);
        }

        /// <summary>JS 的 String(number)：整数不带小数点。</summary>
        static string JsNum(object v)
        {
            double d = Json.Num(v, 0);
            if (d == Math.Floor(d) && Math.Abs(d) < 1e15) return ((long)d).ToString(CultureInfo.InvariantCulture);
            return d.ToString("R", CultureInfo.InvariantCulture);
        }

        /// <summary>组合记录从棋子记录继承的身份字段；其余字段来自角色。</summary>
        public static readonly string[] IDENTITY_FIELDS =
        {
            "chessId", "baseId", "goldenId", "isGolden", "tier", "identifier", "isHidden", "isDiy", "visible", "chessType", "backup",
            "shopSortId", "bonds", "garrisonIds", "price", "sellPrice", "upgradeNum", "upgradeChessId", "status", "diyRequirement",
        };

        static object Get(IDictionary<string, object> o, string k) => o != null && o.TryGetValue(k, out var v) ? v : null;
        static bool Has(IDictionary<string, object> o, string k) => o != null && o.ContainsKey(k);

        /// <summary>备份表里 charId 在给定 status 的形态；没有返回 null。</summary>
        public static Dictionary<string, object> UnitForm(Dictionary<string, object> backups, string charId, Dictionary<string, object> status)
        {
            var units = Get(backups, "units") as Dictionary<string, object>;
            var unit = charId != null && units != null && units.TryGetValue(charId, out var u) ? u as Dictionary<string, object> : null;
            var forms = Get(unit, "forms") as Dictionary<string, object>;
            string key = StatusKey(status);
            return forms != null && forms.TryGetValue(key, out var f) ? f as Dictionary<string, object> : null;
        }

        /// <summary>JS 的 localeCompare(…, {numeric:true})：数字段按数值比较。</summary>
        static int NaturalCompare(string a, string b)
        {
            a = a ?? ""; b = b ?? "";
            int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                bool da = char.IsDigit(a[i]), db = char.IsDigit(b[j]);
                if (da && db)
                {
                    int i0 = i, j0 = j;
                    while (i < a.Length && char.IsDigit(a[i])) i++;
                    while (j < b.Length && char.IsDigit(b[j])) j++;
                    string na = a.Substring(i0, i - i0).TrimStart('0');
                    string nb = b.Substring(j0, j - j0).TrimStart('0');
                    if (na.Length != nb.Length) return na.Length < nb.Length ? -1 : 1;
                    int c = string.CompareOrdinal(na, nb);
                    if (c != 0) return c < 0 ? -1 : 1;
                    continue;
                }
                if (a[i] != b[j]) return a[i] < b[j] ? -1 : 1;
                i++; j++;
            }
            if (i < a.Length) return 1;
            if (j < b.Length) return -1;
            return 0;
        }

        /// <summary>
        /// 用 unit/form 组成 identity 身份的棋子记录（新对象）；技能与模组由选择固定。
        /// 记录在**一个潜能档**上组成：传入已按潜能取好的 form；结果不带潜能注解。
        /// </summary>
        public static Dictionary<string, object> ComposeUnitRecord(
            Dictionary<string, object> identity, Dictionary<string, object> unit, Dictionary<string, object> form,
            double? skillIndex = null, string moduleId = null, string standInFor = null, List<object> bonds = null)
        {
            if (identity == null || unit == null || form == null) return null;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var k in IDENTITY_FIELDS) if (Has(identity, k)) outp[k] = identity[k];
            if (bonds != null) outp["bonds"] = new List<object>(bonds);

            var status = Get(identity, "status") as Dictionary<string, object>;
            double equipLevel = Json.Num(Get(status, "equipLevel"), 0);
            var skills = Get(form, "skills") as List<object> ?? new List<object>();
            Dictionary<string, object> skill = null;
            foreach (var s in skills)
                if (s is Dictionary<string, object> sd && skillIndex.HasValue && Json.Num(Get(sd, "index"), double.NaN) == skillIndex.Value)
                { skill = sd; break; }
            var mods = Get(form, "modules") as List<object>;
            Dictionary<string, object> mod = null;
            if (!string.IsNullOrEmpty(moduleId) && mods != null)
                foreach (var m in mods)
                    if (m is Dictionary<string, object> md && (Get(md, "uniEquipId") as string) == moduleId) { mod = md; break; }

            var talents = LoadoutRecord.ComposeTalents(
                Get(form, "talents") as List<object>,
                Get(mod, "talentChanges") as List<object>);

            var known = new HashSet<string>(StringComparer.Ordinal);
            if (Get(form, "tokens") is List<object> tk)
                foreach (var x in tk) if (x is string sx) known.Add(sx);
            var tokenIds = new HashSet<string>(StringComparer.Ordinal);
            void AddTok(object id)
            {
                if (id is string s0 && known.Contains(s0)) tokenIds.Add(s0);
            }
            if (Get(form, "displayTokens") is List<object> dt)
                foreach (var x in dt) AddTok(x);
            AddTok(Get(skill, "overrideTokenKey"));
            foreach (var t in talents) AddTok(Get(t as Dictionary<string, object>, "tokenKey"));

            var names = Get(unit, "moduleNames") as Dictionary<string, object>;
            Dictionary<string, object> info = null;
            if (!string.IsNullOrEmpty(moduleId) && names != null && names.TryGetValue(moduleId, out var iv)) info = iv as Dictionary<string, object>;

            bool golden = Json.Truthy(Get(identity, "isGolden"));
            var a = Get(unit, "assets") as Dictionary<string, object> ?? new Dictionary<string, object>();

            outp["charId"] = Get(unit, "charId");
            outp["name"] = Get(unit, "name");
            outp["appellation"] = Get(unit, "appellation");
            outp["rarity"] = Get(unit, "rarity");
            outp["profession"] = Get(unit, "profession");
            outp["subProfessionId"] = Get(unit, "subProfessionId");
            outp["subProfessionName"] = Get(unit, "subProfessionName");
            outp["position"] = Get(unit, "position");
            outp["nationId"] = Get(unit, "nationId");
            outp["stats"] = mod != null
                ? LoadoutRecord.ComposeStats(Get(form, "stats") as Dictionary<string, object>, Get(mod, "attr") as Dictionary<string, object>)
                : Get(form, "stats");
            outp["immunities"] = Get(form, "immunities");
            outp["rangeId"] = Get(form, "rangeId");
            outp["rangeGrid"] = Get(form, "rangeGrid");
            outp["dmgType"] = Get(form, "dmgType");
            outp["attackKind"] = Get(form, "attackKind");
            outp["projectile"] = Get(form, "projectile");
            outp["canHitFly"] = Get(form, "canHitFly");
            outp["targetPriority"] = Get(form, "targetPriority");
            if (Get(form, "placeOnRanged") is bool por && por) outp["placeOnRanged"] = true;
            outp["trait"] = Get(mod, "traitOverride") ?? Get(form, "trait");
            outp["skill"] = skill != null ? new Dictionary<string, object>(skill, StringComparer.Ordinal) : null;
            outp["talents"] = talents;
            var tokList = new List<object>();
            foreach (var id in tokenIds) tokList.Add(id);
            tokList.Sort((x, y) => NaturalCompare(x as string, y as string));
            outp["tokens"] = tokList;
            if (!string.IsNullOrEmpty(moduleId))
                outp["module"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = moduleId,
                    ["name"] = Get(info, "name"),
                    ["type"] = Get(info, "typeName"),
                    ["level"] = equipLevel,
                    ["active"] = equipLevel > 0 && mod != null,
                };
            else if (equipLevel > 0)
                outp["module"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = null, ["name"] = null, ["type"] = null, ["level"] = equipLevel, ["active"] = false,
                };
            else outp["module"] = null;

            var assets = new Dictionary<string, object>(StringComparer.Ordinal);
            assets["avatar"] = golden ? Get(a, "avatarGolden") : Get(a, "avatar");
            assets["portrait"] = golden ? Get(a, "portraitGolden") : Get(a, "portrait");
            assets["spine"] = golden ? (Get(a, "spineGolden") ?? Get(a, "spine")) : Get(a, "spine");
            assets["skillIcon"] = (golden ? Get(a, "skillIconGolden") : null) ?? Get(a, "skillIcon") ?? Get(skill, "iconId");
            assets["subProfIcon"] = golden ? (Get(a, "subProfIconGolden") ?? Get(a, "subProfIcon")) : Get(a, "subProfIcon");
            if (Json.Truthy(Get(a, "voice")) || Json.Truthy(Get(a, "voiceGolden")))
                assets["voice"] = golden ? (Get(a, "voiceGolden") ?? Get(a, "voice")) : Get(a, "voice");
            outp["assets"] = assets;

            var skillsOut = new List<object>();
            foreach (var s in skills)
            {
                if (s is Dictionary<string, object> sd)
                {
                    var ns = new Dictionary<string, object>(sd, StringComparer.Ordinal);
                    ns["isDefault"] = skillIndex.HasValue && Json.Num(Get(sd, "index"), double.NaN) == skillIndex.Value;
                    skillsOut.Add(ns);
                }
                else skillsOut.Add(s);
            }
            outp["skills"] = skillsOut;

            if (golden && equipLevel > 0)
            {
                outp["statsBase"] = Get(form, "stats");
                outp["traitBase"] = Get(form, "trait");
                outp["talentsBase"] = Potential.StripPotential(Get(form, "talents"));
                var modsOut = new List<object>();
                if (mods != null)
                    foreach (var m in mods)
                    {
                        if (m is Dictionary<string, object> md)
                        {
                            var nm = new Dictionary<string, object>(md, StringComparer.Ordinal);
                            nm["isDefault"] = (Get(md, "uniEquipId") as string) == moduleId;
                            modsOut.Add(Potential.StripPotential(nm));
                        }
                        else modsOut.Add(Potential.StripPotential(m));
                    }
                outp["modules"] = modsOut;
            }

            foreach (var k in new[] { "kitRef", "skillSpec", "talentMods", "dsl", "pluginId", "origin" })
                if (Has(form, k) || Has(unit, k)) outp[k] = Get(form, k) ?? Get(unit, k);
            if (!string.IsNullOrEmpty(standInFor)) outp["standInFor"] = standInFor;
            return outp;
        }

        /// <summary>玩家是否可以把这条棋子标记为「未持有」（下掉 → 补位）。</summary>
        public static bool IsDroppableChess(Dictionary<string, object> chess)
        {
            var b = Get(chess, "backup") as Dictionary<string, object>;
            if (b == null) return false;
            string bid = Get(b, "charId") as string;
            return !Json.Truthy(Get(chess, "isGolden")) && !Json.Truthy(Get(chess, "isDiy"))
                && (Get(chess, "chessType") as string) == "NORMAL"
                && (Get(chess, "baseId") == null || (Get(chess, "baseId") as string) == (Get(chess, "chessId") as string))
                && !string.IsNullOrEmpty(bid) && bid != (Get(chess, "charId") as string);
        }

        /// <summary>一条棋子的补位记录（NORMAL 棋子用官方补位角色）；特许 / 自选 / 数据缺失返回 null。</summary>
        public static Dictionary<string, object> StandInRecord(Dictionary<string, object> chess, Dictionary<string, object> backups)
        {
            var b = Get(chess, "backup") as Dictionary<string, object>;
            if (b == null || (Get(chess, "chessType") as string) != "NORMAL") return null;
            string cid = Get(b, "charId") as string;
            if (string.IsNullOrEmpty(cid) || cid == (Get(chess, "charId") as string)) return null;
            var units = Get(backups, "units") as Dictionary<string, object>;
            var unit = units != null && units.TryGetValue(cid, out var u) ? u as Dictionary<string, object> : null;
            return ComposeUnitRecord(chess, unit, UnitForm(backups, cid, Get(chess, "status") as Dictionary<string, object>),
                Json.Num(Get(b, "skillIndex"), double.NaN) is double si && !double.IsNaN(si) ? si : (double?)null,
                Get(b, "uniEquipId") as string, Get(chess, "charId") as string);
        }
    }
}
