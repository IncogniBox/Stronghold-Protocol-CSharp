// Stronghold.Sim / Content/GarrisonsBattle.cs
//
// 逐行移植自原工程 server/sim/content/garrisons/battle.js（IN_BATTLE 特质的战斗侧）。
//   ADD_BOND 授予 / 层数事件（技能开始、击杀、死亡、消耗弹药、进入冻结、部署、进入沉睡或晕眩）/
//   act1autochess_gar_event_addition_cnt（魔王）/ 属性与「每叠加 N 层」读取器 / 命中修正（弱点伤害）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class GarrisonsBattle
    {
        static object G(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);
        static bool Fin(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        static List<string> Ids(object s)
            => Convert.ToString(s, System.Globalization.CultureInfo.InvariantCulture) is string str
                ? str.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList()
                : new List<string>();

        static readonly Dictionary<string, string> AB_FLAG_STATUS = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["16"] = "freeze",
        };

        /// <summary>单位携带的 IN_BATTLE 特质 id（raw.garrisonIds / garrisonIds）。</summary>
        public static List<object> GarrisonIdsOf(Unit u)
        {
            var list = (G(O(u?.def, "raw"), "garrisonIds") ?? G(u?.def, "garrisonIds")) as List<object>;
            return list ?? new List<object>();
        }

        // -------------------------------------------------------------------------------------------------------------
        // 状态

        public sealed class GarrisonInst
        {
            public Unit unit;
            public Dictionary<string, object> g;
            public string gid;
            public string key;
            public Dictionary<string, object> bb;
            public Dictionary<string, object> bbStr;
            public GarrisonInst grantedBy;
            public double cap;
            public string capKey;
            public double cnt;
            public double k = -1;
            public double? wholeUsed;
            public bool allies;
            public bool doll;
            public HashSet<long> seen;
            public bool stackApplied;
            public bool payload;
            public HashSet<Unit> aura;
            public bool auraReady;
            public List<string> bonds;
        }

        public sealed class GarrisonAmplifier
        {
            public Unit unit;
            public Dictionary<string, object> bb;
            public Dictionary<int, double> usedBy = new Dictionary<int, double>();
            public Action<Battle, GarrisonInst, Unit> onAmp;
        }

        sealed class GarrisonRuntime
        {
            public List<GarrisonInst> all = new List<GarrisonInst>();
            public Dictionary<Unit, HashSet<string>> owned = new Dictionary<Unit, HashSet<string>>();
            public List<GarrisonAmplifier> amplifiers = new List<GarrisonAmplifier>();
            public bool dispatched;
        }

        static GarrisonRuntime Rt(Battle b)
            => ContentSupport.BattleStore(b, "garrisons:battle", () => new GarrisonRuntime()) as GarrisonRuntime;

        /// <summary>本场「阿米娅 额外触发」放大器列表（mod 用）。</summary>
        public static List<GarrisonAmplifier> Amplifiers(Battle b) => Rt(b).amplifiers;

        static GarrisonInst Add(Battle b, GarrisonRuntime rt, Unit unit, Dictionary<string, object> g, GarrisonInst grantedBy = null)
        {
            string gid = Convert.ToString(G(g, "garrisonId"), System.Globalization.CultureInfo.InvariantCulture);
            if (gid == null) return null;
            if (!rt.owned.TryGetValue(unit, out var set)) { set = new HashSet<string>(StringComparer.Ordinal); rt.owned[unit] = set; }
            if (set.Contains(gid)) return null;
            set.Add(gid);
            var bb = O(g, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            double capN = Num(G(bb, "max_add_count_per_battle"), 0);
            var it = new GarrisonInst
            {
                unit = unit, g = g, gid = gid,
                key = Convert.ToString(G(g, "effectKey"), System.Globalization.CultureInfo.InvariantCulture),
                bb = bb,
                bbStr = O(g, "bbStr") ?? new Dictionary<string, object>(StringComparer.Ordinal),
                grantedBy = grantedBy,
                cap = capN > 0 ? capN + unit.commandLayerCapBonus : double.PositiveInfinity,
                capKey = "gar:" + gid + ":" + unit.id,
            };
            rt.all.Add(it);
            return it;
        }

        public static void Install(Battle b)
        {
            if (b == null) return;
            var rt = Rt(b);
            if (rt.dispatched) return;
            foreach (var u in b.allyUnits)
            {
                if (!ContentSupport.IsOp(u)) continue;
                foreach (var gidObj in GarrisonIdsOf(u))
                {
                    string gid = Convert.ToString(gidObj, System.Globalization.CultureInfo.InvariantCulture);
                    var g = ContentSupport.GarrisonRecord(b, gid);
                    if (g != null && Convert.ToString(G(g, "eventType")) == "IN_BATTLE") Add(b, rt, u, g);
                }
            }
            if (rt.all.Count == 0) return;
            rt.dispatched = true;

            var grants = new List<GarrisonInst>();
            foreach (var it in rt.all.ToList())
            {
                if (it.key != "ADD_BOND") continue;
                string giveId = Convert.ToString(G(it.bbStr, "give_garrison_id"));
                var g2 = ContentSupport.GarrisonRecord(b, giveId);
                if (g2 == null || Convert.ToString(G(g2, "eventType")) != "IN_BATTLE") continue;
                foreach (var t in GrantTargets(b, it))
                {
                    var got = Add(b, rt, t, g2, it);
                    if (got != null) grants.Add(got);
                }
            }

            MarkPayloads(rt.all);
            Dispatch(b, rt, rt.all);

            if (grants.Count > 0)
            {
                b.On("battleStart", (_, __) =>
                {
                    foreach (var it in grants)
                        ContentSupport.FxOn(b, "garrisonGrant", it.unit, "gar:" + it.grantedBy.gid, it.gid,
                            KitShared.M("from", (double)it.grantedBy.unit.id));
                });
            }
        }

        /// <summary>战斗内动态注册的 IN_BATTLE 特质（工坊包：莱伊「复制身前干员的战斗中类效果」）。</summary>
        public static GarrisonInst RbAddGarrison(Battle b, Unit unit, Dictionary<string, object> g)
        {
            var rt = Rt(b);
            var it = Add(b, rt, unit, g);
            if (it != null)
            {
                MarkPayloads(rt.all);
                Dispatch(b, rt, new List<GarrisonInst> { it });
            }
            return it;
        }

        /// <summary>开场后才加入的干员（手牌换人等）：补装其 IN_BATTLE 特质，不含 ADD_BOND 授予。</summary>
        public static void InstallLate(Battle b, Unit unit)
        {
            if (b == null || !ContentSupport.IsOp(unit)) return;
            var rt = Rt(b);
            var fresh = new List<GarrisonInst>();
            foreach (var gidObj in GarrisonIdsOf(unit))
            {
                string gid = Convert.ToString(gidObj, System.Globalization.CultureInfo.InvariantCulture);
                var g = ContentSupport.GarrisonRecord(b, gid);
                if (g == null || Convert.ToString(G(g, "eventType")) != "IN_BATTLE") continue;
                var it = Add(b, rt, unit, g);
                if (it != null) fresh.Add(it);
            }
            if (fresh.Count == 0) return;
            MarkPayloads(rt.all);
            Dispatch(b, rt, fresh);
        }

        /// <summary>
        /// 父特质的 garrison_trigger_buff 指向的子特质、以及只有 garrison_event_key 的行都是 payload，自己不触发。
        /// </summary>
        static void MarkPayloads(List<GarrisonInst> list)
        {
            var byUnit = new Dictionary<Unit, List<GarrisonInst>>();
            foreach (var it in list)
            {
                if (it?.unit == null) continue;
                if (!byUnit.TryGetValue(it.unit, out var group)) { group = new List<GarrisonInst>(); byUnit[it.unit] = group; }
                group.Add(it);
            }
            foreach (var group in byUnit.Values)
            {
                var childIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (var it in group)
                {
                    if (Convert.ToString(G(it.bbStr, "garrison_type")) == "garrison_trigger_buff")
                    {
                        string child = Convert.ToString(G(it.bbStr, "garrison_trigger_buff_garrison_key"));
                        if (!string.IsNullOrEmpty(child)) childIds.Add(child);
                    }
                }
                foreach (var it in group)
                {
                    if (childIds.Contains(it.gid)) it.payload = true;
                    else if (G(it.bbStr, "garrison_event_key") != null && G(it.bbStr, "garrison_type") == null) it.payload = true;
                }
            }
        }

        static void Dispatch(Battle b, GarrisonRuntime rt, List<GarrisonInst> list)
        {
            var by = new Dictionary<string, List<GarrisonInst>>(StringComparer.Ordinal);
            foreach (var it in list)
            {
                if (it.key == null) continue;
                if (!by.TryGetValue(it.key, out var arr)) { arr = new List<GarrisonInst>(); by[it.key] = arr; }
                arr.Add(it);
            }
            foreach (var kv in by)
            {
                if (INSTALLERS.TryGetValue(kv.Key, out var inst)) inst(b, kv.Value);
                else if (EXTRA_INSTALLERS.TryGetValue(kv.Key, out var extra)) extra(b, kv.Value);
            }
            InstallHitMods(b, by);
            InstallReaders(b, by);
        }

        // -------------------------------------------------------------------------------------------------------------
        // ADD_BOND 目标（部署前：按初始格）

        static List<Unit> OpsOf(Battle b, object pid)
            => b.allyUnits.Where(u => ContentSupport.IsOp(u) && Equals(u.ownerId, pid) && !u.removed).ToList();

        static Unit OpAtHome(Battle b, object pid, int r, int c)
            => b.allyUnits.FirstOrDefault(u => ContentSupport.IsOp(u) && Equals(u.ownerId, pid) && !u.removed
                                               && u.homeR == r && u.homeC == c);

        public static List<Unit> GrantTargets(Battle b, GarrisonInst it)
        {
            var u = it.unit;
            string desc = Convert.ToString(G(it.g, "desc")) ?? "";
            string need = G(it.bbStr, "check_bond_id") as string;
            bool Ok(Unit t) => t != null && (need == null || ContentSupport.IsMember(b, t, need));
            Unit Front()
            {
                var f = Dir.FrontOf(u.homeR, u.homeC, u.dir);
                return OpAtHome(b, u.ownerId, f.r, f.c);
            }
            if (desc.Contains("所有")) return OpsOf(b, u.ownerId).Where(Ok).ToList();
            if (desc.Contains("同一行最右边"))
            {
                Unit best = null;
                foreach (var t in OpsOf(b, u.ownerId))
                {
                    if (t.homeR != u.homeR) continue;
                    // 「最右边」按玩家自己的棋盘位置（镜像终局战从左侧数）
                    int Col(Unit x) => (x.player as PlayerState)?.mirror == true ? -x.homeC : x.homeC;
                    if (best == null || Col(t) > Col(best)) best = t;
                }
                return Ok(best) ? new List<Unit> { best } : new List<Unit>();
            }
            var outp = new List<Unit>();
            if (desc.Contains("自身和身前") && Ok(u)) outp.Add(u);
            var f2 = Front();
            if (Ok(f2)) outp.Add(f2);
            return outp;
        }

        // -------------------------------------------------------------------------------------------------------------
        // 层数增益

        static List<string> TargetBonds(Battle b, GarrisonInst it)
        {
            var u = it.unit;
            switch (G(it.bbStr, "bond_type") as string)
            {
                case "bond_self":
                    return ContentSupport.UnitBonds(b, u).Where(x => ContentSupport.BondActive(b, u.ownerId, x)).ToList();
                case "bond_actived_maxstack":
                {
                    var top = ContentSupport.TopActiveBond(b, u.ownerId);
                    return top != null ? new List<string> { top } : new List<string>();
                }
                default:
                    return Ids(G(it.bbStr, "bond_id"));
            }
        }

        static double AmountOf(Battle b, GarrisonInst it)
        {
            var bb = it.bb;
            switch (G(it.bbStr, "bond_add_type") as string)
            {
                case "by_charcount_samerow":
                    return ContentSupport.RowMates(b, it.unit).Count * Num(G(bb, "bond_add_count_multi"), Num(G(bb, "bond_add_count"), 1));
                case "by_charlevel":
                    return ContentSupport.TierOf(it.unit) * Num(G(bb, "bond_add_count"), 1);
                default:
                    return Num(G(bb, "bond_add_count"), 0);
            }
        }

        static bool ConditionMet(Battle b, GarrisonInst it)
        {
            string ck = G(it.bbStr, "conditionkey") as string;
            double need = Num(G(it.bb, "check_count"), 0);
            if (ck == "character_same_row") return ContentSupport.RowMates(b, it.unit).Count >= need;
            if (ck == "character_same_col")
            {
                int n = 0;
                foreach (var a in b.allyUnits)
                    if (ContentSupport.IsOp(a) && Equals(a.ownerId, it.unit.ownerId)
                        && ContentSupport.OnField(a) && a.tileC == it.unit.tileC) n++;
                return n >= need;
            }
            return true;
        }

        /// <summary>触发一次层数增益（不含阿米娅放大器链）。返回加的层数。</summary>
        static double FireGainRaw(Battle b, GarrisonInst it)
        {
            if (!ConditionMet(b, it)) return 0;
            var bonds = TargetBonds(b, it);
            if (bonds.Count == 0) return 0;
            double n = AmountOf(b, it);
            // bond_actived_maxstack：上限是整个实例本场的（塑心 garrison_90，至多 10 层）
            bool whole = (G(it.bbStr, "bond_type") as string) == "bond_actived_maxstack" && Fin(it.cap);
            if (whole)
            {
                n = Math.Min(Math.Floor(n), Math.Max(0, Math.Floor(it.cap) - (it.wholeUsed ?? 0)));
                if (!(n > 0)) return 0;
            }
            double added = ContentSupport.GainLayers(b, new ContentSupport.GainLayersOpts
            {
                playerId = it.unit.ownerId, bonds = bonds.Cast<object>().ToList(), n = n,
                requireActive = true, source = it.unit, reason = "garrison",
                cap = whole ? double.PositiveInfinity : it.cap,
                capKey = whole ? null : it.capKey,
            });
            if (whole && added > 0) it.wholeUsed = (it.wholeUsed ?? 0) + n;
            if (added > 0) ContentSupport.FxOn(b, "garrison", it.unit, "gar:" + it.gid, it.key, KitShared.M("n", added));
            return added;
        }

        /// <summary>触发一次层数增益（含放大器链）。</summary>
        public static double FireGain(Battle b, GarrisonInst it)
        {
            double added = FireGainRaw(b, it);
            if (!(added > 0)) return added;
            var amps = Rt(b).amplifiers;
            if (amps == null || amps.Count == 0) return added;
            var src = it.unit;
            foreach (var amp in amps.ToList())
            {
                var a = amp.unit;
                if (a == null || a == src || !Equals(a.ownerId, src.ownerId) || !ContentSupport.OnField(a)) continue;
                try
                {
                    double used = amp.usedBy.TryGetValue(src.id, out var uv) ? uv : 0;                    if (Num(G(amp.bb, "max_count"), 0) > 0 && used >= Num(G(amp.bb, "max_count"))) continue;
                    double n = Math.Max(1, Num(G(amp.bb, "extra_trigger"), 1));
                    for (int j = 0; j < n; j++) FireGainRaw(b, it);
                    amp.usedBy[src.id] = used + n;
                    amp.onAmp?.Invoke(b, it, src);
                }
                catch (Exception e) { b.HandlerError("garrison:amp", src, e); }
            }
            return added;
        }

        /// <summary>本场全部 IN_BATTLE 实例。</summary>
        public static List<GarrisonInst> AllInstances(Battle b) => Rt(b).all;

        /// <summary>实例单次获得的层数（规程 / 工坊包用）。</summary>
        public static double AmountFor(Battle b, GarrisonInst it) => AmountOf(b, it);

        /// <summary>实例层数增益的目标盟约。</summary>
        public static List<string> TargetBondsFor(Battle b, GarrisonInst it) => TargetBonds(b, it);

        public static Dictionary<Unit, List<GarrisonInst>> ByUnit(List<GarrisonInst> list)
        {
            var m = new Dictionary<Unit, List<GarrisonInst>>();
            foreach (var it in list)
            {
                if (!m.TryGetValue(it.unit, out var a)) { a = new List<GarrisonInst>(); m[it.unit] = a; }
                a.Add(it);
            }
            return m;
        }

        static bool IsFrontOf(Unit holder, Unit u)
        {
            if (u == null || u == holder || !Equals(u.ownerId, holder.ownerId) || !ContentSupport.OnField(u)) return false;
            var f = Dir.FrontOf(holder.tileR, holder.tileC, holder.dir);
            return u.tileR == f.r && u.tileC == f.c;
        }

        static bool SourceInFront(Unit holder, Unit u, object tile)
        {
            if (u == null || u == holder || !Equals(u.ownerId, holder.ownerId) || !ContentSupport.IsOp(u) || !(tile is List<object> t)) return false;
            var f = Dir.FrontOf(holder.tileR, holder.tileC, holder.dir);
            return Num(t.ElementAtOrDefault(0)) == f.r && Num(t.ElementAtOrDefault(1)) == f.c;
        }

        static bool AmmoScope(GarrisonInst it, Unit u)
        {
            var h = it.unit;
            switch (G(it.bbStr, "range_id") as string)
            {
                case "1-1": return ContentSupport.OnField(h) && IsFrontOf(h, u);
                case "x-5":
                    return u == h || (ContentSupport.OnField(h) && ContentSupport.OnField(u)
                        && Equals(u.ownerId, h.ownerId) && ContentSupport.IsOp(u)
                        && Math.Abs(u.tileR - h.tileR) + Math.Abs(u.tileC - h.tileC) == 1);
                default: return u == h;
            }
        }

        static readonly Dictionary<string, Action<Battle, List<GarrisonInst>>> INSTALLERS =
            new Dictionary<string, Action<Battle, List<GarrisonInst>>>(StringComparer.Ordinal)
            {
                ["act1autochess_gar_event_useskill"] = (b, list) =>
                {
                    var m = ByUnit(list);
                    b.On("skillStart", (c, _) =>
                    {
                        if (G(c, "unit") is Unit unit && m.TryGetValue(unit, out var arr))
                            foreach (var it in arr) FireGain(b, it);
                    });
                },
                ["act1autochess_gar_event_selfkillenemy"] = (b, list) =>
                {
                    var m = ByUnit(list);
                    foreach (var it in list) it.allies = Regex.IsMatch(Convert.ToString(G(it.g, "desc")) ?? "", "我方干员");
                    b.On("kill", (c, _) =>
                    {
                        var killer = G(c, "killer") as Unit;
                        var victim = G(c, "victim") as Unit;
                        if (killer == null || victim == null || !m.TryGetValue(killer, out var arr)) return;
                        foreach (var it in arr)
                        {
                            if (!(victim.side == "enemy" || (it.allies && victim.side == "ally" && victim.kind == "op"))) continue;
                            it.cnt++;
                            if (it.cnt % Math.Max(1, Num(G(it.bb, "check_cnt"), 1)) == 0) FireGain(b, it);
                        }
                    });
                },
                ["act1autochess_gar_event_selfdead"] = (b, list) =>
                {
                    var m = ByUnit(list);
                    b.On("death", (c, _) =>
                    {
                        if (Convert.ToString(G(c, "reason")) != "killed") return;
                        if (G(c, "unit") is Unit unit && m.TryGetValue(unit, out var arr))
                            foreach (var it in arr) FireGain(b, it);
                    });
                    var swaps = list.Where(it => Regex.IsMatch(Convert.ToString(G(it.g, "desc")) ?? "", "替身")).ToList();
                    if (swaps.Count == 0) return;
                    foreach (var it in swaps) it.doll = false;
                    b.On("tick", (_, __) =>
                    {
                        foreach (var it in swaps)
                        {
                            var u = it.unit;
                            bool doll = u.trait != null && Json.Truthy(G(u.trait, "doll"));
                            if (doll == it.doll) continue;
                            it.doll = doll;
                            if (u.alive && u.deployed) FireGain(b, it);
                        }
                    });
                },
                ["act1autochess_gar_event_consume_ammo"] = (b, list) =>
                {
                    b.On("ammoUsed", (c, _) =>
                    {
                        if (!(G(c, "unit") is Unit unit)) return;
                        foreach (var it in list)
                        {
                            if (!AmmoScope(it, unit)) continue;
                            it.cnt++;
                            if (it.cnt % Math.Max(1, Num(G(it.bb, "consume_count"), 1)) == 0) FireGain(b, it);
                        }
                    });
                },
                ["act1autochess_gar_event_enemy_abflag_inrange"] = (b, list) =>
                {
                    var watched = new HashSet<string>(list.Select(it => AbFlag(it.bb)),
                        StringComparer.Ordinal);
                    // 「进入冻结时」：只有新的进入（ctx.entered）
                    b.On("statusApplied", (c, _) =>
                    {
                        var target = G(c, "target") as Unit;
                        string status = Convert.ToString(G(c, "status"));
                        if (target == null || !watched.Contains(status) || !Json.Truthy(G(c, "entered")) || target.side != "enemy") return;
                        foreach (var it in list)
                        {
                            if (status != AbFlag(it.bb)) continue;
                            if (!ContentSupport.OnField(it.unit) || !ContentSupport.InRange(it.unit, target)) continue;
                            if (b.Rng() < Num(G(it.bb, "prob"), 1)) FireGain(b, it);
                        }
                    });
                },
                ["act2autochess_gar_event_onstart"] = (b, list) =>
                {
                    var m = ByUnit(list);
                    b.On("deploy", (c, _) =>
                    {
                        if (G(c, "unit") is Unit unit && m.TryGetValue(unit, out var arr))
                            foreach (var it in arr) FireGain(b, it);
                    });
                    // 远牙：授予的特质在本体 / 替身切换时也触发
                    var farTooth = ByUnit(list.Where(it => it.gid == "garrison_108_a" || it.gid == "garrison_108_b").ToList());
                    if (farTooth.Count > 0)
                        b.On("dollSwap", (c, _) =>
                        {
                            if (G(c, "unit") is Unit unit && farTooth.TryGetValue(unit, out var arr))
                                foreach (var it in arr) FireGain(b, it);
                        });
                },
                ["act2autochess_gar_event_allyenemy_sleepstun_inrange"] = (b, list) =>
                {
                    b.On("statusApplied", (c, _) =>
                    {
                        var target = G(c, "target") as Unit;
                        string status = Convert.ToString(G(c, "status"));
                        if (target == null || (status != "sleep" && status != "stun") || !Json.Truthy(G(c, "entered"))) return;
                        if (!(target.side == "enemy" || (target.side == "ally" && target.kind == "op"))) return;
                        foreach (var it in list)
                        {
                            if (!ContentSupport.OnField(it.unit)) continue;
                            bool hasRid = G(it.bbStr, "range_id") is string rid && rid.Length > 0;
                            bool allInRange = Convert.ToString(G(it.bbStr, "bond_type")) == "bond_allinrange";
                            if (hasRid || allInRange)
                            {
                                if (!GarrisonsRegulation.InRange(b, it, target)) continue;
                                if (allInRange) GarrisonsRegulation.GrantBondRange(b, it);
                                else FireGain(b, it);
                            }
                            else if (ContentSupport.InRange(it.unit, target)) FireGain(b, it);
                        }
                    });
                },
                ["act1autochess_gar_event_addition_cnt"] = (b, list) =>
                {
                    b.On("layerGain", (c, _) =>
                    {
                        var ctx = (Dictionary<string, object>)c;
                        if (Convert.ToString(G(ctx, "reason")) != "garrison" || G(ctx, "source") == null) return;
                        var source = G(ctx, "source") as Unit;
                        foreach (var it in list)
                        {
                            var h = it.unit;
                            if (!Equals(h.ownerId, G(ctx, "playerId")) || !ContentSupport.OnField(h)) continue;
                            string rid = G(it.bbStr, "range_id") as string;
                            if (rid != null && rid != "1-1") continue;
                            if (SourceInFront(h, source, G(ctx, "tile")))
                                ctx["n"] = Num(G(ctx, "n")) + Num(G(it.bb, "extra_cnt"), 0);
                        }
                    });
                },
                ["GAIN_BUFF"] = (b, list) =>
                {
                    foreach (var it in list)
                    {
                        var mods = new Dictionary<string, object>(StringComparer.Ordinal);
                        if (Num(G(it.bb, "atk"), 0) > 0) mods["atkMul"] = Num(G(it.bb, "atk"));
                        if (Num(G(it.bb, "max_hp"), 0) > 0) mods["hpMul"] = Num(G(it.bb, "max_hp"));
                        if (Num(G(it.bb, "def"), 0) > 0) mods["defMul"] = Num(G(it.bb, "def"));
                        ContentSupport.PassiveBuff(b, it.unit, "gar:" + it.gid, mods);
                    }
                },
                ["attr_common_global_buff"] = (b, list) =>
                {
                    foreach (var it in list)
                    {
                        var mods = new Dictionary<string, object>(StringComparer.Ordinal);
                        if (Num(G(it.bb, "sp_recovery_per_sec"), 0) != 0) mods["spRecoveryFlat"] = Num(G(it.bb, "sp_recovery_per_sec"));
                        var dm = ContentSupport.DirectMods(Num(G(it.bb, "atk"), 0), 0, Num(G(it.bb, "max_hp"), 0));
                        foreach (var kv in dm) mods[kv.Key] = kv.Value;
                        if (Num(G(it.bb, "attack_speed"), 0) != 0) mods["aspd"] = Num(G(it.bb, "attack_speed"));
                        ContentSupport.PassiveBuff(b, it.unit, "gar:" + it.gid, mods);
                    }
                },
                ["ADD_BOND"] = (_, __) => { },
                ["NONE"] = (_, __) => { },
            };

        static string AbFlag(Dictionary<string, object> bb)
        {
            string k = Convert.ToString(Num(G(bb, "check_ab_flag"), 16), System.Globalization.CultureInfo.InvariantCulture);
            return AB_FLAG_STATUS.TryGetValue(k, out var s) ? s : "freeze";
        }

        static readonly Dictionary<string, Action<Battle, List<GarrisonInst>>> EXTRA_INSTALLERS =
            new Dictionary<string, Action<Battle, List<GarrisonInst>>>(StringComparer.Ordinal);

        static GarrisonsBattle()
        {
            GarrisonsRegulation.Register();
        }

        /// <summary>注册一个内容包 / mod 的战斗侧特质安装器（同 key 的官方安装器优先）。</summary>
        public static void RegisterGarrisonInstaller(string effectKey, Action<Battle, List<GarrisonInst>> fn)
        {
            if (fn != null && !EXTRA_INSTALLERS.ContainsKey(effectKey) && !INSTALLERS.ContainsKey(effectKey))
                EXTRA_INSTALLERS[effectKey] = fn;
        }

        // -------------------------------------------------------------------------------------------------------------
        // 「每叠加 N 层」读取器

        static readonly HashSet<string> READERS = new HashSet<string>(StringComparer.Ordinal)
        {
            "act1autochess_gar_eff_attrByBond", "act1autochess_gar_eff_respawnTimeByBond",
            "act2autochess_gar_eff_attrByBond_add_onstart", "act2autochess_gar_eff_ab_damageScaleByBond",
        };

        static readonly Dictionary<string, Action<Battle, GarrisonInst>> EXTRA_READERS =
            new Dictionary<string, Action<Battle, GarrisonInst>>(StringComparer.Ordinal);

        /// <summary>注册一个内容包 / mod 的层数读取器（官方读取器不被替换）。</summary>
        public static void RegisterGarrisonReader(string effectKey, Action<Battle, GarrisonInst> fn)
        {
            if (fn != null && !EXTRA_READERS.ContainsKey(effectKey) && !READERS.Contains(effectKey))
                EXTRA_READERS[effectKey] = fn;
        }

        /// <summary>floor(Σ 已激活盟约层数 / divide_num)。</summary>
        public static double StepsOf(Battle b, GarrisonInst it)
        {
            double div = Math.Max(1, Num(G(it.bb, "divide_num"), 1));
            double sum = 0;
            if (it.bonds == null) it.bonds = Ids(G(it.bbStr, "bond_id"));
            foreach (var bond in it.bonds)
                if (ContentSupport.BondActive(b, it.unit.ownerId, bond)) sum += ContentSupport.BondLayers(b, it.unit.ownerId, bond);
            return Math.Floor(sum / div);
        }

        static Dictionary<string, object> AttrMods(Dictionary<string, object> bb, double k)
        {
            // 「每叠加 N 层，本干员攻击力 +X%」：直接乘算
            var m = ContentSupport.DirectMods(Num(G(bb, "atk"), 0) * k, Num(G(bb, "def"), 0) * k, Num(G(bb, "max_hp"), 0) * k);
            if (Num(G(bb, "attack_speed"), 0) != 0) m["aspd"] = Num(G(bb, "attack_speed")) * k;
            if (Num(G(bb, "hp_recovery_per_sec"), 0) != 0) m["hpRegen"] = Num(G(bb, "hp_recovery_per_sec")) * k;
            if (Num(G(bb, "sp_recovery_per_sec"), 0) != 0) m["spRecoveryFlat"] = Num(G(bb, "sp_recovery_per_sec")) * k;
            return m;
        }

        static void ApplyReader(Battle b, GarrisonInst it)
        {
            double k = StepsOf(b, it);
            if (k == it.k) return;
            it.k = k;
            var u = it.unit;
            string key = "gar:" + it.gid;
            switch (it.key)
            {
                case "act1autochess_gar_eff_attrByBond":
                    if (k > 0) ContentSupport.PassiveBuff(b, u, key, AttrMods(it.bb, k));
                    else b.RemoveBuff(u, key);
                    break;
                case "act1autochess_gar_eff_respawnTimeByBond":
                    if (k > 0) ContentSupport.PassiveBuff(b, u, key, KitShared.M("redeployMul", Math.Max(0, 1 + Num(G(it.bb, "respawn_time"), 0) * k)));
                    else b.RemoveBuff(u, key);
                    break;
                case "act2autochess_gar_eff_attrByBond_add_onstart":
                {
                    var bf = u.FindBuff(key);
                    if (bf != null && bf.timeLeft > 0) OnstartBuff(b, it, bf.timeLeft);
                    break;
                }
                default:
                    if (EXTRA_READERS.TryGetValue(it.key, out var extra)) extra(b, it);
                    break; // damageScale 在 hit hook 里读 it.k
            }
        }

        static void OnstartBuff(Battle b, GarrisonInst it, double duration)
        {
            double k = Math.Max(0, it.k);
            string key = "gar:" + it.gid;
            if (!(k > 0) || !(duration > 0)) { b.RemoveBuff(it.unit, key); return; }
            b.AddBuff(it.unit, KitShared.M("key", key, "duration", duration, "refresh", "replace",
                "mods", KitShared.M("atkFlat", Num(G(it.bb, "atk"), 0) * k, "hpFlat", Num(G(it.bb, "max_hp"), 0) * k)));
        }

        static void InstallReaders(Battle b, Dictionary<string, List<GarrisonInst>> by)
        {
            var list = new List<GarrisonInst>();
            var keys = new List<string>(READERS);
            foreach (var k in EXTRA_READERS.Keys) if (!keys.Contains(k)) keys.Add(k);
            foreach (var key in keys)
                if (by.TryGetValue(key, out var arr)) list.AddRange(arr);
            if (list.Count == 0) return;
            void Recompute() { foreach (var it in list) ApplyReader(b, it); }
            Recompute();
            bool pending = false;
            b.On("layerGain", (_, __) =>
            {
                if (pending) return;
                pending = true;
                b.After(0, (__, ___) => { pending = false; Recompute(); });
            });
            if (by.TryGetValue("act2autochess_gar_eff_attrByBond_add_onstart", out var onstart))
            {
                var m = ByUnit(onstart);
                b.On("deploy", (c, _) =>
                {
                    if (G(c, "unit") is Unit unit && m.TryGetValue(unit, out var arr))
                        foreach (var it in arr)
                        {
                            it.k = StepsOf(b, it);
                            OnstartBuff(b, it, Num(G(it.bb, "duration"), 0));
                        }
                });
            }
        }

        // -------------------------------------------------------------------------------------------------------------
        // 命中修正

        /// <summary>弱点伤害：物理 / 法术里取对该目标减伤后更高的那一种（平局保留原类型）。</summary>
        public static string WeaknessType(Unit source, Unit target, DamageInfo dmg)
        {
            var ss = source?.s;
            double defIgnPct = Num(dmg.defIgnorePct) + (ss != null ? Num(ss.defIgnorePct) : 0);
            double defIgnFlat = Num(dmg.defIgnoreFlat) + (ss != null ? Num(ss.defIgnoreFlat) : 0);
            double resIgnPct = Num(dmg.resIgnorePct) + (ss != null ? Num(ss.resIgnorePct) : 0);
            double resIgnFlat = Num(dmg.resIgnoreFlat) + (ss != null ? Num(ss.resIgnoreFlat) : 0);
            double ph = Damage.MitigateIgn(dmg.amount, "phys", target.s, defIgnPct, defIgnFlat, resIgnPct, resIgnFlat, 0)
                        * (ss != null ? Num(ss.physDealtMul, 1) : 1) * Num(target.s.physTakenMul, 1);
            double ar = Damage.MitigateIgn(dmg.amount, "arts", target.s, defIgnPct, defIgnFlat, resIgnPct, resIgnFlat, 0)
                        * (ss != null ? Num(ss.artsDealtMul, 1) : 1) * Num(target.s.artsTakenMul, 1);
            if (ar > ph + 1e-9) return "arts";
            if (ph > ar + 1e-9) return "phys";
            return dmg.type;
        }

        static bool Bound(Unit t)
            => t != null && ((t.s.flags.TryGetValue("bind", out var bf) && bf) || t.FindBuff("bind") != null);

        /// <summary>弱点伤害的转换优先级：在所有默认优先级命中修正之后。</summary>
        public const double WEAKNESS_PRIORITY = -10;

        static void InstallHitMods(Battle b, Dictionary<string, List<GarrisonInst>> by)
        {
            var m = new Dictionary<Unit, List<KeyValuePair<GarrisonInst, string>>>();
            void Push(GarrisonInst it, string kind)
            {
                if (!m.TryGetValue(it.unit, out var a)) { a = new List<KeyValuePair<GarrisonInst, string>>(); m[it.unit] = a; }
                a.Add(new KeyValuePair<GarrisonInst, string>(it, kind));
            }
            if (by.TryGetValue("act1autochess_gar_eff_attack_enemy", out var atkList))
                foreach (var it in atkList) Push(it, "tag");
            if (by.TryGetValue("act2autochess_gar_eff_ab_damageScaleByBond", out var abList))
                foreach (var it in abList) Push(it, "ab");
            if (m.Count > 0)
            {
                b.On("hit", (c, _) =>
                {
                    var hc = (HitCtx)c;
                    var source = hc.source;
                    var target = hc.target;
                    var dmg = hc.dmg;
                    if (source == null || target == null || target.side != "enemy" || dmg == null || dmg.type == "element") return;
                    if (!m.TryGetValue(source, out var arr)) return;
                    foreach (var pair in arr)
                    {
                        var it = pair.Key;
                        if (pair.Value == "tag")
                        {
                            // 固定值 DoT 不吃攻击力倍率
                            if (dmg.tags.Contains("dot")) continue;
                            var tags = G(target.def, "tags") as List<object>;
                            if (tags != null && tags.Contains(G(it.bbStr, "check_tag")))
                                dmg.amount *= Num(G(it.bb, "atk"), 1);
                        }
                        else if (it.k > 0)
                        {
                            bool hit = (Num(G(it.bb, "check_ab_flag"), 0) != 0 && Bound(target))
                                       || (Num(G(it.bb, "check_sluggish"), 0) != 0 && target.FindBuff("sluggish") != null);
                            if (hit) dmg.mul = Num(dmg.mul, 1) * (1 + Num(G(it.bb, "damage_scale_per_stack"), 0) * it.k);
                        }
                    }
                });
            }
            var chaos = new HashSet<Unit>();
            if (by.TryGetValue("act1autochess_gar_eff_chaos", out var chaosList))
                foreach (var it in chaosList) chaos.Add(it.unit);
            if (chaos.Count > 0)
            {
                b.On("hit", (c, _) =>
                {
                    var hc = (HitCtx)c;
                    var source = hc.source;
                    var target = hc.target;
                    var dmg = hc.dmg;
                    if (source == null || !chaos.Contains(source) || target == null || target.side != "enemy" || dmg == null) return;
                    if (dmg.type == "phys" || dmg.type == "arts") dmg.type = WeaknessType(source, target, dmg);
                }, WEAKNESS_PRIORITY);
            }
        }
    }
}
