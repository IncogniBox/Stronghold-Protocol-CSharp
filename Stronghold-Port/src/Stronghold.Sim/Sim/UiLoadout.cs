// Stronghold.Sim / UiLoadout.cs
//
// 逐行移植自 public/js/ui/gameLogic/loadout.js 的纯逻辑：卡片/详情页展示的技能与模组配置
// （chessLoadout）、召唤物变体、单位自身的潜能/练度与配置（unitCultivation / unitLoadout）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class UiLoadout
    {
        sealed class Cultivation
        {
            public double potential;
            public double? cultivate;   // null = 无练度（opts.cultivation 未给合法值）
        }

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool IsObj(object v) => v is Dictionary<string, object> || v is List<object>;

        /// <summary>召唤物主人的变体：精确 id → 普通兄弟 → 第一个可用变体。</summary>
        public static object TokenVariantFor(Dictionary<string, object> token, string ownerId = null)
        {
            var vs = Get(token, "variants") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            if (ownerId != null)
            {
                object v = null;
                if (vs.TryGetValue(ownerId, out var v1)) v = v1;
                else
                {
                    var sibling = System.Text.RegularExpressions.Regex.Replace(ownerId, "_b$", "_a");
                    if (vs.TryGetValue(sibling, out var v2)) v = v2;
                }
                if (Json.Truthy(v)) return v;
            }
            foreach (var kv in vs) if (Json.Truthy(kv.Value)) return kv.Value;
            return null;
        }

        static List<Dictionary<string, object>> SkillsOf(Dictionary<string, object> chess)
        {
            var outp = new List<Dictionary<string, object>>();
            if (Get(chess, "skills") is List<object> arr && arr.Count > 0)
            {
                foreach (var s in arr) if (s is Dictionary<string, object> sd) outp.Add(sd);
                return outp;
            }
            if (Get(chess, "skill") is Dictionary<string, object> sk) outp.Add(sk);
            return outp;
        }

        static Cultivation CultivationFor(Dictionary<string, object> chess, Dictionary<string, object> opts)
        {
            if (opts != null && opts.ContainsKey("cultivation"))
            {
                var c = opts["cultivation"];
                if (!(c is Dictionary<string, object> cd) || chess == null
                    || Json.Truthy(Get(chess, "standInFor")) || Json.Truthy(Get(chess, "diyProto"))) return null;
                double pot = Get(cd, "potential") is double p && Potential.IsPotential(p) ? p : 6;
                double? cult = Get(cd, "cultivate") is double cc && Potential.IsCultivate(cc) ? cc : (double?)null;
                return new Cultivation { potential = pot, cultivate = cult };
            }
            var cv = Potential.CultivationOf(chess, opts != null && opts.TryGetValue("ops", out var o) ? o : null);
            return cv.HasValue ? new Cultivation { potential = cv.Value.potential, cultivate = cv.Value.cultivate } : null;
        }

        static Func<string, object> EffectsFn(object effects)
        {
            if (effects is Func<string, object> f) return f;
            if (effects is Dictionary<string, object> d) return id => d.TryGetValue(id, out var v) ? v : null;
            return null;
        }

        static Dictionary<string, object> CultivationOut(Cultivation cv)
            => cv == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["potential"] = cv.potential,
                ["cultivate"] = cv.cultivate.HasValue ? (object)cv.cultivate.Value : null,
            };

        /// <summary>卡片/详情页展示的技能与模组配置（含实际战斗记录）。</summary>
        public static Dictionary<string, object> ChessLoadout(Dictionary<string, object> chess,
            Dictionary<string, object> loadout, Func<object, object> getChess = null, Dictionary<string, object> opts = null)
        {
            if (chess == null) return null;
            getChess = getChess ?? (_ => null);
            var lo = loadout;
            double? skillIndexResolved = null;
            string moduleIdResolved = null;
            try
            {
                var r = ProtocolLoadout.Resolve(lo, chess, getChess);
                skillIndexResolved = r.skillIndex;
                moduleIdResolved = r.moduleId;
            }
            catch { /* 默认值 */ }

            var skills = SkillsOf(chess);
            Dictionary<string, object> skill = null;
            if (skillIndexResolved.HasValue)
                foreach (var s in skills)
                    if (Get(s, "index") is double d && d == skillIndexResolved.Value) { skill = s; break; }
            skill = skill ?? (Get(chess, "skill") as Dictionary<string, object>) ?? (skills.Count > 0 ? skills[0] : null);

            bool goldenChess = Json.Truthy(Get(chess, "isGolden"));
            var baseRec = goldenChess
                ? (getChess(Get(chess, "baseId")) as Dictionary<string, object> ?? chess)
                : chess;
            LoadoutOptions opt;
            try { opt = ProtocolLoadout.Options(baseRec, goldenChess ? chess : null); }
            catch { opt = new LoadoutOptions(); }

            var chessSkill = Get(chess, "skill") as Dictionary<string, object>;
            double? defIdx = opt.defaultSkill ?? (chessSkill != null && Get(chessSkill, "index") is double ci ? ci : (double?)null);
            object skillIdxObj = skill != null ? Get(skill, "index") : null;
            bool skillIdxNull = skillIdxObj == null;
            bool defaultSkill = skill == null || skillIdxNull || defIdx == null
                || (skillIdxObj is double sd2 && sd2 == defIdx.Value);

            Dictionary<string, object> module = null;
            bool defaultModule = true;
            if (goldenChess)
            {
                var chessModule = Get(chess, "module") as Dictionary<string, object>;
                object idObj = moduleIdResolved
                    ?? (chessModule != null && Json.Truthy(Get(chessModule, "active")) ? Get(chessModule, "id") : ProtocolLoadout.MODULE_NONE);
                string id = idObj as string;
                if (id == ProtocolLoadout.MODULE_NONE)
                    module = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["id"] = ProtocolLoadout.MODULE_NONE, ["name"] = "未装备模组", ["typeName"] = "", ["none"] = true,
                    };
                else
                {
                    Dictionary<string, object> rec = null;
                    if (Get(chess, "modules") is List<object> mods)
                        foreach (var m in mods)
                            if (m is Dictionary<string, object> md && Equals(Get(md, "uniEquipId"), id)) { rec = md; break; }
                    if (rec == null && chessModule != null && Equals(Get(chessModule, "id"), id))
                        rec = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["uniEquipId"] = id, ["name"] = Get(chessModule, "name"), ["typeName"] = Get(chessModule, "type"),
                        };
                    object nameObj = Json.Truthy(Get(rec, "name")) ? Get(rec, "name") : id;
                    object typeObj = Json.Truthy(Get(rec, "typeName")) ? Get(rec, "typeName")
                        : Json.Truthy(Get(rec, "type")) ? Get(rec, "type") : "";
                    module = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["id"] = id, ["name"] = nameObj, ["typeName"] = typeObj, ["none"] = false,
                    };
                }
                defaultModule = opt.defaultModule == null || id == opt.defaultModule;
            }

            var cv = CultivationFor(chess, opts);
            Dictionary<string, object> record = chess;
            try
            {
                var rl = LoadoutRecord.Resolve(chess, new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["skillIndex"] = skillIndexResolved.HasValue ? (object)skillIndexResolved.Value : null,
                    ["moduleId"] = moduleIdResolved,
                    ["potential"] = cv != null ? (object)cv.potential : null,
                });
                record = LoadoutRecord.Apply(chess, rl) ?? chess;
            }
            catch { /* 记录原样 */ }
            var mul = cv != null && cv.cultivate.HasValue && Potential.IsCultivate(cv.cultivate.Value)
                ? Potential.CultivateMul(EffectsFn(Get(opts, "effects")), cv.cultivate.Value)
                : null;
            if (mul.HasValue && record != null && Get(record, "stats") is Dictionary<string, object> stats)
            {
                var copy = new Dictionary<string, object>(record, StringComparer.Ordinal)
                {
                    ["stats"] = Potential.CultivatedStats(stats, mul),
                };
                record = copy;
            }
            object skillIndexOut = skillIdxNull ? null : skillIdxObj;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["skill"] = skill, ["skillIndex"] = skillIndexOut, ["defaultSkill"] = defaultSkill,
                ["module"] = module, ["defaultModule"] = defaultModule,
                ["changed"] = !defaultSkill || !defaultModule,
                ["choices"] = (double)Math.Max(skills.Count, opt.skills.Count),
                ["record"] = record,
                ["cultivation"] = CultivationOut(cv),
            };
        }

        /// <summary>战斗/侦察单位自带的潜能 / 练度；两者都没有返回 null。</summary>
        public static Dictionary<string, object> UnitCultivation(Dictionary<string, object> unit)
        {
            if (unit == null) return null;
            double pot = Get(unit, "potential") is double p && Potential.IsPotential(p) ? p : 6;
            double? cult = Get(unit, "cultivate") is double c && Potential.IsCultivate(c) ? c : (double?)null;
            if (cult == null && pot == 6) return null;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["potential"] = pot, ["cultivate"] = cult.HasValue ? (object)cult.Value : null,
            };
        }

        /// <summary>战斗/侦察单位使用的配置（按棋子 baseId 建键）；两项都没有返回 null。</summary>
        public static Dictionary<string, object> UnitLoadout(Dictionary<string, object> chess, Dictionary<string, object> unit)
        {
            if (chess == null || unit == null) return null;
            var baseIdObj = Json.Truthy(Get(chess, "baseId")) ? Get(chess, "baseId") : Get(chess, "chessId");
            if (!(baseIdObj is string baseId) || baseId.Length == 0) return null;
            var e = new Dictionary<string, object>(StringComparer.Ordinal);
            if (Get(unit, "skillIndex") is double si && !double.IsNaN(si) && !double.IsInfinity(si)
                && Math.Floor(si) == si && si >= 0) e["skill"] = si;
            if (Json.Truthy(Get(chess, "isGolden")) && Get(unit, "moduleId") is string mid && mid.Length > 0)
                e["module"] = mid;
            if (e.Count == 0) return null;
            return new Dictionary<string, object>(StringComparer.Ordinal) { [baseId] = e };
        }
    }
}
