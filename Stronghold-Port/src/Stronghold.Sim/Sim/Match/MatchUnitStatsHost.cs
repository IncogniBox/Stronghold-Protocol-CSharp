// Stronghold.Sim / Match/MatchUnitStatsHost.cs
//
// 第 661 批：把 `intents.js` 的 `unitStats` / `_unitStatsOf`（第 647 批留下的桩）接到一局上 ——
// `g.unitStats` 用共享模拟造一场**预览战斗**（`onBattleStart` 的 meta 处理 + `b.start()`，从不 step），
// 读出棋盘上每个干员 / 召唤物的开局属性（`unitStatsEntry`），按输入缓存后推给请求者。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class MatchSession
    {
        sealed class UnitStatsCache
        {
            public string key;
            public List<object> units;
        }

        readonly Dictionary<string, UnitStatsCache> _unitStatsCache =
            new Dictionary<string, UnitStatsCache>(StringComparer.Ordinal);

        /// <summary>`unitStats(ps, seq)`：把棋盘单位的开局属性推给这位玩家。</summary>
        public Dictionary<string, object> UnitStats(MatchPlayerState ps, object seq)
        {
            if (ps == null || !ps.alive) return MatchCommon.Fail("ELIMINATED");
            if (phase != "ROUND_START" && phase != "SP_DRAFT" && phase != "PREP")
                return MatchCommon.Fail("WRONG_PHASE");
            var units = UnitStatsOf(ps);
            double? echo = seq is double sd && MatchBoard.IsInteger(sd) ? sd : (double?)null;
            TrySendTo(ps.playerId, KitShared.M(
                "t", "m.unitStats", "seq", echo, "round", (double)round, "units", units));
            return MatchCommon.Ok();
        }

        /// <summary>
        /// `_unitStatsOf(ps)`：同一条 `battleInput` 过 `onBattleStart` 后造一场只 `start()` 的普通战斗，
        /// 读 `allyUnits` 里 op / token 的开局属性；按 `[round, stageId, battleContent, players]` 缓存。
        /// </summary>
        public List<object> UnitStatsOf(MatchPlayerState ps)
        {
            var input = ps.BattleInput("L", 0);
            var ev = KitShared.M("input", input, "kind", "normal", "round", (double)round, "preview", true);
            DispatchResult(ps, "onBattleStart", ev);
            var useInput = Get(ev, "input") is Dictionary<string, object> changed ? changed : input;
            var players = new List<object> { useInput };
            string key = null;
            try { key = JsJson.Stringify(KitShared.L((double)round, stageId, battleContent, players)); }
            catch { key = null; }
            if (key != null && _unitStatsCache.TryGetValue(ps.playerId, out var cached) && cached.key == key)
                return cached.units;

            var units = new List<object>();
            bool bossRound = round == boot.gd.BossRound || round == (boot.gd.HiddenRound ?? int.MinValue);
            var flags = new Dictionary<string, object>(StringComparer.Ordinal) { ["layerGainsEnabled"] = !bossRound };
            if (boot.gd.Dp != null) foreach (var kv in boot.gd.Dp) flags[kv.Key] = kv.Value;
            var rect = LayoutBattleNormal();
            var opts = KitShared.M(
                "seed", (double)Rng.DeriveSeed(seed, "preview:" + round + ":" + ps.seat),
                "kind", "normal", "modeId", modeId, "round", (double)round,
                "stageId", stageId, "rect", rect, "timeLimit", 60.0,
                "players", players, "spawns", new List<object>(),
                "routes", wave?.routes ?? new List<object>(),
                "sharedBoss", null, "flags", flags, "fieldId", "n:" + ps.playerId,
                "recordEvents", false);
            var b = MatchCombat.NewBattle(BattleOptsOwner, opts, rules, false, ReportError);
            try
            {
                (b as Battle)?.Start();
                if (b is Battle bb)
                    foreach (var u in bb.allyUnits)
                    {
                        if (u == null || !(u.kind == "op" || u.kind == "token")) continue;
                        if (!(u.uid is double uid && !double.IsNaN(uid) && !double.IsInfinity(uid)
                              && Math.Truncate(uid) == uid)) continue;
                        units.Add(ProtocolExtras.UnitStatsEntry(u, u.s));
                    }
            }
            catch (Exception e) { ReportError("unitStats", e); }
            _unitStatsCache[ps.playerId] = new UnitStatsCache { key = key, units = units };
            return units;
        }

        Dictionary<string, object> LayoutBattleNormal()
        {
            var r = Geo.NORMAL_RECT;
            return KitShared.M(
                "r0", (double)r.r0, "r1", (double)r.r1, "c0", (double)r.c0, "c1", (double)r.c1);
        }
    }
}
