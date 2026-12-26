// Stronghold.Sim / MatchInfo.cs
//
// 逐行移植自 public/js/ui/matchInfo.js 的 `matchInfoModel`：两种灰盟约（本局禁用 / 阵容不完整）、说明顺序的盟约
// 列表（核心 / 附加）、被禁干员（按 tier 稳定排序）、每个盟约被禁的成员数、以及自己那几枚被排除的自选干员。
// 面板的 html 留在宿主；bonds / chess / mode / priv / diyData 全部注入。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>matchInfoModel 的结果（`stateOf` 是闭包，C# 用委托带出）。</summary>
    public sealed class MatchInfoModel
    {
        public UiBonds.BondSets sets;
        public Func<string, string> stateOf;   // 'off' | 'drawn' | null
        public List<object> bonds, core, addon, union, banned;
        public List<KeyValuePair<string, double>> perBond;
        public List<Dictionary<string, object>> diyBanned;
    }

    public static class MatchInfo
    {
        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool Truthy(object v) => Json.Truthy(v);

        static double NumOr0(object v) => v == null ? 0 : TestDock.JsNumber(v);

        /// <summary>
        /// 这局的一片信息：`pub` 是 m.public；`bonds` 是 bonds.json 记录；`chess` 是棋子查询；`mode` 是
        /// config.modes[modeId]（用它的 inactiveBondIds）；`priv` + `diyData` 用来列被排除的自选干员。
        /// </summary>
        public static MatchInfoModel Model(Dictionary<string, object> pub, List<object> bonds = null,
            Func<object, object> chess = null, Dictionary<string, object> mode = null,
            Dictionary<string, object> priv = null, Dictionary<string, object> diyData = null)
        {
            var sets = UiBonds.DisabledBondSets(pub, Get(mode, "inactiveBondIds") as List<object>);
            string StateOf(string id) => sets.Off.Has(id) ? "off" : sets.Drawn.Has(id) ? "drawn" : null;

            var list = (bonds ?? new List<object>())
                .Where(b => b is Dictionary<string, object> bd && Get(bd, "bondId") is string)
                .ToList();
            var at = new Dictionary<object, int>();
            for (int i = 0; i < list.Count; i++) at[list[i]] = i;
            list.Sort((a, b) =>
            {
                var da = a as Dictionary<string, object>;
                var db = b as Dictionary<string, object>;
                double d1 = NumOr0(Get(da, "bondOrder")) - NumOr0(Get(db, "bondOrder"));
                if (!double.IsNaN(d1) && d1 != 0) return d1 < 0 ? -1 : 1;
                double d2 = NumOr0(Get(da, "identifier")) - NumOr0(Get(db, "identifier"));
                if (!double.IsNaN(d2) && d2 != 0) return d2 < 0 ? -1 : 1;
                return at[a].CompareTo(at[b]);
            });

            double TierOf(object id)
            {
                var rec = chess == null ? null : chess(id) as Dictionary<string, object>;
                object t = Get(rec, "tier");
                return t == null ? 0 : TestDock.JsNumber(t);
            }

            var banned = (Get(pub, "bannedChess") as List<object> ?? new List<object>())
                .Where(id => id is string s && chess != null && Truthy(chess(s))).ToList();
            var bat = new Dictionary<object, int>();
            for (int i = 0; i < banned.Count; i++) bat[banned[i]] = i;
            banned.Sort((a, b) =>
            {
                double d = TierOf(a) - TierOf(b);
                if (!double.IsNaN(d) && d != 0) return d < 0 ? -1 : 1;
                return bat[a].CompareTo(bat[b]);
            });

            bool Core(object b) => Truthy(Get(b as Dictionary<string, object>, "isCore"));
            // 联合盟约是第三类：不并入核心 / 附加两行。
            bool UnionBond(object b) => Equals(Get(b as Dictionary<string, object>, "bondCategory"), "UNION");
            // §37.396: 只统计灰掉的盟约（drawn / off）；点亮的盟约不列被 ban 成员。
            bool Greyed(object b) => StateOf(Get(b as Dictionary<string, object>, "bondId") as string) != null;
            return new MatchInfoModel
            {
                sets = sets,
                stateOf = StateOf,
                bonds = list,
                core = list.Where(b => !UnionBond(b) && Core(b)).ToList(),
                addon = list.Where(b => !UnionBond(b) && !Core(b)).ToList(),
                union = list.Where(UnionBond).ToList(),
                banned = banned,
                perBond = UiBonds.BannedPerBond(list.Where(Greyed).ToList(), banned),
                diyBanned = priv != null && diyData != null
                    ? UiDiy.DiyBannedPieces(priv, chess, diyData)
                    : new List<Dictionary<string, object>>(),
            };
        }
    }
}
