// Stronghold.Sim / Match/MatchBossStart.cs
//
// 逐行移植自原工程 server/match/match/bossRounds.js 的 `startFinalAssault`（第 591 批）：
// 最终攻势 / 隐秘核心的开场 —— 合并队伍 LP、按座位配对（沿用上一场已配的对）、共享血池与 BOSS_HIT 播报、
// 重构模拟的跨战斗通道池（AMa / 岁 / 洛伦茨）、逐块场地的对手波次与 onBattleStart、场地选项（含第 2… 块的
// 区域矩形）、HUD 的倒计时 / 加时起点，然后走客户端开战或服务端 FieldRunner。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>`startFinalAssault` 要读的一局。</summary>
    public interface IMatchBossStartHost : IMatchBossFinishHost
    {
        /// <summary>`this.bossId` / `this.hiddenBossId`（后者在基接口）。</summary>
        string BossId { get; }
        double Seed { get; }
        bool IsSolo { get; }
        string StageId { get; }
        string ModeId { get; }
        Rng RngWaves { get; }
        List<string> Factions { get; }
        /// <summary>`this.factions.schedule.picks`（JS 的阵营数组挂着排程；首领波次也按它取 pick）。</summary>
        MatchWaves.MatchWavesSetup WavesSetup { get; }
        IEnumerable<MatchPlayerState> OrderPlayers { get; }
        /// <summary>`this.sched.instant`。</summary>
        bool SchedulerInstant { get; }
        double CombatTimeScale { get; }
        double BossOvertimeAfterReal { get; }
        void TickerFor(string kind, List<string> names, Dictionary<string, object> opts);
        Dictionary<string, object> BattleInput(MatchPlayerState ps, string side, double colOffset);
        IMatchSimBattle NewBossBattle(Dictionary<string, object> opts);
        /// <summary>接这块首领战场的 `enemyLeak` / `lpLoss`（队伍 LP）。</summary>
        void HookBossFieldLeaks(IMatchSimBattle battle);
        void DefaultWatch();
        /// <summary>`new FieldRunner(this, this.fields, { onTick, onDone, emit })`。</summary>
        object MakeRunner(List<RunnerField> fields, Action<MatchFieldRunner> onTick, Action<MatchFieldRunner> onDone,
            bool emit = true);
        void StartRunner(object runner);
        /// <summary>`this._ccField({ fieldId, kind, players, opts, boss })`。</summary>
        Dictionary<string, object> CcField(string fieldId, string kind, List<string> players,
            Dictionary<string, object> opts, Dictionary<string, object> boss);
        /// <summary>`this._launch(recs)` / `this._watchBossFields(recs)`。</summary>
        void Launch(List<Dictionary<string, object>> recs);
        void WatchBossFields(List<Dictionary<string, object>> recs);
    }

    public static partial class MatchBossRounds
    {
        static Dictionary<string, object> RectDict(Rect r)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["r0"] = (double)r.r0, ["r1"] = (double)r.r1, ["c0"] = (double)r.c0, ["c1"] = (double)r.c1,
            };

        static List<object> DblList(int[] xs)
            => xs == null ? null : xs.Select(x => (object)(double)x).ToList();

        static object EvInput(Dictionary<string, object> ev, object input)
            => Get(ev, "input") is Dictionary<string, object> changed ? changed : input;

        static double EnemyMaxHp(IMatchGameData gd, string key, double dflt)
        {
            var st = Get(gd?.Enemy(key), "stats") as Dictionary<string, object>;
            var v = Get(st, "maxHp");
            double n = MatchBoard.JsNumber(v);
            return v != null && !(n == 0) && !double.IsNaN(n) ? n : dflt;   // JS 的 `x || dflt`
        }

        static double EnemyMaxHpPositive(IMatchGameData gd, string key, double dflt)
        {
            var st = Get(gd?.Enemy(key), "stats") as Dictionary<string, object>;
            double n = MatchBoard.JsNumber(Get(st, "maxHp"));
            return !double.IsNaN(n) && n > 0 ? n : dflt;
        }

        static string JoinIds(object ids)
            => string.Join(",", (ids as List<object> ?? new List<object>()).OfType<string>());

        /// <summary>`reuse`：排好的首领波次与这次配对逐块一致（重连 / 重进不重抽）。</summary>
        static MatchWaves.WaveBuild ReusedWave(object bossWaves, int i, List<MatchPlayerState> g)
        {
            var list = bossWaves as List<Dictionary<string, object>>;
            if (list == null || i >= list.Count) return null;
            var w = list[i];
            if (JoinIds(Get(w, "players")) != string.Join(",", g.Select(p => p.playerId))) return null;
            return Get(w, "wave") as MatchWaves.WaveBuild;
        }

        static bool CanReuseWaves(object bossWaves, List<List<MatchPlayerState>> groups)
        {
            var list = bossWaves as List<Dictionary<string, object>>;
            if (list == null || list.Count != groups.Count) return false;
            for (int i = 0; i < groups.Count; i++)
                if (JoinIds(Get(list[i], "players")) != string.Join(",", groups[i].Select(p => p.playerId)))
                    return false;
            return true;
        }

        /// <summary>
        /// 最终攻势 / 隐秘核心开场：配对 → 共享池（重构组换通道池）→ 逐块场地（波次 / 首领镜像 / 悬赏 / onBattleStart /
        /// 场地选项）→ 倒计时与加时起点 → 客户端开战或服务端节拍。
        /// </summary>
        public static void StartFinalAssault(IMatchBossStartHost m, bool hidden)
        {
            var alive = m.AlivePlayers() ?? new List<MatchPlayerState>();
            if (alive.Count == 0)
            {
                m.Finish(KitShared.M("victory", false, "reason", "eliminated"));
                return;
            }
            m.Phase = hidden ? Phase.HIDDEN_CORE : Phase.FINAL_ASSAULT;
            m.LastResults = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            if (!hidden) OpenTeamLp(m);
            string bossId = hidden ? m.HiddenBossId : m.BossId;
            // BOSS_HIT 播报：对**这一只**首领造成的池伤害（每回合一条池；战果里的领袖伤害跨两回合，不能拿来播报）
            var hitSteps = new Dictionary<string, int>(StringComparer.Ordinal);
            Action<string, double> onHit = (pid, dmg) =>
            {
                if (!m.Players.TryGetValue(pid, out var ps) || ps == null) return;
                AddStat(ps, "bossDamage", dmg);
                var cur = m.BossPool;
                if (cur == null) return;
                double own = cur.ByPlayer.TryGetValue(pid, out var v) ? v : 0;
                double share = own / cur.MaxHp;
                hitSteps.TryGetValue(pid, out var done);
                int reached = done;
                for (int i = 0; i < MatchFinalAssault.BOSS_HIT_STEPS.Length; i++)
                    if (share >= MatchFinalAssault.BOSS_HIT_STEPS[i]) reached = Math.Max(reached, i + 1);
                if (reached > done)
                {
                    hitSteps[pid] = reached;
                    double step = MatchFinalAssault.BOSS_HIT_STEPS[reached - 1];
                    m.TickerFor("BOSS_HIT", new List<string> { ps.name },
                        KitShared.M("playerId", pid, "param", GameLogicShared.JsNum(step)));
                }
            };
            m.BossPool = new MatchFinalAssault.SharedBossPool(
                BossPoolHpFor(m.Gd, bossId, alive.Count), onHit);
            var groups = MatchFinalAssault.PairPlayers(alive, Rng.Create(Rng.DeriveSeed(m.Seed, "boss-pairs")),
                m.BossPairs as List<List<string>>);
            m.BossPairs = groups.Select(g => g.Select(p => p.playerId).ToList()).ToList();
            bool reuse = CanReuseWaves(m.BossWaves, groups);

            var fields = new List<Dictionary<string, object>>();
            for (int i = 0; i < groups.Count; i++)
            {
                var g = groups[i];
                bool solo = m.IsSolo || g.Count == 1;
                var wave = reuse ? ReusedWave(m.BossWaves, i, g) : null;
                if (wave == null)
                    wave = MatchWaves.BuildBossWave(m.Gd, m.RngWaves, m.WavesSetup, m.Round, bossId, solo);
                // 一块场地的出怪表（本场玩家的 onBattleStart 原地改它）
                var spawns = new List<object>();
                foreach (var raw in wave.spawns ?? new List<object>())
                {
                    var s = raw as Dictionary<string, object>;
                    if (s == null) continue;
                    var copy = new Dictionary<string, object>(s, StringComparer.Ordinal);
                    copy["mods"] = Get(s, "mods") is Dictionary<string, object> mods
                        ? new Dictionary<string, object>(mods, StringComparer.Ordinal) : null;
                    spawns.Add(copy);
                }
                // 0.4：所有场地共用 GEO.BOSS_RECT，不再按第几块场地镜像 / 缩放首领巡逻线
                var areaBattle = Geo.BOSS_RECT;
                for (int j = 0; j < g.Count; j++)
                {
                    var ps = g[j];
                    spawns.AddRange(MatchWaves.BountySpawns(m.Gd, m.Round, wave, ps.bounties, ps.playerId,
                        m.IsSolo, j == 0 ? "L" : "R"));
                }
                var inputs = new List<object>();
                for (int j = 0; j < g.Count; j++)
                {
                    var ps = g[j];
                    // 0.4：所有场地共用 GEO.BOSS_RECT；每名棋手只按左右半边给 colOffset（0 / 8）
                    var input = m.BattleInput(ps, j == 0 ? "L" : "R", j == 0 ? 0 : 8);
                    input["lpForBoss"] = m.TeamLp;
                    var ev = KitShared.M("input", input, "kind", hidden ? "hidden" : "boss",
                        "round", (double)m.Round, "spawns", spawns, "routes", wave.routes,
                        "side", g.Count > 1 ? (j == 0 ? "L" : "R") : null);
                    m.Dispatch(ps, "onBattleStart", ev);
                    inputs.Add(EvInput(ev, input));
                }
                string fieldId = "b" + (i + 1);
                object sharedBoss = m.BossPool;
                var flags = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["layerGainsEnabled"] = m.Gd != null && m.Gd.FinalAssaultLayerGains,
                };
                if (m.Gd?.Dp != null) foreach (var kv in m.Gd.Dp) flags[kv.Key] = kv.Value;
                flags["enemyScale"] = m.Gd?.EnemyScale(m.Round);
                var bopts = KitShared.M(
                    "seed", (double)Rng.DeriveSeed(m.Seed, fieldId + ":" + m.Round),
                    "kind", hidden ? "hidden" : "boss",
                    "modeId", m.ModeId,
                    "round", (double)m.Round,
                    "stageId", m.StageId,
                    "rect", RectDict(areaBattle),
                    "timeLimit", double.PositiveInfinity,
                    "players", inputs,
                    "spawns", MatchCombat.SanitizeSpawns(m.Gd, spawns),
                    "routes", wave.routes,
                    "sharedBoss", sharedBoss,
                    "flags", flags,
                    "fieldId", fieldId,
                    "enemyOverrides", wave.overrides,
                    "waveId", wave.templateId,
                    "bossId", bossId);
                if (m.ClientCombat)
                {
                    fields.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["fieldId"] = fieldId, ["kind"] = hidden ? "hidden" : "boss",
                        ["players"] = g.Select(p => (object)p.playerId).ToList(),
                        ["opts"] = bopts, ["battle"] = null, ["live"] = true,
                    });
                    continue;
                }
                var battle = m.NewBossBattle(bopts);
                try { m.HookBossFieldLeaks(battle); }
                catch (Exception e) { m.ReportError("boss leak hook", e); }
                fields.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["fieldId"] = fieldId, ["kind"] = hidden ? "hidden" : "boss",
                    ["players"] = g.Select(p => (object)p.playerId).ToList(),
                    ["battle"] = battle, ["live"] = true,
                });
            }
            m.Fields = fields;
            m.OvertimeApplied = 0;
            // HUD：可见倒计时（maxPlayTime）与加时抽血起点，都挂在场地时钟上
            Func<double, double> onClock = realS
                => m.Now() + JsRound(((realS * m.CombatTimeScale) / m.GameSpeed) * 1000);
            double? levelTime = m.Gd?.BossLevelTime(m.Round);
            bool noLevel = !levelTime.HasValue || levelTime.Value == 0;
            var team = (m.OrderPlayers ?? Enumerable.Empty<MatchPlayerState>()).Where(p => p != null && !p.left).ToList();
            m.OvertimeStartReal = team.Count > 1 && team.Any(p => p.isBot)
                ? m.BossOvertimeAfterReal : (noLevel ? m.BossOvertimeAfterReal : levelTime.Value);
            m.Deadline = m.SchedulerInstant || noLevel ? 0 : onClock(levelTime.Value);
            m.OvertimeAt = m.SchedulerInstant ? 0 : onClock(m.OvertimeStartReal);
            if (m.ClientCombat) { StartFinalClient(m, hidden); return; }
            m.DefaultWatch();
            m.MarkPublic();
            var runnerFields = new List<RunnerField>();
            foreach (var f in m.Fields)
                runnerFields.Add(new RunnerField
                {
                    fieldId = Get(f, "fieldId") as string,
                    kind = Get(f, "kind") as string ?? "normal",
                    players = PlayersOf(f),
                    battle = Get(f, "battle") as IMatchSimBattle,
                    live = Json.Truthy(Get(f, "live")),
                });
            var runner = m.MakeRunner(runnerFields,
                r => BossTick((IMatchBossTickHost)m, r),
                r => FinalDone(m, r, hidden));
            m.Runner = runner;
            m.StartRunner(runner);
        }

        /// <summary>
        /// 客户端战斗下的开场：每块场地变成 `_ccField` 的复算 spec（带自己那条池的数字）；没人能当授权人就让服务端跑
        /// 全部场地（`FieldRunner`，不推流），否则分派授权、开始看场、广播一次血池并起 Boss 时钟。
        /// </summary>
        public static void StartFinalClient(IMatchBossStartHost m, bool hidden)
        {
            var pool = m.BossPool;
            var recs = new List<Dictionary<string, object>>();
            foreach (var x in m.Fields)
            {
                var opts = Get(x, "opts") as Dictionary<string, object>;
                // 每个战场自己的首领池数字（洛伦茨组的区域1 是源阶方那条池）
                var sb = Get(opts, "sharedBoss") as IMatchBossPool;
                Dictionary<string, object> own = null;
                if (sb != null && !double.IsNaN(sb.MaxHp) && !double.IsInfinity(sb.MaxHp) && sb.MaxHp > 0)
                    own = KitShared.M("poolHp", sb.Hp, "poolMax", sb.MaxHp);
                var boss = own ?? KitShared.M("poolHp", pool?.Hp ?? 0, "poolMax", pool?.MaxHp ?? 0);
                recs.Add(m.CcField(Get(x, "fieldId") as string, Get(x, "kind") as string, PlayersOf(x), opts, boss));
            }
            m.FinalEnding = null;
            m.BossStartAt = m.Now();
            m.ClearWatchers();
            if (!recs.Any(f => m.AuthorityFor(f, null) != null))
            {
                // 没有客户端能模拟：服务端把每块首领场地都跑了（FieldRunner，不推流）
                m.Fields = recs;
                foreach (var f in recs)
                {
                    f["mode"] = "server";
                    // 什么都没确认的 CreditPool 会记全部；它把这块场地的伤害记进 b.pool 的 acked
                    var credit = new MatchFinalAssault.CreditPool(pool);
                    f["credit"] = credit;
                    var battle = m.SpecBattle(Get(f, "spec") as Dictionary<string, object>, credit);
                    f["battle"] = battle;
                    try { m.HookBossLeaks(f, battle); }
                    catch (Exception e) { m.ReportError("boss leak hook", e); }
                }
                m.WatchBossFields(recs);
                m.MarkPublic();
                var runnerFields = new List<RunnerField>();
                foreach (var f in recs)
                    runnerFields.Add(new RunnerField
                    {
                        fieldId = Get(f, "fieldId") as string,
                        kind = Get(f, "kind") as string ?? "normal",
                        players = PlayersOf(f),
                        battle = Get(f, "battle") as IMatchSimBattle,
                        live = Json.Truthy(Get(f, "live")),
                    });
                var runner0 = m.MakeRunner(runnerFields,
                    r => BossTick((IMatchBossTickHost)m, r),
                    r => FinalDone(m, r, hidden), emit: false);
                m.Runner = runner0;
                m.StartRunner(runner0);
                return;
            }
            m.Launch(recs);
            m.WatchBossFields(recs);
            m.MarkPublic();
            BroadcastPool(m, true);
            m.BossClockOn = true;
            m.BossClock = m.Later(MatchCommon.BOSS_CLOCK_MS, () => BossClockTick(m));
        }
    }
}
