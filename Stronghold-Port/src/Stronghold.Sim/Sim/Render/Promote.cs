// Stronghold.Sim / Render/Promote.cs
//
// 逐行移植自 public/js/render/promote.js：哪几个备战棋子刚被「精锐晋升」（合成）吞掉。
// 合成会用一枚新的精英棋子替换掉被消耗的普通复制体：同一批（同一 m.private 更新）里，
// 新 uid + 精英，而上一状态里同一 baseId 的普通复制体消失。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>一条备战区条目（render/app.js prepPieces）：uid + 区域 + 棋子记录。</summary>
    public sealed class PrepEntry
    {
        public double uid;
        public string area;
        public Dictionary<string, object> piece;
    }

    public static class Promote
    {
        static string Str(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v as string : null;

        static bool Bool(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) && v is bool b && b;

        /// <summary>
        /// 新精英 uid → 被它吞掉的上一状态条目。`chessOf` 查棋子记录（baseId / isGolden）；
        /// 顺序：按 next 的顺序分配，同一 baseId 的消失条目按 prev 顺序全部归给第一枚新精英。
        /// </summary>
        public static Dictionary<double, List<PrepEntry>> PromotionsOf(
            List<PrepEntry> prev, List<PrepEntry> next, Func<string, Dictionary<string, object>> chessOf)
        {
            var outp = new Dictionary<double, List<PrepEntry>>();
            if (prev == null || prev.Count == 0 || next == null) return outp;
            var before = new HashSet<double>();
            foreach (var e in prev) before.Add(e.uid);
            var now = new HashSet<double>();
            foreach (var e in next) now.Add(e.uid);

            string BaseOf(string id)
            {
                var rec = chessOf != null ? chessOf(id) : null;
                string b = Str(rec, "baseId");
                return !string.IsNullOrEmpty(b) ? b : id;
            }
            bool IsElite(Dictionary<string, object> p)
            {
                if (Bool(p, "golden")) return true;
                var rec = chessOf != null ? chessOf(Str(p, "id")) : null;
                return Bool(rec, "isGolden");
            }

            var gone = new List<PrepEntry>();
            foreach (var e in prev)
                if (Str(e.piece, "kind") == "chess" && !now.Contains(e.uid) && !IsElite(e.piece)) gone.Add(e);
            if (gone.Count == 0) return outp;

            var used = new HashSet<double>();
            foreach (var e in next)
            {
                if (Str(e.piece, "kind") != "chess" || before.Contains(e.uid) || !IsElite(e.piece)) continue;
                string baseId = BaseOf(Str(e.piece, "id"));
                var copies = new List<PrepEntry>();
                foreach (var g in gone)
                    if (!used.Contains(g.uid) && BaseOf(Str(g.piece, "id")) == baseId) copies.Add(g);
                if (copies.Count == 0) continue;
                foreach (var g in copies) used.Add(g.uid);
                outp[e.uid] = copies;
            }
            return outp;
        }
    }
}
