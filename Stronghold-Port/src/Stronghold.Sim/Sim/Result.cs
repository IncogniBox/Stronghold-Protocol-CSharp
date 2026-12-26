// Stronghold.Sim / Result.cs
//
// 逐行移植自 public/js/ui/gameLogic/result.js：结算 payload 的归一化（队伍共享 LP、座位排序、回退字段）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class Result
    {
        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool IsObj(object v) => v is Dictionary<string, object> || v is List<object>;

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is string s) return s.Length > 0;
            return true;
        }

        static bool IsFiniteObj(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d);

        static double Num(object v, double def = 0) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) ? d : def;

        /// <summary>m.result 的归一化（自由形状；pub 作为回退）。</summary>
        public static Dictionary<string, object> NormalizeResult(Dictionary<string, object> res, Dictionary<string, object> pub)
        {
            var r = res ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var pubPlayers = new Dictionary<object, Dictionary<string, object>>();
            foreach (var p in GameLogicShared.SortedPlayers(pub))
            {
                var pid = Get(p, "playerId");
                if (pid != null) pubPlayers[pid] = p;
            }
            object teamLp = IsFiniteObj(Get(r, "teamLp")) ? Get(r, "teamLp")
                : IsFiniteObj(Get(pub, "teamLp")) ? Get(pub, "teamLp") : null;

            var players = new List<Dictionary<string, object>>();
            foreach (var pRaw in Get(r, "players") as List<object> ?? new List<object>())
            {
                if (!(pRaw is Dictionary<string, object> p)) continue;
                var pp = Get(p, "playerId") is object pid && pubPlayers.TryGetValue(pid, out var ppv)
                    ? ppv : new Dictionary<string, object>(StringComparer.Ordinal);
                object title = Get(p, "title") is string ts ? (object)new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = ts }
                    : IsObj(Get(p, "title")) ? Get(p, "title") : null;
                object alive = Get(p, "alive") ?? Get(pp, "alive") ?? true;
                object ownLp = IsFiniteObj(Get(p, "lp")) ? Get(p, "lp")
                    : IsFiniteObj(Get(pp, "lp")) ? Get(pp, "lp") : null;
                double seat = GameLogicShared.Int(Get(p, "seat"), GameLogicShared.Int(Get(pp, "seat"), 0));
                object name = Truthy(Get(p, "name")) ? Get(p, "name")
                    : Truthy(Get(pp, "name")) ? Get(pp, "name") : "博士";
                object isBot = Get(p, "isBot") ?? Get(pp, "isBot") ?? false;
                object lp;
                if (teamLp != null)
                    lp = Equals(alive, false) ? 0.0 : Math.Max(0, (double)teamLp);
                else lp = ownLp;
                object bandId = Get(p, "bandId") ?? Get(pp, "bandId") ?? null;
                double roundsPassed = IsFiniteObj(Get(p, "roundsPassed")) ? (double)Get(p, "roundsPassed")
                    : IsFiniteObj(Get(r, "roundsPassed")) ? (double)Get(r, "roundsPassed") : 0;
                var lineup = new List<object>();
                var lineupSrc = Get(p, "lineup") as List<object> ?? Get(p, "board") as List<object> ?? new List<object>();
                foreach (var x in lineupSrc.Where(IsObj).Take(12)) lineup.Add(x);
                var bonds = new List<object>();
                var bondSrc = Get(p, "bonds") as List<object> ?? Get(pp, "bonds") as List<object> ?? new List<object>();
                foreach (var x in bondSrc.Where(IsObj)) bonds.Add(x);
                players.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["playerId"] = Get(p, "playerId"),
                    ["seat"] = seat,
                    ["name"] = name,
                    ["isBot"] = Truthy(isBot),
                    ["alive"] = alive,
                    ["lp"] = lp,
                    ["lpShared"] = teamLp != null,
                    ["bandId"] = bandId,
                    ["roundsPassed"] = roundsPassed,
                    ["title"] = title,
                    ["lineup"] = lineup,
                    ["bonds"] = bonds,
                    ["stats"] = IsObj(Get(p, "stats")) ? Get(p, "stats") : new Dictionary<string, object>(StringComparer.Ordinal),
                    ["trophies"] = IsFiniteObj(Get(p, "trophies")) ? Get(p, "trophies") : 0.0,
                    ["reward"] = IsFiniteObj(Get(p, "reward")) ? Get(p, "reward") : 0.0,
                    ["left"] = Truthy(Get(p, "left")),
                });
            }
            players = players.OrderBy(p => (double)p["seat"]).ToList();

            double maxRounds = 0;
            foreach (var p in players) maxRounds = Math.Max(maxRounds, (double)p["roundsPassed"]);
            object hiddenReached;
            if (Get(r, "hiddenReached") is bool hr)
                hiddenReached = hr || Truthy(Get(r, "hiddenCleared"));
            else hiddenReached = Truthy(Get(r, "hiddenCleared"));
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["victory"] = Truthy(Get(r, "victory")),
                ["roundsPassed"] = IsFiniteObj(Get(r, "roundsPassed")) ? Get(r, "roundsPassed") : maxRounds,
                ["lastRound"] = IsFiniteObj(Get(r, "lastRound")) ? Get(r, "lastRound")
                    : IsFiniteObj(Get(pub, "lastRound")) ? Get(pub, "lastRound") : 14.0,
                ["hiddenCleared"] = Truthy(Get(r, "hiddenCleared")),
                ["hiddenReached"] = hiddenReached,
                ["difficulty"] = Truthy(Get(r, "difficulty")) ? Get(r, "difficulty")
                    : Truthy(Get(pub, "difficulty")) ? Get(pub, "difficulty") : null,
                ["modeId"] = Truthy(Get(r, "modeId")) ? Get(r, "modeId")
                    : Truthy(Get(pub, "modeId")) ? Get(pub, "modeId") : null,
                ["bossId"] = Get(r, "bossId") ?? Get(pub, "bossId") ?? null,
                ["hiddenBossId"] = Get(r, "hiddenBossId") ?? Get(pub, "hiddenBossId") ?? null,
                ["durationMs"] = IsFiniteObj(Get(r, "durationMs")) ? Get(r, "durationMs") : null,
                ["players"] = players.Cast<object>().ToList(),
            };
        }
    }
}
