// Stronghold.Sim / Match/MatchAiHandover.cs
//
// 逐行移植自上游 0.4 `server/match/match/platform.js` 的观战者继承 AI 座位的两个方法：
//   * `aiHandoverView()`——大厅读取的资格快照（阶段 / 回合 / 每位棋手是否 AI / 手牌与棋盘 uid）；
//   * `acceptAiHandover(botId, name)`——把机器人座位交给观战者（取消它的排练、重置准备令牌、记接管回合）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class MatchSession
    {
        /// <summary>`this.emergencyFrozen`（当前没有任何规则会置真）。</summary>
        public bool emergencyFrozen;

        /// <summary>`aiHandoverView()`：大厅的资格快照。</summary>
        public Dictionary<string, object> AiHandoverView()
        {
            var players = new List<object>();
            foreach (var p in order)
            {
                var pieceUids = new List<string>();
                void PushUid(Dictionary<string, object> piece)
                {
                    if (piece == null) return;
                    var uid = KitShared.Get(piece, "uid");
                    if (uid == null || Equals(uid, "")) return;
                    pieceUids.Add(MatchBoard.JsStr(uid));
                }
                foreach (var piece in p.hand ?? new List<Dictionary<string, object>>()) PushUid(piece);
                foreach (var piece in p.board.Values) PushUid(piece);
                pieceUids.Sort(StringComparer.Ordinal);
                players.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["playerId"] = p.playerId,
                    ["isBot"] = p.isBot,
                    ["left"] = p.left,
                    ["alive"] = p.alive,
                    ["autoplay"] = p.autoplay,
                    ["funds"] = p.funds is double f && !double.IsNaN(f) && !double.IsInfinity(f) ? f : 0.0,
                    ["pieceUids"] = pieceUids.Cast<object>().ToList(),
                });
            }
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ok"] = true,
                ["phase"] = phase,
                ["round"] = (double)round,
                ["ended"] = ended,
                ["disposed"] = disposed,
                ["emergencyFrozen"] = emergencyFrozen,
                ["players"] = players,
            };
        }

        /// <summary>`acceptAiHandover(botId, name)`：对局侧的接管（大厅负责会话 / 座位 / 令牌的改绑）。</summary>
        public Dictionary<string, object> AcceptAiHandover(string botId, string name)
        {
            players.TryGetValue(botId ?? "", out var ps);
            if (name == null || ps == null || !ps.isBot || ps.left || !ps.alive || phase != "PREP"
                || ended || disposed || emergencyFrozen)
                return MatchCommon.Fail("BAD_TARGET", "AI handover unavailable");
            ps._botPrepToken++;
            MatchRehearsal.CancelSeatRehearsal(this, rehearsalState, botId);
            ps.isBot = false;
            ps.autoplay = false;
            ps.connected = true;
            ps.ready = false;
            ps.name = name;
            loneHuman = order.Count(p => !p.isBot && !p.left) == 1;
            ps.AiTakeoverRound = round;
            MarkPublic();
            ps.Dirty();
            return MatchCommon.Ok();
        }
    }
}
