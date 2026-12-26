// Stronghold.Sim / BattleRunnerBits.cs
//
// 逐行移植自 public/js/battle/runner.js 的纯助手（本地战斗运行器的判据那一半）：
// 快进预算、隐藏页签积压的压缩、事件保真、帧预算与 联防 的结算标记。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class BattleRunnerBits
    {
        /// <summary>落后时每帧的快进预算（tick）。</summary>
        public const double CATCHUP_TICKS = 240;
        /// <summary>屏幕上那场战斗的隐藏页签积压上限（条）。</summary>
        public const double HELD_MAX = 3000;
        /// <summary>跨多帧的一次 step 里，事件按这么多 tick 分批（每批带自己的游戏时间）。</summary>
        public const double EV_SLICE = 15;
        /// <summary>本地播放倍速的上下限。</summary>
        public const double RATE_MIN = 0.5;
        public const double RATE_MAX = 4;
        /// <summary>顶栏按钮循环的四档。</summary>
        public static readonly List<object> RATE_STEPS = new List<object> { 1.0, 2.0, 3.0, 4.0 };
        /// <summary>这些结果码说明结果没送到（要留着重发）；服务端的拒绝是终局。</summary>
        public static readonly List<object> LOST_RESULT_CODES = new List<object> { "DISCONNECTED", "OFFLINE", "TIMEOUT" };

        static readonly List<object> STATE_EV = new List<object> { "spawn", "die", "deploy", "status", "skill", "leak" };

        /// <summary>快进帧 / 隐藏页签积压保留的事件：带状态的种类，加上会换敌人形态的 fx。</summary>
        public static bool KeepsState(object x)
        {
            if (!(x is List<object> ev)) return false;
            if (ev.Count > 0 && ev[0] is string k && STATE_EV.Contains(k)) return true;
            return Interp.FxForm(ev) != null;
        }

        /// <summary>
        /// 去掉被后续覆盖的开关：`status` 只留每个（单位, 状态）的最后一条，`skill` 只留每个单位的最后一条，
        /// 其余（spawn / die / deploy / leak / 形态 fx，数量受单位数限制）全部保留，顺序不变。
        /// </summary>
        public static List<object> CompactHeld(object list)
        {
            var outp = new List<object>();
            if (!(list is List<object> src)) return outp;
            var last = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < src.Count; i++)
            {
                if (!(src[i] is List<object> x) || x.Count == 0) continue;
                if (x[0] is string kind && kind == "status")
                    last["s:" + DataUtils.JsString(x.Count > 1 ? x[1] : null) + ":" + DataUtils.JsString(x.Count > 2 ? x[2] : null)] = i;
                else if (x[0] is string kind2 && kind2 == "skill")
                    last["k:" + DataUtils.JsString(x.Count > 1 ? x[1] : null)] = i;
            }
            for (int i = 0; i < src.Count; i++)
            {
                if (!(src[i] is List<object> x) || x.Count == 0) { outp.Add(src[i]); continue; }
                if (x[0] is string kind && kind == "status")
                {
                    string key = "s:" + DataUtils.JsString(x.Count > 1 ? x[1] : null) + ":" + DataUtils.JsString(x.Count > 2 ? x[2] : null);
                    if (last.TryGetValue(key, out var idx) && idx == i) outp.Add(x);
                }
                else if (x[0] is string kind2 && kind2 == "skill")
                {
                    string key = "k:" + DataUtils.JsString(x.Count > 1 ? x[1] : null);
                    if (last.TryGetValue(key, out var idx) && idx == i) outp.Add(x);
                }
                else outp.Add(x);
            }
            return outp;
        }

        static double Number(object v)
        {
            if (ReferenceEquals(v, JsJson.Undefined)) return double.NaN;
            if (v == null) return 0;
            if (v is double d) return d;
            if (v is bool b) return b ? 1 : 0;
            if (v is string s) return GameLogicShared.JsNumberText(s);
            return double.NaN;
        }

        /// <summary>`max(8, ceil((Number(speed) || 2) * 4))`。</summary>
        public static double TicksPerFrameCap(object speed)
        {
            double n = Number(speed);
            double picked = double.IsNaN(n) || n == 0 ? 2 : n;
            return Math.Max(8, Math.Ceiling(picked * 4));
        }

        /// <summary>联防场上的结算标记：击杀 / 漏怪 / 总数 / 剩余敌人 / 是否结束。</summary>
        public static string UniteLeftMark(Dictionary<string, object> b)
        {
            double N(object v)
            {
                double n = Number(v);
                return double.IsNaN(n) ? 0 : n;
            }
            object Get(string k) => b != null && b.TryGetValue(k, out var v) ? v : null;
            object left = Get("enemies") is List<object> enemies ? (double)enemies.Count : 0.0;
            return GameLogicShared.JsNum(N(Get("killed"))) + ":" + GameLogicShared.JsNum(N(Get("leakedCount"))) + ":"
                + GameLogicShared.JsNum(N(Get("total"))) + ":" + GameLogicShared.JsNum((double)left) + ":"
                + (Json.Truthy(Get("finished")) ? "1" : "0");
        }
    }
}
