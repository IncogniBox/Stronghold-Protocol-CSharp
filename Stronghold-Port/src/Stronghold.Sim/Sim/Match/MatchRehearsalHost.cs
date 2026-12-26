// Stronghold.Sim / Match/MatchRehearsalHost.cs
//
// 第 662 批：把 `rehearsal.js`（`MatchRehearsal`，625 批已对拍）接到一局上 ——
// `MatchSession : IMatchRehearsalHost`：
//   * 委托演练的宿主面（botRehearsalDelegate / hostId / 答案时限 / 任务表 / 计时与发送）；
//   * 预览战斗的构造（`_normalOpts(ps, { preview: true, board })` / `newBattle(opts, { preview: true })`）；
//   * `b.rehearsalResult`、宿主迁移（setHost）、断线 / 离开、dispose 的取消都转给已对拍的纯逻辑。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class MatchSession : IMatchRehearsalHost
    {
        // ---- IMatchRehearsalHost -------------------------------------------------------------------------------------
        bool IMatchRehearsalHost.BotRehearsalDelegate => botRehearsalDelegate;
        bool IMatchRehearsalHost.RequireCs => requireCs;
        string IMatchRehearsalHost.HostId { get => hostId; set => hostId = value; }
        double IMatchRehearsalHost.BotRehearsalDelegateMs => botRehearsalDelegateMs;
        Dictionary<string, MatchPlayerState> IMatchRehearsalHost.Players => players;
        MatchRehearsalState IMatchRehearsalHost.RehearsalState => rehearsalState;
        bool IMatchRehearsalHost.SendTo(string playerId, Dictionary<string, object> payload)
            => TrySendTo(playerId, payload);

        // ---- MatchBot.IMatchBotRehearsalHost --------------------------------------------------------------------------
        public Dictionary<string, object> PreviewNormalOpts(MatchPlayerState ps, object board)
            => MatchCombat.NormalOpts(this, ps, new NormalOptsOptions { preview = true, board = board });

        public Battle NewPreviewBattle(Dictionary<string, object> opts)
        {
            var b = MatchCombat.NewBattle(BattleOptsOwner, opts, rules, true, ReportError);
            return b as Battle
                ?? throw new InvalidOperationException("preview battle unavailable");
        }

        /// <summary>
        /// `bossCandidateOpts`：首领场候选的战斗选项 —— 这一组的首领波次、每位棋手的 onBattleStart、队伍 LP、
        /// 最终攻势的固定矩形与共享血池、独立种子（`faRehearsalSeed`，不用正式战斗的种子）。
        /// </summary>
        public Dictionary<string, object> BossCandidateOpts(MatchPlayerState ps,
            Dictionary<double, Dictionary<string, object>> byUid, LayoutPlan plan)
        {
            var g = MatchViewEnemies.BossGroupOf(bossWaves, ps.playerId);
            if (g?.Wave == null) return null;
            var wave = g.Wave;
            var gd = boot.gd;
            bool hidden = gd.HiddenRound.HasValue && Round == gd.HiddenRound.Value && Round != gd.BossRound;
            string kind = hidden ? "hidden" : "boss";
            string bid = hidden ? HiddenBossId : BossId;
            List<object> CopySpawns()
            {
                var outp = new List<object>();
                foreach (var raw in wave.spawns ?? new List<object>())
                {
                    var s = raw as Dictionary<string, object>;
                    if (s == null) continue;
                    var copy = new Dictionary<string, object>(s, StringComparer.Ordinal);
                    copy["mods"] = KitShared.Get(s, "mods") is Dictionary<string, object> mods
                        ? new Dictionary<string, object>(mods, StringComparer.Ordinal) : null;
                    outp.Add(copy);
                }
                return outp;
            }
            var spawns = CopySpawns();
            var waveSpawns = CopySpawns();
            var members = g.Players.Select(id => players.TryGetValue(id, out var p) ? p : null)
                .Where(p => p != null).ToList();
            for (int j = 0; j < members.Count; j++)
                spawns.AddRange(MatchWaves.BountySpawns(gd, Round, wave, members[j].bounties,
                    members[j].playerId, IsSolo, j == 0 ? "L" : "R"));
            bool duel = members.Count > 1;
            double teamLp = AlivePlayerList().Sum(p => Math.Max(0, p.lp));
            var inputs = new List<object>();
            for (int j = 0; j < members.Count; j++)
            {
                var p = members[j];
                object board = p.playerId == ps.playerId ? PlannedBoard(byUid, plan) : null;
                var view = p.PreviewPlayer(board);
                var input = BattleInput(view, j == 0 ? "L" : "R", j == 0 ? 0 : 8);
                input["lpForBoss"] = teamLp;
                var ev = KitShared.M("input", input, "kind", kind, "round", (double)Round,
                    "spawns", spawns, "waveSpawns", waveSpawns, "routes", wave.routes,
                    "side", duel ? (j == 0 ? "L" : "R") : null, "preview", true);
                DispatchResult(view, "onBattleStart", ev);
                inputs.Add(KitShared.Get(ev, "input") is Dictionary<string, object> changed
                    ? (object)changed : input);
            }
            var flags = new Dictionary<string, object>(StringComparer.Ordinal) { ["layerGainsEnabled"] = false };
            if (gd.Dp != null) foreach (var kv in gd.Dp) flags[kv.Key] = kv.Value;
            flags["enemyScale"] = gd.EnemyScale(Round);
            double hp = MatchBossRounds.BossPoolHpFor(gd, bid, AlivePlayerList().Count);
            return KitShared.M(
                "seed", (double)Rng.DeriveSeed(0xA11CE, "fa:" + Round + ":" + ps.seat),
                "kind", kind,
                "modeId", modeId,
                "round", (double)Round,
                "stageId", stageId,
                "rect", new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["r0"] = (double)Geo.BOSS_RECT.r0, ["r1"] = (double)Geo.BOSS_RECT.r1,
                    ["c0"] = (double)Geo.BOSS_RECT.c0, ["c1"] = (double)Geo.BOSS_RECT.c1,
                },
                "timeLimit", double.PositiveInfinity,
                "players", inputs,
                "spawns", MatchCombat.SanitizeSpawns(gd, spawns),
                "routes", wave.routes,
                "sharedBoss", new MatchFinalAssault.SharedBossPool(hp),
                "boss", KitShared.M("poolHp", hp, "poolMax", hp),
                "flags", flags,
                "fieldId", "rb:" + ps.playerId,
                "enemyOverrides", wave.overrides,
                "waveId", wave.templateId,
                "bossId", bid);
        }

        /// <summary>`plannedBoard(byUid, plan)`：候选布阵当成一块脱离出去的棋盘（每块带朝向）。</summary>
        static Dictionary<string, object> PlannedBoard(Dictionary<double, Dictionary<string, object>> byUid,
            LayoutPlan plan)
        {
            var board = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in plan.positions)
            {
                if (!byUid.TryGetValue(kv.Key, out var p) || p == null) continue;
                var copy = new Dictionary<string, object>(p, StringComparer.Ordinal);
                copy["dir"] = MatchBot.PlanDir(plan, kv.Key);
                board[kv.Value] = copy;
            }
            return board;
        }

        /// <summary>`setHost(playerId)`：房间主人迁移（委托演练跟着换执行者）。</summary>
        public void SetHost(string playerId) => MatchRehearsal.SetHost(this, rehearsalState, playerId);

        /// <summary>`_onRehearsalResult(ps, msg)`（C2S `b.rehearsalResult`）。</summary>
        public void OnRehearsalResult(MatchPlayerState ps, Dictionary<string, object> msg)
            => MatchRehearsal.OnRehearsalResult(this, rehearsalState, ps, msg);
    }
}
