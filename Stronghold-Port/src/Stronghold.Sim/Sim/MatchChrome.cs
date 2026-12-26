// Stronghold.Sim / MatchChrome.cs
//
// 逐行移植自 public/js/ui/matchChrome.js 的纯逻辑：退出对话框的两段文案，以及「暂离」标记何时随对局结束
// （对局状态被清掉，或结算到达）。UI 与暂离开关本身不在移植范围内。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class MatchChrome
    {
        /// <summary>退出对话框的两行说明（N_ 标记的源文案）。</summary>
        public static readonly Dictionary<string, string> EXIT_TEXT = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["soloRest"] = "独立模拟的休整期没有时间限制，你可以随时继续。",
            ["soloQuit"] = "放弃模拟将立即结束本局并返回大厅，本局进度不会保留，也不会进行结算。",
        };

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static Dictionary<string, object> Node(Dictionary<string, object> d, string k)
            => Get(d, k) as Dictionary<string, object>;

        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>这次 store 变化是否结束了「暂离」所属的对局：对局状态被清掉，或结算到达。</summary>
        public static bool AwayEnds(Dictionary<string, object> s, Dictionary<string, object> prev)
        {
            var pubPrev = Node(Node(prev, "match"), "public");
            var pubNow = Node(Node(s, "match"), "public");
            var resPrev = Get(Node(prev, "match"), "result");
            var resNow = Get(Node(s, "match"), "result");
            return (Truthy(pubPrev) && !Truthy(pubNow)) || (Truthy(resNow) && !Truthy(resPrev));
        }
    }
}
