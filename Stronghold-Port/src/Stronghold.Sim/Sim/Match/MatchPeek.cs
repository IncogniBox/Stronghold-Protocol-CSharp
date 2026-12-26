// Stronghold.Sim / Match/MatchPeek.cs
//
// 逐行移植自原工程 server/match/match/peek.js：「同盟盟约速查」浮窗的名册通道。
//   C→S  g.peek { open }                              玩家展开 / 收起浮窗
//   S→C  m.peek { seq, ops: { pid: [...] } }          展开快照（除自己外的所有座位）
//        m.peek { seq, seat, ops }                     打开期间某座位名单变化
// 只传名册（与 m.private 的 boardOps 同形），不传战况，也不写 MatchWatch.watchers。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class MatchSession
    {
        const double PEEK_OPEN_DEBOUNCE_MS = 1000;

        sealed class PeekSub
        {
            public int round;
            public string phase;
            public Dictionary<string, string> known = new Dictionary<string, string>(StringComparer.Ordinal);
        }

        Dictionary<string, PeekSub> _peekSubs;
        Dictionary<string, double> _peekOpenAt;
        double _peekSeq;

        /// <summary>`peek(ps, open)`：订阅 / 解除并回快照。</summary>
        public Dictionary<string, object> PeekPeek(MatchPlayerState ps, bool open)
        {
            double now = sched.Now();
            _peekSubs ??= new Dictionary<string, PeekSub>(StringComparer.Ordinal);
            if (!open)
            {
                _peekSubs.Remove(ps.playerId);
                _peekOpenAt?.Remove(ps.playerId);
                return MatchCommon.Ok();
            }
            _peekSubs.TryGetValue(ps.playerId, out var prev);
            bool same = prev != null && prev.round == round && prev.phase == phase;
            var sub = new PeekSub
            {
                round = round,
                phase = phase,
                known = same ? prev.known : new Dictionary<string, string>(StringComparer.Ordinal),
            };
            _peekSubs[ps.playerId] = sub;
            _peekOpenAt ??= new Dictionary<string, double>(StringComparer.Ordinal);
            double last = _peekOpenAt.TryGetValue(ps.playerId, out var lv) ? lv : 0;
            _peekOpenAt[ps.playerId] = now;
            if (same && now - last < PEEK_OPEN_DEBOUNCE_MS) return MatchCommon.Ok();
            SendPeek(ps.playerId, KitShared.M("ops", PeekSnapshot(ps, sub)));
            return MatchCommon.Ok();
        }

        /// <summary>除自己外的每个座位的精简名单，并写入订阅的 known 集合。</summary>
        Dictionary<string, object> PeekSnapshot(MatchPlayerState viewer, PeekSub sub)
        {
            var ops = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var ps in order)
            {
                if (ps == null || ps.playerId == viewer.playerId) continue;
                var list = PeekOps(ps);
                ops[ps.playerId] = list;
                sub.known[ps.playerId] = PeekSigOf(list);
            }
            return ops;
        }

        /// <summary>该座位的浮窗名单：`_boardOps` 的稳定排序副本。</summary>
        List<object> PeekOps(MatchPlayerState ps)
        {
            var list = ps.BoardOps().Select(raw =>
            {
                var u = raw as Dictionary<string, object>;
                var o = new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = KitShared.Get(u, "id") };
                if (KitShared.Num(KitShared.Get(u, "golden")) > 0) o["golden"] = 1.0;
                if (KitShared.Get(u, "eq") is List<object> eq && eq.Count > 0) o["eq"] = new List<object>(eq);
                return (object)o;
            }).ToList();
            string EqKey(Dictionary<string, object> u)
                => KitShared.Get(u, "eq") is List<object> eq ? string.Concat(eq.Select(x => MatchBoard.JsStr(x))) : "";
            list.Sort((a, b) =>
            {
                var x = a as Dictionary<string, object>;
                var y = b as Dictionary<string, object>;
                string xi = KitShared.Get(x, "id") as string ?? "";
                string yi = KitShared.Get(y, "id") as string ?? "";
                int c = string.CompareOrdinal(xi, yi);
                if (c != 0) return c;
                int g = (KitShared.Num(KitShared.Get(x, "golden")) > 0 ? 1 : 0) - (KitShared.Num(KitShared.Get(y, "golden")) > 0 ? 1 : 0);
                if (g != 0) return g;
                return string.CompareOrdinal(EqKey(x), EqKey(y));
            });
            return list;
        }

        /// <summary>一份名单的身份：排序后的干员 id、精英位与装备标记（位置不参与）。</summary>
        static string PeekSigOf(List<object> list)
            => string.Join(",", list.Select(raw =>
            {
                var u = (Dictionary<string, object>)raw;
                string eq = KitShared.Get(u, "eq") is List<object> e ? ":" + string.Concat(e.Select(x => MatchBoard.JsStr(x))) : "";
                return (KitShared.Get(u, "id") as string ?? "") + (KitShared.Num(KitShared.Get(u, "golden")) > 0 ? "*" : "") + eq;
            }));

        /// <summary>解除某座位的订阅（离场、断线）。</summary>
        public void PeekForget(string playerId)
        {
            _peekSubs?.Remove(playerId);
            _peekOpenAt?.Remove(playerId);
        }

        /// <summary>一次 flush 的名单差分。</summary>
        public void FlushPeek()
        {
            var subs = _peekSubs;
            if (subs == null || subs.Count == 0 || disposed) return;
            foreach (var pid in subs.Where(kv => kv.Value.round != round || kv.Value.phase != phase)
                         .Select(kv => kv.Key).ToList())
            {
                subs.Remove(pid);
                _peekOpenAt?.Remove(pid);
            }
            if (subs.Count == 0) return;

            var lists = new Dictionary<string, List<object>>(StringComparer.Ordinal);
            var sigs = new Dictionary<string, string>(StringComparer.Ordinal);
            List<object> ListOf(MatchPlayerState ps)
            {
                if (!lists.TryGetValue(ps.playerId, out var list))
                {
                    list = PeekOps(ps);
                    lists[ps.playerId] = list;
                    sigs[ps.playerId] = PeekSigOf(list);
                }
                return list;
            }
            foreach (var kv in subs.ToList())
            {
                string pid = kv.Key;
                var sub = kv.Value;
                if (!players.TryGetValue(pid, out var viewer) || viewer.left || !viewer.connected) continue;
                var seen = sub.known;
                var live = new HashSet<string>(StringComparer.Ordinal);
                foreach (var ps in order)
                {
                    if (ps == null || ps.playerId == viewer.playerId) continue;
                    live.Add(ps.playerId);
                    var list = ListOf(ps);
                    string sig = sigs[ps.playerId];
                    if (seen.TryGetValue(ps.playerId, out var prevSig) && prevSig == sig) continue;
                    seen[ps.playerId] = sig;
                    SendPeek(pid, KitShared.M("seat", ps.playerId, "ops", list));
                }
                foreach (var known in seen.Keys.ToList())
                {
                    if (live.Contains(known)) continue;
                    seen.Remove(known);
                    SendPeek(pid, KitShared.M("seat", known, "ops", new List<object>()));
                }
            }
        }

        /// <summary>单播一帧 m.peek；`seq` 整局递增。</summary>
        void SendPeek(string playerId, Dictionary<string, object> body)
        {
            _peekSeq += 1;
            var msgOut = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["t"] = "m.peek", ["seq"] = _peekSeq,
            };
            foreach (var kv in body) msgOut[kv.Key] = kv.Value;
            SendTo(playerId, msgOut);
        }
    }
}
