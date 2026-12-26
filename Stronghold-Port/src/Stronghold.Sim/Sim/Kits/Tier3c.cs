// Stronghold.Sim / Kits/Tier3c.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/chess_char_3_04（琳琅诗怀雅）、3_19（伺夜）、3_20（耶拉）、3_21（空弦）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        // =============================================================================================================
        // 3_04 琳琅诗怀雅
        static readonly List<object> SWIRE2_BOMB_GRID = new List<object>
        {
            KitShared.L(2.0, 0.0), KitShared.L(1.0, 0.0), KitShared.L(0.0, -2.0), KitShared.L(0.0, -1.0),
            KitShared.L(0.0, 0.0), KitShared.L(0.0, 1.0), KitShared.L(0.0, 2.0), KitShared.L(-1.0, 0.0),
            KitShared.L(-2.0, 0.0),
        };

        /// <summary>行商特性（每次成功付款的回调）。</summary>
        static Action<Battle, Unit> MerchantInstall(Action<Battle, Unit, double> onPay)
            => (battle, unit) =>
            {
                double iv = unit.profile.merchantInterval ?? 3;
                double cost = unit.profile.merchantCost ?? 3;
                battle.Every(iv, (b, __) =>
                {
                    if (!KitShared3.Alive(unit)) return;
                    var pl = b.GetPlayer(unit.ownerId);
                    if (pl == null) return;
                    if (pl.dp >= cost)
                    {
                        // 付款前让天赋改写费用（老鲤 有备无患）；cancel 则不付
                        var ctx = M("unit", unit, "cost", cost);
                        if (b.HasHook("merchantCost")) b.Emit("merchantCost", ctx);
                        double pay = KitShared.Num(KitShared.Get(ctx, "cost"), cost);
                        if (Json.Truthy(KitShared.Get(ctx, "cancel"))) return;
                        if (pl.dp < pay) { b.Retreat(unit, "merchant"); return; }
                        b.AddDp(unit.ownerId, -pay);
                        onPay(b, unit, pay);
                        b.Emit("merchantPay", M("unit", unit, "cost", pay));
                    }
                    else b.Retreat(unit, "merchant");
                }, unit);
            };

        static Dictionary<string, object> Swire2(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var d = D3(chess, def);
            var t0 = BB3(d, 0); var t1 = BB3(d, 1);
            string sel = KitShared3.SelectedId(chess, d);
            const string S1 = "skchr_swire2_1", S2 = "skchr_swire2_2", S3 = "skchr_swire2_3";
            double coinMax = N(G(bb, "sp"), 3);
            double coinCost = Math.Abs(N(G(bb, "attack@sp"), -1));
            if (coinCost == 0) coinCost = 1;
            var modTal = KitShared3.ModuleTalentBb(chess);
            double scale = N(G(bb, "atk_scale"), 1);
            double slug = N(G(bb, "sluggish"), 2);
            string tokenId = (G(G(chess, "skill"), "overrideTokenKey") as string);
            if (tokenId == null)
            {
                var toks = LA(d, "tokens");
                if (toks != null)
                    foreach (var x in toks)
                    {
                        var s = Convert.ToString(x, System.Globalization.CultureInfo.InvariantCulture) ?? "";
                        if (Regex.IsMatch(s, "gdtrap")) { tokenId = s; break; }
                    }
            }
            if (tokenId == null) tokenId = "token_10031_swire2_gdtrap";
            var tid = tokenId;

            void AddCoins(Battle battle, Unit unit, double n)
            {
                double before = MemN(unit, "coins");
                SetMem(unit, "coins", Math.Min(coinMax, before + n));
                if (MemN(unit, "coins") > before) KitShared3.FxAt(battle, "coin", unit, M("n", MemN(unit, "coins")));
            }

            Dictionary<string, object> BombKit(Unit owner, double switchT) => M(
                "skill", null,
                "trait", M("noAttack", true),
                "install", (Action<Battle, Unit>)((battle, bomb) =>
                {
                    TokenHolds.ChampagneHold(battle, bomb);
                    battle.On("tick", (_, __) =>
                    {
                        if (!bomb.alive || !bomb.deployed) return;
                        foreach (var e in battle.enemies)
                        {
                            if (!Targeting.CanTargetEnemy(bomb, e, TokenHolds.CHAMPAGNE_TRIGGER)) continue;
                            if (!Body.BodyOnTile((IBodyUnit)e, bomb.tileR, bomb.tileC)) continue;
                            double hits = battle.time - bomb.deployedAt >= switchT - 1e-9 ? 2 : 1;
                            for (int i = 0; i < hits && e.alive; i++)
                                battle.DealDamage(owner, e, KitShared.Dmg(owner.s.atk * scale, "phys", true, false, "skill", "trap"));
                            if (e.alive) battle.ApplyStatus(e, "sluggish", new StatusOpts { duration = slug, source = owner });
                            KitShared3.FxAt(battle, "explode", bomb,
                                M("src", (double)owner.id, "target", (double)e.id, "hits", hits, "consumed", true));
                            battle.Retreat(bomb, "expired", true);
                            break;
                        }
                    }, 0, bomb);
                }));

            double healRatio = Text3(G(G(d, "skill"), "description"), new Regex(@"血量不足(\d+)%"), 70) / 100;

            void InstallS1(Battle battle, Unit unit)
            {
                double hs = N(G(bb, "attack@heal_scale"), N(G(bb, "heal_scale"), 0));
                double nextAt = double.NegativeInfinity;

                Unit HealTarget()
                {
                    Unit best = null;
                    foreach (var a in battle.allyUnits)
                    {
                        if (!KitShared3.Alive(a) || a.hidden || a.kind == "device" || a.hpRatio >= healRatio) continue;
                        if (!ReferenceEquals(a, unit) && ((a.s.flags.TryGetValue("noHeal", out var nh) && nh)
                            || (a.profile != null && a.profile.noHeal))) continue;
                        if (ReferenceEquals(a, unit) && a.s.flags.TryGetValue("healFree", out var hf) && hf) continue;
                        if (Math.Max(Math.Abs(a.tileR - unit.tileR), Math.Abs(a.tileC - unit.tileC)) > 1) continue;
                        if (best == null || a.hpRatio < best.hpRatio
                            || (a.hpRatio == best.hpRatio && a.deploySeq < best.deploySeq)) best = a;
                    }
                    return best;
                }

                void TryHeal()
                {
                    if (!KitShared3.Alive(unit) || MemN(unit, "coins") < coinCost || !(hs > 0)
                        || battle.time < nextAt - 1e-9) return;
                    var best = HealTarget();
                    if (best == null) return;
                    SetMem(unit, "coins", MemN(unit, "coins") - coinCost);
                    nextAt = battle.time + unit.s.interval;
                    battle.Heal(unit, best, unit.s.atk * hs);
                    KitShared3.FxAt(battle, "coin", unit, M("n", MemN(unit, "coins"), "heal", (double)best.id, "skill", "swire2_1"));
                }

                battle.On("attack", (ctx, _) =>
                {
                    var c = (Dictionary<string, object>)ctx;
                    if (ReferenceEquals(G(c, "attacker"), unit)) TryHeal();
                }, -10, unit);
                battle.On("tick", (_, __) =>
                {
                    if (unit.deployed && unit.canAct && !(unit.trait.TryGetValue("hadTarget", out var ht) && Json.Truthy(ht)))
                        TryHeal();
                }, 0, unit);
            }

            List<int> BombTiles(Battle battle, Unit unit)
            {
                var outp = new List<int>();
                foreach (var k in KitShared3.GridKeys(SWIRE2_BOMB_GRID, unit))
                {
                    int r = k / Constants.COLS, c = k % Constants.COLS;
                    if (KitShared3.FreeTile(battle, r, c) && KitShared3.GroundTile(battle, r, c)) outp.Add(k);
                }
                return outp;
            }

            bool HasCoin(Battle battle, Unit unit)
                => MemN(unit, "coins") >= coinCost && !(battle.time < MemN(unit, "bombHold", -1));

            bool ThrowDue(Battle battle, Unit unit) => HasCoin(battle, unit) && BombTiles(battle, unit).Count > 0;

            void InstallS2(Battle battle, Unit unit)
            {
                double switchT = N(G(G(G(battle.TokenDef(tid, unit), "skill"), "bb"), "duration_switch"), 3);
                var ground = unit.profile.Clone();
                ground.canHitFly = false;
                battle.On("tick", (_, __) =>
                {
                    if (!KitShared3.Alive(unit) || !unit.canAct || unit.atkCd > 1e-9) return;
                    if (unit.s.flags.TryGetValue("disarm", out var dis) && dis) return;
                    if (!HasCoin(battle, unit)) return;
                    var keys = BombTiles(battle, unit);
                    if (keys.Count == 0) return;
                    var free = new HashSet<int>(keys);
                    int? key = null;
                    foreach (var e in KitShared3.EnemiesOn(battle, unit, keys, 0, ground))
                    {
                        int k = (int)(Math.Floor(e.y + 0.5) * Constants.COLS + Math.Floor(e.x + 0.5));
                        if (!e.isFlying && free.Contains(k)) { key = k; break; }
                    }
                    if (key == null) key = battle.rng.Pick(keys);
                    var bomb = battle.SpawnToken(unit, tid, key.Value / Constants.COLS, key.Value % Constants.COLS,
                        M("untargetable", true, "kit", BombKit(unit, switchT)));
                    if (bomb == null) { SetMem(unit, "bombHold", battle.time + unit.s.interval); return; }
                    SetMem(unit, "coins", MemN(unit, "coins") - coinCost);
                    KitShared3.FxAt(battle, "summon", bomb,
                        M("src", (double)unit.id, "token", tid, "coins", MemN(unit, "coins")));
                }, 0, unit);
            }

            void InstallS3(Battle battle, Unit unit)
            {
                battle.On("kill", (ctx, _) =>
                {
                    var c = (Dictionary<string, object>)ctx;
                    var victim = G(c, "victim") as Unit;
                    if (ReferenceEquals(G(c, "killer"), unit) && victim != null && victim.side == "enemy"
                        && unit.skill != null && unit.skill.active)
                        AddCoins(battle, unit, 1);
                }, 0, unit);
            }

            var trait = new Dictionary<string, object>(StringComparer.Ordinal);
            if (sel == S2 || sel == null)
                trait["canAttack"] = (Func<IAiBattle, Unit, bool>)((battle, unit) => !ThrowDue((Battle)battle, unit));
            trait["install"] = MerchantInstall((battle, unit, cost) =>
            {
                if (modTal != null && N(G(modTal, "atk")) > 0)
                    battle.AddBuff(unit, M("key", "trait:swire2_module", "refresh", "stack", "stacks", 1.0,
                        "maxStacks", Math.Max(1, N(G(modTal, "max_stack_cnt"), 5)), "mods", Mods("atkPct", N(G(modTal, "atk")))));
                if (unit.skill == null || !unit.skill.active) return;
                AddCoins(battle, unit, N(G(t0, "trait_sp"), 1));
                battle.AddBuff(unit, M("key", "talent:swire2_buyer", "refresh", "stack", "stacks", 1.0,
                    "maxStacks", Math.Max(1, N(G(t0, "max_stack_cnt"), 8)), "mods", Mods("atkPct", N(G(t0, "atk")))));
            });

            return M(
                "skill", new SkillSpec { kind = "passive" },
                "skills", KitShared3.AltSkills(chess, d, bb,
                    (S1, s => new SkillSpec { kind = "passive" }),
                    (S3, s => new SkillSpec { kind = "toggle", attack = M("hits", 2.0) })),
                "trait", trait,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (sel == S1) { InstallS1(battle, unit); return; }
                    if (sel == S3) { InstallS3(battle, unit); return; }
                    if (sel != S2 && sel != null) return;
                    InstallS2(battle, unit);
                }),
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G(c, "unit"), unit)) return;
                            SetMem(unit, "coins", 0.0);
                            if (unit.skill != null && unit.skill.kind == "passive") AddCoins(battle, unit, N(G(t0, "sp"), 1));
                        }, 0, unit);
                        battle.On("skillStart", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G(c, "unit"), unit) && unit.skill != null && unit.skill.kind != "passive")
                                AddCoins(battle, unit, N(G(t0, "sp"), 1));
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G(c, "unit"), unit)) SetMem(unit, "saveCount", 0.0);
                        }, 0, unit);
                        battle.On("fatal", (ctx, _) =>
                        {
                            var f = (FatalCtx)ctx;
                            if (!ReferenceEquals(f.unit, unit) || f.prevented) return;
                            double n = MemN(unit, "saveCount");
                            double cost = Math.Abs(N(G(t1, "cost"), -5)) * DetMath.Powi(N(G(t1, "cost_multi"), 2), n);
                            var pl = battle.GetPlayer(unit.ownerId);
                            if (pl == null || pl.dp + 1e-9 < cost) return;
                            battle.AddDp(unit.ownerId, -cost);
                            SetMem(unit, "saveCount", n + 1);
                            f.prevented = true;
                            unit.hp = Math.Max(1, unit.s.maxHp * N(G(t1, "hp_ratio"), 0.7));
                            KitShared3.FxAt(battle, "revive", unit, M("cost", cost));
                        }, 0, unit);
                    })));
        }

        // =============================================================================================================
        // 3_19 伺夜
        sealed class VigilGift
        {
            public double scale, dp;
            public bool paid;
        }

        static Dictionary<string, object> Vigil(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var d = D3(chess, def);
            string sel = KitShared3.SelectedId(chess, d);
            var t0 = (LA(d, "talents") is List<object> tl && tl.Count > 0 ? tl[0] as Dictionary<string, object> : null)
                     ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var t1 = BB3(d, 1);
            var t0bb = O(t0, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            string wolfId = (G(t0, "tokenKey") as string);
            if (wolfId == null)
            {
                var toks = LA(d, "tokens");
                if (toks != null)
                    foreach (var x in toks)
                    {
                        var s = Convert.ToString(x, System.Globalization.CultureInfo.InvariantCulture) ?? "";
                        if (Regex.IsMatch(s, "wolf")) { wolfId = s; break; }
                    }
            }
            if (wolfId == null) wolfId = "token_10028_vigil_wolf";
            double initial = KitShared3.TextCount(G(t0, "description"), new Regex(@"初始(\d+|[一二两三四五])只"), 2, "initial-pack");
            double maxWolves = KitShared3.TextCount(G(t0, "description"), new Regex(@"至多(\d+)只"), 3, "at-most-pack");
            double hits = KitShared3.TextCount(G(G(d, "skill"), "description"), new Regex(@"(\d+|[一二两三四五])连击"), 3, "combo");
            double bonus = N(G(bb, "attack@vigil_s_3.atk_scale"), 0);
            double pen = N(G(t1, "def_penetrate_fixed"), 0);

            Unit WolfOf(Unit u) => u.trait.TryGetValue("reinforcement", out var rv) && rv is Unit r && r.alive ? r : null;
            Unit PackOf(Unit u)
            {
                var w = u.trait.TryGetValue("reinforcement", out var rv) ? rv as Unit : null;
                return w != null && (w.alive || TokenHolds.WolfTacticalPoint(w) != null) ? w : null;
            }

            Dictionary<string, object> WolfKit(Unit vigil) => M(
                "skill", null,
                "trait", M("hitsFn", (Func<IAiBattle, Unit, AttackInfo, double>)((b, w, info) =>
                    Math.Max(1, MemN(w, "wolves", 1)))),
                "install", (Action<Battle, Unit>)((battle, w) =>
                {
                    SetMem(w, "wolfCapacity", maxWolves);
                    var tal = LA(w.def, "talents");
                    var wb = (tal != null && tal.Count > 0 ? O(tal[0], "bb") : null) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                    double per = N(G(wb, "block_cnt"), N(G(wb, "vigil_wolf_t_1_enhance[trigger].block_cnt"), 1));
                    double grow = TokenHolds.WolfShadowInterval(w.def);

                    void Apply()
                    {
                        SetMem(w, "shadows", MemN(w, "wolves"));
                        battle.AddBuff(w, M("key", "token:wolves", "mods", Mods("blockCnt", per * MemN(w, "wolves")), "allowDead", true));
                    }

                    SetMem(w, "addWolf", (Action)(() =>
                    {
                        if (!w.alive || MemN(w, "wolves") >= maxWolves) return;
                        SetMem(w, "wolves", MemN(w, "wolves") + 1);
                        Apply();
                        KitShared3.FxAt(battle, "summon", w, M("src", (double)vigil.id, "wolves", MemN(w, "wolves")));
                    }));
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(G(c, "unit"), w)) return;
                        var back = w.mem.TryGetValue("wolfReturn", out var bv) ? bv as Dictionary<string, object> : null;
                        SetMem(w, "wolves", back != null ? 1.0 : Math.Max(1, Math.Min(maxWolves, initial)));
                        Apply();
                        if (back != null && G(back, "src") == null)
                            KitShared3.FxAt(battle, "summon", w, M("wolves", MemN(w, "wolves")));
                        int seq = w.deploySeq;
                        if (grow > 0)
                            battle.Every(grow, (b, sched) =>
                            {
                                if (!w.alive || w.deploySeq != seq) { sched.Cancel(); return; }
                                if (w.mem.TryGetValue("addWolf", out var av) && av is Action add) add();
                            }, w);
                    }, 20, w);
                    battle.On("fatal", (ctx, _) =>
                    {
                        var f = (FatalCtx)ctx;
                        if (!ReferenceEquals(f.unit, w) || f.prevented || MemN(w, "wolves") <= 1) return;
                        SetMem(w, "wolves", MemN(w, "wolves") - 1);
                        Apply();
                        f.prevented = true;
                        w.hp = w.s.maxHp;
                        KitShared3.FxAt(battle, "revive", w, M("wolves", MemN(w, "wolves")));
                    }, 0, w);
                    TokenHolds.InstallWolfTacticalPoint(battle, w, (b, u) =>
                    {
                        SetMem(u, "wolves", 0.0);
                        Apply();
                        KitShared3.FxAt(b, "wolfShadowLost", u, M("wolves", 0.0));
                    });
                    Dictionary<string, object> mod = null;
                    if (tal != null)
                        foreach (var t in tal)
                            if (t is Dictionary<string, object> td && O(td, "bb") != null
                                && O(td, "bb").ContainsKey("damage_scale")) { mod = O(td, "bb"); break; }
                    if (mod != null)
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (ReferenceEquals(c.target, w) && c.source != null && ReferenceEquals(c.source.blockedBy, w) && c.dmg != null)
                                c.dmg.mul *= N(G(mod, "damage_scale"), 1);
                        }, 0, w);
                }));

            double PackTaunt(Unit w)
            {
                if (!w.mem.TryGetValue("packTaunt", out var pv))
                {
                    double v = 0;
                    var tal = LA(w.def, "talents");
                    if (tal != null)
                        foreach (var t in tal)
                            if (t is Dictionary<string, object> td && O(td, "bb") != null && O(td, "bb").ContainsKey("taunt_level"))
                            { v = N(G(O(td, "bb"), "taunt_level")); break; }
                    SetMem(w, "packTaunt", v);
                    return v;
                }
                return N(pv);
            }

            void InstallPackMark(Battle battle, Unit unit)
            {
                var cur = new HashSet<Unit>();
                double LevelOf(Unit w) => w != null && KitShared3.Alive(w) && KitShared3.Alive(unit) ? PackTaunt(w) : 0;
                void Mark(Unit e, Unit w, double lvl) => battle.AddBuff(e, M("key", "token:pack_mark", "duration", 0.25,
                    "refresh", "extend", "mods", Mods("taunt", lvl), "source", w, "visible", true));
                battle.On("blocked", (ctx, _) =>
                {
                    var c = (Dictionary<string, object>)ctx;
                    var w = WolfOf(unit);
                    var lvl = ReferenceEquals(G(c, "blocker"), w) ? LevelOf(w) : 0;
                    var enemy = G(c, "enemy") as Unit;
                    if (lvl != 0 && enemy != null && enemy.alive) { Mark(enemy, w, lvl); cur.Add(enemy); }
                }, 0, unit);
                battle.Every(0.1, (b, __) =>
                {
                    var w = WolfOf(unit);
                    double lvl = LevelOf(w);
                    var next = new HashSet<Unit>();
                    if (lvl != 0)
                        foreach (var e in w.blocking)
                        {
                            if (!e.alive || e.side != "enemy" || !ReferenceEquals(e.blockedBy, w)) continue;
                            Mark(e, w, lvl);
                            next.Add(e);
                        }
                    foreach (var e in cur)
                    {
                        if (next.Contains(e)) continue;
                        var buff = e.FindBuff("token:pack_mark");
                        if (buff != null) battle.RemoveBuff(e, buff);
                    }
                    cur = next;
                }, unit, null, true);
            }

            bool AddShadow(Battle battle, Unit vigil, Unit w)
            {
                if (w.mem.TryGetValue("addWolf", out var av) && av is Action add) { add(); return true; }
                double n = Math.Max(1, MemN(w, "shadows", 1));
                if (n >= maxWolves) return false;
                var tal = LA(w.def, "talents");
                var wb = (tal != null && tal.Count > 0 ? O(tal[0], "bb") : null) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                double per = N(G(wb, "vigil_wolf_t_1_enhance[trigger].block_cnt"), N(G(wb, "block_cnt"), 1));
                SetMem(w, "shadows", n + 1);
                battle.AddBuff(w, M("key", "wolf:shadows", "persist", true, "allowDead", true, "refresh", "replace",
                    "mods", Mods("blockCnt", MemN(w, "shadows") * per)));
                KitShared3.FxAt(battle, "summon", w, M("src", (double)vigil.id, "wolves", MemN(w, "shadows")));
                return true;
            }

            void DpGain(Battle battle, Unit unit, double n)
            {
                if (n > 0) { battle.AddDp(unit.ownerId, n); KitShared3.FxAt(battle, "dp", unit, M("n", n)); }
            }

            void InstallCall(Battle battle, Unit unit)
            {
                battle.On("tick", (_, __) =>
                {
                    var sk = unit.skill;
                    if (!KitShared3.Alive(unit) || sk == null || !sk.ready || sk.active || !unit.canAct) return;
                    if (unit.s.flags.TryGetValue("silence", out var sil) && sil) return;
                    if (PackOf(unit) == null) return;
                    sk.Activate("SP_FULL");
                }, 0, unit);
            }

            void InstallGift(Battle battle, Unit unit)
            {
                battle.On("tick", (_, __) =>
                {
                    var sk = unit.skill;
                    var w = PackOf(unit);
                    if (!KitShared3.Alive(unit) || sk == null || !sk.ready || sk.active || !unit.canAct) return;
                    if (unit.s.flags.TryGetValue("silence", out var sil) && sil) return;
                    if (w == null || (w.mem.TryGetValue("vigilGift", out var vg0) && vg0 != null)) return;
                    sk.Activate("SP_FULL");
                }, 0, unit);
                battle.On("beforeAttack", (ctx, _) =>
                {
                    var c = (BeforeAttackCtx)ctx;
                    var w = WolfOf(unit);
                    if (w == null || !ReferenceEquals(c.attacker, w) || !(w.mem.TryGetValue("vigilGift", out var vg1) && vg1 != null)) return;
                    SetMem(w, "vigilGiftOn", w.mem["vigilGift"]);
                    w.mem["vigilGift"] = null;
                }, -100, unit);
                battle.On("hit", (ctx, _) =>
                {
                    var c = (HitCtx)ctx;
                    var g = c.source != null && c.source.mem.TryGetValue("vigilGiftOn", out var gv) ? gv as VigilGift : null;
                    if (g != null && c.dmg != null && c.dmg.isAttack && ReferenceEquals(c.source, WolfOf(unit))) c.dmg.mul *= g.scale;
                }, 0, unit);
                battle.On("kill", (ctx, _) =>
                {
                    var c = (Dictionary<string, object>)ctx;
                    var killer = G(c, "killer") as Unit;
                    var victim = G(c, "victim") as Unit;
                    var g = killer != null && killer.mem.TryGetValue("vigilGiftOn", out var gv) ? gv as VigilGift : null;
                    if (g == null || g.paid || victim == null || victim.side != "enemy") return;
                    if (!ReferenceEquals(killer, unit.trait.TryGetValue("reinforcement", out var rv) ? rv : null)) return;
                    g.paid = true;
                    DpGain(battle, unit, g.dp);
                }, 0, unit);
                battle.On("attack", (ctx, _) =>
                {
                    var c = (Dictionary<string, object>)ctx;
                    var attacker = G(c, "attacker") as Unit;
                    if (attacker != null && attacker.mem.TryGetValue("vigilGiftOn", out var ago) && ago != null
                        && ReferenceEquals(attacker, unit.trait.TryGetValue("reinforcement", out var rv) ? rv : null))
                        attacker.mem["vigilGiftOn"] = null;
                }, 0, unit);
            }

            var skill = new SkillSpec
            {
                kind = "duration",
                attack = M("hits", hits),
                onStart = ctx => { SetMem(ctx.unit, "vigilAcc", 0.0); SetMem(ctx.unit, "vigilDp", 0.0); return null; },
                onTick = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    double iv = KitShared.StepOf("interval", N(G(bb, "interval"), 1.5), 1.5);
                    double step = KitShared.StepOf("cost", N(G(bb, "cost"), 1), 1);
                    double cap = N(G(bb, "value"), 0);
                    if (!(iv > 0) || !(step > 0)) return null;
                    SetMem(unit, "vigilAcc", MemN(unit, "vigilAcc") + ctx.dt);
                    int guard = 0;
                    while (MemN(unit, "vigilAcc") >= iv - 1e-9 && MemN(unit, "vigilDp") + step <= cap + 1e-9
                           && guard++ < KitShared.STEP_PER_TICK)
                    {
                        SetMem(unit, "vigilAcc", MemN(unit, "vigilAcc") - iv);
                        SetMem(unit, "vigilDp", MemN(unit, "vigilDp") + step);
                        b.AddDp(unit.ownerId, step);
                    }
                    return null;
                },
                onEnd = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    double rest = N(G(bb, "value"), 0) - MemN(unit, "vigilDp");
                    if (ctx.reason == "duration" && rest > 1e-9)
                    {
                        b.AddDp(unit.ownerId, rest);
                        SetMem(unit, "vigilDp", MemN(unit, "vigilDp") + rest);
                    }
                    KitShared3.FxAt(b, "dp", unit, M("n", MemN(unit, "vigilDp")));
                    return null;
                },
            };

            return M(
                "trait", M("install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    void Spawn()
                    {
                        if (!KitShared3.Alive(unit) || PackOf(unit) != null) return;
                        var pieces = battle.allyUnits.Where(t => t.kind == "token" && t.defId == wolfId
                            && ReferenceEquals(t.ownerUnit, unit)
                            && !(t.mem.TryGetValue("isClone", out var ic) && Json.Truthy(ic))).ToList();
                        var live = pieces.FirstOrDefault(t => KitShared3.Alive(t));
                        if (live != null) { unit.trait["reinforcement"] = live; return; }
                        var waiting = pieces.FirstOrDefault(t => !t.alive && !t.removed);
                        if (waiting != null && battle.Redeploy(waiting, true))
                        {
                            unit.trait["reinforcement"] = waiting;
                            KitShared3.FxAt(battle, "summon", waiting,
                                M("src", (double)unit.id, "token", wolfId, "wolves", MemN(waiting, "shadows")));
                            return;
                        }
                        var board = pieces.FirstOrDefault(t => t.uid != null);
                        var tile = KitShared3.TacticalPoint(battle, unit, board != null ? new[] { board.homeR, board.homeC } : null);
                        if (tile == null) return;
                        var w = battle.SpawnToken(unit, wolfId, tile[0], tile[1], M("kit", WolfKit(unit)));
                        unit.trait["reinforcement"] = w;
                        if (w == null) return;
                        KitShared3.FxAt(battle, "summon", w, M("src", (double)unit.id, "token", wolfId, "wolves", MemN(w, "wolves")));
                    }
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (ReferenceEquals(G(c, "unit"), unit)) Spawn();
                    }, 0, unit);
                    InstallPackMark(battle, unit);
                    battle.On("death", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(G(c, "unit"), unit)) return;
                        var w = WolfOf(unit);
                        if (w != null) battle.Retreat(w, "expired", true);
                    }, 0, unit);
                })),
                "skill", skill,
                "skills", KitShared3.AltSkills(chess, d, bb,
                    ("skchr_vigil_1", s => new SkillSpec
                    {
                        kind = "instant",
                        trigger = "NEVER",
                        onStart = ctx =>
                        {
                            var b = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            DpGain(b, unit, N(G(O(s, "bb"), "cost"), 0));
                            var w = PackOf(unit);
                            if (w == null) return null;
                            if (!w.alive)
                            {
                                if (TokenHolds.WolfReturnNow(b, w, unit.id))
                                    KitShared3.FxAt(b, "summon", w, M("src", (double)unit.id, "wolves", MemN(w, "shadows")));
                                return null;
                            }
                            if (AddShadow(b, unit, w)) return null;
                            w.hp = w.s.maxHp;
                            KitShared3.FxAt(b, "revive", w, M("src", (double)unit.id, "wolves", MemN(w, "shadows")));
                            return null;
                        },
                    }),
                    ("skchr_vigil_2", s => new SkillSpec
                    {
                        kind = "instant",
                        trigger = "NEVER",
                        onStart = ctx =>
                        {
                            var b = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            DpGain(b, unit, N(G(O(s, "bb"), "cost"), 0));
                            var w = PackOf(unit);
                            if (w == null) return null;
                            double hr = N(G(O(s, "bb"), "vigil_wolf_s_2.hp_ratio"), 0);
                            if (hr > 0 && w.alive) b.Heal(w, w, w.s.maxHp * hr, new HealOpts { self = true });
                            SetMem(w, "vigilGift", new VigilGift
                            {
                                scale = N(G(O(s, "bb"), "vigil_wolf_s_2.atk_scale"), 1),
                                dp = N(G(O(s, "bb"), "vigil_wolf_s_2.cost"), 0),
                                paid = false,
                            });
                            KitShared3.FxAt(b, "buff", w, M("src", (double)unit.id, "skill", "vigil_2"));
                            return null;
                        },
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (sel == "skchr_vigil_1") InstallCall(battle, unit);
                    if (sel == "skchr_vigil_2") InstallGift(battle, unit);
                }),
                "talents", KitShared.L(
                    Talent((battle, unit) => { }),
                    Talent((battle, unit) =>
                    {
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            var w = WolfOf(unit);
                            if (w == null || pen <= 0 || c.dmg == null || !c.dmg.isAttack) return;
                            if (!ReferenceEquals(c.source, unit) && !ReferenceEquals(c.source, w)) return;
                            if (!ReferenceEquals(c.target.blockedBy, w)) return;
                            c.dmg.defIgnoreFlat += pen;
                        }, 0, unit);
                        battle.On("damaged", (ctx, _) =>
                        {
                            var c = (DamagedCtx)ctx;
                            var w = WolfOf(unit);
                            if (w == null || !(bonus > 0) || unit.skill == null || !unit.skill.active) return;
                            if (c.dmg == null || !c.dmg.isAttack) return;
                            if (!ReferenceEquals(c.source, unit) && !ReferenceEquals(c.source, w)) return;
                            var e = c.target;
                            if (e == null || e.side != "enemy" || !e.alive || !ReferenceEquals(e.blockedBy, w)) return;
                            battle.DealDamage(c.source, e, KitShared.Dmg(unit.s.atk * bonus, "arts", true, false, "skill", "vigilBonus"));
                        }, 0, unit);
                    })));
        }

        // =============================================================================================================
        // 3_20 耶拉
        public const string KJERA_DRONE_TAG = "kjera:drone";

        sealed class KjeraDrone
        {
            public Unit lockUnit;
            public double? scale;
        }

        sealed class KjeraRel
        {
            public string key;
            public object mul;
            public bool restart;
            public Dictionary<int, FunnelRamp> ramp;
            public double cd;
            public double? target;
            public double? scale;
            public List<KjeraDrone> drones;
        }

        static double KjeraStepMap(Dictionary<int, FunnelRamp> ramp, int id, double time, FunnelSpec f)
        {
            ramp.TryGetValue(id, out var prev);
            if (prev != null && prev.t == time) return prev.s;
            double s = prev == null ? f.init : Math.Min(f.max, prev.s + f.delta);
            ramp[id] = new FunnelRamp { s = s, t = time };
            return s;
        }

        static void KjeraAcquire(Battle battle, Unit unit, KjeraRel rel)
        {
            var prof = unit.profile;
            bool Ok(Unit e) => e != null && e.alive && Targeting.CanTargetEnemy(unit, e, prof);
            var cands = battle.EnemiesInKeys(unit.rangeKeys, unit, prof);
            foreach (var e in battle.BlockedTargets(unit, prof)) if (!cands.Contains(e)) cands.Add(e);
            Targeting.SortEnemyTargets(battle, unit, cands, prof != null ? prof.priority : null);
            var usable = cands.Where(Ok).ToList();
            var held = new HashSet<Unit>();
            foreach (var d in rel.drones)
            {
                if (d.lockUnit != null && Ok(d.lockUnit)) held.Add(d.lockUnit);
                else { d.lockUnit = null; d.scale = null; }
            }
            foreach (var d in rel.drones)
            {
                if (d.lockUnit != null) continue;
                var e = usable.FirstOrDefault(x => !held.Contains(x)) ?? usable.FirstOrDefault()
                        ?? rel.drones.FirstOrDefault(x => x.lockUnit != null)?.lockUnit;
                if (e == null) continue;
                held.Add(e);
                d.lockUnit = e;
                d.scale = null;
            }
        }

        /// <summary>3_20 心随意动（也供 op 版使用）。</summary>
        public static Dictionary<string, object> KjeraRelease(Dictionary<string, object> bb, bool restart, bool announce)
        {
            int n = 1 + (int)Math.Max(0, Math.Floor(N(G(bb, "attack@cnt"), 0)));
            double prob = N(G(bb, "attack@prob"), 0), cold = N(G(bb, "attack@cold"), 0);
            var skill = new SkillSpec
            {
                kind = "duration",
                mods = Mods("atkPct", N(G(bb, "atk"))),
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    string key = unit.profile.funnelMul != null ? "funnelMul" : "dmgMul";
                    object mul = key == "funnelMul" ? (object)unit.profile.funnelMul : unit.profile.dmgMul;
                    if (key == "funnelMul") unit.profile.funnelMul = null;
                    else unit.profile.dmgMul = null;
                    Dictionary<int, FunnelRamp> ramp = restart ? null : new Dictionary<int, FunnelRamp>();
                    if (ramp != null && unit.trait.TryGetValue("funnelMap", out var mv) && mv is Dictionary<int, FunnelRamp> src)
                        foreach (var kv in src) ramp[kv.Key] = new FunnelRamp { s = kv.Value.s, t = kv.Value.t };
                    var rel = new KjeraRel
                    {
                        key = key, mul = mul, restart = restart, ramp = ramp, cd = 0,
                        target = KitShared.NumOrNull(unit.trait.TryGetValue("funnelTarget", out var ft) ? ft : null),
                        scale = KitShared.NumOrNull(unit.trait.TryGetValue("funnelScale", out var fs) ? fs : null),
                        drones = Enumerable.Range(0, n).Select(_ => new KjeraDrone()).ToList(),
                    };
                    SetMem(unit, "kjeraRel", rel);
                    if (announce) KitShared3.FxAt(b, "drones", unit, M("n", (double)n));
                    return null;
                },
                onTick = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    var rel = unit.mem.TryGetValue("kjeraRel", out var rv) ? rv as KjeraRel : null;
                    if (rel == null || !unit.alive || unit.skill == null || !unit.skill.active) return null;
                    rel.cd = Math.Max(0, rel.cd - ctx.dt);
                    KjeraAcquire(b, unit, rel);
                    if (!rel.drones.Any(d => d.lockUnit != null) || rel.cd > 1e-9) return null;
                    rel.cd = unit.s.interval;
                    var f = unit.profile.funnel ?? new FunnelSpec();
                    foreach (var d in rel.drones)
                    {
                        if (d.lockUnit == null || !d.lockUnit.alive) continue;
                        double sc;
                        if (rel.restart)
                        {
                            d.scale = d.scale == null ? f.init : Math.Min(f.max, d.scale.Value + f.delta);
                            sc = d.scale.Value;
                        }
                        else sc = KjeraStepMap(rel.ramp, d.lockUnit.id, b.time, f);
                        KitShared3.FxAt(b, "drone", d.lockUnit, M("id", (double)unit.id));
                        var dmg = KitShared.Dmg(unit.s.atk * unit.s.atkScaleMul * sc, "arts", true, true, "skill", "drone", KJERA_DRONE_TAG);
                        dmg.isAttack = false;
                        b.DealDamage(unit, d.lockUnit, dmg);
                        if (d.lockUnit.alive && cold > 0 && b.rng.Chance(prob))
                            b.ApplyStatus(d.lockUnit, "cold", new StatusOpts { duration = cold, source = unit });
                    }
                    return null;
                },
                onEnd = ctx =>
                {
                    var unit = ctx.unit;
                    var rel = unit.mem.TryGetValue("kjeraRel", out var rv) ? rv as KjeraRel : null;
                    unit.mem["kjeraRel"] = null;
                    if (rel == null) return null;
                    unit.trait["funnelTarget"] = rel.target.HasValue ? (object)rel.target.Value : null;
                    unit.trait["funnelScale"] = rel.scale.HasValue ? (object)rel.scale.Value : null;
                    if (rel.ramp != null) unit.trait["funnelMap"] = rel.ramp;
                    if (rel.key == "funnelMul") unit.profile.funnelMul = rel.mul as Func<IAiBattle, Unit, Unit, double>;
                    else unit.profile.dmgMul = rel.mul;
                    return null;
                },
            };
            return M(
                "skill", skill,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    battle.On("damaged", (ctx, _) =>
                    {
                        var c = (DamagedCtx)ctx;
                        if (!(unit.mem.TryGetValue("kjeraRel", out var relv) && relv != null) || !ReferenceEquals(c.source, unit)
                            || c.target == null || !c.target.alive || c.dmg == null) return;
                        if (!c.dmg.isAttack || c.dmg.isSkill) return;
                        var tags = c.dmg.tags ?? new List<string>();
                        if (tags.Contains("addition") || tags.Contains("funnel") || tags.Contains(KJERA_DRONE_TAG)) return;
                        if (!(cold > 0) || !battle.rng.Chance(prob)) return;
                        battle.ApplyStatus(c.target, "cold", new StatusOpts { duration = cold, source = unit });
                    }, 0, unit);
                }));
        }

        static Dictionary<string, object> Kjera(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var d = D3(chess, def);
            var t0 = BB3(d, 0);
            var rel = KjeraRelease(bb, false, false);
            return M(
                "trait", M("funnelMul", (Func<IAiBattle, Unit, Unit, double>)((b, u, t) => KitShared3.FunnelMap((Battle)b, u, t))),
                "skill", rel["skill"],
                "skills", KitShared3.AltSkills(chess, d, bb,
                    ("skcom_atk_up[3]", s => KitShared3.StatSkill(s))),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    KitShared3.InstallFunnelPrune(battle, unit);
                    if (rel["install"] is Action<Battle, Unit> inst) inst(battle, unit);
                }),
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(G(c, "unit"), unit)) return;
                        int low = 0;
                        foreach (var k in unit.baseRangeKeys ?? new List<int>())
                        {
                            int r = k / Constants.COLS, cc = k % Constants.COLS;
                            if (battle.grid.InRect(r, cc) && battle.grid.IsLow(r, cc)) low++;
                        }
                        double atk = low >= N(G(t0, "cnt"), 2)
                            ? N(G(t0, "kjera_t_1[high].atk"), N(G(t0, "atk")))
                            : N(G(t0, "atk"));
                        battle.AddBuff(unit, M("key", "talent:kjera_brow", "mods", Mods("atkPct", atk)));
                    }, 0, unit);
                })));
        }

        // =============================================================================================================
        // 3_21 空弦
        const double ARCHET_AROUND_R = 1.5;

        static double ProfileMul(Battle battle, Unit unit, Unit target)
        {
            object f = unit.profile != null ? unit.profile.dmgMul : null;
            object m = f is Func<IAiBattle, Unit, Unit, double> fn
                ? fn(battle, unit, target)
                : f;
            return m is double d && !double.IsNaN(d) && !double.IsInfinity(d) ? d : 1;
        }

        static List<Unit> EnemiesAround(Battle battle, Unit unit, double x, double y, double r, HashSet<Unit> skip = null)
        {
            var outp = battle.FoesInRadius(x, y, r)
                .Where(e => !(skip != null && skip.Contains(e)))
                .Where(e => Targeting.CanTargetEnemy(unit, e, new UnitProfile { canHitFly = true }))
                .ToList();
            return outp.OrderBy(e => Body.BodyDist((IBodyUnit)e, x, y))
                .ThenBy(e => e.spawnSeq != 0 ? e.spawnSeq : e.id).ToList();
        }

        static Dictionary<string, object> Archet(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var d = D3(chess, def);
            var t0 = BB3(d, 0); var t1 = BB3(d, 1);
            var mod = KitShared3.ModuleTalentBb(chess);
            var skill = new SkillSpec
            {
                kind = "duration",
                mods = Mods("atkPct", N(G(bb, "atk"))),
                attack = M("hits", Math.Max(1, Math.Floor(N(G(bb, "attack@times"), 1)))),
            };
            var tg = new TargetingSpec();
            bool hasTg = false;
            if (N(G(bb, "ability_range_forward_extend")) > 0)
            {
                tg.rangeExtend = Math.Floor(N(G(bb, "ability_range_forward_extend")) + 0.5);
                hasTg = true;
            }
            if (N(G(bb, "attack@max_target")) > 1)
            {
                tg.maxTargets = Math.Floor(N(G(bb, "attack@max_target")));
                hasTg = true;
            }
            if (hasTg) skill.targeting = tg;

            void Hit(Battle battle, Unit unit, Unit e, double scale, string tag)
                => battle.DealDamage(unit, e, KitShared.Dmg(unit.s.atk * scale * ProfileMul(battle, unit, e),
                    "phys", true, true, "skill", tag));

            var kit = M(
                "skill", skill,
                "skills", KitShared3.AltSkills(chess, d, bb,
                    ("skchr_archet_1", s =>
                    {
                        int more = (int)Math.Max(0, Math.Floor(N(G(O(s, "bb"), "max_target"), 4)) - 1);
                        double sc2 = N(G(O(s, "bb"), "atk_scale_2"), 1);
                        return new SkillSpec
                        {
                            kind = KitShared3.InstantKindOf(s),
                            attack = M("atkScale", N(G(O(s, "bb"), "atk_scale"), 1),
                                "onHit", (Func<SkillHitCtx, object>)(c =>
                                {
                                    var b = (Battle)c.battle;
                                    double cx = c.target != null ? c.target.x : c.x;
                                    double cy = c.target != null ? c.target.y : c.y;
                                    if (double.IsNaN(cx) || double.IsInfinity(cx) || double.IsNaN(cy) || double.IsInfinity(cy)
                                        || !(more > 0)) return null;
                                    var skip = new HashSet<Unit> { c.target };
                                    var others = EnemiesAround(b, c.unit, cx, cy, ARCHET_AROUND_R, skip).Take(more).ToList();
                                    foreach (var e in others) Hit(b, c.unit, e, sc2, "archetScatter");
                                    if (others.Count > 0)
                                        KitShared3.FxAt(b, "volley", c.unit,
                                            M("targets", others.Select(e => (object)(double)e.id).ToList(), "skill", "archet_1"));
                                    return null;
                                })),
                        };
                    }),
                    ("skchr_archet_2", s =>
                    {
                        double times = Math.Max(1, Math.Floor(N(G(O(s, "bb"), "times"), 5)));
                        double sc = N(G(O(s, "bb"), "atk_scale"), 1);
                        return new SkillSpec
                        {
                            kind = KitShared3.InstantKindOf(s),
                            onStart = ctx =>
                            {
                                var b = (Battle)ctx.battle;
                                var unit = ctx.unit;
                                var first = KitShared3.EnemiesOn(b, unit, unit.rangeKeys, 1, unit.profile).FirstOrDefault();
                                if (first == null) return null;
                                var seen = new HashSet<Unit>();
                                void Fire(Unit fromUnit, double? fx, double? fy, Unit target, double nn)
                                {
                                    seen.Add(target);
                                    b.AddProjectile(new Projectile
                                    {
                                        fromUnit = fromUnit, fromX = fx ?? 0, fromY = fy ?? 0,
                                        target = target, speed = 16, visual = "arrow", source = unit, hitDead = true,
                                        onHit = c =>
                                        {
                                            var t = c.target;
                                            if (t != null && t.alive)
                                                for (int i = 0; i < nn && t.alive; i++)
                                                    Hit(b, unit, t, sc, "archetPursuit");
                                            if (nn <= 1) return;
                                            var next = EnemiesAround(b, unit, c.x, c.y, ARCHET_AROUND_R, seen).FirstOrDefault();
                                            if (next != null) Fire(null, c.x, c.y, next, nn - 1);
                                        },
                                    });
                                }
                                Fire(unit, null, null, first, times);
                                KitShared3.FxAt(b, "volley", unit, M("target", (double)first.id, "skill", "archet_2"));
                                return null;
                            },
                        };
                    })),
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        SetMem(unit, "archetTactics", true);
                        battle.Every(N(G(t0, "interval"), 2.5), (b, __) =>
                        {
                            if (!KitShared3.Alive(unit) || !KitShared3.IsLeader(b, unit, "archetTactics")) return;
                            foreach (var a in b.Allies(unit.ownerId))
                                if (a.kind == "op" && (G(a.def, "profession") as string) == "SNIPER"
                                    && a.skill != null && a.skill.spType == "attack")
                                    KitShared.GiveSp(a, N(G(t0, "sp"), 1), "talent");
                        }, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G(c, "unit"), unit)) return;
                            battle.AddBuff(unit, M("key", "talent:archet_shield", "shieldHits", 1.0, "visible", true,
                                "onRemove", (BuffHook)((buff, bobj, u) =>
                                {
                                    if (buff.shieldHits > 0 || !u.alive) return;
                                    KitShared.GiveSp(u, N(G(t1, "sp")), "talent");
                                    KitShared3.FxAt((Battle)bobj, "shieldBreak", u);
                                })));
                            KitShared3.FxAt(battle, "shield", unit);
                        }, 0, unit);
                    })));
            if (mod != null && N(G(mod, "attack_speed")) > 0)
                kit["install"] = KitShared3.GroundAspd("trait:archet_ground", N(G(mod, "attack_speed")));
            return kit;
        }
    }
}
