// Stronghold.Sim / SetupReroll.cs
//
// 逐行移植自 ui/setupReroll.js 的纯判定：重刷本局（room.rerollSetup / g.rerollVote）的房主 / 自己 / 在线 /
// 全员连接 / 投票资格，以及投票里的玩家行。组件渲染与发送门禁由宿主负责。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class SetupReroll
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>缺键按 JS 的 undefined（`===` 与 null 不等）。</summary>
        static object Member(Dictionary<string, object> d, string k)
            => d != null && d.ContainsKey(k) ? d[k] : JsJson.Undefined;

        /// <summary>JS 的 `===`（undefined 与 null 严格不等）。</summary>
        static bool StrictEq(object a, object b)
        {
            if (ReferenceEquals(a, JsJson.Undefined) || ReferenceEquals(b, JsJson.Undefined))
                return ReferenceEquals(a, b);
            if (a == null || b == null) return a == null && b == null;
            if (a is string sa) return b is string sb && string.Equals(sa, sb, StringComparison.Ordinal);
            if (a is double da) return b is double db && da == db;
            if (a is bool ba) return b is bool bb && ba == bb;
            return ReferenceEquals(a, b);
        }

        /// <summary>JS 的 Array.prototype.includes（SameValueZero：NaN 等于 NaN）。</summary>
        static bool Includes(object list, object v)
        {
            if (!(list is List<object> xs)) return false;
            foreach (var x in xs)
            {
                if (x is double dx && v is double dv)
                {
                    if (dx == dv || (double.IsNaN(dx) && double.IsNaN(dv))) return true;
                    continue;
                }
                if (StrictEq(x, v)) return true;
            }
            return false;
        }

        static List<object> PlayersOf(object pub) => Get(pub, "players") as List<object> ?? new List<object>();

        /// <summary>`players.find((p) => p.playerId === myId && p.status !== 'left')`。</summary>
        static Dictionary<string, object> FindMe(List<object> players, object myId)
        {
            foreach (var p in players)
            {
                if (!(p is Dictionary<string, object> d)) continue;
                if (!StrictEq(Member(d, "playerId"), myId)) continue;
                if (Equals(Get(d, "status"), "left")) continue;
                return d;
            }
            return null;
        }

        /// <summary>`players.every((p) => p.isBot || p.status === 'left' || p.connected)`。</summary>
        static bool AllConnected(List<object> players)
        {
            foreach (var p in players)
            {
                if (!(p is Dictionary<string, object> d)) return false;
                if (Truthy(Get(d, "isBot")) || Equals(Get(d, "status"), "left") || Truthy(Get(d, "connected"))) continue;
                return false;
            }
            return true;
        }

        /// <summary>
        /// 重刷面板的派生事实：`host` / `me` / `allConnected` / `voter` / `agreed` / `visible`，
        /// 以及四个按钮的可用性（在线 + 资格）与 `setupRevision ?? 0`。
        /// </summary>
        public static Dictionary<string, object> Facts(Dictionary<string, object> pub, object myId, object hostId, bool online)
        {
            var vote = Get(pub, "rerollVote") as Dictionary<string, object>;
            List<object> players = PlayersOf(pub);
            bool host = StrictEq(myId, hostId);
            bool me = FindMe(players, myId) != null;
            bool allConnected = AllConnected(players);
            bool voter = vote != null && Includes(Get(vote, "voters"), myId);
            bool agreed = vote != null && Includes(Get(vote, "agreed"), myId);
            bool hasVote = vote != null;
            object revision = Get(pub, "setupRevision");
            if (revision == null) revision = 0.0;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["host"] = host,
                ["me"] = me,
                ["allConnected"] = allConnected,
                ["voter"] = voter,
                ["agreed"] = agreed,
                ["visible"] = hasVote || (host && me),
                ["canReroll"] = !hasVote && host && me && online && allConnected,
                ["canAgree"] = hasVote && voter && !agreed && online,
                ["canReject"] = hasVote && voter && online,
                ["canCancel"] = hasVote && host && me && online,
                ["setupRevision"] = revision,
                ["agreedCount"] = hasVote ? (double)((Get(vote, "agreed") as List<object>)?.Count ?? 0) : (object)null,
                ["voterCount"] = hasVote ? (double)((Get(vote, "voters") as List<object>)?.Count ?? 0) : (object)null,
            };
        }

        /// <summary>投票里的玩家行：`{ id, name, agreed }`，名字缺失时退回 id。</summary>
        public static List<object> VoterRows(Dictionary<string, object> pub, Dictionary<string, object> vote)
        {
            var rows = new List<object>();
            if (vote == null || !(Get(vote, "voters") is List<object> voters)) return rows;
            List<object> players = PlayersOf(pub);
            List<object> agreed = Get(vote, "agreed") as List<object>;
            foreach (var id in voters)
            {
                object name = null;
                foreach (var p in players)
                {
                    if (p is Dictionary<string, object> d && StrictEq(Member(d, "playerId"), id))
                    {
                        name = Get(d, "name");
                        break;
                    }
                }
                rows.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = id,
                    ["name"] = Truthy(name) ? name : id,
                    ["agreed"] = Includes(agreed, id),
                });
            }
            return rows;
        }
    }
}
