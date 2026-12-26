// Stronghold.Sim / ProtocolLoadout.cs
//
// 逐行移植自 shared/protocol.js 中与配置（loadout）相关的纯逻辑：MODULE_NONE、skillIndexesOf、
// loadoutOptions（干员调配可选技能/模组）、resolveLoadout（棋子实际使用的技能/模组）。
// 网络消息编码留在协议层。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>loadoutOptions 的结果。</summary>
    public sealed class LoadoutOptions
    {
        public List<double> skills = new List<double>();
        public double? defaultSkill;
        public List<string> modules = new List<string>();
        public string defaultModule;
    }

    public static class ProtocolLoadout
    {
        public const string MODULE_NONE = "none";
        public const int LOADOUT_ENTRIES_MAX = 160;
        public const int LOADOUT_SKILL_MAX = 9;
        public const int LOADOUT_OPS_MAX = 256;

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool IsInt(object v, double lo = double.NegativeInfinity, double hi = double.PositiveInfinity)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d && d >= lo && d <= hi;

        public static bool IsId(object v)
        {
            if (!(v is string s) || s.Length == 0 || s.Length > 64) return false;
            foreach (var ch in s)
            {
                bool ok = (ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9')
                    || ch == '_' || ch == '-' || ch == '.' || ch == ':';
                if (!ok) return false;
            }
            return true;
        }

        /// <summary>记录能提供的技能编号（`skills[]`，缺省只有默认技能）。</summary>
        static List<double> SkillIndexesOf(Dictionary<string, object> c)
        {
            var outp = new List<double>();
            if (c == null) return outp;
            if (Get(c, "skills") is List<object> skills && skills.Count > 0)
            {
                foreach (var s in skills)
                {
                    if (!(s is Dictionary<string, object> sd)) continue;
                    var idx = Get(sd, "index");
                    if (IsInt(idx, 0, LOADOUT_SKILL_MAX) && !outp.Contains((double)idx)) outp.Add((double)idx);
                }
                outp.Sort();
                return outp;
            }
            var sk = Get(c, "skill") as Dictionary<string, object>;
            if (sk != null && IsInt(Get(sk, "index"), 0, LOADOUT_SKILL_MAX)) outp.Add((double)Get(sk, "index"));
            return outp;
        }

        /// <summary>干员调配界面能为一件棋子选的技能 / 模组。</summary>
        public static LoadoutOptions Options(Dictionary<string, object> baseRec, Dictionary<string, object> golden = null)
        {
            var n = SkillIndexesOf(baseRec);
            var g = golden != null ? SkillIndexesOf(golden) : null;
            var skills = g != null && g.Count > 0 ? n.Where(g.Contains).ToList() : n;

            Dictionary<string, object> flagged = null;
            if (Get(baseRec, "skills") is List<object> bs)
                foreach (var s in bs)
                    if (s is Dictionary<string, object> sd && Json.Truthy(Get(sd, "isDefault"))
                        && IsInt(Get(sd, "index"), 0, LOADOUT_SKILL_MAX)) { flagged = sd; break; }
            var baseSkill = Get(baseRec, "skill") as Dictionary<string, object>;
            double? defaultSkill = flagged != null ? (double)Get(flagged, "index")
                : baseSkill != null && IsInt(Get(baseSkill, "index"), 0, LOADOUT_SKILL_MAX) ? (double)Get(baseSkill, "index")
                : (double?)null;
            if (defaultSkill == null || !skills.Contains(defaultSkill.Value))
                defaultSkill = skills.Count > 0 ? skills[0] : defaultSkill;

            var modules = new List<string>();
            string defaultModule = null;
            if (golden != null)
            {
                string def = null;
                if (Get(golden, "modules") is List<object> mods)
                {
                    foreach (var m in mods)
                        if (m is Dictionary<string, object> md && IsId(Get(md, "uniEquipId")) && (string)Get(md, "uniEquipId") != MODULE_NONE)
                        {
                            var id = (string)Get(md, "uniEquipId");
                            if (!modules.Contains(id)) modules.Add(id);
                        }
                    foreach (var m in mods)
                        if (m is Dictionary<string, object> md && Json.Truthy(Get(md, "isDefault")) && IsId(Get(md, "uniEquipId")))
                        { def = (string)Get(md, "uniEquipId"); break; }
                }
                else
                {
                    var gm = Get(golden, "module") as Dictionary<string, object>;
                    if (gm != null && Json.Truthy(Get(gm, "active")) && IsId(Get(gm, "id")))
                        modules.Add((string)Get(gm, "id"));
                }
                var gmod = Get(golden, "module") as Dictionary<string, object>;
                if (def == null && gmod != null && Json.Truthy(Get(gmod, "active"))
                    && IsId(Get(gmod, "id")) && modules.Contains((string)Get(gmod, "id")))
                    def = (string)Get(gmod, "id");
                modules.Add(MODULE_NONE);
                defaultModule = def ?? MODULE_NONE;
            }
            return new LoadoutOptions
            {
                skills = skills, defaultSkill = defaultSkill, modules = modules, defaultModule = defaultModule,
            };
        }

        static string KeyOf(object v)
        {
            if (v is string s) return s;
            if (v is double d) return d.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            return null;
        }

        /// <summary>棋子（普通/精锐）在给定配置下实际使用的技能编号 / 模组 id。</summary>
        public static (double? skillIndex, string moduleId) Resolve(Dictionary<string, object> loadout,
            Dictionary<string, object> chess, Func<object, object> getChess)
        {
            if (chess == null) return (null, null);
            var baseId = Json.Truthy(Get(chess, "baseId")) ? Get(chess, "baseId") : Get(chess, "chessId");
            bool goldenChess = Json.Truthy(Get(chess, "isGolden"));
            var baseRec = goldenChess
                ? (getChess?.Invoke(baseId) as Dictionary<string, object> ?? chess)
                : chess;
            var golden = goldenChess ? chess : null;
            var opt = Options(baseRec, goldenChess
                ? chess
                : (Json.Truthy(Get(baseRec, "goldenId"))
                    ? getChess?.Invoke(Get(baseRec, "goldenId")) as Dictionary<string, object>
                    : null));
            var key = KeyOf(baseId);
            Dictionary<string, object> e = null;
            if (loadout != null && key != null && loadout.TryGetValue(key, out var ev)) e = ev as Dictionary<string, object>;
            double? skillIndex = opt.defaultSkill;
            if (e != null && Get(e, "skill") is double es && opt.skills.Contains(es)) skillIndex = es;
            string moduleId = null;
            if (golden != null)
            {
                moduleId = opt.defaultModule;
                if (e != null && Get(e, "module") is string ms && opt.modules.Contains(ms)) moduleId = ms;
            }
            return (skillIndex, moduleId);
        }
    }
}
