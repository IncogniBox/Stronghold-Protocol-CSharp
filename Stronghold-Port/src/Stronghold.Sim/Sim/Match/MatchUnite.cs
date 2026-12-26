// Stronghold.Sim / Match/MatchUnite.cs
//
// 逐行移植自原工程 server/match/unite.js（联防规划与 LP 归属）。本批覆盖纯规则层：
// planUnite / helperStats / helperOrder / uniteSurvivors / uniteBattleOpts。
// 0.4 已删除 server/match/unite100.mjs（100 席变体的按队规划 / 阶段 2 接力），对应函数随之退场。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>`_uniteLeft` 要读的一块联防场地（`f`）。</summary>
    public interface IMatchUniteLeftField
    {
        string Kind { get; }
        bool Cc { get; }
        bool Done { get; }
        /// <summary>`f.result`（客户端跑的战斗结果；没有则 null）。</summary>
        Dictionary<string, object> Result { get; }
        bool HasBattle { get; }
        bool BattleFinished { get; }
        /// <summary>`f.battle.result()`（宿主已隔离异常）。</summary>
        Dictionary<string, object> BattleResult { get; }
        /// <summary>`uniteLeft(f.battle)`（宿主算好；没有战斗则 null）。</summary>
        Dictionary<string, object> BattleLeft { get; }
        /// <summary>`f.mode`（`'server'` 才有时间线）。</summary>
        string Mode { get; }
        List<object> Timeline { get; }
        /// <summary>`f.progress`（客户端上报的进度，含 `left`）。</summary>
        Dictionary<string, object> Progress { get; }
        /// <summary>`this._fieldElapsed(f)`。</summary>
        double FieldElapsed();
    }

    /// <summary>`_uniteLeft` 要读的一局。</summary>
    public interface IMatchUniteLeftHost
    {
        string Phase { get; }
        IMatchGameData Gd { get; }
        /// <summary>`this.unitePlan`（0.4 只有唯一一份）。</summary>
        MatchUnite.UnitePlan UnitePlan { get; }
        List<IMatchUniteLeftField> Fields { get; }
        object LastResult(string playerId);
        /// <summary>`uniteBillBounds(plan.leaked, gd)`（宿主可缓存）。</summary>
        Dictionary<string, int> UniteBoundsFor(MatchUnite.UnitePlan plan);
    }

    /// <summary>
    /// 逐行移植自 server/match/match/unitePhase.js 的 `_uniteLeft` / `_unitePlanFor` / `_uniteFieldFor`：
    /// 联防里一位漏怪者还有多少敌人站在场上（没入场 + 活着 + 又漏过去），也就是这一轮结算要扣它的数。
    /// </summary>
    public static class MatchUniteLeft
    {
        static object Get(object o, string k) => KitShared.Get(o, k);

        /// <summary>这位棋手的联防计划：0.4 只有唯一一份 `unitePlan`（100 席变体已退场）。</summary>
        public static MatchUnite.UnitePlan UnitePlanFor(IMatchUniteLeftHost m, MatchPlayerState ps)
            => m.UnitePlan;

        /// <summary>跑这个计划的场地：0.4 取第一块联防场地。</summary>
        public static IMatchUniteLeftField UniteFieldFor(List<IMatchUniteLeftField> fields)
            => (fields ?? new List<IMatchUniteLeftField>()).FirstOrDefault(x => x != null && x.Kind == "unite");

        /// <summary>
        /// 一位漏怪者还站在联防场地上的敌人数（含没能再入场的），未按每回合上限封顶；不是联防的漏怪者 ⇒ null。
        /// 飘着的分身 / 召唤物不加数（`uniteRuntime`）。
        /// </summary>
        public static double? UniteLeft(IMatchUniteLeftHost m, MatchPlayerState ps)
        {
            var plan = UnitePlanFor(m, ps);
            if (m.Phase != "UNITE" || plan == null || ps == null || !plan.leakers.Contains(ps)) return null;
            string pid = ps.playerId;
            var f = UniteFieldFor(m.Fields);
            Dictionary<string, object> res = null;
            if (f != null && f.Cc) res = f.Done ? f.Result : null;
            else if (f != null && f.HasBattle && f.BattleFinished) res = f.BattleResult;
            if (res != null && Json.Truthy(Get(res, "synthetic")))
            {
                // 合成结果：只扣它自己报的漏怪
                var own = m.LastResult(pid);
                var leaked = Get(own, "leaked") as List<object>;
                if (leaked == null) return 0;
                int counted = 0;
                foreach (var lo in leaked)
                {
                    if (lo == null) continue;
                    object cv = lo is Dictionary<string, object> ld ? Get(ld, "counted") : null;
                    if (!(cv is bool b && !b)) counted++;
                }
                return counted;
            }
            if (res != null)
                return MatchUnite.UniteSurvivors(plan, res).TryGetValue(pid, out var survivors) ? survivors : 0;
            int sent = plan.leaked.Count(l => l != null && (Get(l, "sourcePlayerId") as string) == pid);
            Dictionary<string, object> live = null;
            if (f != null && f.Cc)
            {
                if (f.Mode == "server" && f.Timeline != null)
                {
                    // 样本是 [gt, killed, total, resolved(, left)]：联防样本的 `left` 是第 5 项
                    var sample = MatchFieldsTimeline.TimelineAt(f.Timeline, f.FieldElapsed());
                    if (sample.Count > 4 && sample[4] is Dictionary<string, object> sd) live = sd;
                }
                else live = Get(f.Progress, "left") as Dictionary<string, object>;
            }
            else if (f != null && f.HasBattle) live = f.BattleLeft;
            var bounds = m.UniteBoundsFor(plan);
            int bound = bounds != null && bounds.TryGetValue(pid, out var bv) ? bv : sent;
            double standing;
            if (live != null)
            {
                double raw = live.TryGetValue(pid, out var lv) ? Json.Num(lv) : double.NaN;
                double n = double.IsNaN(raw) || double.IsInfinity(raw) ? 0 : raw;
                standing = Math.Min(bound, Math.Max(0, Math.Truncate(n)));
            }
            else standing = sent;
            int notRe = plan.notReentered != null && plan.notReentered.TryGetValue(pid, out var nr) ? nr : 0;
            return standing + notRe;
        }
    }

    public static class MatchUnite
    {
        // ---- 数据结构 -------------------------------------------------------------------------------------------------

        public sealed class UnitePlan
        {
            public List<MatchPlayerState> helpers = new List<MatchPlayerState>();
            public List<MatchPlayerState> leakers = new List<MatchPlayerState>();
            public List<Dictionary<string, object>> leaked = new List<Dictionary<string, object>>();
            public Dictionary<string, int> notReentered = new Dictionary<string, int>(StringComparer.Ordinal);
        }

        public sealed class HelperStat
        {
            public double units;
            public bool active;
            public double layers;
            public double standing;
        }

        static bool Counted(object leak)
        {
            var d = leak as Dictionary<string, object>;
            return d != null && !(Json.Get(d, "counted") is bool b && !b);
        }

        static List<object> CountedLeaks(Dictionary<string, object> r)
            => (Json.Get(r, "leaked") as List<object> ?? new List<object>()).Where(Counted).ToList();

        static bool IsPerfect(Dictionary<string, object> r)
            => !(Json.Get(r, "perfect") is bool p && !p);

        // ---- 房间级规划（≤ 4 位参与者） -------------------------------------------------------------------------------

        /// <summary>一场 COMBAT 回合结束后的联防计划：单人 / 没有漏怪 / 没有完美作战时为 null。</summary>
        public static object PlanUnite(IMatchGameData gd, bool isSolo,
            List<MatchPlayerState> alive, Dictionary<string, Dictionary<string, object>> results)
        {
            if (isSolo) return null;
            var leakers = new List<MatchPlayerState>();
            var perfects = new List<MatchPlayerState>();
            foreach (var ps in alive ?? new List<MatchPlayerState>())
            {
                if (!results.TryGetValue(ps.playerId, out var r) || r == null) continue;
                if (CountedLeaks(r).Count > 0) leakers.Add(ps);
                else if (IsPerfect(r)) perfects.Add(ps);
            }
            if (leakers.Count == 0 || perfects.Count == 0) return null;
            var helpers = HelperOrder(gd, perfects, results);
            var leaked = new List<Dictionary<string, object>>();
            var notReentered = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var ps in leakers)
            {
                var r = results[ps.playerId];
                foreach (var lo in Json.Get(r, "leaked") as List<object> ?? new List<object>())
                {
                    var l = lo as Dictionary<string, object>;
                    if (l == null || !Counted(l)) continue;
                    var key = Json.Get(l, "enemyKey") as string;
                    if (gd.Enemy(key) == null)
                    {
                        notReentered[ps.playerId] = (notReentered.TryGetValue(ps.playerId, out var n) ? n : 0) + 1;
                        continue;
                    }
                    leaked.Add(LeakEntry(ps, l, key));
                }
            }
            return new UnitePlan { helpers = helpers, leakers = leakers, leaked = leaked, notReentered = notReentered };
        }

        /// <summary>一条漏怪 → 联防波次条目（击杀悬赏只按卡上的敌人付钱）。</summary>
        static Dictionary<string, object> LeakEntry(MatchPlayerState ps, Dictionary<string, object> l, string key)
        {
            var mods = Json.Get(l, "mods") as Dictionary<string, object>;
            var bountyId = Json.Get(mods, "bountyId") as string;
            Dictionary<string, object> b = null;
            if (bountyId != null) b = ps.bounties.FirstOrDefault(x => (Json.Get(x, "id") as string) == bountyId);
            var card = Json.Get(b, "card") as Dictionary<string, object>;
            Dictionary<string, object> bounty = null;
            if (card != null && (Json.Get(card, "payout") as string) != "perfect"
                && Json.Num(Json.Get(card, "coin")) > 0 && key == Json.Get(card, "enemyKey") as string)
            {
                bounty = KitShared.M("coins", Math.Truncate(Json.Num(Json.Get(card, "coin"))),
                    "ownerPlayerId", ps.playerId);
            }
            double extra = bountyId == null && mods != null
                ? Math.Truncate(MatchWaves.NumOrZero(Json.Get(mods, "bountyCoins"))) : 0;
            if (bounty == null && extra > 0)
                bounty = KitShared.M("coins", extra, "ownerPlayerId", ps.playerId);
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["enemyKey"] = key,
                ["mods"] = mods != null ? MatchWaves.Copy(mods) : null,
                ["lpr"] = Json.Get(l, "lpr") ?? 1.0,
                ["sourcePlayerId"] = ps.playerId,
                ["tag"] = Json.Get(l, "tag"),
                ["bounty"] = bounty,
            };
        }

        /// <summary>
        /// 一位完美作战棋手的联防指标：场上单位数（含倒地）、是否有盟约激活、激活盟约的层数（含本回合待入账、
        /// 按 settle 的封顶）、本场结束时还站着的干员数。
        /// </summary>
        public static HelperStat HelperStats(IMatchGameData gd, MatchPlayerState ps,
            Dictionary<string, Dictionary<string, object>> results)
        {
            double units = ps.DeployCount;
            bool active = false;
            double layers = 0;
            var pending = ps.pendingLayerGains;
            foreach (var kv in ps.bonds ?? new Dictionary<string, object>(StringComparer.Ordinal))
            {
                var b = kv.Value as Dictionary<string, object>;
                if (b == null || !Json.Truthy(Json.Get(b, "active"))) continue;
                active = true;
                double stored = ps.layers != null && ps.layers.TryGetValue(kv.Key, out var lv) && lv != 0
                    ? lv : Json.Num(Json.Get(b, "layers"));
                double gain = pending != null && pending.TryGetValue(kv.Key, out var gv) ? gv : double.NaN;
                double add = !double.IsNaN(gain) && gain > 0
                    ? Constants.LayerGainRoom(stored, Math.Floor(gain))
                    : 0;
                layers += stored + add;
            }
            Dictionary<string, object> r = null;
            results?.TryGetValue(ps.playerId, out r);
            var opUids = new HashSet<double>();
            foreach (var p in ps.board.Values)
                if (Equals(KitShared.Get(p, "kind"), "chess")) opUids.Add(KitShared.Num(KitShared.Get(p, "uid")));
            double standing = units;
            if (r != null && Json.Get(r, "unitsEnd") is List<object> ue && ue.Count > 0)
            {
                standing = 0;
                foreach (var uo in ue)
                {
                    var u = uo as Dictionary<string, object>;
                    if (u != null && opUids.Contains(Json.Num(Json.Get(u, "uid"))) && Json.Truthy(Json.Get(u, "alive")))
                        standing++;
                }
            }
            return new HelperStat { units = units, active = active, layers = layers, standing = standing };
        }

        /// <summary>
        /// 最多 maxHelpers 位帮手，第一位先迎敌（右半场）：先按 单位 > 激活盟约 > 站着的人 选，再按
        /// 单位 > 激活盟约 > 层数 > 站着的人 > 座位 排序。
        /// </summary>
        public static List<MatchPlayerState> HelperOrder(IMatchGameData gd, List<MatchPlayerState> perfects,
            Dictionary<string, Dictionary<string, object>> results)
        {
            var st = new Dictionary<string, HelperStat>(StringComparer.Ordinal);
            foreach (var ps in perfects) st[ps.playerId] = HelperStats(gd, ps, results);
            HelperStat S(MatchPlayerState ps) => st[ps.playerId];
            double maxHelpers = Json.Num(Json.Get(gd?.Unite, "maxHelpers"), 2);
            var select = perfects
                .OrderByDescending(ps => S(ps).units)
                .ThenByDescending(ps => S(ps).active)
                .ThenByDescending(ps => S(ps).standing)
                .ThenBy(ps => ps.seat)
                .Take((int)maxHelpers)
                .ToList();
            return select
                .OrderByDescending(ps => S(ps).units)
                .ThenByDescending(ps => S(ps).active)
                .ThenByDescending(ps => S(ps).layers)
                .ThenByDescending(ps => S(ps).standing)
                .ThenBy(ps => ps.seat)
                .ToList();
        }

        // ---- LP 归属 -------------------------------------------------------------------------------------------------

        /// <summary>
        /// 联防战后每位漏怪者的损失：场上存活（按来源计）+ 没重新入场的 + 从未入场的，每回合封顶由调用方做。
        /// 只算这波**送进去**的敌人（`uniteRuntime` 的分裂子体 / 召唤物没人付）。
        /// </summary>
        public static Dictionary<string, int> UniteSurvivors(UnitePlan plan, Dictionary<string, object> result)
        {
            var outp = new Dictionary<string, int>(StringComparer.Ordinal);
            void Add(string pid)
            {
                if (string.IsNullOrEmpty(pid)) return;
                outp[pid] = (outp.TryGetValue(pid, out var n) ? n : 0) + 1;
            }
            if (plan?.notReentered != null)
                foreach (var kv in plan.notReentered) outp[kv.Key] = (outp.TryGetValue(kv.Key, out var n) ? n : 0) + kv.Value;
            var perPlayer = Json.Get(result, "perPlayer") as Dictionary<string, object>;
            if (perPlayer != null)
            {
                foreach (var ppv in perPlayer.Values)
                {
                    var pp = ppv as Dictionary<string, object>;
                    if (pp == null) continue;
                    foreach (var lo in Json.Get(pp, "leaked") as List<object> ?? new List<object>())
                    {
                        var l = lo as Dictionary<string, object>;
                        if (l == null || !Counted(l)) continue;
                        if (Json.Truthy(Json.Get(l, "uniteRuntime"))) continue;
                        Add(Json.Get(l, "sourcePlayerId") as string);
                    }
                }
            }
            foreach (var uo in Json.Get(result, "unspawned") as List<object> ?? new List<object>())
            {
                var u = uo as Dictionary<string, object>;
                Add(Json.Get(u, "sourcePlayerId") as string);
            }
            return outp;
        }

        /// <summary>
        /// 联防战场的配置：出怪波次 + 每位帮手的 PlayerBattleInput（携带自己战斗结束时的 HP 比例 / 技力 / 倒地状态；
        /// 两位帮手时第一位站右半场 —— 官方单块带 +8 列平移，左右两半的图按镜像轴，不再平移）。
        /// `battleInput` 由调用方接 `ps.BattleInput`，`dispatch` 接 `m.dispatch`（`onBattleStart`）。
        /// </summary>
        public static Dictionary<string, object> UniteBattleOpts(IMatchGameData gd,
            int round, UnitePlan plan, double timeLimit,
            Dictionary<string, Dictionary<string, object>> lastResults,
            Func<MatchPlayerState, string, double, Dictionary<double, object>, bool, Dictionary<string, object>> battleInput,
            Action<MatchPlayerState, string, Dictionary<string, object>> dispatch)
        {
            var wave = MatchWaves.BuildUniteWave(gd, plan.leaked, plan.helpers.Count, timeLimit);
            var players = new List<object>();
            for (int i = 0; i < plan.helpers.Count; i++)
            {
                var ps = plan.helpers[i];
                var carry = new Dictionary<double, object>();
                Dictionary<string, object> r = null;
                if (lastResults != null) lastResults.TryGetValue(ps.playerId, out r);
                var summonUids = new HashSet<double>();
                foreach (var p in ps.board.Values)
                    if (Equals(KitShared.Get(p, "kind"), "token"))
                        summonUids.Add(KitShared.Num(KitShared.Get(p, "uid")));
                foreach (var uo in Json.Get(r, "unitsEnd") as List<object> ?? new List<object>())
                {
                    var u = uo as Dictionary<string, object>;
                    if (u == null || Json.Get(u, "uid") == null) continue;
                    double uid = Json.Num(Json.Get(u, "uid"));
                    double sp = Json.Get(u, "sp") is double spv && !double.IsNaN(spv) && !double.IsInfinity(spv)
                        ? Math.Max(0, spv) : 0;
                    // 召唤物只带技力；自己战斗里已经倒下的强制退场；其余只带 HP 比例与技力
                    if (summonUids.Contains(uid))
                    {
                        if (Json.Truthy(Json.Get(u, "alive"))) carry[uid] = KitShared.M("sp", sp);
                        continue;
                    }
                    if (!Json.Truthy(Json.Get(u, "alive"))) { carry[uid] = KitShared.M("down", true); continue; }
                    double hp = Json.Get(u, "hpPct") is double hv && !double.IsNaN(hv) && !double.IsInfinity(hv)
                        ? Math.Max(0, Math.Min(1, hv)) : 1;
                    carry[uid] = KitShared.M("hpPct", hp, "sp", sp);
                }
                bool two = plan.helpers.Count > 1;
                // 0.4：两位帮手时第一位站右半场（+8 列平移）；没有按地图半场的 side=R 分支
                string side = "L";
                double colOffset = two && i == 0 ? 8 : 0;
                var input = battleInput(ps, side, colOffset, carry, true);
                if (Json.Get(r, "tempLayerGains") is Dictionary<string, object> tg && tg.Count > 0)
                    input["tempLayers"] = new Dictionary<string, object>(tg, StringComparer.Ordinal);
                var ev = KitShared.M("input", input, "kind", "unite", "round", (double)round,
                    "spawns", wave["spawns"]);
                dispatch?.Invoke(ps, "onBattleStart", ev);
                var evInput = Json.Get(ev, "input");
                players.Add(evInput ?? input);
            }
            return KitShared.M("wave", wave, "players", players);
        }
    }
}
