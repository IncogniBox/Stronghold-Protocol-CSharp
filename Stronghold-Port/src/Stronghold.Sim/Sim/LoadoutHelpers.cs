// Stronghold.Sim / LoadoutHelpers.cs
//
// 逐行移植自 public/js/screens/loadout.js（0.4）的纯助手：缺数据的页 / 导入拒绝的理由、面板自动收起、入口徽标数。
// 0.3.1 的 `codexItems` / `notSold`（装备图鉴）在 0.4 已删，随 `LoadoutCodex` 一起退场。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class LoadoutHelpers
    {
        static object Get(object o, string k) => KitShared.Get(o, k);

        static bool Truthy(object v) => Json.Truthy(v);

        static int KeyCount(object o)
        {
            if (o is Dictionary<string, object> d) return d.Count;
            if (o is List<object> l) return l.Count;
            return 0;
        }

        /// <summary>这一页依赖、但没下载成功的数据文件名（自选页要多一份 backups）。</summary>
        public static List<object> MissingGameData(string tab, Func<string, string> status)
        {
            var names = tab == "diy" ? new[] { "chess", "backups" } : new[] { "chess" };
            var outp = new List<object>();
            foreach (var name in names)
                if ((status != null ? status(name) : null) == "missing") outp.Add(name);
            return outp;
        }

        /// <summary>导入现在的拒绝理由（文件还在载入 → warn；游戏数据缺失 → error）；可以导入就是 null。</summary>
        public static Dictionary<string, object> ImportRefusal(string kind, bool ready, Func<string, string> status)
        {
            if (!ready)
                return Reason(I18n.T("干员数据仍在载入，请稍候再导入"), "warn");
            if (MissingGameData(kind, status).Count > 0)
                return Reason(I18n.T("导入失败：游戏数据没有载入，未做任何改动。请刷新页面；仍不行时，请检查广告拦截插件和网络"), "error");
            return null;
        }

        static Dictionary<string, object> Reason(string text, string tone)
            => new Dictionary<string, object>(StringComparer.Ordinal) { ["text"] = text, ["tone"] = tone };

        /// <summary>载荷带 `ops`（含空对象）时才可能拒绝；没有 `ops` 的旧文件不动练度，直接放行。</summary>
        public static Dictionary<string, object> LoadoutOpsImportRefusal(object ops, bool ready, Func<string, string> status)
            => ops == null ? null : ImportRefusal("diy", ready, status);

        /// <summary>
        /// 面板该不该自己收起（0.4）：简报打开的离开 INFO_CHECK 就收，休整期打开的离开 PREP 或已准备就收，
        /// 其余在「刚进对局」时收。
        /// </summary>
        public static bool ShouldAutoClose(Dictionary<string, object> st, string phase, bool inMatch, bool wasInMatch,
            bool ready)
        {
            if (st == null || !Truthy(Get(st, "open"))) return false;
            string from = Get(st, "from") as string;
            if (from == "briefing") return !string.IsNullOrEmpty(phase) && phase != Phase.INFO_CHECK;
            if (from == "prep") return phase != "PREP" || ready;
            return inMatch && !wasInMatch;
        }

        /// <summary>入口徽标数：有棋子数据时是「与缺省不同的棋子数」，否则是 entries + ops 的键数和。</summary>
        public static double BadgeCount(object entries, Func<string, Dictionary<string, object>> getChess,
            object ops = null, List<object> roster = null, Func<string, bool> potentialEditable = null)
        {
            if (getChess != null) return LoadoutModel.ChangedCount(entries, getChess, ops, roster, potentialEditable);
            return KeyCount(entries) + KeyCount(ops);
        }
    }
}
