// Stronghold.Sim / ReconTrain.cs
//
// 逐行移植自 public/js/ui/reconTrain.js 的纯逻辑：本回合已有的特训记录、候选棋子（棋盘 + 临时区 + 手牌的
// 干员棋子，按这个顺序）、以及「教官 ≠ 学员且都已选」的就绪判定。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class ReconTrain
    {
        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>本回合的特训记录（同 round 的第一条），没有 null。</summary>
        public static Dictionary<string, object> Prev(object records, object round)
        {
            if (!(records is List<object> arr)) return null;
            foreach (var x in arr)
                if (x is Dictionary<string, object> d && Equals(Get(d, "round"), round)) return d;
            return null;
        }

        /// <summary>候选棋子：board、temp、hand 里的 kind === 'chess'。</summary>
        public static List<object> Pieces(Dictionary<string, object> priv)
        {
            var outp = new List<object>();
            foreach (var key in new[] { "board", "temp", "hand" })
            {
                if (!(Get(priv, key) is List<object> list)) continue;
                foreach (var p in list)
                    if (p is Dictionary<string, object> d && Get(d, "kind") is string k && k == "chess") outp.Add(d);
            }
            return outp;
        }

        /// <summary>教官与学员都已选且不是同一枚棋子。</summary>
        public static bool Ready(object mentorUid, object traineeUid)
            => mentorUid != null && traineeUid != null && !Equals(mentorUid, traineeUid);
    }
}
