// Stronghold.Sim / Content/BondsCore2.cs
//
// bonds/core.js 的第二批：阿戈尔 / 叙拉古 / 卡西米尔。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class BondsCore2
    {
        static object G(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);

        // ---- 阿戈尔 ----

        sealed class EgirStart
        {
            public double passes, depth;
            public List<Action> flush = new List<Action>();
        }

        static EgirStart EgirStartOf(Battle b)
            => ContentSupport.BattleStore(b, "bonds:egir:start", () => new EgirStart()) as EgirStart;

        static double BoardCol(Unit u) => u.player is PlayerState ps && ps.mirror ? -u.tileC : u.tileC;
        static int EgirOrder(Unit a, Unit b)
        {
            int c = BoardCol(a).CompareTo(BoardCol(b));
            if (c != 0) return c;
            c = b.tileR.CompareTo(a.tileR);
            return c != 0 ? c : a.id.CompareTo(b.id);
        }
        static int EgirReviveScan(Unit a, Unit b)
        {
            int c = BoardCol(a).CompareTo(BoardCol(b));
            if (c != 0) return c;
            c = a.tileR.CompareTo(b.tileR);
            return c != 0 ? c : a.id.CompareTo(b.id);
        }

        static bool IsDown(Battle b, Unit u)
            => u != null && u.kind == "op" && !u.alive && !u.removed && u.removeReason == Constants.FORCED_EXIT;

        static bool EgirDownAtStart(Battle b, Unit u)
            => ContentSupport.IsOp(u) && !u.alive && u.removeReason == Constants.FORCED_EXIT
               && u.carry != null && Json.Truthy(G(u.carry, "down")) && IsDown(b, u);

        static Unit DownOn(Battle b, int r, int c)
            => b.allyUnits.FirstOrDefault(u => u.kind == "op" && !u.alive && !u.removed
                && u.homeR == r && u.homeC == c && EgirDownAtStart(b, u));

        static void Devour(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members)
        {
            var order = members.Where(u => ContentSupport.OnField(u) || EgirDownAtStart(b, u)).ToList();
            order.Sort(EgirOrder);
            Unit OpAt(Unit u)
            {
                var f = ContentSupport.FrontTile(u);
                var a = ContentSupport.AllyAt(b, f.r, f.c);
                if (a != null) return ContentSupport.IsOp(a) && a.alive ? a : null;
                var d = DownOn(b, f.r, f.c);
                return d != null && EgirDownAtStart(b, d) ? d : null;
            }
            var markedBy = new Dictionary<Unit, List<Unit>>();
            var marks = new List<(Unit m, Unit t)>();
            foreach (var m in order)
            {
                var mine = new List<Unit>();
                var seen = new HashSet<Unit> { m };
                var queue = new Queue<Unit>();
                queue.Enqueue(m);
                for (int guard = 0; queue.Count > 0 && guard < 64; guard++)
                {
                    var x = queue.Dequeue();
                    var t = OpAt(x);
                    if (t == null || seen.Contains(t)) continue;
                    if (markedBy.TryGetValue(t, out var mb) && mb.Contains(m)) continue;
                    seen.Add(t);
                    mine.Add(t);
                    if (ContentSupport.IsMember(b, t, "egirShip")) queue.Enqueue(t);
                }
                markedBy[m] = mine;
                if (mine.Count == 0) continue;
                double atk = 0, block = 0;
                foreach (var t in mine)
                {
                    atk += t.@base.TryGetValue("atk", out var av) ? av : 0;
                    block += t.@base.TryGetValue("blockCnt", out var bv) ? bv : 0;
                    marks.Add((m, t));
                }
                var mods = new Dictionary<string, object>(StringComparer.Ordinal);
                if (atk > 0) mods["atkFinal"] = atk;
                if (block > 0) mods["blockCnt"] = block;
                if (mods.Count > 0) ContentSupport.PassiveBuff(b, m, "bond:egir:devour", mods);
            }
            double amount = Num(G(bb, "damage_value"));
            var layered = new HashSet<Unit>();
            var dep = new Dictionary<Unit, string>();
            foreach (var (_, t) in marks) if (!dep.ContainsKey(t)) dep[t] = ContentItems.DeploymentOf(t);
            bool Knocked(Unit t) => !t.alive || ContentItems.DeploymentOf(t) != dep[t];
            foreach (var (m, t) in marks)
            {
                if (Knocked(t)) continue;
                ContentSupport.FxOn(b, "devour", t, "bond:egirShip", "devour", KitShared.M("from", (double)m.id));
                bool restored = Convert.ToString(G(b.opts, "kind") ?? "normal",
                    System.Globalization.CultureInfo.InvariantCulture) == "unite"
                    && t.carry != null && G(t.carry, "hpPct") is double hpPct && !double.IsNaN(hpPct) && hpPct > 0;
                if (amount > 0 && !restored)
                    // PRTS：吞噬是物理流失，来源为被付与目标自身，击杀归属对应标记的付与来源。
                    b.LoseHp(t, amount, new LoseHpOpts
                    {
                        source = t, credit = m, type = "phys", tags = new List<string> { "bond:egir:devour" },
                    });
                if (!layered.Contains(t))
                {
                    layered.Add(t);
                    ContentSupport.GainLayers(b, new ContentSupport.GainLayersOpts
                    {
                        playerId = pid, bonds = "egirShip", n = ContentSupport.TierOf(t), source = m, reason = "bond",
                    });
                }
            }
        }

        static void InstallEgir(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members)
            => InstallEgirCore(b, pid, bb, members, true);

        /// <summary>规程【阿戈尔】：legacy.egir(battle, pid, bb, members, { respawn:false })。</summary>
        public static void InstallEgirLegacy(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members, bool respawn)
            => InstallEgirCore(b, pid, bb, members, respawn);

        static void InstallEgirCore(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members, bool respawn)
        {
            void Apply()
            {
                var mods = ContentSupport.DirectMods(0, 0,
                    Num(G(bb, "base_max_hp")) + Num(G(bb, "max_hp_per_stack")) * ContentSupport.BondLayers(b, pid, "egirShip"));
                foreach (var u in members) ContentSupport.PassiveBuff(b, u, "bond:egir", mods);
            }
            Apply();
            BondsCore.OnLayers(b, pid, "egirShip", Apply);
            double max = respawn && BondsCore.Reached(b, pid, "egirShip", G(bb, "power_bond_char_cnt"))
                ? Math.Max(0, Math.Floor(Num(G(bb, "max_free_respawn_cnt")))) : 0;
            var start = EgirStartOf(b);
            start.passes++;
            b.On("battleStart", (_, __) =>
            {
                start.depth++;
                try { Devour(b, pid, bb, members); }
                finally
                {
                    start.depth--;
                    if (--start.passes <= 0)
                    {
                        foreach (var f in start.flush.ToList()) f();
                        start.flush.Clear();
                    }
                }
            }, 0, null, null, true);
            if (!(max > 0)) return;
            var memberOps = new HashSet<Unit>(members.Where(ContentSupport.IsOp));
            var knockedOut = new HashSet<Unit>();
            var batch = new List<Unit>();
            double revives = 0;
            void Revive(Unit u)
            {
                if (!b.Redeploy(u, true)) return;
                revives++;
                ContentSupport.FxOn(b, "revive", u, "bond:egirShip", "respawn", KitShared.M("n", revives));
            }
            start.flush.Add(() =>
            {
                var list = batch.Where(x => !x.alive && !x.removed).ToList();
                batch.Clear();
                list.Sort(EgirReviveScan);
                foreach (var u in list)
                {
                    if (revives >= max) break;
                    Revive(u);
                }
            });
            b.On("death", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                var u = G(c, "unit") as Unit;
                if ((G(c, "reason") as string) != "killed" || G(c, "revivedBy") != null || u == null
                    || !memberOps.Contains(u) || knockedOut.Contains(u)) return;
                knockedOut.Add(u);
                if (start.depth > 0) { batch.Add(u); return; }
                if (revives >= max || u.alive || u.removed) return;
                Revive(u);
            }, 11);
        }

        // ---- 叙拉古 ----

        static bool SiracusaRolls(DamageInfo dmg)
        {
            if (dmg == null || dmg.isSplash || dmg.sourceless || dmg.type == "element" || dmg.type == "elemental") return false;
            var tags = dmg.tags;
            if (tags == null) return true;
            foreach (var t in tags)
            {
                if (t == "dot" || t == "periodic" || t == "addition" || t == "item" || t == "hpLoss") return false;
                if (t != null && t.StartsWith("bond:", StringComparison.Ordinal)) return false;
            }
            return true;
        }

        static void InstallSiracusa(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members)
        {
            var memberSet = new HashSet<Unit>(members);
            bool six = BondsCore.Reached(b, pid, "siracusaShip", G(bb, "power_bond_char_cnt"));
            double end = Num(G(bb, "end_duration"));
            b.On("deploy", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                var unit = G(c, "unit") as Unit;
                if (unit == null || !memberSet.Contains(unit)) return;
                double L = ContentSupport.BondLayers(b, pid, "siracusaShip");
                double dur = Num(G(bb, "base_duration")) + Num(G(bb, "duration_per_stack")) * L;
                if (!(dur > 0)) return;
                b.AddBuff(unit, KitShared.M("key", "bond:siracusa", "duration", dur,
                    "mods", KitShared.M("aspd", Num(G(bb, "base_attack_speed")) + Num(G(bb, "attack_speed_per_stack")) * L)));
                if (!six) return;
                unit.mem["siraStealthEnd"] = double.PositiveInfinity;
                void Off(Unit u) => u.mem["siraStealthEnd"] = b.time;
                b.AddBuff(unit, KitShared.M("key", "bond:siracusa:stealth", "duration", dur,
                    "flags", KitShared.M("stealth", true), "status", "stealth",
                    "onExpire", (BuffHook)((buff, bobj, unit2) => Off(unit2)),
                    "onRemove", (BuffHook)((buff, bobj, unit2) => Off(unit2))));
            });
            if (!six) return;
            double cc = BondsCore.PrdConstant(Num(G(bb, "prob")));
            if (!(cc > 0)) return;
            int n = 0;
            void OnDmg(DamagedCtx ctx)
            {
                var u = ctx.source;
                var t = ctx.target;
                var dmg = ctx.dmg;
                if (!BondsCore.IsEnemyTarget(t) || !SiracusaRolls(dmg)) return;
                bool hidden = (u.s.flags.TryGetValue("stealth", out var st) && st)
                              || b.time <= (u.mem.TryGetValue("siraStealthEnd", out var se) ? Num(se) : double.NegativeInfinity) + end + 1e-9;
                if (!hidden) return;
                n++;
                if (!(b.rng.Next() < Math.Min(1, cc * n))) return;
                n = 0;
                double amount = Num(G(bb, "base_damage")) + Num(G(bb, "damage_per_stack")) * ContentSupport.BondLayers(b, pid, "siracusaShip");
                ContentSupport.FxOn(b, "bondProc", t, "bond:siracusaShip", "assassin",
                    KitShared.M("from", (double)u.id, "amount", amount));
                if (amount > 0)
                    b.DealDamage(u, t, b.MakeDamage(KitShared.M("amount", amount, "type", "true", "canDodge", false,
                        "tags", KitShared.L("bond:siracusa"))));
                if (t.alive && Num(G(bb, "fear")) > 0)
                    b.ApplyStatus(t, "fear", new StatusOpts { duration = Num(G(bb, "fear")), source = u });
            }
            foreach (var u in members) BondsCore.OnUnitDamaged(b, u, OnDmg);
        }

        // ---- 卡西米尔 ----

        public static void InstallKazimierzLegacy(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members)
            => InstallKazimierz(b, pid, bb, members);

        static void InstallKazimierz(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members)
        {
            double deploys = 0;
            void Apply()
            {
                double cap = Num(G(bb, "base_max_atk_when_born")) + Num(G(bb, "max_atk_when_born_per_stack")) * ContentSupport.BondLayers(b, pid, "kazimierzShip");
                double bonus = Math.Max(0, Math.Min(cap, deploys * Num(G(bb, "atk_when_born"))));
                if (!(bonus > 0)) return;
                foreach (var u in members) ContentSupport.PassiveBuff(b, u, "bond:kazimierz", ContentSupport.DirectMods(bonus));
            }
            b.On("deploy", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                var unit = G(c, "unit") as Unit;
                if (unit == null || !ContentSupport.IsOp(unit) || !Equals(unit.ownerId, pid)) return;
                deploys++;
                Apply();
            });
            BondsCore.OnLayers(b, pid, "kazimierzShip", Apply);
            if (!BondsCore.Reached(b, pid, "kazimierzShip", G(bb, "power_bond_char_cnt"))) return;
            double iv = Num(G(bb, "damage_interval")), radius = Num(G(bb, "range_radius")), scale = Num(G(bb, "damage_atk_scale")), stun = Num(G(bb, "stun"));
            if (iv > 0 && scale > 0)
                b.Every(iv, (bb2, __) =>
                {
                    foreach (var m in members)
                    {
                        if (!ContentSupport.OnField(m) || m.blocking == null || m.blocking.Count == 0) continue;
                        var hits = b.FoesInRadius(m.x, m.y, radius);
                        if (hits.Count == 0) continue;
                        double amount = scale * m.s.atk;
                        foreach (var e in hits)
                        {
                            if (!e.alive) continue;
                            b.DealDamage(m, e, b.MakeDamage(KitShared.M("amount", amount, "type", "true", "canDodge", false,
                                "isSplash", true, "tags", KitShared.L("bond:kazimierz"))));
                            if (e.alive && stun > 0) b.ApplyStatus(e, "stun", new StatusOpts { duration = stun, source = m });
                        }
                        ContentSupport.FxOn(b, "aoe", m, "bond:kazimierzShip", "pulse",
                            KitShared.M("radius", radius, "dmgType", "true", "n", (double)hits.Count));
                    }
                });
            double pure = Num(G(bb, "pure_atk_scale"));
            if (!(pure > 0)) return;
            void OnDmg(DamagedCtx ctx)
            {
                var u = ctx.source;
                var t = ctx.target;
                var dmg = ctx.dmg;
                if (dmg == null || Damage.IsHpLoss(dmg) || Damage.DamageAttackType(dmg) != "NORMAL"
                    || dmg.type == "element" || !BondsCore.IsEnemyTarget(t) || BondsCore.OwnTag(dmg, "bond:kazimierz")) return;
                if (u.blocking != null && u.blocking.Count > 0) return;
                b.DealDamage(u, t, b.MakeDamage(KitShared.M("amount", pure * u.s.atk, "type", "true", "canDodge", false,
                    "tags", KitShared.L("bond:kazimierz"))));
            }
            foreach (var u in members) BondsCore.OnUnitDamaged(b, u, OnDmg);
        }


        public static readonly Dictionary<string, BondsCore.BondInstaller> INSTALLERS =
            new Dictionary<string, BondsCore.BondInstaller>(StringComparer.Ordinal)
            {
                ["egirShip"] = InstallEgir,
                ["siracusaShip"] = InstallSiracusa,
                ["kazimierzShip"] = InstallKazimierz,
            };
    }
}
