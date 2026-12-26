// Stronghold.Sim / Kits/VersionKits7.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/ver-*.js —— 第 7 批（最后一批）：
// ver-ju（矩）、ver-hbound（旅骨）、ver-brigid（水灯心）、ver-robrta（罗比菈塔）、ver-turdus（乌啾）、ver-mitm（渡桥）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        // =============================================================================================================
        // ver-ju.js — 矩 (char_4221_ju)
        static Dictionary<string, object> VJu(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_ju_1", S2 = "skchr_ju_2";
            const double EXTRA = 0.5;
            var t0 = KitShared.TalentBb(chess, 0);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    id = id, kind = VersionKitShared.ChargeKind(rec),
                    attack = M("atkScale", N(G(sbb, "atk_scale_s1"), 1)),
                };
                if (id == S2) return new SkillSpec
                {
                    id = id, kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods("atkPct", N(G(sbb, "atk"))),
                    targeting = new TargetingSpec { maxTargets = N(G(sbb, "attack@max_target_s2"), 2) },
                    onStart = ctx =>
                    {
                        ctx.unit.mem["juSeen"] = new HashSet<int>();
                        ctx.unit.mem["juQ"] = new List<Dictionary<string, object>>();
                        return null;
                    },
                    onTick = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        double gate = N(G(sbb, "hp_ratio"), 0.5);
                        var seen = unit.mem["juSeen"] as HashSet<int> ?? new HashSet<int>();
                        var queue = unit.mem["juQ"] as List<Dictionary<string, object>> ?? new List<Dictionary<string, object>>();
                        foreach (var e in KitShared.EnemiesInGrid(battle, unit, null))
                        {
                            if (!e.alive || !(e.hpRatio < gate) || seen.Contains(e.id)) continue;
                            seen.Add(e.id);
                            queue.Add(M("id", (double)e.id, "until", battle.time + EXTRA));
                        }
                        var inRange = new HashSet<int>(KitShared.EnemiesInGrid(battle, unit, null).Select(e => e.id));
                        var left = new List<Dictionary<string, object>>();
                        foreach (var q in queue)
                        {
                            if (battle.time + 1e-9 < N(G(q, "until"))) { left.Add(q); continue; }
                            int qid = (int)N(G(q, "id"));
                            var e = battle.enemies.FirstOrDefault(x => x.id == qid && x.alive);
                            if (e != null && e.hpRatio < gate && inRange.Contains(e.id))
                                battle.DealDamage(unit, e, Damage.MakeDamageInfo(M(
                                    "amount", unit.s.atk * N(G(sbb, "atk_scale_s2_extra"), 1),
                                    "type", "phys", "isSkill", true, "tags", KitShared.Tags("ju:extra"))));
                        }
                        unit.mem["juQ"] = left;
                        return null;
                    },
                };
                return new SkillSpec { id = id, kind = "instant" };
            });
            var outp = M(
                "skills", ks.skills, "skill", ks.skill,
                "trait", M("priority", "heaviest", "skipEnemy", (Func<Unit, bool>)IsDying));
            outp["talents"] = KitShared.L(Talent((battle, unit) =>
            {
                double sp = N(G(t0, "sp"));
                double life = N(G(t0, "interval"), 10);
                double ms = N(G(t0, "move_speed"));
                battle.On("fatal", (ctx, _) =>
                {
                    var c = (FatalCtx)ctx;
                    var e = c.unit;
                    if (e == null || e.side != "enemy" || e.bossPool != null || IsDying(e)) return;
                    if (!ReferenceEquals(c.source, unit) && !ReferenceEquals(c.credit, unit)) return;
                    c.prevented = true;
                    ApplyDying(battle, unit, e, sp, life, ms);
                }, 0, unit);
                battle.On("kill", (ctx, _) =>
                {
                    var c = (Dictionary<string, object>)ctx;
                    var victim = (KitShared.Get(c, "victim") ?? KitShared.Get(c, "unit")) as Unit;
                    var buff = victim != null ? victim.FindBuff(SAGA_DYING) : null;
                    if (buff == null || !ReferenceEquals(buff.source, unit)) return;
                    KitShared.GiveSp(KitShared.Get(c, "killer") as Unit,
                        KitShared.Num(KitShared.Get(buff.data, "sp")), "talent");
                }, 0, unit);
                if (N(G(t0, "atk_scale"), 1) > 1 && G(t0, "value") != null)
                {
                    double gate = N(G(t0, "value"));
                    double mul = N(G(t0, "atk_scale"));
                    battle.On("hit", (ctx, _) =>
                    {
                        var c = (HitCtx)ctx;
                        if (!ReferenceEquals(c.source, unit) || c.dmg == null || !c.dmg.isAttack || c.target == null) return;
                        if (c.target.weight >= gate) c.dmg.mul *= mul;
                    }, 0, unit);
                }
                battle.On("beforeAttack", (ctx, _) =>
                {
                    var c = (BeforeAttackCtx)ctx;
                    if (!ReferenceEquals(c.attacker, unit)) return;
                    var sk = unit.skill;
                    if (sk == null || !sk.pending || sk.id != S1) return;
                    c.targets = (c.targets ?? new List<Unit>())
                        .Where(e => e != null && e.hpRatio <= 0.5).ToList();
                }, 0, unit);
            }));
            return outp;
        }

        // =============================================================================================================
        // ver-hbound.js — 旅骨 (char_4232_hbound)
        sealed class HboundZone
        {
            public double x, y, radius, until, cut, heavyCut, heavyAt;
        }

        static readonly ConditionalWeakTable<Battle, List<HboundZone>> HBOUND_ZONES
            = new ConditionalWeakTable<Battle, List<HboundZone>>();

        static List<HboundZone> HboundZones(Battle battle)
        {
            bool fresh = false;
            var list = HBOUND_ZONES.GetValue(battle, _ => { fresh = true; return new List<HboundZone>(); });
            if (fresh)
            {
                var rolls = new ConditionalWeakTable<Unit, object>();
                battle.On("hit", (ctx, _) =>
                {
                    var c = (HitCtx)ctx;
                    var src = c.source;
                    var d = c.dmg;
                    if (src == null || src.side != "enemy" || d == null || !d.isAttack) return;
                    if (d.type != "phys" && d.type != "arts") return;
                    if (src.isFlying) return;
                    double cut = 0;
                    foreach (var z in list)
                    {
                        if (battle.time > z.until + 1e-9) continue;
                        double dx = src.x - z.x, dy = src.y - z.y;
                        if (dx * dx + dy * dy > z.radius * z.radius + 1e-9) continue;
                        double cc = src.weight >= z.heavyAt ? z.heavyCut : z.cut;
                        if (cc > cut) cut = cc;
                    }
                    if (!(cut > 0)) return;
                    double id = d.attackId;
                    var rec = rolls.TryGetValue(src, out var rv) ? rv as Dictionary<string, object> : null;
                    if (rec == null || N(G(rec, "id"), -1) != id)
                    {
                        rec = M("id", id, "miss", battle.rng.Next() < cut);
                        rolls.AddOrUpdate(src, rec);
                    }
                    if (Json.Truthy(G(rec, "miss"))) d.cancel = true;
                }, 300);
            }
            return list;
        }

        static void HboundThrowZone(Battle battle, Unit unit, Dictionary<string, object> sbb,
            Dictionary<string, object> talent, string id)
        {
            const string S2 = "skchr_hbound_2";
            bool heavySkill = id == S2;
            var foundList = KitShared.EnemiesInGrid(battle, unit, null, 1, null, true, true);
            var found = foundList.Count > 0 ? foundList[0] : null;
            var fwd = unit.fwd;
            double x = found != null ? found.x : unit.x + fwd.c;
            double y = found != null ? found.y : unit.y + fwd.r;
            double delay = N(G(sbb, "projectile_delay_time"));
            double interval = N(G(sbb, "interval"), 1);
            if (interval == 0) interval = 1;
            double radius = N(G(sbb, "projectile_range"), 1.5);
            double atk = unit.s.atk;
            var list = HboundZones(battle);
            var zone = new HboundZone
            {
                x = x, y = y, radius = radius, until = battle.time + delay,
                cut = Math.Abs(N(G(talent, "hitrate"))),
                heavyCut = Math.Abs(N(G(talent, "heavy_hitrate"))),
                heavyAt = N(G(talent, "value"), 3),
            };
            list.Add(zone);
            unit.mem["hZones"] = MemN(unit, "hZones") + 1;
            double scale = N(G(sbb, "atk_scale"));
            double heavyScale = heavySkill ? N(G(sbb, "heavy_atk_scale")) : 0;
            double heavyAt = N(G(sbb, "value"), 3);
            double slow = Math.Abs(N(G(sbb, "move_speed")));
            KitShared.MakeZone(battle, unit, x, y, radius, delay, id, b =>
            {
                foreach (var e in b.FoesInRadius(x, y, radius, true))
                {
                    if (!e.alive || e.isFlying || e.hasFlag("untargetable")) continue;
                    bool heavy = heavySkill && e.weight >= heavyAt;
                    b.DealDamage(null, e, Damage.MakeDamageInfo(M(
                        "amount", atk * scale + (heavy ? atk * heavyScale : 0),
                        "type", "arts", "calculation", "precomputed", "isSkill", true, "sourceless", true,
                        "tags", KitShared.Tags("dot", "zone"))));
                    if ((heavySkill ? heavy : slow > 0) && e.alive && slow > 0)
                        b.ApplyStatus(e, "slow", new StatusOpts { value = slow, duration = interval + 0.25, source = unit });
                }
            }, null, interval);
            battle.After(delay, (b, __) =>
            {
                list.Remove(zone);
                unit.mem["hZones"] = Math.Max(0, MemN(unit, "hZones") - 1);
            }, unit);
        }

        static Dictionary<string, object> VHbound(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_hbound_1", S2 = "skchr_hbound_2";
            var t0 = KitShared.TalentBb(chess, 0);
            double per = N(G(KitShared.ModuleBb(chess), "sp_recovery_per_sec"));
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1 || id == S2) return new SkillSpec
                {
                    id = id, kind = VersionKitShared.ChargeKind(rec),
                    onStart = ctx => { HboundThrowZone((Battle)ctx.battle, ctx.unit, sbb, t0, id); return null; },
                };
                return new SkillSpec { id = id, kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    unit.mem["hZones"] = 0.0;
                    HboundZones(battle);
                    KitShared.SpTimeBonus(battle, unit, per, () => MemN(unit, "hZones") > 0);
                })));
        }

        // =============================================================================================================
        // ver-brigid.js — 水灯心 (char_4177_brigid)
        static Dictionary<string, object> VBrigid(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_brigid_1", S2 = "skchr_brigid_2";
            var tb = KitShared.TraitBb(chess);
            var t0 = KitShared.TalentBb(chess, 0);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "instant",
                    attack = M(
                        "atkScale", N(G(sbb, "atk_scale"), 1),
                        "boomerangOnward", (Func<BoomerangCtx, bool>)(ctx =>
                        {
                            var battle = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            var hit = new HashSet<Unit>();
                            if (ctx.target != null) hit.Add(ctx.target);
                            var on = ctx.target;
                            double x = ctx.x, y = ctx.y;
                            double left = Math.Max(0, Math.Floor(N(G(sbb, "times"))));
                            Action Next = null;
                            Next = () =>
                            {
                                if (left <= 0 || !ctx.home()) { ctx.comeBack(x, y); return; }
                                var cands = battle.FoesInRadius(x, y, KitShared.RING1, false)
                                    .Where(e => !ReferenceEquals(e, on) && Targeting.CanTargetEnemy(unit, e, ctx.profile)).ToList();
                                if (cands.Count == 0) { ctx.comeBack(x, y); return; }
                                double D2(Unit e) => (e.x - x) * (e.x - x) + (e.y - y) * (e.y - y);
                                cands.Sort((a, b) =>
                                {
                                    int c1 = (hit.Contains(a) ? 1 : 0) - (hit.Contains(b) ? 1 : 0);
                                    if (c1 != 0) return c1;
                                    int c2 = D2(a).CompareTo(D2(b));
                                    return c2 != 0 ? c2 : a.spawnSeq.CompareTo(b.spawnSeq);
                                });
                                var tgt = cands[0];
                                left--;
                                battle.AddProjectile(new Projectile
                                {
                                    fromX = x, fromY = y, target = tgt, speed = Constants.PROJECTILE_SPEEDS.boomerang,
                                    visual = "boomerang", source = unit, hitDead = true,
                                    onHit = c =>
                                    {
                                        x = c.x; y = c.y;
                                        on = c.target;
                                        if (c.target != null) { hit.Add(c.target); ctx.hit(c.target, c.x, c.y); }
                                        Next();
                                    },
                                });
                            };
                            Next();
                            return true;
                        })),
                };
                if (id == S2)
                {
                    double slow = N(G(sbb, "attack@sluggish"));
                    var atk = M("atkPct", N(G(sbb, "atk")));
                    if (slow > 0)
                        atk["onHitStatus"] = new HitStatusSpec { key = "sluggish", duration = slow };
                    atk["boomerangOnward"] = (Func<BoomerangCtx, bool>)(ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var target = ctx.target;
                        double iv = N(G(sbb, "attack@interval"));
                        double n = iv > 0 ? Math.Max(0, Math.Round(N(G(sbb, "attack@cut_duration")) / iv)) : 0;
                        double scale = N(G(sbb, "attack@cut_scale"), 1);
                        if (target != null && n > 0)
                        {
                            double left = n;
                            battle.Every(iv, (b, sc) =>
                            {
                                if (!KitShared.Up(unit) || !target.alive || left <= 0) { sc.Cancel(); return; }
                                left--;
                                b.DealDamage(unit, target, Damage.MakeDamageInfo(M(
                                    "amount", unit.s.atk * scale, "type", "phys", "isAttack", true,
                                    "isSkill", true, "tags", KitShared.Tags("brigid:cut"))));
                                if (left <= 0) sc.Cancel();
                            }, unit);
                        }
                        battle.After(N(G(sbb, "attack@projectile_delay_time"), 1), (b, __) =>
                        {
                            if (ctx.home()) ctx.comeBack(ctx.x, ctx.y);
                        }, unit);
                        return true;
                    });
                    return new SkillSpec
                    {
                        kind = "duration", duration = VersionKitShared.PosDur(rec),
                        mods = Mods("atkPct", N(G(sbb, "atk"))),
                        attack = atk,
                    };
                }
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double need = Math.Max(1, Math.Floor(N(G(t0, "trigger_damage_count"))));
                    double prob = N(G(t0, "prob"));
                    if (prob > 0 && need > 0)
                    {
                        unit.mem["brigidHits"] = 0.0;
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(KitShared.Get(c, "unit"), unit)) return;
                            unit.mem["brigidHits"] = 0.0;
                            battle.RemoveBuff(unit, "brigid:dodge");
                        }, 0, unit);
                        battle.On("damageOutput", (ctx, _) =>
                        {
                            var c = (HpDamageCtx)ctx;
                            if (!ReferenceEquals(c.source, unit) || !KitShared.Up(unit) || unit.FindBuff("brigid:dodge") != null) return;
                            if (c.dmg == null || c.dmg.type == "element" || Damage.IsHpLoss(c.dmg) || !(c.amount > 0)) return;
                            double n = MemN(unit, "brigidHits") + 1;
                            unit.mem["brigidHits"] = n;
                            if (n == need)
                                battle.AddBuff(unit, M("key", "brigid:dodge", "mods", Mods("dodgePhys", prob),
                                    "persist", true, "allowDead", true, "tags", KitShared.Tags("talent")));
                        }, 0, unit);
                    }
                    double near = N(G(tb, "atk_scale"));
                    if (near > 1)
                        KitShared.OnHitBy(battle, unit, c =>
                        {
                            if (c.dmg.isAttack && c.target != null && KitShared.Cheb(unit, c.target) <= 1)
                                c.dmg.amount *= near;
                        });
                })));
        }

        // =============================================================================================================
        // ver-robrta.js — 罗比菈塔 (char_484_robrta)
        const string ROBRTA_TOKEN = "token_10018_robrta_mach";
        static readonly Regex RX_SHIELD_LAYERS = new Regex("(\\d+)层", RegexOptions.Compiled);

        static double RobrtaShieldLayers(string desc)
        {
            var m = RX_SHIELD_LAYERS.Match(desc ?? "");
            return m.Success ? double.Parse(m.Groups[1].Value) : 0;
        }

        static string RobrtaFaceOwner(int r, int c, Unit owner)
        {
            int tr = owner.tileR, tc = owner.tileC;
            if (tr == r + 1 && tc == c) return "UP";
            if (tr == r - 1 && tc == c) return "DOWN";
            if (tc == c + 1 && tr == r) return "RIGHT";
            if (tc == c - 1 && tr == r) return "LEFT";
            return owner.dir;
        }

        static Dictionary<string, object> RobrtaTokenTalent(Battle battle, Unit owner)
        {
            var td = battle.TokenDefOf(ROBRTA_TOKEN, owner);
            foreach (var x in KitShared.ListOf(td, "talents") ?? new List<object>())
            {
                if (!(x is Dictionary<string, object> xd)) continue;
                var bb = KitShared.Obj(xd, "bb");
                if (bb != null && (KitShared.Get(bb, "def") != null || KitShared.Get(bb, "duration") != null)) return xd;
            }
            return null;
        }

        static Dictionary<string, object> RobrtaMachineKit(Unit owner)
        {
            void Install(Battle battle, Unit dev)
            {
                battle.On("deploy", (ctx, _) =>
                {
                    var c = (Dictionary<string, object>)ctx;
                    if (!ReferenceEquals(KitShared.Get(c, "unit"), dev)) return;
                    var talent = RobrtaTokenTalent(battle, owner);
                    var tbb = KitShared.Obj(talent, "bb");
                    double defPct = N(G(tbb, "def"));
                    double dur = N(G(tbb, "duration"));
                    double layers = RobrtaShieldLayers(KitShared.Get(talent, "desc") as string);
                    if (layers <= 0) layers = RobrtaShieldLayers(KitShared.Get(talent, "descRaw") as string);
                    if (!(layers > 0)) layers = 2;
                    var t = Dir.OffsetTile(dev.tileR, dev.tileC, 0, 1, dev.dir);
                    var a = battle.UnitAt(t.r, t.c);
                    if (a == null || a.kind != "op" || a.side != "ally") return;
                    string pos = KitShared.Get(a.def, "position") as string;
                    string atk = a.profile != null ? a.profile.attack : null;
                    if (pos != "MELEE" && atk != "melee") return;
                    if (!(dur > 0)) return;
                    if (defPct > 0)
                        battle.AddBuff(a, M("key", "robrta:def", "mods", Mods("defPct", defPct),
                            "duration", dur, "refresh", "replace", "source", dev, "tags", KitShared.Tags("talent")));
                    if (layers > 0)
                        battle.AddBuff(a, M("key", "robrta:shield", "shieldHits", layers,
                            "duration", dur, "refresh", "replace", "visible", true, "source", dev,
                            "tags", KitShared.Tags("talent")));
                }, 0, dev);
            }
            return M("trait", M("noAttack", true), "install", (Action<Battle, Unit>)Install);
        }

        static Unit RobrtaPlaceDevice(Battle battle, Unit unit)
        {
            var st = Craftsman(unit);
            if (st.stock <= 0 || IronmnDevicesUp(unit).Count >= Math.Max(1, MemN(unit, "robrtaField", 1))) return null;
            int[] tile = null;
            foreach (var (dr, dc) in new[] { (0, -1), (0, 1), (1, 0), (-1, 0) })
            {
                var t = Dir.OffsetTile(unit.tileR, unit.tileC, dr, dc, unit.dir);
                if (KitShared.SummonTileFree(battle, t.r, t.c)) { tile = new[] { t.r, t.c }; break; }
            }
            if (tile == null) return null;
            st.stock -= 1;
            var dev = battle.SpawnToken(unit, ROBRTA_TOKEN, tile[0], tile[1], M(
                "dir", RobrtaFaceOwner(tile[0], tile[1], unit),
                "untargetable", true,
                "kit", RobrtaMachineKit(unit)));
            if (dev == null) { st.stock += 1; return null; }
            st.devices.Add(dev);
            battle.Fx("summon", M("x", dev.x, "y", dev.y, "id", (double)dev.id, "src", (double)unit.id));
            return dev;
        }

        static Dictionary<string, object> VRobrta(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_robrta_1", S2 = "skchr_robrta_2";
            double stockCap = Math.Max(1, Math.Floor(N(G(KitShared.TalentBb(chess, 0), "cnt"), 3)
                + N(G(KitShared.TraitBb(chess), "cnt"))));
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods("atkPct", N(G(sbb, "atk")), "defPct", N(G(sbb, "def"))),
                };
                if (id == S2) return new SkillSpec
                {
                    kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods("blockCnt", N(G(sbb, "block_cnt")), "defPct", N(G(sbb, "def"))),
                    attack = M("noAttack", true),
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        if (!KitShared.Up(unit)) return null;
                        IronmnRecharge(unit, N(G(sbb, "robrta_s_2[recharge].cnt")));
                        RobrtaPlaceDevice(battle, unit);
                        return null;
                    },
                };
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    var td = battle.TokenDefOf(ROBRTA_TOKEN, unit);
                    object limitObj = KitShared.Get(KitShared.Obj(td, "stats"), "deployLimit") ?? KitShared.Get(td, "deployLimit");
                    unit.mem["robrtaField"] = Math.Max(1, Math.Floor(N(limitObj, 3)));
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(KitShared.Get(c, "unit"), unit)) return;
                        var st = Craftsman(unit);
                        if (IronmnDevicesUp(unit).Count == 0) { st.cap = stockCap; st.stock = stockCap; }
                        RobrtaPlaceDevice(battle, unit);
                    }, 0, unit);
                    IronmnDevicesLeaveWithOwner(battle, unit);
                })));
        }

        // =============================================================================================================
        // ver-turdus.js — 乌啾 (char_4224_turdus)
        static double TurdusHealBase(Unit unit)
        {
            var p = unit.profile;
            double atkScale = p != null && p.atkScale != null ? p.atkScale.Value : 1;
            double healScale = p != null && p.healScale != null ? p.healScale.Value : 1;
            return unit.s.atk * atkScale * healScale * unit.s.atkScaleMul;
        }

        static Dictionary<string, object> VTurdus(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_turdus_1", S2 = "skchr_turdus_2";
            var t0 = KitShared.TalentBb(chess, 0);
            double tScale = N(G(t0, "attack@chain.atk_scale_2") ?? G(t0, "chain.atk_scale_2"), 1);
            double s1extra = N(G(KitShared.SkillBbOf(chess, S1), "attack@chain.extra_value"));
            var ks = VersionKitShared.KitSkills(chess, null, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods("aspd", N(G(sbb, "attack_speed"))),
                };
                if (id == S2)
                {
                    double ratio = N(G(sbb, "turdus_s2[self_damage].hp_ratio"));
                    double dur = N(G(sbb, "bonus_duration"));
                    double healScale = N(G(sbb, "turdus_s2[continues_heal].heal_scale"));
                    return new SkillSpec
                    {
                        kind = "instant",
                        onStart = ctx =>
                        {
                            var battle = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            battle.LoseHp(unit, unit.hp * ratio);
                            if (!unit.alive) return null;
                            var burst = M("dur", dur, "hit", new HashSet<int>());
                            unit.mem["turdusBurst"] = burst;
                            try { battle.ForceAttack(unit); }
                            finally { unit.mem["turdusBurst"] = null; }
                            var ids = new List<int>((HashSet<int>)burst["hit"]);
                            int ticks = (int)Math.Round(dur);
                            if (ticks <= 0 || !(healScale > 0) || ids.Count == 0) return null;
                            int n = 0;
                            battle.Every(1.0, (b, sc) =>
                            {
                                if (!KitShared.Up(unit) || ++n > ticks) { sc.Cancel(); return; }
                                double amount = unit.s.atk * healScale;
                                foreach (var idv in ids)
                                {
                                    var a = b.allyUnits.FirstOrDefault(x => x.id == idv);
                                    if (a != null && a.alive && a.deployed)
                                        b.Heal(unit, a, amount, new HealOpts { tags = new List<string> { "turdusHoT" } });
                                }
                            }, unit);
                            return null;
                        },
                    };
                }
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    var h = unit.profile != null ? unit.profile.heal : null;
                    double savedCount = h != null && h.count != null ? h.count.Value : 3;
                    double savedFalloff = h != null && h.falloff != null ? h.falloff.Value : 0.25;
                    if (unit.profile != null)
                    {
                        if (unit.profile.heal == null) unit.profile.heal = new HealInfo { count = 3, falloff = 0.25 };
                        unit.profile.heal.mode = "single";
                    }
                    void Hop(Unit from, Unit to, double amount, List<string> tags)
                    {
                        battle.Ev(new List<object> { "atk", (double)from.id, (double)to.id, "chainHeal" });
                        battle.Heal(unit, to, amount, new HealOpts { tags = tags });
                    }
                    void ContinueChain(Unit primary)
                    {
                        if (primary == null) return;
                        double count = savedCount;
                        if (unit.skill != null && unit.skill.active && unit.skill.id == S1) count += s1extra;
                        double baseAmt = TurdusHealBase(unit);
                        var seen = new HashSet<int> { primary.id };
                        var reached = new List<Unit> { primary };
                        var prev = primary;
                        Unit ExtraHop(Unit from, double amount)
                        {
                            var to = Ai.ChainHealNext(battle, unit, from, seen);
                            if (to == null) return null;
                            Hop(from, to, amount, new List<string> { "turdusExtra" });
                            seen.Add(to.id);
                            reached.Add(to);
                            return to;
                        }
                        if (ReferenceEquals(primary, unit))
                        {
                            var to = ExtraHop(primary, baseAmt * tScale);
                            if (to != null) prev = to;
                        }
                        for (int k = 1; k < count; k++)
                        {
                            var next = Ai.ChainHealNext(battle, unit, prev, seen);
                            if (next == null) break;
                            double amount = baseAmt * Math.Pow(1 - savedFalloff, k);
                            var tags = new List<string>();
                            if (ReferenceEquals(next, unit)) { amount *= tScale; tags.Add("turdusScaled"); }
                            Hop(prev, next, amount, tags);
                            seen.Add(next.id);
                            reached.Add(next);
                            prev = next;
                            if (ReferenceEquals(next, unit))
                            {
                                var to = ExtraHop(next, amount);
                                if (to != null) prev = to;
                            }
                        }
                        var burst = unit.mem.TryGetValue("turdusBurst", out var bv) ? bv as Dictionary<string, object> : null;
                        if (burst == null) return;
                        var hit = burst["hit"] as HashSet<int>;
                        foreach (var a in reached)
                        {
                            if (hit.Contains(a.id)) continue;
                            hit.Add(a.id);
                            battle.ApplyStatus(a, "camou", new StatusOpts { duration = N(G(burst, "dur")), source = unit });
                        }
                    }
                    battle.On("beforeAttack", (ctx, _) =>
                    {
                        var c = (BeforeAttackCtx)ctx;
                        if (!ReferenceEquals(c.attacker, unit)) return;
                        unit.mem["turdusChain"] = c.targets != null && c.targets.Count > 0;
                    }, -50, unit);
                    battle.On("attack", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(KitShared.Get(c, "attacker"), unit)
                            || !Json.Truthy(unit.mem.TryGetValue("turdusChain", out var cv) ? cv : null)) return;
                        try
                        {
                            var targets = KitShared.Get(c, "targets") as List<Unit>;
                            ContinueChain(targets != null && targets.Count > 0 ? targets[0] : null);
                        }
                        finally { unit.mem["turdusChain"] = false; }
                    }, 0, unit);
                    battle.On("heal", (ctx, _) =>
                    {
                        var c = (HealCtx)ctx;
                        if (!Json.Truthy(unit.mem.TryGetValue("turdusChain", out var cv) ? cv : null)
                            || !ReferenceEquals(c.source, unit) || !ReferenceEquals(c.target, unit)) return;
                        var o = c.opts;
                        var tags = o != null ? o.tags : null;
                        if (tags != null && (tags.Contains("turdusScaled") || tags.Contains("turdusHoT") || tags.Contains("turdusExtra"))) return;
                        if (o != null && o.regen) return;
                        c.amount *= tScale;
                    }, 0, unit);
                })));
        }

        // =============================================================================================================
        // ver-mitm.js — 渡桥 (char_4147_mitm)
        const string MITM_TOKEN = "token_10037_mitm_trshrb";
        const string MITM_GENERIC = "token_tactician_reinforce";
        static readonly (int dr, int dc)[] MITM_ORTHO = { (1, 0), (-1, 0), (0, 1), (0, -1) };

        static Dictionary<string, object> MitmMergedBb(Dictionary<string, object> def)
        {
            var o = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var t in KitShared.ListOf(def, "talents") ?? new List<object>())
            {
                var bb = KitShared.Obj(t, "bb");
                if (bb == null) continue;
                foreach (var kv in bb) o[kv.Key] = kv.Value;
            }
            return o;
        }

        static bool MitmIsMine(Unit a, Unit owner)
            => ReferenceEquals(a.ownerUnit, owner)
               && (a.defId == MITM_TOKEN || a.defId == MITM_GENERIC
                   || Json.Truthy(a.mem.TryGetValue("mitmWreck", out var wv) ? wv : null));

        static Unit MitmLivingCar(Battle battle, Unit owner)
        {
            var c = owner.mem.TryGetValue("mitmCar", out var cv) ? cv as Unit : null;
            if (c != null && c.alive && c.deployed && !Json.Truthy(c.mem.TryGetValue("mitmWreck", out var wv) ? wv : null)) return c;
            return battle.allyUnits.FirstOrDefault(a => a.alive && a.deployed
                && ReferenceEquals(a.ownerUnit, owner) && a.defId == MITM_TOKEN
                && !Json.Truthy(a.mem.TryGetValue("mitmWreck", out var w2) ? w2 : null));
        }

        static void MitmSweep(Battle battle, Unit owner)
        {
            foreach (var a in battle.allyUnits.Where(a => a.alive && MitmIsMine(a, owner)).ToList())
                battle.Retreat(a, "retreat", true);
        }

        static Dictionary<string, object> MitmWreckKit()
            => M("skill", null, "trait", M("noAttack", true),
                "install", (Action<Battle, Unit>)((b, w) => w.mem["mitmWreck"] = true));

        static void MitmSpawnWrecks(Battle battle, Unit owner, Unit car)
        {
            var bb = MitmMergedBb(car.def);
            double hpF = N(G(bb, "trshrb_t_1[trash_born].max_hp"));
            double atkF = N(G(bb, "trshrb_t_1[trash_born].atk"));
            double defF = N(G(bb, "trshrb_t_1[trash_born].def"));
            double block = N(G(bb, "trshrb_t_1[trash_born].block_cnt"));
            var stats = M(
                "maxHp", Math.Max(1, car.@base["maxHp"] * (1 + hpF)),
                "atk", Math.Max(0, car.@base["atk"] * (1 + atkF)),
                "def", Math.Max(0, car.@base["def"] * (1 + defF)),
                "blockCnt", Math.Max(0, block));
            foreach (var (dr, dc) in MITM_ORTHO)
            {
                int r = car.tileR + dr, c = car.tileC + dc;
                if (!battle.grid.InRect(r, c) || !battle.grid.CanStand(r, c) || battle.IsReservedTile(r, c)) continue;
                var w = battle.SpawnToken(owner, MITM_TOKEN, r, c, M(
                    "anySource", true, "kit", MitmWreckKit(), "stats", stats));
                if (w != null) w.mem["mitmWreck"] = true;
            }
        }

        static void MitmOnCarDown(Battle battle, Unit owner, Unit car)
        {
            if (Json.Truthy(owner.mem.TryGetValue("mitmSweep", out var sv) ? sv : null)
                || Json.Truthy(owner.mem.TryGetValue("mitmLeave", out var lv) ? lv : null)
                || Json.Truthy(car.mem.TryGetValue("mitmWreck", out var wv) ? wv : null)) return;
            if (ReferenceEquals(owner.mem.TryGetValue("mitmCar", out var cv) ? cv : null, car)) owner.mem["mitmCar"] = null;
            if (owner.trait.TryGetValue("reinforcement", out var rv) && ReferenceEquals(rv, car)) owner.trait["reinforcement"] = null;
            MitmSpawnWrecks(battle, owner, car);
            if (!KitShared.Up(owner) || Json.Truthy(owner.mem.TryGetValue("mitmWait", out var wq) ? wq : null)) return;
            owner.mem["mitmWait"] = true;
            double gen = MemN(owner, "mitmGen");
            double interval = Math.Max(0.05, N(G(MitmMergedBb(car.def), "interval"), 15));
            battle.After(interval, (b, __) =>
            {
                if (MemN(owner, "mitmGen") != gen || !KitShared.Up(owner)
                    || Json.Truthy(owner.mem.TryGetValue("mitmLeave", out var lv2) ? lv2 : null)) return;
                owner.mem["mitmWait"] = false;
                MitmTrySpawn(b, owner);
            }, owner);
        }

        static Dictionary<string, object> MitmCarKit(Unit owner)
        {
            void Install(Battle battle, Unit car)
            {
                var bb = MitmMergedBb(car.def);
                double block = N(G(bb, "block_cnt"));
                if (block != 0)
                    battle.AddBuff(car, M("key", "mitm:block", "mods", Mods("blockCnt", block),
                        "persist", true, "allowDead", true, "tags", KitShared.Tags("talent")));
                double taunt = N(G(bb, "taunt_level"));
                if (taunt != 0)
                    battle.Every(0.25, (b, __) =>
                    {
                        if (!car.alive || !car.deployed) return;
                        foreach (var e in car.blocking)
                            if (ReferenceEquals(e.blockedBy, car) && e.alive)
                                b.ApplyStatus(e, "taunt", new StatusOpts { value = taunt, duration = 0.4, source = car });
                    }, car);
                battle.On("death", (ctx, _) =>
                {
                    var c = (Dictionary<string, object>)ctx;
                    if (ReferenceEquals(KitShared.Get(c, "unit"), car)) MitmOnCarDown(battle, owner, car);
                }, 0, car);
            }
            return M("skill", null, "install", (Action<Battle, Unit>)Install);
        }

        static void MitmTrySpawn(Battle battle, Unit owner)
        {
            if (!KitShared.Up(owner)
                || Json.Truthy(owner.mem.TryGetValue("mitmLeave", out var lv) ? lv : null)
                || Json.Truthy(owner.mem.TryGetValue("mitmWait", out var wv) ? wv : null)
                || Json.Truthy(owner.mem.TryGetValue("mitmSweep", out var sv) ? sv : null)) return;
            if (MitmLivingCar(battle, owner) != null) return;
            var tile = battle.FindTacticalPoint(owner);
            if (tile == null) return;
            var car = battle.SpawnToken(owner, MITM_TOKEN, tile[0], tile[1], M(
                "anySource", true, "kit", MitmCarKit(owner)));
            if (car == null) return;
            owner.mem["mitmCar"] = car;
            owner.trait["reinforcement"] = car;
            battle.Fx("summon", M("x", car.x, "y", car.y, "id", (double)owner.id, "token", MITM_TOKEN));
        }

        static void MitmApplyS2(Battle battle, Unit unit, Dictionary<string, object> sbb)
        {
            var car = MitmLivingCar(battle, unit);
            if (car == null || car.FindBuff("mitm:s2") != null) return;
            double talentBlock = N(G(MitmMergedBb(car.def), "block_cnt"));
            double extra = N(G(sbb, "mitm_s_2[to_token].block_cnt")) - talentBlock;
            var mods = Mods("defPct", N(G(sbb, "mitm_s_2[to_token].def")));
            if (extra != 0) mods["blockCnt"] = extra;
            battle.AddBuff(car, M("key", "mitm:s2", "mods", mods, "source", unit, "tags", KitShared.Tags("skill")));
            if (car.profile != null) car.profile.noAttack = true;
        }

        static Dictionary<string, object> VMitm(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_mitm_1", S2 = "skchr_mitm_2";
            var ks = VersionKitShared.KitSkills(chess, null, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "instant",
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        battle.AddDp(unit.ownerId, N(G(sbb, "cost")));
                        var car = MitmLivingCar(battle, unit);
                        if (car == null) return null;
                        var keys = new List<int>();
                        foreach (var (dr, dc) in MITM_ORTHO)
                        {
                            int r = car.tileR + dr, c = car.tileC + dc;
                            if (battle.grid.InRect(r, c)) keys.Add(r * Constants.COLS + c);
                        }
                        double amount = unit.s.atk * N(G(sbb, "aoe_damage_scale"), 1);
                        foreach (var e in battle.EnemiesOnTiles(keys, unit, new UnitProfile { canHitFly = true }))
                            battle.DealDamage(unit, e, Damage.MakeDamageInfo(M(
                                "amount", amount, "type", "phys", "tags", KitShared.Tags("mitm:blast"))));
                        battle.Retreat(car, "expired", true);
                        return null;
                    },
                };
                if (id == S2)
                {
                    double interval = N(G(sbb, "mitm_s_2[cost].interval"), 1.25);
                    double packets = N(G(sbb, "mitm_s_2[cost].display"), 12);
                    double per = N(G(sbb, "mitm_s_2[cost].cost"), 1);
                    double maxT = Math.Max(1, Math.Floor(N(G(sbb, "attack@max_target"), 1)));
                    return new SkillSpec
                    {
                        kind = "duration", duration = VersionKitShared.PosDur(rec),
                        mods = Mods("atkPct", N(G(sbb, "atk"))),
                        targeting = new TargetingSpec { maxTargets = maxT },
                        onStart = ctx =>
                        {
                            VersionKitShared.BeginDp(ctx.unit, "mitm:dp", interval, packets, per);
                            MitmApplyS2((Battle)ctx.battle, ctx.unit, sbb);
                            return null;
                        },
                        onTick = ctx =>
                        {
                            VersionKitShared.TickDp((Battle)ctx.battle, ctx.unit, "mitm:dp", ctx.dt);
                            MitmApplyS2((Battle)ctx.battle, ctx.unit, sbb);
                            return null;
                        },
                        onEnd = ctx =>
                        {
                            var battle = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            VersionKitShared.EndDp(battle, unit, "mitm:dp", ctx.reason);
                            var car = MitmLivingCar(battle, unit);
                            if (car == null) return null;
                            battle.RemoveBuff(car, "mitm:s2");
                            if (car.profile != null) car.profile.noAttack = false;
                            battle.Retreat(car, "expired", true);
                            return null;
                        },
                    };
                }
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    unit.mem["mitmGen"] = 0.0;
                    unit.mem["mitmWait"] = false;
                    unit.mem["mitmLeave"] = false;
                    unit.mem["mitmSweep"] = false;
                    void ClearOwned()
                    {
                        unit.mem["mitmGen"] = MemN(unit, "mitmGen") + 1;
                        unit.mem["mitmWait"] = false;
                        unit.mem["mitmSweep"] = true;
                        MitmSweep(battle, unit);
                        unit.mem["mitmSweep"] = false;
                        unit.mem["mitmCar"] = null;
                        unit.trait["reinforcement"] = null;
                    }
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(KitShared.Get(c, "unit"), unit)) return;
                        unit.mem["mitmLeave"] = false;
                        ClearOwned();
                        MitmTrySpawn(battle, unit);
                    }, -1, unit);
                    battle.On("death", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(KitShared.Get(c, "unit"), unit)) return;
                        unit.mem["mitmLeave"] = true;
                        ClearOwned();
                    }, 0, unit);
                    battle.Every(0.5, (b, __) =>
                    {
                        if (!KitShared.Up(unit)
                            || Json.Truthy(unit.mem.TryGetValue("mitmLeave", out var lv) ? lv : null)
                            || Json.Truthy(unit.mem.TryGetValue("mitmWait", out var wv) ? wv : null)
                            || MitmLivingCar(b, unit) != null) return;
                        MitmTrySpawn(b, unit);
                    }, unit);
                })));
        }
    }
}
