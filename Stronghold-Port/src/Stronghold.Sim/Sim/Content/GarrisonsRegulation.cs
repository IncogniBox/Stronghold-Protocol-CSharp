// Stronghold.Sim / Content/GarrisonsRegulation.cs
//
// 逐行移植自原工程 server/sim/content/garrisons/regulation.js 的规程·序列Ⅰ IN_BATTLE 特质。
// 按 effectKey 注册到 GarrisonsBattle 的 EXTRA_INSTALLERS；默认数据没有这些键。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Stronghold.Sim
{
    public static class GarrisonsRegulation
    {
        static object G(object o, string k) => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;
        static double Num(object v, double d = 0)
        {
            if (v is double x && !double.IsNaN(x) && !double.IsInfinity(x)) return x;
            if (v is string s && s.Trim().Length > 0 && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var p)
                && !double.IsNaN(p) && !double.IsInfinity(p)) return p;
            return d;
        }

        /// <summary>把规程安装器注册进 GarrisonsBattle（GarrisonsBattle 静态构造时调用）。</summary>
        public static void Register()
        {
            GarrisonsBattle.RegisterGarrisonInstaller("act3autochess_gar_effect_addsp_inrange", (_, __) => { });
            GarrisonsBattle.RegisterGarrisonInstaller("act3autochess_gar_effect_minus_respawn", (_, __) => { });
            GarrisonsBattle.RegisterGarrisonInstaller("act3autochess_gar_effect_bondstackmax", BondStackMax);
            GarrisonsBattle.RegisterGarrisonInstaller("act3autochess_gar_effect_switchcharinhand[trigger]", SwitchCharInHandTrigger);
            GarrisonsBattle.RegisterGarrisonInstaller("act3autochess_gar_effect_switchhand_triggergar", SwitchHandTriggerGar);
            GarrisonsBattle.RegisterGarrisonInstaller("act3autochess_gar_effect_ursusexbondcnt", (_, __) => { });
            GarrisonsBattle.RegisterGarrisonInstaller("act3autochess_gar_effect_ex_bond_cnt", ExBondCnt);
            GarrisonsBattle.RegisterGarrisonInstaller("act3autochess_gar_effect_firstdamgecold", FirstDamageCold);
            GarrisonsBattle.RegisterGarrisonInstaller("act3autochess_gar_effect_attackslow_inrange", AttackSlowInRange);
            GarrisonsBattle.RegisterGarrisonInstaller("act3autochess_gar_effect_attrbybond_inrange", AttrByBondInRange);
            GarrisonsBattle.RegisterGarrisonInstaller("act3autochess_gar_effect_block_eprecoverspeed_inrange", BlockEpRecoverSpeedInRange);
            GarrisonsBattle.RegisterGarrisonInstaller("act3autochess_gar_event_battlestart", BattleStartEvent);
            GarrisonsBattle.RegisterGarrisonInstaller("act3autochess_gar_event_onstart_inrange", OnStartInRange);
            GarrisonsBattle.RegisterGarrisonInstaller("act1autochess_gar_event_enemykilled_inrange", EnemyKilledInRange);
            GarrisonsBattle.RegisterGarrisonInstaller("act3autochess_gar_event_enemy_epbreak_inrange", EnemyEpBreakInRange);
        }

        // ---- 范围 ----

        /// <summary>官方 range_table 偏移（朝 RIGHT，[行,列]）。</summary>
        static readonly Dictionary<string, List<object>> GRIDS = new Dictionary<string, List<object>>(StringComparer.Ordinal)
        {
            ["0-1"] = Cells((0, 0)),
            ["1-1"] = Cells((0, 0), (0, 1)),
            ["1-5"] = Cells((0, 1)),
            ["x-5"] = Cells((1, 0), (0, -1), (0, 0), (0, 1), (-1, 0)),
            ["x-4"] = Cells((-1, -1), (-1, 0), (-1, 1), (0, -1), (0, 0), (0, 1), (1, -1), (1, 0), (1, 1)),
            ["b-4"] = Cells((0, -1)),
            ["x-1"] = Cells((2, 0), (1, -1), (1, 0), (1, 1), (0, -2), (0, -1), (0, 0), (0, 1), (0, 2), (-1, -1), (-1, 0), (-1, 1), (-2, 0)),
        };

        static List<object> Cells(params (int r, int c)[] cells)
            => cells.Select(x => (object)new List<object> { (double)x.r, (double)x.c }).ToList();

        static readonly Dictionary<string, string> EP_LOCK = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["WATER"] = "erosionBurst", ["FIRE"] = "burnBurst", ["SANITY"] = "neuralBurst", ["DARK"] = "apoptosisBurst",
        };

        static string ScopeMode(GarrisonsBattle.GarrisonInst it)
        {
            var bb = it.bb ?? new Dictionary<string, object>(StringComparer.Ordinal);
            if (Num(G(bb, "use_global_range")) == 1) return "global";
            if (Num(G(bb, "use_attack_range")) == 1 || Num(G(bb, "bond_use_char_range")) == 1) return "attack";
            if (it.bbStr != null && G(it.bbStr, "range_id") is string rid && rid.Length > 0) return "grid";
            string desc = Convert.ToString(G(it.g, "desc")) ?? "";
            if (desc.Contains("攻击范围") || Num(G(bb, "at_root")) == 1) return "attack";
            return "none";
        }

        static bool GridExcludesSelf(GarrisonsBattle.GarrisonInst it)
        {
            string desc = Convert.ToString(G(it.g, "desc")) ?? "";
            string rid = G(it.bbStr, "range_id") as string ?? "";
            if (rid == "0-1") return false;
            if (desc.Contains("自身及周围") || desc.Contains("自身及身前")) return false;
            if (desc.Contains("周围") || desc.Contains("身前")) return true;
            return false;
        }

        static List<int> AttackKeys(Unit u)
        {
            if (u.rangeKeys != null && u.rangeKeys.Count > 0) return u.rangeKeys;
            if (u.baseRangeKeys != null && u.baseRangeKeys.Count > 0) return u.baseRangeKeys;
            return u.rangeGrid != null ? Targeting.AbsoluteRangeKeys(u.rangeGrid, u.tileR, u.tileC, u.dir, 0).ToList() : new List<int>();
        }

        static HashSet<int> RangeKeySet(GarrisonsBattle.GarrisonInst it)
        {
            string mode = ScopeMode(it);
            if (mode == "global") return null;
            var u = it.unit;
            if (u == null) return new HashSet<int>();
            if (mode == "attack") return new HashSet<int>(AttackKeys(u));
            if (mode == "grid")
            {
                string rid = G(it.bbStr, "range_id") as string;
                if (rid == null || !GRIDS.TryGetValue(rid, out var grid)) return new HashSet<int>();
                var set = new HashSet<int>(Targeting.AbsoluteRangeKeys(grid, u.tileR, u.tileC, u.dir, 0));
                if (GridExcludesSelf(it)) set.Remove(u.tileR * Constants.COLS + u.tileC);
                return set;
            }
            return new HashSet<int>();
        }

        static bool InGarrisonRange(Battle b, GarrisonsBattle.GarrisonInst it, Unit target)
        {
            if (target == null) return false;
            if (ScopeMode(it) == "global") return true;
            return ContentSupport.OnKeys(target, RangeKeySet(it));
        }

        static List<Unit> AllyOpsInRange(Battle b, GarrisonsBattle.GarrisonInst it)
        {
            bool global = ScopeMode(it) == "global";
            var keys = global ? null : RangeKeySet(it);
            var outp = new List<Unit>();
            foreach (var t in b.allyUnits)
            {
                if (!ContentSupport.IsOp(t) || !Equals(t.ownerId, it.unit.ownerId) || !ContentSupport.OnField(t)) continue;
                if (!global && !ContentSupport.OnKeys(t, keys)) continue;
                outp.Add(t);
            }
            return outp;
        }

        static List<string> Ids(object s)
            => Convert.ToString(s, CultureInfo.InvariantCulture).Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();

        static double BondSteps(Battle b, GarrisonsBattle.GarrisonInst it)
        {
            double div = Math.Max(1, Num(G(it.bb, "denominator"), 1));
            double sum = 0;
            foreach (var bond in Ids(G(it.bbStr, "bond_id")))
                if (ContentSupport.BondActive(b, it.unit.ownerId, bond))
                    sum += ContentSupport.BondLayers(b, it.unit.ownerId, bond);
            return Math.Floor(sum / div);
        }

        /// <summary>兵营获得的层数按 `extra_cnt` 追加（只认 garrison / item 来源，且来源不属于他人）。</summary>
        static void ExBondCnt(Battle b, List<GarrisonsBattle.GarrisonInst> list)
        {
            b.On("layerGain", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                string reason = G(c, "reason") as string;
                if (reason != "garrison" && reason != "item") return;
                var src = G(c, "source") as Unit;
                object pid = G(c, "playerId");
                if (src != null && src.ownerId != null && !Equals(src.ownerId, pid)) return;
                double add = 0;
                foreach (var it in list)
                {
                    if (it?.unit == null || !Equals(it.unit.ownerId, pid) || !ContentSupport.OnField(it.unit)) continue;
                    add += Num(G(it.bb, "extra_cnt"));
                }
                if (add != 0) c["n"] = Num(G(c, "n")) + add;
            }, 0);
        }

        /// <summary>每个目标第一次受到该干员的伤害时附加寒冷。</summary>
        static void FirstDamageCold(Battle b, List<GarrisonsBattle.GarrisonInst> list)
        {
            foreach (var it in list) it.seen = new HashSet<long>();
            b.On("damaged", (ctx, _) =>
            {
                var c = (DamagedCtx)ctx;
                if (!(c.amount > 0) || c.target == null || c.target.side != "enemy") return;
                foreach (var it in list)
                {
                    if (it?.unit == null) continue;
                    if (!ReferenceEquals(c.source, it.unit) && !ReferenceEquals(c.credit, it.unit)) continue;
                    if (it.seen.Contains(c.target.id)) continue;
                    it.seen.Add(c.target.id);
                    b.ApplyStatus(c.target, "cold", new StatusOpts { duration = Num(G(it.bb, "cold")), source = it.unit });
                }
            }, 0);
        }
        /// <summary>范围内的己方干员造成伤害时，按兵营层数给目标减速。</summary>
        static void AttackSlowInRange(Battle b, List<GarrisonsBattle.GarrisonInst> list)
        {
            b.On("damaged", (ctx, _) =>
            {
                var c = (DamagedCtx)ctx;
                if (!(c.amount > 0) || c.target == null) return;
                foreach (var it in list)
                {
                    double steps = BondSteps(b, it);
                    if (!(steps > 0)) continue;
                    var dealers = AllyOpsInRange(b, it);
                    if (!dealers.Any(d => ReferenceEquals(d, c.source) || ReferenceEquals(d, c.credit))) continue;
                    b.AddBuff(c.target, KitShared.M("key", "gar:" + it.gid + ":slow",
                        "duration", Num(G(it.bb, "slow_duration")), "refresh", "replace",
                        "mods", KitShared.M("moveMul", 1 + Num(G(it.bb, "numerator")) * steps)));
                }
            }, 0);
        }

        /// <summary>范围内的元素爆发锁定按层数加速恢复。</summary>
        static void BlockEpRecoverSpeedInRange(Battle b, List<GarrisonsBattle.GarrisonInst> list)
        {
            var armed = new Dictionary<GarrisonsBattle.GarrisonInst, (double rate, string key)>();
            void Arm()
            {
                armed.Clear();
                foreach (var it in list)
                {
                    double rate = Num(G(it.bb, "ep_break_recover_speed_base")) * BondSteps(b, it);
                    string type = G(it.bbStr, "ep_type") as string;
                    string key = type != null && EP_LOCK.TryGetValue(type, out var lk) ? lk : null;
                    armed[it] = (rate, key);
                }
            }
            b.On("battleStart", (_, __) => Arm(), 0);
            if (b.started) Arm();
            b.On("tick", (ctx, _) =>
            {
                double dt = ctx is Dictionary<string, object> cd && cd.TryGetValue("dt", out var dv) ? Num(dv) : b.dt;
                if (!(dt > 0)) return;
                foreach (var kv in armed)
                {
                    if (!(kv.Value.rate > 0) || kv.Value.key == null) continue;
                    foreach (var e in b.enemies)
                    {
                        if (e == null || !e.alive) continue;
                        var lockBuff = e.FindBuff(kv.Value.key);
                        if (lockBuff != null && !double.IsNaN(lockBuff.timeLeft) && !double.IsInfinity(lockBuff.timeLeft))
                            lockBuff.timeLeft -= dt * kv.Value.rate;
                    }
                }
            }, 0);
        }

        // -------------------------------------------------------------------------------------------------------------
        // 层数授予 / 范围

        /// <summary>与上游 regulation.js gainLike 等价的层数授予（不含 fireGain 的 condition 与 amplifying）。</summary>
        static double GainLike(Battle b, GarrisonsBattle.GarrisonInst it, List<string> bonds = null,
            Unit source = null, string capKey = null, double? n = null)
        {
            var list = bonds ?? GarrisonsBattle.TargetBondsFor(b, it);
            double amt = n ?? GarrisonsBattle.AmountFor(b, it);
            if (list == null || list.Count == 0 || !(amt > 0)) return 0;
            return ContentSupport.GainLayers(b, new ContentSupport.GainLayersOpts
            {
                playerId = it.unit.ownerId, bonds = list.Cast<object>().ToList(), n = amt,
                requireActive = true, source = source ?? it.unit, reason = "garrison",
                cap = it.cap, capKey = capKey ?? it.capKey,
            });
        }

        /// <summary>行驶范围判定（供 GarrisonsBattle 中 act2 事件安装器复用）。</summary>
        public static bool InRange(Battle b, GarrisonsBattle.GarrisonInst it, Unit target)
            => InGarrisonRange(b, it, target);

        /// <summary>bond_allinrange：范围内每名干员按自己的激活盟约获得层数。</summary>
        public static double GrantBondRange(Battle b, GarrisonsBattle.GarrisonInst it)
        {
            var u = it.unit;
            string rid = G(it.bbStr, "bond_range_id") as string;
            if (rid == null || !GRIDS.TryGetValue(rid, out var grid)) grid = GRIDS["b-4"];
            var keys = new HashSet<int>(Targeting.AbsoluteRangeKeys(grid, u.tileR, u.tileC, u.dir, 0));
            string desc = Convert.ToString(G(it.g, "desc")) ?? "";
            var targets = new List<Unit>();
            if (desc.Contains("自身")) targets.Add(u);
            foreach (var t in b.allyUnits)
            {
                if (!ContentSupport.IsOp(t) || !Equals(t.ownerId, u.ownerId) || !ContentSupport.OnField(t) || ReferenceEquals(t, u)) continue;
                if (keys.Contains(t.tileR * Constants.COLS + t.tileC)) targets.Add(t);
            }
            double total = 0;
            foreach (var t in targets)
            {
                var bonds = ContentSupport.UnitBonds(b, t).Where(x => ContentSupport.BondActive(b, t.ownerId, x)).ToList();
                total += GainLike(b, it, bonds, u);
            }
            return total;
        }

        // -------------------------------------------------------------------------------------------------------------
        // payloads（由父特质 runChild 调用，安装器自身不触发）

        static GarrisonsBattle.GarrisonInst PayloadInst(Battle b, GarrisonsBattle.GarrisonInst parent, Dictionary<string, object> g)
        {
            var bb = G(g, "bb") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            string gid = Convert.ToString(G(g, "garrisonId"), CultureInfo.InvariantCulture);
            double capN = Num(G(bb, "max_add_count_per_battle"));
            return new GarrisonsBattle.GarrisonInst
            {
                unit = parent.unit, g = g, gid = gid,
                key = Convert.ToString(G(g, "effectKey"), CultureInfo.InvariantCulture),
                bb = bb,
                bbStr = G(g, "bbStr") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal),
                cap = capN > 0 ? capN : double.PositiveInfinity,
                capKey = "gar:" + gid + ":" + parent.unit.id,
                payload = true,
            };
        }

        static readonly Dictionary<string, Action<Battle, GarrisonsBattle.GarrisonInst>> PAYLOADS =
            new Dictionary<string, Action<Battle, GarrisonsBattle.GarrisonInst>>(StringComparer.Ordinal)
            {
                ["act3autochess_gar_effect_addsp_inrange"] = RunAddSp,
                ["act3autochess_gar_effect_minus_respawn"] = RunMinusRespawn,
                ["act3autochess_gar_effect_bondstackmax"] = (b, it) => ApplyStackMax(b, it),
                ["act3autochess_gar_effect_switchcharinhand[trigger]"] = (b, it) => SummonFromBench(b, it),
            };

        /// <summary>运行父特质指向的子特质一次。</summary>
        public static void RunChild(Battle b, GarrisonsBattle.GarrisonInst parent)
        {
            string gid = G(parent.bbStr, "garrison_trigger_buff_garrison_key") as string;
            var g = string.IsNullOrEmpty(gid) ? null : ContentSupport.GarrisonRecord(b, gid);
            if (g == null) return;
            string ek = Convert.ToString(G(g, "effectKey"), CultureInfo.InvariantCulture);
            if (ek == null || !PAYLOADS.TryGetValue(ek, out var fn)) return;
            fn(b, PayloadInst(b, parent, g));
        }

        static void RunAddSp(Battle b, GarrisonsBattle.GarrisonInst it)
        {
            double sp = Num(G(it.bb, "sp"));
            if (!(sp > 0)) return;
            var need = Ids(G(it.bbStr, "bond_id"));
            foreach (var t in AllyOpsInRange(b, it))
            {
                if (need.Count > 0 && !need.All(x => ContentSupport.IsMember(b, t, x))) continue;
                if (t.skill != null && !t.skill.noSkill) t.skill.GainSp(sp, "garrison");
            }
        }

        static void ApplyRespawnCut(Battle b, Unit u, (bool ratio, double value) cut)
        {
            if (u == null || double.IsNaN(u.respawnAt) || double.IsInfinity(u.respawnAt)) return;
            if (cut.ratio)
            {
                double rem = Math.Max(0, u.respawnAt - b.time);
                u.respawnAt = b.time + rem * cut.value;
            }
            else
            {
                u.respawnAt = Math.Max(b.time, u.respawnAt - cut.value);
            }
        }

        static Dictionary<string, List<(bool ratio, double value)>> BenchCuts(Battle b)
            => ContentSupport.BattleStore(b, "gar:benchCuts", () => new Dictionary<string, List<(bool, double)>>(StringComparer.Ordinal))
                as Dictionary<string, List<(bool ratio, double value)>>;

        static void EnsureRespawnHook(Battle b)
        {
            if (ContentSupport.BattleStore(b, "gar:respawnHook", () => new bool[1]) is bool[] flag && flag[0]) return;
            var f = ContentSupport.BattleStore(b, "gar:respawnHook", () => new bool[1]) as bool[];
            if (f != null) f[0] = true;
            b.On("death", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                var unit = G(c, "unit") as Unit;
                if (unit == null || unit.side != "ally" || unit.kind != "op") return;
                if (unit.mem != null && unit.mem.TryGetValue("respawnCut", out var raw) && raw is List<(bool ratio, double value)> cuts)
                {
                    foreach (var cut in cuts) ApplyRespawnCut(b, unit, cut);
                    unit.mem["respawnCut"] = new List<(bool ratio, double value)>();
                }
                var bench = BenchCuts(b);
                string uid = Convert.ToString(unit.uid, CultureInfo.InvariantCulture);
                if (bench.TryGetValue(uid, out var pending))
                {
                    foreach (var cut in pending) ApplyRespawnCut(b, unit, cut);
                    bench.Remove(uid);
                }
            }, 0);
        }

        static void PushPendingCut(Unit u, (bool ratio, double value) cut)
        {
            if (u.mem == null) return;
            if (!u.mem.TryGetValue("respawnCut", out var raw) || !(raw is List<(bool ratio, double value)> list))
            {
                list = new List<(bool ratio, double value)>();
                u.mem["respawnCut"] = list;
            }
            list.Add(cut);
        }

        static void QueueBenchCut(Battle b, object uid, (bool ratio, double value) cut)
        {
            var bench = BenchCuts(b);
            string k = Convert.ToString(uid, CultureInfo.InvariantCulture);
            if (!bench.TryGetValue(k, out var list)) { list = new List<(bool, double)>(); bench[k] = list; }
            list.Add(cut);
        }

        /// <summary>削减范围内干员的重部署倒计时（is_ratio 0 减秒，1 乘剩余比例）。</summary>
        static void RunMinusRespawn(Battle b, GarrisonsBattle.GarrisonInst it)
        {
            EnsureRespawnHook(b);
            var cut = Num(G(it.bb, "is_ratio")) == 1
                ? (ratio: true, value: Num(G(it.bb, "remaining_respawn_time"), 1))
                : (ratio: false, value: Num(G(it.bb, "remaining_respawn_time"), 0));
            var host = it.unit;
            if (Num(G(it.bb, "use_to_attackrange")) == 1)
            {
                foreach (var t in b.allyUnits)
                {
                    if (!ContentSupport.IsOp(t) || !Equals(t.ownerId, host.ownerId) || ReferenceEquals(t, host)) continue;
                    if (!InGarrisonRange(b, it, t)) continue;
                    if (ContentSupport.OnField(t)) PushPendingCut(t, cut);
                    else ApplyRespawnCut(b, t, cut);
                }
            }
            // use_to_hand：整备区实体的重部署削减（0.4 regulation.js 读 ps.input.bench）。
            if (Num(G(it.bb, "use_to_hand")) == 1)
            {
                var inp = b.GetPlayer(host.ownerId)?.input;
                var bench = inp != null && inp.TryGetValue("bench", out var braw) ? braw as List<object> : null;
                if (bench != null)
                {
                    foreach (var eRaw in bench)
                    {
                        var e = eRaw as Dictionary<string, object>;
                        var uid = e != null ? G(e, "uid") : null;
                        if (uid == null) continue;
                        var u = b.allyUnits.FirstOrDefault(x => Equals(x.uid, uid));
                        if (u != null && !ContentSupport.OnField(u)) ApplyRespawnCut(b, u, cut);
                        else if (u != null) PushPendingCut(u, cut);
                        else QueueBenchCut(b, uid, cut);
                    }
                }
            }
        }

        /// <summary>“换上场”：从整备区换一名带指定盟约的棋子到己方棋盘最右下的空格。</summary>
        static Unit SummonFromBench(Battle b, GarrisonsBattle.GarrisonInst it)
        {
            var ps = b.GetPlayer(it.unit.ownerId);
            if (ps == null) return null;
            // 0.4 regulation.js：只认战斗输入的整备区（`ps.input.bench`），没有就不再换人。
            var benchIn = ps.input != null && ps.input.TryGetValue("bench", out var braw) ? braw as List<object> : null;
            if (benchIn == null || benchIn.Count == 0) return null;
            var need = Ids(G(it.bbStr, "switch_bond_id"));
            Dictionary<string, object> best = null;
            foreach (var eRaw in benchIn)
            {
                var e = eRaw as Dictionary<string, object>;
                if (e == null || !Equals(G(e, "kind"), "chess")) continue;
                var bonds = G(e, "bonds") as List<object>;
                if (need.Count > 0 && (bonds == null || !need.All(x => bonds.Contains(x)))) continue;
                var uid = G(e, "uid");
                if (uid != null && b.allyUnits.Any(u => Equals(u.uid, uid))) continue;
                if (best == null || Num(G(e, "idx")) > Num(G(best, "idx"))) best = e;
            }
            if (best == null) return null;
            var tile = SummonTile(b, ps, G(best, "chessId") as string);
            if (tile == null) return null;
            var inp = new Dictionary<string, object>(best, StringComparer.Ordinal)
            {
                ["row"] = (double)tile.Value.r,
                ["col"] = (double)tile.Value.c,
                ["abs"] = true,
            };
            var u = b.CreateAllyFromInput(ps, inp);
            if (u == null) return null;
            // 整备区里排着的重生削减，换上场后转给新单位。
            var bench = BenchCuts(b);
            string uidKey = Convert.ToString(u.uid, CultureInfo.InvariantCulture);
            if (bench.TryGetValue(uidKey, out var pending))
            {
                if (u.mem != null)
                {
                    if (!u.mem.TryGetValue("respawnCut", out var raw) || !(raw is List<(bool ratio, double value)> list))
                    {
                        list = new List<(bool ratio, double value)>();
                        u.mem["respawnCut"] = list;
                    }
                    list.AddRange(pending);
                }
                bench.Remove(uidKey);
            }
            b.SetupUnit(u, null);
            GarrisonsBattle.InstallLate(b, u);
            if (!b.Deploy(u, new DeployOpts { initial = false }))
            {
                u.removed = true;
                return null;
            }
            return u;
        }

        /// <summary>己方棋盘最右列、同列更高行的可站立空格（与上游 summonTile 一致）。</summary>
        static (int r, int c)? SummonTile(Battle b, PlayerState ps, string chessId)
        {
            var rec = b.data?.GetChess(chessId);
            bool ranged = Convert.ToString(G(rec, "position"), CultureInfo.InvariantCulture) == "RANGED";
            (int r, int c)? best = null;
            for (int r = 0; r < Constants.ROWS; r++)
                for (int c = 0; c < Constants.COLS; c++)
                {
                    if (!b.OnOwnBoard(ps, r, c)) continue;
                    if (!b.grid.InRect(r, c) || !b.grid.CanStand(r, c, ranged)) continue;
                    if (b.UnitAt(r, c) != null) continue;
                    if (b.DownOn(r, c) != null) continue;
                    if (b.IsReservedTile(r, c)) continue;
                    if (best == null || c > best.Value.c || (c == best.Value.c && r > best.Value.r)) best = (r, c);
                }
            return best;
        }

        // -------------------------------------------------------------------------------------------------------------
        // 安装器

        /// <summary>战斗开始时提高范围内友方 IN_BATTLE 特质的层数上限。</summary>
        static void BondStackMax(Battle b, List<GarrisonsBattle.GarrisonInst> list)
        {
            void Run()
            {
                foreach (var it in list) if (!it.payload) ApplyStackMax(b, it);
            }
            OnBattleStart(b, Run);
        }

        static void ApplyStackMax(Battle b, GarrisonsBattle.GarrisonInst it)
        {
            if (it.stackApplied) return;
            it.stackApplied = true;
            bool global = ScopeMode(it) == "global";
            var keys = global ? null : RangeKeySet(it);
            var need = Ids(G(it.bbStr, "filter_bond_ids"));
            bool bySelf = Num(G(it.bb, "filter_bond_by_self")) == 1;
            var mine = new HashSet<string>(ContentSupport.UnitBonds(b, it.unit), StringComparer.Ordinal);
            bool flat = it.bb != null && it.bb.ContainsKey("max_add");
            bool factor = it.bb != null && it.bb.ContainsKey("max_factor");
            foreach (var t in b.allyUnits)
            {
                if (!ContentSupport.IsOp(t) || !Equals(t.ownerId, it.unit.ownerId) || !ContentSupport.OnField(t)) continue;
                if (bySelf && ReferenceEquals(t, it.unit)) continue;
                var tb = ContentSupport.UnitBonds(b, t);
                if (bySelf && !tb.Any(x => mine.Contains(x))) continue;
                if (need.Count > 0 && !need.All(x => tb.Contains(x))) continue;
                if (!global && !ContentSupport.OnKeys(t, keys)) continue;
                foreach (var inst in GarrisonsBattle.AllInstances(b))
                {
                    if (!ReferenceEquals(inst.unit, t)) continue;
                    if (double.IsNaN(inst.cap) || double.IsInfinity(inst.cap)) continue;
                    if (flat) inst.cap += Num(G(it.bb, "max_add"));
                    else if (factor) inst.cap = Math.Floor(inst.cap * (1 + Num(G(it.bb, "max_factor"))));
                }
            }
        }

        /// <summary>阵亡时从手牌换人（手牌不可用），并给自身及换上的干员授予层数。</summary>
        static void SwitchCharInHandTrigger(Battle b, List<GarrisonsBattle.GarrisonInst> list)
        {
            var live = list.Where(it => !it.payload).ToList();
            if (live.Count == 0) return;
            b.On("death", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                if (Convert.ToString(G(c, "reason")) != "killed") return;
                var unit = G(c, "unit") as Unit;
                foreach (var it in live) if (ReferenceEquals(it.unit, unit)) SummonFromBench(b, it);
            }, 0);
        }

        static void SwitchHandTriggerGar(Battle b, List<GarrisonsBattle.GarrisonInst> list)
        {
            b.On("death", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                if (Convert.ToString(G(c, "reason")) != "killed") return;
                var unit = G(c, "unit") as Unit;
                foreach (var it in list)
                {
                    if (!ReferenceEquals(it.unit, unit) || it.payload) continue;
                    var summoned = SummonFromBench(b, it) as Unit;
                    GrantSwitchLayers(b, it, it.unit);
                    GrantSwitchLayers(b, it, summoned);
                }
            }, 0);
        }

        static void GrantSwitchLayers(Battle b, GarrisonsBattle.GarrisonInst it, Unit unit)
        {
            if (unit == null) return;
            var bonds = ContentSupport.UnitBonds(b, unit).Where(x => ContentSupport.BondActive(b, unit.ownerId, x)).ToList();
            GainLike(b, it, bonds, it.unit, "gar:" + it.gid + ":" + unit.id);
        }

        /// <summary>按激活盟约层数给范围内干员刷新光环属性（层数档变化时重算并替换）。</summary>
        static void AttrByBondInRange(Battle b, List<GarrisonsBattle.GarrisonInst> list)
        {
            void Run()
            {
                foreach (var it in list) RefreshAura(b, it);
            }
            OnBattleStart(b, Run);
            b.On("layerGain", (_, __) => Run(), 0);
        }

        static void RefreshAura(Battle b, GarrisonsBattle.GarrisonInst it)
        {
            double steps = BondSteps(b, it);
            if (steps == it.k && it.auraReady) return;
            it.k = steps;
            it.auraReady = true;
            var prev = it.aura ?? new HashSet<Unit>();
            var now = new HashSet<Unit>();
            string key = "gar:" + it.gid + ":aura";
            if (steps > 0)
            {
                var mods = new Dictionary<string, object>(StringComparer.Ordinal);
                double aspd = Num(G(it.bb, "attack_speed_base"));
                if (aspd != 0) mods["aspd"] = aspd * steps;
                double atk = Num(G(it.bb, "atk_base"));
                if (atk != 0) foreach (var kv in ContentSupport.DirectMods(atk * steps)) mods[kv.Key] = kv.Value;
                double duration = Num(G(it.bb, "attr_duration"));
                foreach (var t in AllyOpsInRange(b, it))
                {
                    now.Add(t);
                    b.AddBuff(t, KitShared.M("key", key, "duration", duration, "refresh", "replace", "mods", mods));
                }
            }
            foreach (var t in prev) if (!now.Contains(t)) b.RemoveBuff(t, key);
            it.aura = now;
        }

        static bool ProbPasses(Battle b, GarrisonsBattle.GarrisonInst it)
        {
            // garrison_prob_key 1 且没有 prob 字段视为必定触发，不消耗随机数。
            if (it.bb == null || !it.bb.ContainsKey("prob")) return true;
            return b.Rng() < Num(G(it.bb, "prob"), 1);
        }

        static void FireRow(Battle b, GarrisonsBattle.GarrisonInst it)
        {
            if (Convert.ToString(G(it.bbStr, "garrison_type")) == "garrison_trigger_buff") RunChild(b, it);
            else GainLike(b, it);
        }

        static void OnBattleStart(Battle b, Action fn)
        {
            b.On("battleStart", (_, __) => fn(), 0);
            if (b.started) fn();
        }

        /// <summary>战斗开始时：trigger_buff 运行子特质；bond_add_as_tmp 则加临时层数。</summary>
        static void BattleStartEvent(Battle b, List<GarrisonsBattle.GarrisonInst> list)
        {
            OnBattleStart(b, () =>
            {
                foreach (var it in list) RunBattleStart(b, it);
            });
        }

        static void RunBattleStart(Battle b, GarrisonsBattle.GarrisonInst it)
        {
            if (it.payload) return;
            if (Convert.ToString(G(it.bbStr, "garrison_type")) == "garrison_trigger_buff") { RunChild(b, it); return; }
            if (Num(G(it.bb, "bond_add_as_tmp")) != 1) return;
            double n = GarrisonsBattle.AmountFor(b, it);
            if (!(n > 0)) return;
            foreach (var bond in GarrisonsBattle.TargetBondsFor(b, it))
            {
                if (!ContentSupport.BondActive(b, it.unit.ownerId, bond)) continue;
                BondsRegulation.AddTempLayers(b, it.unit.ownerId, bond, n);
            }
        }

        /// <summary>范围内有干员部署时触发。</summary>
        static void OnStartInRange(Battle b, List<GarrisonsBattle.GarrisonInst> list)
        {
            b.On("deploy", (ctx, _) =>
            {
                var unit = G((Dictionary<string, object>)ctx, "unit") as Unit;
                if (unit == null || unit.kind != "op") return;
                foreach (var it in list)
                {
                    if (it.payload || !Equals(unit.ownerId, it.unit.ownerId)) continue;
                    if (!InGarrisonRange(b, it, unit)) continue;
                    FireRow(b, it);
                }
            }, 0);
        }

        /// <summary>范围内击杀 N 个敌人时触发。</summary>
        static void EnemyKilledInRange(Battle b, List<GarrisonsBattle.GarrisonInst> list)
        {
            b.On("kill", (ctx, _) =>
            {
                var victim = G((Dictionary<string, object>)ctx, "victim") as Unit;
                if (victim == null || victim.side != "enemy") return;
                foreach (var it in list)
                {
                    if (it.payload || !ContentSupport.OnField(it.unit)) continue;
                    if (!InGarrisonRange(b, it, victim)) continue;
                    it.cnt++;
                    if (it.cnt % Math.Max(1, Num(G(it.bb, "kill_count"), 1)) != 0) continue;
                    FireRow(b, it);
                }
            }, 0);
        }

        /// <summary>范围内敌人元素爆发（EP 击破）时触发。</summary>
        static void EnemyEpBreakInRange(Battle b, List<GarrisonsBattle.GarrisonInst> list)
        {
            b.On("elementBurst", (ctx, _) =>
            {
                var target = (ctx as ElementBurstCtx)?.target;
                if (target == null || target.side != "enemy") return;
                foreach (var it in list)
                {
                    if (it.payload || !ContentSupport.OnField(it.unit)) continue;
                    if (!InGarrisonRange(b, it, target)) continue;
                    if (!ProbPasses(b, it)) continue;
                    FireRow(b, it);
                }
            }, 0);
        }
    }
}
