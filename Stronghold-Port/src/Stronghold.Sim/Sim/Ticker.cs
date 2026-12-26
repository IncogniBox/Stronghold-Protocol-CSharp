// Stronghold.Sim / Ticker.cs
//
// 逐行移植自 public/js/ui/ticker.js 的**队列规则**：广播条的“还能不能播”判定、同一玩家同一回合的
// 领袖伤害新播报顶掉旧的、按优先级入队 / 超长丢弃最旧的最低优先级、换回合清理与本回合取下一行。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class Ticker
    {
        public const double TICKER_MS = 5200;
        public const double QUEUE_MAX = 4;

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>JS 的 `===`（缺失与 null 都算相等，端口分不出 undefined）。</summary>
        static bool StrictEq(object a, object b)
        {
            if (a == null || b == null) return a == null && b == null;
            if (a is double da && b is double db) return da == db;
            if (a is string sa && b is string sb) return string.Equals(sa, sb, StringComparison.Ordinal);
            if (a is bool ba && b is bool bb) return ba == bb;
            return false;
        }

        /// <summary>这一行在 `round` 里还能播吗：除了「别的回合的 BOSS_HIT」，其余都能（没有回合的行总能播）。</summary>
        public static bool TickerLineLive(Dictionary<string, object> line, object round)
        {
            if (line == null || Get(line, "type") as string != "BOSS_HIT") return true;
            object lr = Get(line, "round");
            return lr == null || round == null || StrictEq(lr, round);
        }

        /// <summary>`line` 是否让 `old` 变得多余：同一玩家、同一回合的两条 BOSS_HIT（新的阈值更高）。</summary>
        public static bool TickerSupersedes(Dictionary<string, object> line, Dictionary<string, object> old)
        {
            if (line == null || old == null) return false;
            if (Get(line, "type") as string != "BOSS_HIT" || Get(old, "type") as string != "BOSS_HIT") return false;
            object pid = Get(line, "playerId");
            return pid != null && StrictEq(pid, Get(old, "playerId")) && StrictEq(Get(line, "round"), Get(old, "round"));
        }

        /// <summary>广播优先级（m.ticker 带来的 broadcastList priority；没有 = 0）。</summary>
        static double Prio(Dictionary<string, object> line)
            => Get(line, "priority") is double p && !double.IsNaN(p) && !double.IsInfinity(p) ? p : 0;

        /// <summary>
        /// 收下一批新行：顶掉屏幕上 / 队列里同玩家同回合的旧 BOSS_HIT；其余按优先级插到同级或更低之前
        /// （同级先到先播），超过 `max` 条时丢掉最低优先级里最早的那条。屏幕上那行永远不被打断。
        /// </summary>
        public static Dictionary<string, object> EnqueueTickerLines(List<object> queue, Dictionary<string, object> cur,
            List<object> fresh, double max = QUEUE_MAX)
        {
            var q = new List<object>(queue ?? new List<object>());
            var c = cur;
            foreach (var raw in fresh ?? new List<object>())
            {
                if (!(raw is Dictionary<string, object> t)) continue;
                if (c != null && TickerSupersedes(t, c)) { c = t; continue; }
                q = q.Where(o => !(o is Dictionary<string, object> d) || !TickerSupersedes(t, d)).ToList();
                int at = q.Count;
                while (at > 0 && q[at - 1] is Dictionary<string, object> prev && Prio(prev) < Prio(t)) at--;
                q.Insert(at, t);
            }
            while (q.Count > max)
            {
                int low = 0;
                for (int i = 1; i < q.Count; i++)
                    if (q[i] is Dictionary<string, object> di && q[low] is Dictionary<string, object> dl && Prio(di) < Prio(dl))
                        low = i;
                q.RemoveAt(low);
            }
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["queue"] = q, ["cur"] = c };
        }

        /// <summary>换回合：别的回合的 BOSS_HIT 离开队列；屏幕上那行是的话返回 dropCur。</summary>
        public static Dictionary<string, object> PruneTickerLines(List<object> queue, Dictionary<string, object> cur,
            object round)
        {
            var q = (queue ?? new List<object>())
                .Where(o => !(o is Dictionary<string, object> d) || TickerLineLive(d, round)).ToList();
            bool dropCur = cur != null && !TickerLineLive(cur, round);
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["queue"] = q, ["dropCur"] = dropCur };
        }

        /// <summary>这个回合该播的下一行（跳过过期行）与剩余的队列。</summary>
        public static Dictionary<string, object> NextTickerLine(List<object> queue, object round)
        {
            var q = new List<object>(queue ?? new List<object>());
            object line = q.Count > 0 ? q[0] : null;
            if (q.Count > 0) q.RemoveAt(0);
            while (line is Dictionary<string, object> d && !TickerLineLive(d, round))
            {
                line = q.Count > 0 ? q[0] : null;
                if (q.Count > 0) q.RemoveAt(0);
            }
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["line"] = line, ["queue"] = q };
        }
    }
}
