// Stronghold.Sim / HudLogic.cs
//
// 逐行移植自 public/js/ui/hud.js 的纯助手：阶段胶囊的过场种类（capsuleFxKind）、漏怪提示（missTip）、本回合漏怪要扣的
// LP（pendingLoss）、本地 / 服务端两个来源的漏怪数（ownLeaks / uniteRemaining）、本回合实时 LP（liveLp）、
// LP 塔的提示（pendingTip）、临时整备区（tempInfo / TEMP_RULE / tempReadyReason）。顶栏本体留在宿主。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class HudLogic
    {
        /// <summary>临时整备区的规则文案（N_ 的源文案）。</summary>
        public const string TEMP_RULE =
            "放入整备区或战场、配发或使用后才能准备就绪；休整期结束时仍留在临时整备区的单位将被销毁";

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static double Num(object v) => TestDock.JsNumber(v);

        /// <summary>JS 的 Number.isFinite（只认真正的数字，不认数字字符串）。</summary>
        static bool Finite(object v)
        {
            if (!(v is double d)) return false;
            return !double.IsNaN(d) && !double.IsInfinity(d);
        }

        static readonly HashSet<string> LEAK_PHASES = new HashSet<string>(StringComparer.Ordinal)
        {
            Phase.COMBAT, Phase.UNITE,
        };

        /// <summary>胶囊上放哪种过场：wait / rest / clash / unite / enter / null。</summary>
        public static string CapsuleFxKind(string phase, string prev)
        {
            if (string.IsNullOrEmpty(phase) || phase == Phase.RESULT) return null;
            if (phase == Phase.ROUND_START) return "wait";
            if (phase == Phase.COMBAT) return "clash";
            if (phase == Phase.UNITE) return "unite";
            if (prev == Phase.ROUND_START && (phase == Phase.PREP || phase == Phase.SP_DRAFT)) return "rest";
            return "enter";
        }

        /// <summary>漏怪标签的提示（自己 / 队友）。</summary>
        public static string MissTip(object n, string name = null)
        {
            bool named = Json.Truthy(name);
            if (Num(n) > 0)
                return named
                    ? I18n.T("{name} 漏过的敌人还剩 {n} 个（联防中）", M("name", name, "n", n))
                    : I18n.T("你漏过的敌人还剩 {n} 个（队友正在迎战）", M("n", n));
            return named
                ? I18n.T("{name} 漏过的敌人已全部被击倒", M("name", name))
                : I18n.T("你漏过的敌人已全部被击倒");
        }

        /// <summary>本回合漏怪在结算时要扣的 LP：min(lpCapPerRound, 已计入的漏怪)，不为负。</summary>
        public static double PendingLoss(object leaks, object cap = null)
        {
            double raw = Num(leaks);
            double n = double.IsNaN(raw) ? 0 : Math.Truncate(raw);
            n = Math.Max(0, n);
            double cRaw = Num(cap);
            double c = cRaw > 0 ? Math.Truncate(cRaw) : 10;
            return Math.Min(c, n);
        }

        /// <summary>自己这一场已计入的漏怪：本地与服务器两个来源取较大者（缺失 / 无效按 0）。</summary>
        public static double OwnLeaks(object local, object server)
        {
            double N(object v) => Finite(v) && Num(v) > 0 ? Math.Truncate(Num(v)) : 0;
            return Math.Max(N(local), N(server));
        }

        /// <summary>联防场上还站着的漏怪：本地副本优先，其次服务器；都不知道给 null。</summary>
        public static double? UniteRemaining(object local, object server)
        {
            foreach (var v in new[] { local, server })
                if (Finite(v) && Num(v) >= 0) return Math.Truncate(Num(v));
            return null;
        }

        /// <summary>
        /// 本回合实时 LP：`base` 是这一回合 COMBAT / 联防开始时记下的已结算值；返回 base / pending / shown / unite / left。
        /// </summary>
        public static Dictionary<string, object> LiveLp(Dictionary<string, object> baseState, Dictionary<string, object> s)
        {
            s = s ?? new Dictionary<string, object>(StringComparer.Ordinal);
            object lpObj = Get(s, "lp");
            string phase = Get(s, "phase") as string;
            object round = Get(s, "round");
            object statsLeaks = Get(s, "statsLeaks");
            object leaks = Get(s, "leaks");
            object cap = Get(s, "cap");
            object uniteLeft = Get(s, "uniteLeft");
            bool alive = !(Get(s, "alive") is bool a && !a);

            if (!Finite(lpObj))
                return Live(0, null, false, null, null);
            double lp = Num(lpObj);
            if (!LEAK_PHASES.Contains(phase) || !alive)
                return Live(0, lp, false, null, null);
            double? sl = Finite(statsLeaks) ? Num(statsLeaks) : (double?)null;
            bool sameRound = baseState != null && Equals(Get(baseState, "round"), round);
            var b = sameRound ? baseState : new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["round"] = round, ["lp"] = lp, ["statsLeaks"] = sl,
            };
            double bLp = Num(Get(b, "lp"));
            double? bSl = Get(b, "statsLeaks") == null ? (double?)null : Num(Get(b, "statsLeaks"));
            bool landed = lp != bLp || (sl != null && bSl != null && sl != bSl);
            double? left = phase == Phase.UNITE && Finite(uniteLeft) && Num(uniteLeft) >= 0 && !landed
                ? Math.Truncate(Num(uniteLeft)) : (double?)null;
            double pending = landed ? 0 : Math.Min(lp, PendingLoss(left != null ? (object)left.Value : leaks, cap));
            double shown = lp - pending;
            bool unite = phase == Phase.UNITE && (pending > 0 || left != null);
            return Live(pending, shown, unite, left, b);
        }

        static Dictionary<string, object> Live(double pending, double? shown, bool unite, double? left,
            Dictionary<string, object> baseRec)
        {
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["base"] = baseRec,
                ["pending"] = pending,
                ["shown"] = shown,
                ["unite"] = unite,
                ["left"] = left,
            };
        }

        /// <summary>LP 塔带待扣时的提示；没有待扣给 null。</summary>
        public static string PendingTip(object lp, object pending, Dictionary<string, object> opts = null)
        {
            opts = opts ?? new Dictionary<string, object>(StringComparer.Ordinal);
            bool unite = Json.Truthy(Get(opts, "unite"));
            object cap = opts.ContainsKey("cap") ? Get(opts, "cap") : 10d;
            object left = Get(opts, "left");
            if (!(Num(pending) > 0)) return null;
            if (unite && Finite(left))
            {
                string each = Num(left) > Num(cap)
                    ? I18n.T("剩余不足 {cap} 个后，队友每击倒一个少扣 1 点", M("cap", cap))
                    : I18n.T("队友每击倒一个就少扣 1 点");
                return I18n.T("目标生命值 {lp}：联防中，你漏过的敌人还剩 {left} 个，{each}；按现在结算扣除 {pending} 点（每回合至多 {cap} 点）",
                    M("lp", lp, "left", left, "each", each, "pending", pending, "cap", cap));
            }
            if (unite)
                return I18n.T("目标生命值 {lp}：联防中，队友正在迎战你漏过的敌人，结算时按联防后剩余的敌人扣除（至多 {pending} 点）",
                    M("lp", lp, "pending", pending));
            return Num(pending) >= Num(cap)
                ? I18n.T("目标生命值 {lp}：本回合已有 {cap} 个以上敌人进入蓝门，结算时扣除 {pending} 点（每回合至多 {cap} 点）",
                    M("lp", lp, "pending", pending, "cap", cap))
                : I18n.T("目标生命值 {lp}：本回合已有 {pending} 个敌人进入蓝门，结算时扣除 {pending} 点（每回合至多 {cap} 点）",
                    M("lp", lp, "pending", pending, "cap", cap));
        }

        /// <summary>两个 🔍 按钮在这一状态下的贴图与文案（左：本局信息 / 返回；右：敌方情报 / 返回）。</summary>
        public static Dictionary<string, object> CheckButtons(bool pen, bool penAvail, bool infoOpen)
        {
            var left = pen
                ? new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["sprite"] = "btn_check_player_back", ["back"] = true,
                    ["label"] = I18n.T("返回"), ["tip"] = I18n.T("返回战场"),
                }
                : new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["sprite"] = infoOpen ? "btn_check_player_unfold" : "btn_check_player_normal", ["back"] = false,
                    ["label"] = I18n.T("本局信息"), ["tip"] = I18n.T("本局信息（策略 / 禁用盟约 / 干员）"),
                };
            var right = pen
                ? new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["sprite"] = "btn_check_enemy_unfold", ["grey"] = true,
                    ["label"] = I18n.T("返回"), ["tip"] = I18n.T("返回"),
                }
                : penAvail
                    ? new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["sprite"] = "btn_check_enemy", ["grey"] = false,
                        ["label"] = I18n.T("敌方情报"), ["tip"] = I18n.T("查看即将迎击的敌方单位"),
                    }
                    : new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["sprite"] = "btn_check_enemy_unfold", ["grey"] = true,
                        ["label"] = I18n.T("敌方情报"), ["tip"] = I18n.T("休整期可以查看即将迎击的敌方单位"),
                    };
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["left"] = left, ["right"] = right };
        }

        /// <summary>临时整备区里等着处理的单位数与自己人装备数（0.4：`equipHand` 规则下改看 `priv.stashCount`）。</summary>
        public static Dictionary<string, object> TempInfo(Dictionary<string, object> priv, Dictionary<string, object> config = null)
        {
            if (EquipHandRule(config))
            {
                object stash = Get(priv, "stashCount");
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["count"] = Json.Truthy(stash) ? stash : 0.0, ["items"] = 0.0,
                };
            }
            var list = (Get(priv, "temp") as List<object> ?? new List<object>())
                .Where(p => p is Dictionary<string, object>).ToList();
            int items = list.Count(p => Get((Dictionary<string, object>)p, "kind") as string == "item");
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["count"] = (double)list.Count, ["items"] = (double)items,
            };
        }

        /// <summary>临时整备区还有东西时，准备就绪为什么被拒；空则 null。</summary>
        public static string TempReadyReason(Dictionary<string, object> priv, Dictionary<string, object> config = null)
        {
            var info = TempInfo(priv, config);
            if (EquipHandRule(config))
                return Json.Truthy(info["count"])
                    ? I18n.T("暂存 {count} 个单位：{rule}", M("count", info["count"],
                        "rule", I18n.T("有空位时自动移入；休整期结束时仍在暂存的单位将被销毁")))
                    : null;
            double count = Num(info["count"]);
            return count != 0
                ? I18n.T("临时整备区还有 {count} 个单位：{rule}", M("count", info["count"], "rule", I18n.T(TEMP_RULE)))
                : null;
        }

        /// <summary>`config.version.rules.equipHand === true`（规程装备栏）。</summary>
        static bool EquipHandRule(Dictionary<string, object> config)
            => GetAny(GetAny(GetAny(config, "version"), "rules"), "equipHand") is bool b && b;

        static object GetAny(object o, string k) => o is Dictionary<string, object> d ? Get(d, k) : null;

        static Dictionary<string, object> M(params object[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }
    }
}
