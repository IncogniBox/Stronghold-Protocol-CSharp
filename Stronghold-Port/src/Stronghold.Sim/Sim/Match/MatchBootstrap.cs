// Stronghold.Sim / Match/MatchBootstrap.cs
//
// 第 634 批：逐行移植自原工程 server/match/Match.js 的**构造器纯装配**（不建 PlayerState、不碰网络 / 调度）：
//   选项归一化（room / mode / modeId / dev / seed / cs / vs / mods）→
//   派生标量（difficulty / isSolo / aiPicksLast / bossHitLimit / timerScale / gameSpeed / botRehearsal /
//   battlePrefix / loneHuman / participants / variant）→ 六条随机流 → 抽图（setupMatchWaves）与禁用抽签
//   （drawDisabledBonds）→ 场地布局与整备区容量 → 助战供给 → 共享池。
//
// 参考副本缺 `server/viewsDelta.js`（`match/messaging.js` 依赖它），整份 `Match.js` 不能在 node 里导入；对拍侧的
// JS 按同一顺序调用同一批公共助手重演这一段，本文件是它的 C# 对应物。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class MatchBootstrap
    {
        static object Get(object o, string k)
            => o is Dictionary<string, object> d && k != null && d.TryGetValue(k, out var v) ? v : null;
        static bool Truthy(object v) => Json.Truthy(v);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);
        static bool Fin(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        /// <summary>`Number(x) >>> 0`。</summary>
        static uint ToUint32(object v)
        {
            double n = Num(v, 0);
            if (double.IsNaN(n) || double.IsInfinity(n)) return 0;
            double t = Math.Truncate(n);
            double m = t % 4294967296.0;
            if (m < 0) m += 4294967296.0;
            return (uint)m;
        }

        static readonly Regex CONTENT_HASH = new Regex("^[0-9a-f]{64}$", RegexOptions.CultureInvariant);
        static string ContentHash(object v) => v is string s && CONTENT_HASH.IsMatch(s) ? s : null;

        /// <summary>`Number.isInteger(x) &amp;&amp; x &gt;= 0 ? min(x, cap) : dflt`。</summary>
        static double IntClamp(object v, double cap, double dflt)
        {
            double n = Num(v, double.NaN);
            return Fin(n) && Math.Floor(n) == n && n >= 0 ? Math.Min(n, cap) : dflt;
        }

        /// <summary>JS 的 `n.toString(36)`（uint32）。</summary>
        static string Base36(uint n)
        {
            if (n == 0) return "0";
            const string DIGITS = "0123456789abcdefghijklmnopqrstuvwxyz";
            var sb = new System.Text.StringBuilder();
            while (n > 0)
            {
                sb.Insert(0, DIGITS[(int)(n % 36)]);
                n /= 36;
            }
            return sb.ToString();
        }

        static List<object> L(object v) => v as List<object> ?? new List<object>();

        /// <summary>构造器纯装配的全部产物（第 637 批起由 MatchSession 复用，不再重算一遍）。</summary>
        public sealed class State
        {
            public Dictionary<string, object> opts;
            public Dictionary<string, object> data;
            public List<object> seats;
            public string roomCode, mode, rawDifficulty, modeId, cs, vs, battlePrefix;
            public bool requireCs, isSolo, aiPicksLast, loneHuman, variant;
            public uint seed;
            public Dictionary<string, object> mods;
            public List<object> packs;
            public MatchGameData gd;
            public double timerScale, gameSpeed, botRehearsal, matchNo;
            public List<Dictionary<string, object>> orderPairs;
            public int participants;
            public Dictionary<string, Rng> rngs;
            public MatchWaves.MatchWavesSetup setup;
            public string stageId;
            public Dictionary<string, object> stage;
            public MatchBenchView benchSize;
            public DisabledBonds bans;
            public MatchPool.SharedPool pool;
        }

        /// <summary>构造器的纯装配；返回与 JS 对拍同形的快照。</summary>
        public static Dictionary<string, object> Run(Dictionary<string, object> opts, Dictionary<string, object> data)
            => Snapshot(Build(opts, data));

        /// <summary>构造器的纯装配（不建 PlayerState、不碰网络 / 调度）。</summary>
        public static State Build(Dictionary<string, object> opts, Dictionary<string, object> data)
        {
            opts = opts ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var seats = L(Get(opts, "seats"));

            string roomCode = Get(opts, "roomCode") as string ?? "----";
            string mode = Get(opts, "mode") as string == "solo" ? "solo" : "coop";
            string rawDifficulty = Get(opts, "difficulty") as string;
            string modeId = Get(opts, "modeId") as string ?? LobbyInfo.ModeIdFor(mode, rawDifficulty);
            uint seed = ToUint32(Get(opts, "seed"));
            if (seed == 0) seed = 1;
            data = data ?? new Dictionary<string, object>(StringComparer.Ordinal);
            string cs = ContentHash(Get(opts, "cs"));
            string vs = ContentHash(Get(opts, "vs"));
            bool requireCs = Equals(Get(opts, "requireCs"), true) && cs != null;
            var mods = Get(opts, "mods") as Dictionary<string, object>;
            if (mods == null || !(Get(mods, "digest") is string)) mods = null;
            var packs = mods != null && Get(mods, "packs") is List<object> pl ? pl : new List<object>();
            var gd = new MatchGameData(data, modeId);
            // 「全量模拟」（开发者测试房）：无限回合、不出首领 / 隐秘核心、波次由面板现场添加。
            bool dev = Truthy(Get(opts, "dev"));
            if (dev) gd.DevMode = true;
            string difficulty = rawDifficulty ?? gd.DifficultyName;
            bool isSolo = mode == "solo" || gd.IsSolo;
            bool aiPicksLast = !isSolo && Equals(Get(opts, "aiPicksLast"), true);
            // 0.4：限伤是 shared/constants.js 的 BOSS_HIT_LIMIT 常量，Match 不再有 bossHitLimit 选项
            double timerScaleNum = Num(Get(opts, "timerScale"), double.NaN);
            double timerScale = Fin(timerScaleNum) && timerScaleNum >= 0 ? timerScaleNum : 1;
            double combatSpeed = Num(Get(opts, "combatSpeed"), double.NaN);
            double gameSpeed = Fin(combatSpeed) && combatSpeed > 0
                ? Math.Min(combatSpeed, 200) : MatchFields.GAME_SPEED;
            double botRehearsal = IntClamp(Get(opts, "botRehearsal"), 8, 6);
            double matchNo = Num(Get(opts, "matchNo"), double.NaN);
            string battlePrefix = Base36(seed)
                + (Fin(matchNo) && Math.Floor(matchNo) == matchNo && matchNo > 0 ? "-" + Base36((uint)matchNo) : "");

            // players / order（只留读数；不建 PlayerState）
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var orderPairs = new List<Dictionary<string, object>>();
            foreach (var raw in seats)
            {
                if (!(raw is Dictionary<string, object> s) || !(Get(s, "playerId") is string pid) || !seen.Add(pid)) continue;
                orderPairs.Add(KitShared.M("playerId", pid, "seat", Num(Get(s, "seat")), "isBot", Truthy(Get(s, "isBot"))));
            }
            orderPairs.Sort((a, b) => Num(a["seat"]).CompareTo(Num(b["seat"])));
            bool loneHuman = orderPairs.Count(p => !Truthy(p["isBot"])) == 1;
            int participants = orderPairs.Count;
            bool variant = participants > 4;   // MAX_SEATS

            var rngs = new Dictionary<string, Rng>(StringComparer.Ordinal);
            foreach (var name in new[] { "setup", "shop", "waves", "draft", "bots", "meta" })
                rngs[name] = Rng.Create(Rng.DeriveSeed(seed, name));

            var setup = MatchWaves.SetupMatchWaves(gd, rngs["setup"]);
            string stageId = setup.stageId;
            var stage = stageId != null ? gd.Stage(stageId) : null;
            // 0.4：整备区容量是定值（GEO.HAND_SIZE / TEMP_SIZE），不再按地图的 bench 格子算
            // 0.4：没有开发者换图（devStage）入口
            var bans = MatchPool.DrawDisabledBonds(gd, rngs["setup"]);

            // 0.4：共享池只排除禁用棋子（助战供给已随助战体系退场）
            var pool = new MatchPool.SharedPool(gd, bans.banned);

            return new State
            {
                opts = opts, data = data, seats = seats,
                roomCode = roomCode, mode = mode, rawDifficulty = rawDifficulty, modeId = modeId,
                seed = seed, cs = cs, vs = vs, requireCs = requireCs,
                mods = mods, packs = packs,
                gd = gd,
                isSolo = isSolo, aiPicksLast = aiPicksLast,
                timerScale = timerScale, gameSpeed = gameSpeed, botRehearsal = botRehearsal, matchNo = matchNo,
                battlePrefix = battlePrefix, orderPairs = orderPairs, loneHuman = loneHuman,
                participants = participants, variant = variant,
                rngs = rngs, setup = setup, stageId = stageId, stage = stage,
                benchSize = null, bans = bans,
                pool = pool,
            };
        }

        /// <summary>把装配产物摊成与 JS 对拍同形的快照（`drawRngs` 只在对拍时抽一枚）。</summary>
        public static Dictionary<string, object> Snapshot(State st, bool drawRngs = true)
        {
            var rngDraws = new List<object>();
            if (drawRngs)
                foreach (var name in new[] { "setup", "shop", "waves", "draft", "bots", "meta" })
                    rngDraws.Add(new List<object> { name, st.rngs[name].Next() });

            string difficulty = st.rawDifficulty ?? st.gd.DifficultyName;
            return KitShared.M(
                "room", st.roomCode, "mode", st.mode, "difficulty", difficulty, "modeId", st.modeId,
                "dev", null, "devStage", null, "seed", (double)st.seed, "cs", st.cs, "vs", st.vs,
                "requireCs", st.requireCs,
                // 0.4：Match 上没有内容声明 / 席位变体 / 形态投影 / 整备容量 / 助战供给
                "variants", null, "behaviour", null, "morphPairing", null,
                "seatCap", null,
                "eliteForm", null, "isSolo", st.isSolo, "aiPicksLast", st.aiPicksLast,
                "bossHitLimit", null,
                "timerScale", st.timerScale, "gameSpeed", st.gameSpeed, "botRehearsal", st.botRehearsal,
                "battlePrefix", st.battlePrefix, "loneHuman", st.loneHuman,
                "participants", null, "variant", null,
                "stageId", st.stageId, "factions", st.setup.factions.Cast<object>().ToList(),
                "bossId", st.setup.bossId, "hiddenBossId", st.setup.hiddenBossId,
                "bench", null,
                "order", st.orderPairs.Cast<object>().ToList(),
                "disabled", st.bans.drawn.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList(),
                "staticOff", st.bans.staticOff.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList(),
                "banned", st.bans.banned.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList(),
                "removed", new List<object>(),
                "support", new List<object>(),
                "pool", new[] { "chess_char_1_01_a", "chess_char_1_02_a", "chess_char_6_01_a", "chess_char_3_01_a" }
                    .Select(id => (object)(double)st.pool.Left(id)).ToList(),
                "rngs", rngDraws);
        }
    }
}
