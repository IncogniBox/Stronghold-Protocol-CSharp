// Stronghold.Sim / UiMatchChrome.cs
//
// 逐行移植自 public/js/ui/matchChrome.js 的纯部分：退出对话框文案、暂离旗标何时因 store 变化而结束。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class UiMatchChrome
    {
        /// <summary>退出对话框的两条文案（msgid）。</summary>
        public static readonly Dictionary<string, object> EXIT_TEXT = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["soloRest"] = "独立模拟的休整期没有时间限制，你可以随时继续。",
            ["soloQuit"] = "放弃模拟将立即结束本局并返回大厅，本局进度不会保留，也不会进行结算。",
        };

        static object Get(object o, string k)
            => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;

        static object Pub(object s) => Get(Get(s, "match"), "public");
        static object Result(object s) => Get(Get(s, "match"), "result");

        /// <summary>
        /// 这次 store 变化是否结束了「暂离」所属的那一局：`match.public` 被清掉（返回同盟 / 放弃模拟 / 新一局 /
        /// 房间关闭 / 新会话），或结算到了。下一局不许在上一局的「AI 托管中」浮层下开场。
        /// </summary>
        public static bool AwayEnds(object s, object prev)
            => (Truthy(Pub(prev)) && !Truthy(Pub(s))) || (Truthy(Result(s)) && !Truthy(Result(prev)));

        static bool Truthy(object v) => Json.Truthy(v);
    }
}
