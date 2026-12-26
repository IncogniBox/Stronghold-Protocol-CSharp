// Stronghold.Sim / Match/MatchTestCommands.cs
//
// 逐行移植自原工程 server/match/match/testCommands.js —— 测试房的 g.test 指令（DESIGN §36.8 phase 2）：
// 限流（每种命令 8 次 / 10 秒，先记格子再审计）、每条尝试的审计（testLog 上限 200）、只承认房主自己的座位、
// 以及 16 条命令各自的判据与落点（资金 / 干员 / 装备 / 召唤物 / LP / 首领血池 / 队伍 LP / 回合 / 阶段 / 商店 /
// 计时器 / 盟约 / 策略 / 升级 / 悬赏 / 选择）。
// 棋手与对局面按最小接口承接（`IMatchTestPlayer` / `IMatchTestCommandsHost`）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>一块场地（只看是否在跑）。</summary>
    public interface IMatchTestField { bool Live { get; } }

    /// <summary>共享首领血池读面。</summary>
    public interface IMatchTestBossPool
    {
        double MaxHp { get; }
        double Hp { get; set; }
    }

    /// <summary>测试指令要读的内容表。</summary>
    public interface IMatchTestData
    {
        Dictionary<string, object> Chess(string id);
        Dictionary<string, object> Item(string id);
        Dictionary<string, object> Bond(string id);
        Dictionary<string, object> Enemy(string key);
        List<Dictionary<string, object>> PlaceableTokens(string chessId, Dictionary<string, object> loadout);
        HashSet<string> ModeInactiveBonds { get; }
        /// <summary>`gd.shopSlots(level)` → `{ chess, item }`。</summary>
        Dictionary<string, object> ShopSlots(double level);
        bool BandAllowed(string id);
        double StartLp(string id);
        HashSet<string> InactiveEnemies { get; }
        int LastRound { get; }
        int HiddenRound { get; }
        int BossRound { get; }
        List<int> SpRounds();
        string ModeId { get; }
    }

    /// <summary>测试指令要碰的一名棋手。</summary>
    public interface IMatchTestPlayer
    {
        string PlayerId { get; }
        bool Spectator { get; }
        bool Alive { get; }
        double Funds { get; }
        double Lp { get; set; }
        string BandId { get; set; }
        Dictionary<string, double> Layers { get; }
        Dictionary<string, double> BondCountBonus { get; }
        Dictionary<string, object> Shop { get; }
        List<Dictionary<string, object>> Hand { get; }
        List<Dictionary<string, object>> Temp { get; }
        /// <summary>`ps._testShopNext`（排队中的下一次商店）。</summary>
        object TestShopNext { get; set; }
        IMatchTestData Data { get; }
        double AddFunds(double n, string reason);
        bool AcquireChess(string id, string source);
        bool AcquireItem(string id, string source, bool displayed);
        /// <summary>`ps.find(uid)` → `{ piece }`（找不到 null）。</summary>
        Dictionary<string, object> Find(double uid);
        Dictionary<string, object> NewPiece(string kind, string id, double count, double ownerUid);
        void Stow(Dictionary<string, object> piece, bool allowTemp);
        void Dirty();
        double AddLayers(string bondId, double n, string reason);
        void Recompute();
        Dictionary<string, object> LevelUp();
        Dictionary<string, object> LoadoutFor(Dictionary<string, object> rec);
        bool FieldsStandIn(Dictionary<string, object> rec);
    }

    /// <summary>`_testHeld` / `_testArmed` 的形状。</summary>
    public sealed class MatchTestHeldTimer
    {
        public double Seconds;
        public Action Fn;
        public bool Silent;
    }

    /// <summary>测试指令需要的一局（JS 的 `m`）。</summary>
    public interface IMatchTestCommandsHost
    {
        bool Test { get; }
        /// <summary>「全量模拟」对局（刷怪指令只在这里生效）。</summary>
        bool Dev { get; }
        IMatchTestData GData { get; }
        bool TestTimers { get; set; }
        MatchTestHeldTimer TestHeld { get; set; }
        MatchTestHeldTimer TestArmed { get; set; }
        string Phase { get; }
        string HostId { get; }
        double Now { get; }
        List<IMatchTestField> Fields { get; }
        double Deadline { get; set; }
        object PhaseTimer { get; set; }
        double? TeamLp { get; set; }
        IMatchTestBossPool BossPool { get; }
        List<IMatchTestPlayer> AlivePlayers();
        int Round { get; }
        int TestSeq { get; set; }
        List<Dictionary<string, object>> TestLog { get; }
        int TestActions { get; set; }
        Dictionary<string, List<double>> TestRate { get; }
        void MarkPublic();
        void MarkPrivate(IMatchTestPlayer ps);
        void LogInfo(string line);
        object TestOutcome { get; set; }
        void Finish(object outcome);
        void ReportError(string label, Exception e);
        void BroadcastPool(bool force);
        void SetDeadline(double seconds, Action fn = null, bool silent = false);
        void Cancel(object handle);
        void EliminateBroken();
        void StartRound(int round, Action after);
        void OpenTeamLp();
        void FinishBandDraft();
        void EnterPrep();
        void FinishSpDraft();
        void EnterSpDraft();
        void PrepDeadline();
        List<string> SpOrder { get; }
        Dictionary<string, object> SpPicks { get; }
        bool HasDraft { get; }
        void SetDraftPick(string playerId, string bandId);
        void SetDraftTurnDeadline(double value);
        Dictionary<string, object> PickBand(IMatchTestPlayer ps, string id);
        bool BandTaken(string id, string playerId);
        object TurnTimer { get; set; }
        void BumpTurnToken();
        int AddBounty(IMatchTestPlayer ps, Dictionary<string, object> src);
        Dictionary<string, object> PickPersonalChoice(IMatchTestPlayer ps, object idx, object choiceId);
        Dictionary<string, object> PickCard(IMatchTestPlayer ps, object idx);
        List<object> WaveRoutes { get; }
        /// <summary>「全量模拟」：把一条敌人追加进本回合的出怪表（routeIndex 为 -1 时轮询路线）。</summary>
        void AddDevSpawn(string enemyKey, int count, int routeIndex);
        /// <summary>是否有正在跑的服务端战斗（全量模拟里可以在战斗进行中现场刷怪）。</summary>
        bool HasLiveServerBattle { get; }
        string RoomCode { get; }
    }

    public static class MatchTestCommands
    {
        static readonly HashSet<string> BLOCKED = new HashSet<string>(StringComparer.Ordinal)
        {
            "LOBBY", "COMBAT", "UNITE", "FINAL_ASSAULT", "HIDDEN_CORE", "RESULT",
        };

        static object Get(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> Obj(object o) => o as Dictionary<string, object>;
        static List<object> Arr(object o) => o as List<object>;
        static bool Truthy(object v) => Json.Truthy(v);
        static double Num(object v, double dflt = 0) => Json.Num(v, dflt);
        static bool IsInt(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;

        static string Slice(string s, int n) => s == null ? "" : (s.Length <= n ? s : s.Substring(0, n));

        /// <summary>g.test { cmd, args? }：限流 / 身份 / 形状判定 → 执行 → 审计。</summary>
        public static Dictionary<string, object> ApplyTestCommand(IMatchTestCommandsHost m, IMatchTestPlayer ps,
            Dictionary<string, object> msg)
        {
            if (!m.Test) return MatchCommon.Fail("TEST_FORBIDDEN");
            if (ps == null) return MatchCommon.Fail("NOT_HOST");
            string cmd = TestMode.IsTestCommand(Get(msg, "cmd")) ? Get(msg, "cmd") as string : "invalid";
            if (!TestRateAllows(m, cmd))
            {
                TestAudit(m, ps, cmd, KitShared.M("rejected", true), "RATE", null);
                return MatchCommon.Fail("RATE");
            }
            TestStamp(m, cmd);
            if (ps.Spectator)
            {
                TestAudit(m, ps, cmd, KitShared.M("rejected", true), "SPECTATOR", null);
                return MatchCommon.Fail("SPECTATOR");
            }
            if (ps.PlayerId != m.HostId)
            {
                TestAudit(m, ps, cmd, KitShared.M("rejected", true), "NOT_HOST", null);
                return MatchCommon.Fail("NOT_HOST");
            }
            if (msg != null && (Get(msg, "oversize") as string == "BAD_TARGET" || Get(msg, "oversize") as string == "BAD_MSG"))
            {
                bool badTarget = Get(msg, "oversize") as string == "BAD_TARGET";
                TestAudit(m, ps, cmd, KitShared.M("rejected", true), badTarget ? "BAD_TARGET" : "BAD_MSG", null);
                return MatchCommon.Fail(badTarget ? "BAD_TARGET" : "BAD_MSG");
            }
            if (msg != null)
            {
                foreach (var k in msg.Keys)
                {
                    if (k == "t" || k == "cmd" || k == "args" || k == "rid") continue;
                    TestAudit(m, ps, cmd, KitShared.M("rejected", true), "BAD_MSG", null);
                    return MatchCommon.Fail("BAD_MSG");
                }
            }
            object rawArgs = msg != null && msg.ContainsKey("args") ? msg["args"] : TestMode.Undefined;
            var parsed = TestMode.ParseTestArgs(cmd, rawArgs);
            if (parsed.ContainsKey("error"))
            {
                string err = parsed["error"] as string;
                TestAudit(m, ps, cmd, KitShared.M("rejected", true), err, null);
                return MatchCommon.Fail(err == "BAD_TARGET" ? "BAD_TARGET" : "BAD_MSG");
            }
            var args = Obj(parsed["args"]) ?? new Dictionary<string, object>(StringComparer.Ordinal);
            Dictionary<string, object> res;
            try
            {
                res = ApplyTest(m, ps, cmd, args);
            }
            catch (Exception e)
            {
                m.ReportError("g.test " + cmd, e);
                res = MatchCommon.Fail("INTERNAL");
            }
            string code = res != null && res.ContainsKey("error") ? res["error"] as string : null;
            TestAudit(m, ps, cmd, args, code, res != null && res.ContainsKey("detail") ? res["detail"] as string : null);
            if (m.TestOutcome != null)
            {
                var outcome = m.TestOutcome;
                m.TestOutcome = null;
                m.Finish(outcome);
            }
            return code != null ? res : MatchCommon.Ok();
        }

        static bool TestRateAllows(IMatchTestCommandsHost m, string cmd)
        {
            double now = m.Now;
            if (!m.TestRate.TryGetValue(cmd, out var list)) list = new List<double>();
            list = list.Where(t => now >= t && now - t < TestMode.TEST_RATE_WINDOW_MS).ToList();
            m.TestRate[cmd] = list;
            return list.Count < TestMode.TEST_RATE_COUNT;
        }

        static void TestStamp(IMatchTestCommandsHost m, string cmd)
        {
            if (!m.TestRate.TryGetValue(cmd, out var list)) list = new List<double>();
            list.Add(m.Now);
            m.TestRate[cmd] = list;
        }

        static void TestAudit(IMatchTestCommandsHost m, IMatchTestPlayer ps, string cmd, object args, string code, string detail)
        {
            bool ok = code == null;
            var entry = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["seq"] = (double)(++m.TestSeq),
                ["playerId"] = ps.PlayerId,
                ["cmd"] = Slice(cmd, 16),
                ["args"] = args,
                ["at"] = m.Now,
                ["ok"] = ok,
            };
            if (code != null) entry["code"] = Slice(code, 32);
            if (!string.IsNullOrEmpty(detail)) entry["detail"] = Slice(detail, 120);
            m.LogInfo("[test-audit " + m.RoomCode + "] " + Sig(entry));
            m.TestLog.Add(entry);
            if (m.TestLog.Count > TestMode.TEST_LOG_CAP)
                m.TestLog.RemoveRange(0, m.TestLog.Count - (int)TestMode.TEST_LOG_CAP);
            if (ok) m.TestActions++;
            m.MarkPublic();
        }

        static string Sig(object v)
        {
            // 只用于日志文本（不参与对拍）：与 JSON.stringify 同序（键按插入序）。
            if (v == null) return "null";
            if (v is double d) return GameLogicShared.JsNum(d);
            if (v is bool b) return b ? "true" : "false";
            if (v is string s) return "\"" + s + "\"";
            if (v is List<object> l) return "[" + string.Join(",", l.Select(Sig)) + "]";
            if (v is Dictionary<string, object> o)
                return "{" + string.Join(",", o.Select(kv => "\"" + kv.Key + "\":" + Sig(kv.Value))) + "}";
            return "null";
        }

        static Dictionary<string, object> ApplyTest(IMatchTestCommandsHost m, IMatchTestPlayer ps, string cmd,
            Dictionary<string, object> args)
        {
            switch (cmd)
            {
                case "funds": return TestFunds(m, ps, Num(args.ContainsKey("amount") ? args["amount"] : null));
                case "chess": return TestChess(m, ps, args["id"] as string);
                case "item": return TestItem(m, ps, args["id"] as string);
                case "token": return TestToken(m, ps, args["id"] as string, Num(args.ContainsKey("ownerUid") ? args["ownerUid"] : null));
                case "lp": return TestLp(m, ps, Num(args["value"]));
                case "hp": return TestHp(m, Num(args["value"]));
                case "teamLp": return TestTeamLp(m, Num(args["value"]));
                case "round": return TestRound(m, ps, (int)Num(args["round"]));
                case "phase": return TestPhase(m, args["name"] as string);
                case "shop": return TestShop(m, ps, args["slots"] as List<object>);
                case "timers": return TestTimers(m, args["on"] is bool b && b);
                case "bond": return TestBond(m, ps, args["id"] as string, Num(args["layers"]),
                    args.ContainsKey("count") ? Num(args["count"]) : double.NaN);
                case "strategy": return TestStrategy(m, ps, args["id"] as string, args.ContainsKey("resetLp") && Truthy(args["resetLp"]));
                case "level": return ps.LevelUp();
                case "bounty": return TestBounty(m, ps, args["enemyKey"] as string);
                case "choice": return TestChoice(m, ps, args["idx"], args.ContainsKey("choiceId") ? args["choiceId"] : null);
                case "spawnEnemy": return TestSpawnEnemy(m, ps, args["enemyKey"] as string,
                    args.ContainsKey("count") ? (int)Num(args["count"]) : 1,
                    args.ContainsKey("routeIndex") ? (int)Num(args["routeIndex"]) : -1);
                default: return MatchCommon.Fail("BAD_MSG");
            }
        }

        /// <summary>经济与发放：战斗中 / 终局阶段一律拒绝。</summary>
        static Dictionary<string, object> TestQuiet(IMatchTestCommandsHost m)
        {
            if (m.Fields.Any(f => f != null && f.Live)) return MatchCommon.Fail("WRONG_PHASE");
            if (BLOCKED.Contains(m.Phase)) return MatchCommon.Fail("WRONG_PHASE");
            return null;
        }

        static Dictionary<string, object> TestFunds(IMatchTestCommandsHost m, IMatchTestPlayer ps, double amount)
        {
            var blocked = TestQuiet(m);
            if (blocked != null) return blocked;
            ps.AddFunds(amount - ps.Funds, "test");
            return MatchCommon.Ok();
        }

        static Dictionary<string, object> TestChess(IMatchTestCommandsHost m, IMatchTestPlayer ps, string id)
        {
            var blocked = TestQuiet(m);
            if (blocked != null) return blocked;
            var rec = ps.Data.Chess(id);
            if (rec == null || (Truthy(Get(rec, "isDiy")) && !Truthy(Get(rec, "diyFor")))) return MatchCommon.Fail("BAD_TARGET");
            if (!ps.AcquireChess(id, "grant")) return MatchCommon.Fail("BAD_TARGET");
            return MatchCommon.Ok();
        }

        static Dictionary<string, object> TestItem(IMatchTestCommandsHost m, IMatchTestPlayer ps, string id)
        {
            var blocked = TestQuiet(m);
            if (blocked != null) return blocked;
            if (ps.Data.Item(id) == null) return MatchCommon.Fail("BAD_TARGET");
            if (!ps.AcquireItem(id, "grant", true)) return MatchCommon.Fail("SOLD_OUT");
            return MatchCommon.Ok();
        }

        static Dictionary<string, object> TestToken(IMatchTestCommandsHost m, IMatchTestPlayer ps, string id, double ownerUid)
        {
            var blocked = TestQuiet(m);
            if (blocked != null) return blocked;
            var loc = ps.Find(ownerUid);
            var owner = Obj(Get(loc, "piece"));
            if (loc == null || !Equals(Get(owner, "kind"), "chess")) return MatchCommon.Fail("BAD_TARGET");
            var rec = ps.Data.Chess(Get(owner, "id") as string);
            if (rec == null || ps.FieldsStandIn(rec)) return MatchCommon.Fail("BAD_TARGET");
            var placeable = ps.Data.PlaceableTokens(Get(owner, "id") as string, ps.LoadoutFor(rec));
            if (placeable == null || !placeable.Any(t => Equals(Get(t, "tokenId"), id))) return MatchCommon.Fail("BAD_TARGET");
            var stack = ps.Hand.Concat(ps.Temp).FirstOrDefault(p => p != null && Equals(Get(p, "kind"), "token")
                && Num(Get(p, "ownerUid")) == Num(Get(owner, "uid")) && Equals(Get(p, "id"), id));
            if (stack != null) stack["count"] = Num(Get(stack, "count"), 1) + 1;
            else ps.Stow(ps.NewPiece("token", id, 1, Num(Get(owner, "uid"))), true);
            ps.Dirty();
            return MatchCommon.Ok();
        }

        static Dictionary<string, object> TestLp(IMatchTestCommandsHost m, IMatchTestPlayer ps, double value)
        {
            var blocked = TestQuiet(m);
            if (blocked != null) return blocked;
            ps.Lp = value;
            ps.Dirty();
            m.MarkPrivate(ps);
            return MatchCommon.Ok();
        }

        /// <summary>首领血池。也可以在首领阶段写（血池那时才存在）。</summary>
        static Dictionary<string, object> TestHp(IMatchTestCommandsHost m, double value)
        {
            if (m.Phase == "LOBBY" || m.Phase == "COMBAT" || m.Phase == "UNITE" || m.Phase == "RESULT")
                return MatchCommon.Fail("WRONG_PHASE");
            if (m.Fields.Any(f => f != null && f.Live) && m.Phase != "FINAL_ASSAULT" && m.Phase != "HIDDEN_CORE")
                return MatchCommon.Fail("WRONG_PHASE");
            var pool = m.BossPool;
            if (pool == null || double.IsNaN(pool.MaxHp) || double.IsInfinity(pool.MaxHp)) return MatchCommon.Fail("WRONG_PHASE");
            if (value > pool.MaxHp) return MatchCommon.Fail("BAD_TARGET");
            pool.Hp = value;
            m.BroadcastPool(true);
            m.MarkPublic();
            return MatchCommon.Ok();
        }

        static Dictionary<string, object> TestTeamLp(IMatchTestCommandsHost m, double value)
        {
            if (m.Phase == "LOBBY" || m.Phase == "COMBAT" || m.Phase == "UNITE" || m.Phase == "RESULT")
                return MatchCommon.Fail("WRONG_PHASE");
            if (!m.TeamLp.HasValue || double.IsNaN(m.TeamLp.Value) || double.IsInfinity(m.TeamLp.Value))
                return MatchCommon.Fail("WRONG_PHASE");
            m.TeamLp = value;
            if (m.BossPool != null) m.BroadcastPool(true);
            m.MarkPublic();
            return MatchCommon.Ok();
        }

        static Dictionary<string, object> TestRound(IMatchTestCommandsHost m, IMatchTestPlayer ps, int round)
        {
            var blocked = TestQuiet(m);
            if (blocked != null) return blocked;
            if (m.Phase == "INFO_CHECK" || m.Phase == "BAND_DRAFT" || string.IsNullOrEmpty(ps.BandId))
                return MatchCommon.Fail("WRONG_PHASE");
            int hidden = m.GData.HiddenRound;
            int hi = Math.Max(m.GData.LastRound, hidden > 0 ? hidden : 0);
            if (round > hi) return MatchCommon.Fail("BAD_TARGET", "round|{\"hi\":" + GameLogicShared.JsNum(hi) + "}");
            m.EliminateBroken();
            if (m.AlivePlayers().Count == 0)
            {
                m.Finish(new Dictionary<string, object>(StringComparer.Ordinal) { ["victory"] = false, ["reason"] = "eliminated" });
                return MatchCommon.Ok();
            }
            m.SetDeadline(0);
            m.Cancel(m.TurnTimer);
            m.BumpTurnToken();
            int bossRound = m.GData.BossRound;
            m.StartRound(round, () =>
            {
                if (hidden > 0 && hidden != bossRound && m.Round == hidden && !m.TeamLp.HasValue) m.OpenTeamLp();
            });
            return MatchCommon.Ok();
        }

        static Dictionary<string, object> TestPhase(IMatchTestCommandsHost m, string name)
        {
            if (name == "advance") return TestAdvance(m);
            if (name == "battleCheck")
            {
                if (m.Phase != "BAND_DRAFT") return MatchCommon.Fail("WRONG_PHASE");
                m.FinishBandDraft();
                return MatchCommon.Ok();
            }
            if (name == "prep")
            {
                if (m.Phase == "ROUND_START") { m.SetDeadline(0); m.EnterPrep(); return MatchCommon.Ok(); }
                if (m.Phase == "SP_DRAFT")
                {
                    if (m.SpOrder.Any(id => m.SpPicks.TryGetValue(id, out var pick) ? pick == null : true))
                        return MatchCommon.Fail("WRONG_PHASE");
                    m.FinishSpDraft();
                    return MatchCommon.Ok();
                }
                return MatchCommon.Fail("WRONG_PHASE");
            }
            if (name == "sp")
            {
                if (m.Phase != "ROUND_START" || !m.GData.SpRounds().Contains(m.Round)) return MatchCommon.Fail("WRONG_PHASE");
                m.SetDeadline(0);
                m.EnterSpDraft();
                return MatchCommon.Ok();
            }
            if (name == "combat")
            {
                if (m.Phase != "PREP") return MatchCommon.Fail("WRONG_PHASE");
                m.PrepDeadline();
                return MatchCommon.Ok();
            }
            return MatchCommon.Fail("BAD_TARGET");
        }

        static Dictionary<string, object> TestAdvance(IMatchTestCommandsHost m)
        {
            var held = m.TestHeld;
            if (held == null || held.Fn == null) return MatchCommon.Fail("WRONG_PHASE");
            m.TestHeld = null;
            m.TestArmed = null;
            held.Fn();
            return MatchCommon.Ok();
        }

        static Dictionary<string, object> TestShop(IMatchTestCommandsHost m, IMatchTestPlayer ps, List<object> slots)
        {
            var blocked = TestQuiet(m);
            if (blocked != null) return blocked;
            double level = Num(Get(ps.Shop, "level"));
            var spec = ps.Data.ShopSlots(level) ?? new Dictionary<string, object>(StringComparer.Ordinal);
            int chess = (int)Num(Get(spec, "chess"));
            int item = (int)Num(Get(spec, "item"));
            int n = chess + item;
            string detail = "shop|{\"chess\":" + GameLogicShared.JsNum(chess) + ",\"item\":" + GameLogicShared.JsNum(item) + "}";
            if (slots == null || slots.Count != n) return MatchCommon.Fail("BAD_TARGET", detail);
            for (int i = 0; i < n; i++)
            {
                string want = i < chess ? "chess" : "item";
                var s = Obj(slots[i]);
                if (s == null || !Equals(Get(s, "kind"), want)) return MatchCommon.Fail("BAD_TARGET", detail);
                string id = Get(s, "id") as string;
                bool valid = want == "chess"
                    ? ps.Data.Chess(id) != null && !(Truthy(Get(ps.Data.Chess(id), "isDiy")) && !Truthy(Get(ps.Data.Chess(id), "diyFor")))
                    : ps.Data.Item(id) != null;
                if (!valid) return MatchCommon.Fail("BAD_TARGET", detail);
            }
            ps.TestShopNext = slots.Cast<Dictionary<string, object>>()
                .Select(s => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["kind"] = Get(s, "kind"), ["id"] = Get(s, "id"),
                }).ToList();
            ps.Dirty();
            return MatchCommon.Ok();
        }

        static Dictionary<string, object> TestTimers(IMatchTestCommandsHost m, bool on)
        {
            // COMBAT / UNITE / FINAL_ASSAULT / HIDDEN_CORE 自己写 deadline：清零会藏掉所有倒计时，且打开也回不来。
            if (m.Phase == "COMBAT" || m.Phase == "UNITE" || m.Phase == "FINAL_ASSAULT" || m.Phase == "HIDDEN_CORE"
                || m.Fields.Any(f => f != null && f.Live))
                return MatchCommon.Fail("WRONG_PHASE", "timers");
            if (m.Phase == "LOBBY" || m.Phase == "RESULT") return MatchCommon.Fail("WRONG_PHASE");
            if (on == m.TestTimers) return MatchCommon.Ok();
            if (on)
            {
                var held = m.TestHeld;
                m.TestTimers = true;
                m.TestHeld = null;
                if (held != null) m.SetDeadline(held.Seconds, held.Fn, held.Silent);
            }
            else
            {
                m.TestTimers = false;
                var armed = m.TestArmed;
                m.Cancel(m.PhaseTimer);
                m.PhaseTimer = null;
                m.Deadline = 0;
                m.TestHeld = armed;
            }
            if (m.Phase == "BAND_DRAFT" && m.HasDraft) m.SetDraftTurnDeadline(m.Deadline);
            m.MarkPublic();
            return MatchCommon.Ok();
        }

        static Dictionary<string, object> TestBond(IMatchTestCommandsHost m, IMatchTestPlayer ps, string id,
            double layers, double count)
        {
            var blocked = TestQuiet(m);
            if (blocked != null) return blocked;
            if (ps.Data.Bond(id) == null || ps.Data.ModeInactiveBonds.Contains(id)) return MatchCommon.Fail("BAD_TARGET", "bond");
            double cur = ps.Layers.TryGetValue(id, out var v) ? v : 0;
            if (layers < cur) return MatchCommon.Fail("BAD_TARGET", "layers");
            bool hasCount = !double.IsNaN(count);
            // [ASSUMED] count 是「额外盟约人数」的绝对值，由普通的盟约计算器读它。
            if (hasCount) ps.BondCountBonus[id] = count;
            if (layers == cur)
            {
                if (hasCount) ps.Recompute();
                return MatchCommon.Ok();
            }
            double delta = layers - cur;
            if (Constants.LayerGainRoom(cur, delta) != delta)
                return MatchCommon.Fail("BAD_TARGET");
            double add = ps.AddLayers(id, delta, "test");
            if (add != delta) return MatchCommon.Fail("BAD_TARGET");
            return MatchCommon.Ok();
        }

        static Dictionary<string, object> TestStrategy(IMatchTestCommandsHost m, IMatchTestPlayer ps, string id, bool resetLp)
        {
            if (m.Fields.Any(f => f != null && f.Live)) return MatchCommon.Fail("WRONG_PHASE");
            if (BLOCKED.Contains(m.Phase) || m.Phase == "INFO_CHECK") return MatchCommon.Fail("WRONG_PHASE");
            if (!ps.Data.BandAllowed(id)) return MatchCommon.Fail("BAD_TARGET");
            if (m.Phase == "BAND_DRAFT") return m.PickBand(ps, id);
            if (m.BandTaken(id, ps.PlayerId)) return MatchCommon.Fail("BAD_TARGET");
            ps.BandId = id;
            if (m.HasDraft) m.SetDraftPick(ps.PlayerId, id);
            if (resetLp) ps.Lp = ps.Data.StartLp(id);
            ps.Dirty();
            m.MarkPrivate(ps);
            m.MarkPublic();
            return MatchCommon.Ok();
        }

        static Dictionary<string, object> TestBounty(IMatchTestCommandsHost m, IMatchTestPlayer ps, string enemyKey)
        {
            var blocked = TestQuiet(m);
            if (blocked != null) return blocked;
            var enemy = m.GData.Enemy(enemyKey);
            if (enemy == null || ps.Data.InactiveEnemies.Contains(enemyKey)) return MatchCommon.Fail("BAD_TARGET");
            string name = Get(enemy, "name") as string;
            int id = m.AddBounty(ps, new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["enemyKey"] = enemyKey,
                ["name"] = string.IsNullOrEmpty(name) ? enemyKey : name,
                ["coin"] = 0.0,
                ["payout"] = "kill",
                ["count"] = 1.0,
                ["rounds"] = 1.0,
            });
            if (id == 0) return MatchCommon.Fail("BAD_TARGET");
            return MatchCommon.Ok();
        }

        /// <summary>「全量模拟」：现场往本回合的出怪表加敌人（只在 dev 房间；服务端战斗进行中也允许直接注入）。</summary>
        static Dictionary<string, object> TestSpawnEnemy(IMatchTestCommandsHost m, IMatchTestPlayer ps,
            string enemyKey, int count, int routeIndex)
        {
            if (!m.Dev) return MatchCommon.Fail("WRONG_PHASE");
            var enemy = m.GData.Enemy(enemyKey);
            if (enemy == null || ps.Data.InactiveEnemies.Contains(enemyKey)) return MatchCommon.Fail("BAD_TARGET");
            // 服务端战斗已经在跑（例如全量模拟里空波次开战后现场加怪）：跳过阶段闸门，直接注入正在跑的战斗。
            // 客户端战斗下没有服务端战斗可注入，仍按原判据拒绝（保持与原工程一致）。
            bool live = m.Phase == "COMBAT" && m.HasLiveServerBattle;
            Console.WriteLine($"[dbg-spawn] key={enemyKey} count={count} phase={m.Phase} dev={m.Dev} liveServer={m.HasLiveServerBattle} bypass={live}");
            if (!live)
            {
                var blocked = TestQuiet(m);
                if (blocked != null) { Console.WriteLine("[dbg-spawn] blocked"); return blocked; }
            }
            m.AddDevSpawn(enemyKey, Math.Max(1, count), routeIndex);
            m.MarkPrivate(ps);
            return MatchCommon.Ok();
        }

        static Dictionary<string, object> TestChoice(IMatchTestCommandsHost m, IMatchTestPlayer ps, object idx, object choiceId)
        {
            if (choiceId != null) return m.PickPersonalChoice(ps, idx, choiceId);
            if (m.Phase != "SP_DRAFT") return MatchCommon.Fail("WRONG_PHASE");
            return m.PickCard(ps, idx);
        }
    }
}
