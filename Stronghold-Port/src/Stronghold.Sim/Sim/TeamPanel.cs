// Stronghold.Sim / TeamPanel.cs
//
// 逐行移植自 public/js/ui/teamPanel.js 的纯助手：一行的 LP 塔数据（rowLp）、这个队友的场是否已经显示
//（teammateFieldShown）、单击 / 双击是否要打开队友的场（teammateClickWatches / prepDblClickWatches）、
// LP 塔的提示（rowLpTip）。面板本体留在宿主。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class TeamPanel
    {
        /// <summary>双击的第二下在这个时间内算「已经请求过」（等 watching 重新渲染）。</summary>
        public const double AVATAR_CLICK_GAP_MS = 500;

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool Truthy(object v) => Json.Truthy(v);

        static double Num(object v) => TestDock.JsNumber(v);

        static bool Finite(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d);

        static Dictionary<string, object> M(params object[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        /// <summary>
        /// 一行的 LP 塔：已结算的 LP 与本回合的待扣（COMBAT / 联防之外为 0）。自己的行用顶栏的实时值（`self`）；
        /// `uniteLocal` 是本地联防副本按 playerId 的剩余数（有它时待扣 = min(cap, 剩余)）。
        /// </summary>
        public static Dictionary<string, object> RowLp(Dictionary<string, object> p, Dictionary<string, object> pub,
            Dictionary<string, object> self = null, Dictionary<string, object> uniteLocal = null, object cap = null)
        {
            object pubLpObj = Get(p, "lp");
            double? pubLp = Finite(pubLpObj) ? Num(pubLpObj) : (double?)null;
            string phase = Get(pub, "phase") as string;
            if ((phase != Phase.COMBAT && phase != Phase.UNITE) || Get(p, "alive") is bool a && !a)
                return M("lp", pubLp, "pending", 0d, "unite", false, "left", null);

            double? lp = self != null && Finite(Get(self, "lp")) ? Num(Get(self, "lp")) : pubLp;
            object leakers = Get(Get(pub, "unite") as Dictionary<string, object>, "leakers");
            bool leaker = phase == Phase.UNITE && leakers is List<object> ll
                && ll.Any(x => Equals(x, Get(p, "playerId")));
            object local = null;
            if (self == null && leaker && uniteLocal != null)
            {
                object v = Get(uniteLocal, DataUtils.JsString(Get(p, "playerId")));
                local = HudLogic.UniteRemaining(v == null ? (object)0d : v, null);
            }
            object rawLeft = phase != Phase.UNITE ? null
                : self != null ? Get(self, "left")
                : local != null ? local : Get(p, "uniteLeft");
            double? left = Finite(rawLeft) && Num(rawLeft) >= 0 ? Math.Truncate(Num(rawLeft)) : (double?)null;
            if (lp == null) return M("lp", null, "pending", 0d, "unite", false, "left", left);

            object raw = self != null ? Get(self, "pending")
                : local != null ? Math.Min(Num(cap), Num(local))
                : Get(p, "pendingLp");
            double rawN = Num(raw);
            double pending = Math.Min(lp.Value, Math.Max(0, Math.Truncate(double.IsNaN(rawN) ? 0 : rawN)));
            bool unite = (pending > 0 || left != null)
                && (self != null ? Truthy(Get(self, "unite")) : phase == Phase.UNITE);
            return M("lp", lp, "pending", pending, "unite", unite, "left", left);
        }

        /// <summary>`watching` 已经就是这个队友的场（他的实战场，或整备期的 `n:<id>`）。</summary>
        public static bool TeammateFieldShown(object watching, Dictionary<string, object> player)
        {
            if (!Truthy(watching) || player == null) return false;
            string w = DataUtils.JsString(watching);
            bool byField = Get(player, "fieldId") is string f && w == f;   // JS 严格相等：fieldId 不是字符串就不等
            return byField || w == "n:" + DataUtils.JsString(Get(player, "playerId"));
        }

        /// <summary>服务端跑战斗时，单击队友头像要不要打开他的场（已在屏幕上就不重复请求）。</summary>
        public static bool TeammateClickWatches(object observe, object watching, Dictionary<string, object> player,
            bool askedRecently = false)
        {
            if (Truthy(observe) || askedRecently) return false;
            if (TeammateFieldShown(watching, player)) return false;
            return player != null;
        }

        /// <summary>整备期的双击：跳过「前往查看」直接打开队友的场（没有场 / 已经打开 / 自己的行都不开）。</summary>
        public static bool PrepDblClickWatches(string phase, bool self, bool hasObserve, Func<object, object> canObserve,
            object watching, Dictionary<string, object> player, bool askedRecently = false)
        {
            if (phase != Phase.PREP || self || player == null || !hasObserve) return false;
            if (askedRecently || TeammateFieldShown(watching, player)) return false;
            var view = (canObserve == null ? null : canObserve(player)) as Dictionary<string, object>;
            return Truthy(Get(view, "fieldId"));
        }

        /// <summary>一行 LP 塔带待扣时的提示；没有待扣给 null。</summary>
        public static string RowLpTip(Dictionary<string, object> lp, object cap = null)
        {
            if (lp == null || !(Num(Get(lp, "pending")) > 0)) return null;
            bool unite = Truthy(Get(lp, "unite"));
            object left = Get(lp, "left");
            object capv = cap ?? 10d;
            object lpV = Get(lp, "lp");
            object pend = Get(lp, "pending");
            if (unite && left != null)
                return I18n.T("目标生命值 {lp}，联防中：漏过的敌人还剩 {left} 个，按现在结算扣除 {pending} 点（每回合至多 {cap} 点）",
                    M("lp", lpV, "left", left, "pending", pend, "cap", capv));
            return unite
                ? I18n.T("目标生命值 {lp}，联防中，结算时扣除至多 {pending} 点", M("lp", lpV, "pending", pend))
                : I18n.T("目标生命值 {lp}，结算时扣除 {pending} 点", M("lp", lpV, "pending", pend));
        }
    }
}
