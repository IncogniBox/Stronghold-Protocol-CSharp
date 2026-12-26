// Stronghold.Sim / LoadoutRecord.cs
//
// 逐行移植自原工程 shared/loadoutRecord.js（干员配置：技能 / 模组 / 潜能 → 实际战斗记录）。
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    /// <summary>resolveRecordLoadout 的结果。</summary>
    public sealed class Loadout
    {
        public double? skillIndex;
        public string moduleId;          // null = 该干员没有模组可选
        public double potential = Potential.POTENTIAL_DEFAULT;
        public bool skillIsDefault, moduleIsDefault, potentialIsDefault, isDefault;
    }

    public static class LoadoutRecord
    {
        static object Get(IDictionary<string, object> o, string k) => o != null && o.TryGetValue(k, out var v) ? v : null;
        static bool IsInt(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && d == Math.Floor(d);

        /// <summary>把配置解析到记录上（非法技能/模组回落默认；潜能非法按 6）。</summary>
        public static Loadout Resolve(Dictionary<string, object> rec, Dictionary<string, object> loadout)
        {
            if (rec == null) return null;
            var skills = Get(rec, "skills") as List<object>;
            double? defSkill = null;
            var sk = Get(rec, "skill") as Dictionary<string, object>;
            if (sk != null && IsInt(Get(sk, "index"))) defSkill = (double)Get(sk, "index");
            else if (skills != null)
                foreach (var s in skills)
                    if (s is Dictionary<string, object> sd && Json.Truthy(Get(sd, "isDefault")) && IsInt(Get(sd, "index")))
                    { defSkill = (double)Get(sd, "index"); break; }

            var lo = loadout ?? new Dictionary<string, object>();
            object wantSkill = Get(lo, "skillIndex") ?? Get(lo, "skill");
            double? skillIndex = defSkill;
            if (skills != null && IsInt(wantSkill))
            {
                double ws = (double)wantSkill;
                foreach (var s in skills)
                    if (s is Dictionary<string, object> sd && IsInt(Get(sd, "index")) && (double)Get(sd, "index") == ws)
                    { skillIndex = ws; break; }
            }

            var mods = Get(rec, "modules") as List<object>;
            string defMod = null;
            if (mods != null)
            {
                defMod = "none";
                foreach (var m in mods)
                    if (m is Dictionary<string, object> md && Json.Truthy(Get(md, "isDefault")) && Get(md, "uniEquipId") is string uid)
                    { defMod = uid; break; }
            }
            object wantMod = Get(lo, "moduleId") ?? Get(lo, "module");
            string moduleId = defMod;
            if (mods != null)
            {
                string ws = wantMod as string;
                if (ws == "none") moduleId = ws;
                else if (ws != null)
                    foreach (var m in mods)
                        if (m is Dictionary<string, object> md && (Get(md, "uniEquipId") as string) == ws) { moduleId = ws; break; }
            }

            double pot = Get(lo, "potential") is double p && Potential.IsPotential(p) ? p : Potential.POTENTIAL_DEFAULT;
            bool sDef = skillIndex.HasValue && defSkill.HasValue && skillIndex.Value == defSkill.Value
                || (!skillIndex.HasValue && !defSkill.HasValue);
            bool mDef = moduleId == defMod;
            bool pDef = pot == Potential.POTENTIAL_DEFAULT;
            return new Loadout
            {
                skillIndex = skillIndex, moduleId = moduleId, potential = pot,
                skillIsDefault = sDef, moduleIsDefault = mDef, potentialIsDefault = pDef,
                isDefault = sDef && mDef && pDef,
            };
        }

        /// <summary>与 JS 的 clean6 相同：非整数 / 超大值原样；其余四舍五入到 1e-6。</summary>
        static object Clean6(object v)
        {
            if (!(v is double d) || double.IsNaN(d) || double.IsInfinity(d) || d == Math.Floor(d) || Math.Abs(d) >= 1e6) return v;
            return Math.Floor(d * 1e6 + 0.5) / 1e6;
        }

        /// <summary>无模组 statsBase + 模组 attr（与 tools/build-data.mjs 同一算术）。</summary>
        public static Dictionary<string, object> ComposeStats(Dictionary<string, object> statsBase, Dictionary<string, object> attr)
        {
            var s = statsBase != null
                ? new Dictionary<string, object>(statsBase, StringComparer.Ordinal)
                : new Dictionary<string, object>(StringComparer.Ordinal);
            if (attr != null)
                foreach (var kv in attr)
                {
                    double baseV = s.TryGetValue(kv.Key, out var bv) ? Json.Num(bv, 0) : 0;
                    double addV = Json.Num(kv.Value, 0);
                    s[kv.Key] = Clean6(baseV + addV);
                }
            return s;
        }

        static Dictionary<string, object> Unchained(Dictionary<string, object> t)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in t)
                if (kv.Key != "potMin" && kv.Key != "potBelow") outp[kv.Key] = kv.Value;
            return outp;
        }

        /// <summary>基础天赋 + 模组 talentChanges 的合并（同 index 覆盖，其余追加，空占位丢弃）。</summary>
        public static List<object> ComposeTalents(List<object> baseList, List<object> changes)
        {
            var talents = new List<object>();
            if (baseList != null)
                foreach (var t in baseList)
                    talents.Add(t is Dictionary<string, object> td ? Unchained(td) : t);

            if (changes != null)
                foreach (var ch0 in changes)
                {
                    if (!(ch0 is Dictionary<string, object> ch)) { talents.Add(ch0); continue; }
                    var rest = Unchained(ch);
                    object talentIndexObj = rest.TryGetValue("talentIndex", out var ti) ? ti : null;
                    rest.Remove("talentIndex");
                    var rec = new Dictionary<string, object>(StringComparer.Ordinal) { ["index"] = talentIndexObj };
                    foreach (var kv in rest) rec[kv.Key] = kv.Value;
                    rec["fromModule"] = true;

                    double talentIndex = Json.Num(talentIndexObj, double.NaN);
                    int at = -1;
                    if (talentIndex >= 0)
                        for (int i = 0; i < talents.Count; i++)
                            if (talents[i] is Dictionary<string, object> td && Json.Num(Get(td, "index"), double.NaN) == talentIndex) { at = i; break; }

                    if (at >= 0)
                    {
                        var old = (Dictionary<string, object>)talents[at];
                        var merged = new Dictionary<string, object>(rec, StringComparer.Ordinal);
                        merged["name"] = Get(rec, "name") ?? Get(old, "name");
                        merged["desc"] = Get(rec, "desc") ?? Get(old, "desc");
                        merged["descRaw"] = Get(rec, "descRaw") ?? Get(old, "descRaw");
                        merged["bb"] = MergeDict(Get(old, "bb"), Get(rec, "bb"));
                        merged["bbStr"] = MergeDict(Get(old, "bbStr"), Get(rec, "bbStr"));
                        merged["rangeGrid"] = Get(rec, "rangeGrid") ?? Get(old, "rangeGrid");
                        merged["tokenKey"] = Get(rec, "tokenKey") ?? Get(old, "tokenKey");
                        merged["hidden"] = Json.Truthy(Get(old, "hidden")) && Json.Truthy(Get(rec, "hidden"));
                        talents[at] = merged;
                    }
                    else talents.Add(rec);
                }

            var outp = new List<object>();
            foreach (var t in talents)
            {
                if (!(t is Dictionary<string, object> td)) { outp.Add(t); continue; }
                bool keep = Json.Truthy(Get(td, "name")) || Json.Truthy(Get(td, "desc"))
                    || (Get(td, "bb") is Dictionary<string, object> bb && bb.Count > 0)
                    || Json.Truthy(Get(td, "tokenKey"));
                if (keep) outp.Add(td);
            }
            return outp;
        }

        static Dictionary<string, object> MergeDict(object a, object b)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (a is Dictionary<string, object> ad) foreach (var kv in ad) outp[kv.Key] = kv.Value;
            if (b is Dictionary<string, object> bd) foreach (var kv in bd) outp[kv.Key] = kv.Value;
            return outp;
        }

        /// <summary>配置后的完整记录（新对象；默认配置返回原记录）。</summary>
        public static Dictionary<string, object> Apply(Dictionary<string, object> rec0, Loadout lo)
        {
            if (rec0 == null || lo == null || lo.isDefault) return rec0;
            var rec = lo.potentialIsDefault ? rec0 : Potential.AtPotential(rec0, lo.potential);
            var outp = new Dictionary<string, object>(rec, StringComparer.Ordinal);

            if (!lo.moduleIsDefault && Get(rec, "modules") is List<object> mods)
            {
                Dictionary<string, object> m = null;
                if (lo.moduleId != "none")
                    foreach (var x in mods)
                        if (x is Dictionary<string, object> xd && (Get(xd, "uniEquipId") as string) == lo.moduleId) { m = xd; break; }

                outp["stats"] = ComposeStats(
                    Get(rec, "statsBase") as Dictionary<string, object> ?? Get(rec, "stats") as Dictionary<string, object>,
                    Get(m, "attr") as Dictionary<string, object>);
                outp["trait"] = Get(m, "traitOverride") ?? Get(rec, "traitBase") ?? Get(rec, "trait");
                outp["talents"] = ComposeTalents(
                    Get(rec, "talentsBase") as List<object> ?? Get(rec, "talents") as List<object>,
                    Get(m, "talentChanges") as List<object>);
                double lvl = Json.Num(Get(Get(rec, "module") as Dictionary<string, object>, "level"), 0);
                outp["module"] = m != null
                    ? new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["id"] = Get(m, "uniEquipId"),
                        ["name"] = Get(m, "name"),
                        ["type"] = Get(m, "typeName"),
                        ["level"] = Get(m, "level") ?? (object)lvl,
                        ["active"] = true,
                    }
                    : new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["id"] = null, ["name"] = null, ["type"] = null, ["level"] = lvl, ["active"] = false,
                    };
            }

            if (!lo.skillIsDefault && Get(rec, "skills") is List<object> skills)
            {
                Dictionary<string, object> s = null;
                foreach (var x in skills)
                    if (x is Dictionary<string, object> xd && Json.Num(Get(xd, "index"), double.NaN) == lo.skillIndex) { s = xd; break; }
                if (s != null)
                {
                    outp["skill"] = s;
                    if (Get(rec, "assets") is Dictionary<string, object> assets)
                    {
                        var na = new Dictionary<string, object>(assets, StringComparer.Ordinal);
                        na["skillIcon"] = Get(s, "iconId") ?? Get(assets, "skillIcon");
                        outp["assets"] = na;
                    }
                    string tok = Get(s, "overrideTokenKey") as string;
                    if (!string.IsNullOrEmpty(tok)
                        && Get(rec, "tokens") is List<object> toks && toks.Contains(tok)
                        && outp.TryGetValue("talents", out var tl) && tl is List<object> talents
                        && talents.Exists(t => t is Dictionary<string, object> td && Json.Truthy(Get(td, "containerTokenKey"))))
                    {
                        var nl = new List<object>();
                        foreach (var t in talents)
                        {
                            if (t is Dictionary<string, object> td && Json.Truthy(Get(td, "containerTokenKey")))
                            {
                                var nt = new Dictionary<string, object>(td, StringComparer.Ordinal) { ["tokenKey"] = tok };
                                nl.Add(nt);
                            }
                            else nl.Add(t);
                        }
                        outp["talents"] = nl;
                    }
                }
            }
            return outp;
        }

        // ---- 攻击范围 ----

        static bool SkillCarriesOwnRange(Dictionary<string, object> sk)
        {
            if (sk == null || !(Get(sk, "rangeGrid") is List<object> rg) || rg.Count == 0) return false;
            if (Get(sk, "passiveRange") is bool pr && pr) return true;
            return Regex.IsMatch(Convert.ToString(Get(sk, "desc") ?? ""), "被动效果：攻击范围扩大");
        }

        static bool ModuleWidensRange(Dictionary<string, object> trait)
        {
            if (trait != null && Get(trait, "rangeExpand") is bool re && re) return true;
            return Regex.IsMatch(Convert.ToString(Get(trait, "moduleDesc") ?? ""), "攻击范围扩大");
        }

        /// <summary>部署时实际使用的攻击范围（技能自带 / 模组扩范围 / 特性攻击距离加长）。</summary>
        public static List<Cell> AttackRangeGrid(Dictionary<string, object> rec)
        {
            if (rec == null) return null;
            List<Cell> g = ToCells(Get(rec, "rangeGrid"));
            var sk = Get(rec, "skill") as Dictionary<string, object>;
            var m = Get(rec, "module") as Dictionary<string, object>;
            if (SkillCarriesOwnRange(sk))
            {
                g = ToCells(Get(sk, "rangeGrid"));
            }
            else if (Json.Truthy(Get(rec, "isGolden")) && m != null && Json.Truthy(Get(m, "active")) && Json.Truthy(Get(m, "id"))
                     && ModuleWidensRange(Get(rec, "trait") as Dictionary<string, object>))
            {
                var mods = Get(rec, "modules") as List<object>;
                if (mods != null)
                    foreach (var x in mods)
                        if (x is Dictionary<string, object> xd && (Get(xd, "uniEquipId") as string) == (Get(m, "id") as string))
                        {
                            if (Get(xd, "talentChanges") is List<object> tcs)
                                foreach (var t in tcs)
                                    if (t is Dictionary<string, object> td && Json.Num(Get(td, "talentIndex"), 0) == -1
                                        && Get(td, "rangeGrid") is List<object> mg && mg.Count > 0) { g = ToCells(mg); break; }
                            break;
                        }
            }
            double ext = TraitRangeExtend(rec);
            if (g != null && ext > 0) return ExtendedGrid(g, ext);
            return g;
        }

        /// <summary>JSON 的 [[r,c]…] → 格列表（非整数项按原实现丢弃）。</summary>
        public static List<Cell> ToCells(object grid)
        {
            if (!(grid is List<object> arr)) return null;
            var outp = new List<Cell>();
            foreach (var p in arr)
            {
                if (!(p is List<object> pr) || pr.Count < 2) continue;
                if (!IsInt(pr[0]) || !IsInt(pr[1])) continue;
                outp.Add(new Cell((int)(double)pr[0], (int)(double)pr[1]));
            }
            return outp;
        }

        /// <summary>特性永久攻击距离（集成战略专用返回 0）。</summary>
        public static double TraitRangeExtend(Dictionary<string, object> rec)
        {
            var t = Get(rec, "trait") as Dictionary<string, object>;
            if (t == null) return 0;
            if (Get(t, "modeOnly") is bool mo && mo) return 0;
            if (Regex.IsMatch(Convert.ToString(Get(t, "moduleDesc") ?? ""), "集成战略")) return 0;
            double n = Math.Floor(Json.Num(Get(Get(t, "bb") as Dictionary<string, object>, "ability_range_forward_extend"), 0));
            return n > 0 ? n : 0;
        }

        /// <summary>范围格按 extend 向每行最右（+dCol）延伸，去重。</summary>
        public static List<Cell> ExtendedGrid(object grid, double extend = 0) => ExtendedGrid(ToCells(grid), extend);

        /// <summary>范围格按 extend 向每行最右（+dCol）延伸，去重。</summary>
        public static List<Cell> ExtendedGrid(List<Cell> cells0, double extend = 0)
        {
            var outp = new List<Cell>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            void Add(int dr, int dc)
            {
                string k = dr + "," + dc;
                if (seen.Add(k)) outp.Add(new Cell(dr, dc));
            }
            if (cells0 == null) return outp;
            var cells = cells0;
            foreach (var c in cells) Add(c.r, c.c);
            if (extend > 0 && !double.IsInfinity(extend))
            {
                var maxByRow = new Dictionary<int, int>();
                foreach (var c in cells)
                {
                    maxByRow.TryGetValue(c.r, out int mx);
                    if (!maxByRow.ContainsKey(c.r) || c.c > mx) maxByRow[c.r] = c.c;
                }
                foreach (var kv in maxByRow)
                    for (int k = 1; k <= Math.Min(extend, Constants.COLS); k++) Add(kv.Key, kv.Value + k);
            }
            return outp;
        }
    }
}
