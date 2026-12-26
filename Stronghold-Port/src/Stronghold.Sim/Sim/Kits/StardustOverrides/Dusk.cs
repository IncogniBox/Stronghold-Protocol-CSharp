using System;
using System.Collections.Generic;
using System.Linq;
using static Stronghold.Sim.KitShared;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace Stronghold.Sim
{
    internal static partial class StardustOverrides
    {
        const string Brush = "skchr_dusk_1", Wash = "skchr_dusk_2", Form = "skchr_dusk_3";

        static Content.KitBuilder Dusk(Content.KitBuilder _) => (bb, chess, def) =>
        {
            SkillSpec Timed(string id)
            {
                var record = SkillRec(chess, id);
                var values = SkillBbOf(chess, id);
                var mods = M("atkPct", Num(Get(values, "atk")));
                if (id == Wash)
                    mods["batPct"] = Num(Get(values, "attack_interval"), .8) / Num(Get(Get(chess, "stats"), "bat"), 1.6) - 1;
                return new SkillSpec
                {
                    kind = "duration",
                    mods = mods,
                    targeting = new TargetingSpec { rangeGrid = Get(record, "rangeGrid"), noRangeExtend = true },
                    attack = id == Wash
                        ? M("splashRadius", Get(values, "splash_radius"), "splashScale", Get(values, "splash_scale"),
                            "onEachHit", (Func<SkillHitCtx, object>)(hit => WashStun(hit.battle, hit.unit, hit.target,
                                hit.kind, Num(Get(values, "stun_duration"), .3))))
                        : M(),
                };
            }
            var skills = M(Brush, new SkillSpec
            {
                kind = "charges", charges = 1.0,
                // Resolve once per attack over all summons instead of hitting the selected enemy.
                attack = M("projectile", "none", "hitsFn", (Func<IAiBattle, Unit, AttackInfo, double>)((a,u,i) => 0)),
            }, Wash, Timed(Wash), Form, Timed(Form));
            return M("skills", skills, "skill", Get(skills, Get(Get(def, "skill"), "id") as string ?? Wash),
                "talents", L(M("install", (Action<Battle, Unit>)((b, u) => new DuskSummons(b, u, chess).Install()))),
                "install", (Action<Battle, Unit>)((b, u) => KitShared5.ModuleRangeUp(b, u, chess)));
        };

        static object WashStun(IAiBattle battle, Unit source, Unit target, string kind, double duration)
        {
            if (target.alive && target.side == "enemy" && (kind == "main" || kind == "splash")
                && !target.buffs.Any(buff => buff.status == "stun" && buff.timeLeft >= duration))
                battle.ApplyStatus(target, "stun", new StatusOpts { duration = duration, source = source, refresh = "replace" });
            return null;
        }

        sealed class DuskSummons
        {
            const string Token = "token_10015_dusk_drgn";
            readonly Battle b;
            readonly Unit owner;
            readonly Map realm, ink;
            readonly double blockedScale;
            readonly List<Unit> live = new List<Unit>();
            readonly Dictionary<Unit, object> grids = new Dictionary<Unit, object>();
            readonly List<object> wide = new List<object>();
            int generation;
            bool Active => owner.skill.active;
            bool Washing => Active && owner.skill.id == Wash;
            bool Shaping => Active && owner.skill.id == Form;
            double Param(string key) => Num(Get(owner.skill.bb, key));
            double TokenLimit => Num(Get(realm, "max_token_cnt"), 2) + (Washing ? Param("token_bonus") : 0);
            double brushUntil;
            const string SpeedKey = "dusk:form-speed";
            public DuskSummons(Battle battle, Unit unit, Map chess)
            {
                b = battle;
                owner = unit;
                blockedScale = ModuleOn(chess) ? Num(Get(TraitBb(chess), "atk_scale"), 1) : 1;
                realm = TalentBb(chess, 0);
                ink = TalentBb(chess, 1);
                for (int r = -1; r <= 1; r++)
                    for (int c = -1; c <= 1; c++) wide.Add(L((double)r, (double)c));
            }

            HashSet<int> OwnRange()
            {
                var keys = new HashSet<int>(Targeting.AbsoluteRangeKeys(
                    owner.liveRangeGrid ?? owner.rangeGrid, owner.tileR, owner.tileC, owner.dir, 0));
                if (Washing)
                    foreach (var t in live.Where(Up)) keys.UnionWith(t.rangeKeys);
                return keys;
            }

            void SyncExtraRange()
            {
                if (!Up(owner) || (live.Count == 0 && owner.extraRangeKeys == null)) return;
                var keys = Blocked();
                if (Washing)
                    keys = keys.Concat(live.Where(Up).SelectMany(t => t.rangeKeys)).Distinct().OrderBy(k => k).ToList();
                if (owner.extraRangeKeys == null ? keys.Count > 0 : !owner.extraRangeKeys.SequenceEqual(keys))
                    b.SetExtraRange(owner, keys);
            }

            static int Cell(Unit e) => (int)Math.Floor(e.y + 0.5) * Constants.COLS + (int)Math.Floor(e.x + 0.5);
            List<int> Blocked() => live.SelectMany(t => t.blocking.Where(e => e.alive && e.blockedBy == t))
                .Select(Cell).Distinct().OrderBy(k => k).ToList();

            bool Free(int k)
            {
                int r = k / Constants.COLS, c = k % Constants.COLS;
                return b.grid.InRect(r, c) && !b.IsReservedTile(r, c) && b.grid.CanStand(r, c, false)
                    && !b.grid.IsObstacle(r, c);
            }

            void SetRange(Unit t)
            {
                t.rangeGrid = Active ? wide : grids[t];
                t.profile.splashRadius = Washing ? Param("splash_radius") : 0;
                t.profile.splashScale = Washing ? Param("splash_scale") : 1;
                if (Washing)
                {
                    b.AddBuff(t, M("key", "dusk:wash", "mods", M("batPct", Param("attack_interval") / t.@base["bat"] - 1)));
                    t.profile.onEachHit = (battle, source, target, hit) =>
                        WashStun(battle, source, target, hit.kind, Param("stun_duration"));
                }
                else if (owner.skill.id == Wash)
                {
                    b.RemoveBuff(t, "dusk:wash");
                    t.profile.onEachHit = null;
                }
                b.RefreshRange(t);
            }

            bool Spawn(int cell)
            {
                if (!Free(cell)) return false;
                // The built-in token kit enforces a one-token limit and expiry. Realm owns both here.
                var t = b.SpawnToken(owner, Token, cell / Constants.COLS, cell % Constants.COLS, M("anySource", true, "kit", M("skill", null)));
                if (t == null) return false;
                live.Add(t);
                grids[t] = t.rangeGrid;
                SetRange(t);
                if (Washing) SyncExtraRange();
                b.Fx("summon", M("x", t.x, "y", t.y, "id", (double)t.id, "src", (double)owner.id));
                return true;
            }

            void Stack(Unit enemy, string key, string mod, double value, double seconds)
            {
                b.AddBuff(enemy, M("key", "dusk:" + key, "refresh", "stack", "maxStacks", Num(Get(ink, "max_stacks"), 3),
                    "duration", seconds, "mods", M(mod, value)));
            }

            void Burst(Unit t, double bonus = 0)
            {
                // One impact per burst, independent of the number of enemies hit or the token's lifetime.
                b.Fx("duskInkBurst", M("x", t.x, "y", t.y, "src", (double)owner.id));
                double amount = owner.s.atk * (Num(Get(ink, "atk_scale"), 1.1) + bonus);
                foreach (var e in b.EnemiesInKeys(t.rangeKeys, owner, new UnitProfile { canHitFly = true }).ToArray())
                {
                    if (!e.alive) continue;
                    double dealt = b.DealDamage(owner, e, b.MakeDamage(M("amount", amount, "type", "arts",
                        "tags", Tags("talent", "dusk:ink"))));
                    if (dealt > 0 && e.alive)
                        Stack(e, "slow", "moveMul", 1 - Num(Get(ink, "slow"), .4) * (Washing ? 1 + Param("slow_bonus") : 1), Num(Get(ink, "slow_duration"), 6));
                }
            }

            void Reset(Unit t)
            {
                if (!Up(t)) return;
                int old = t.tileR * Constants.COLS + t.tileC;
                Burst(t);
                if (!Up(owner) || !Up(t)) return;
                b.Retreat(t, "reset", true);
                Spawn(old);
            }

            List<int> EnemyTiles(List<int> free) =>
                free.Where(k => b.enemies.Any(e => e.alive && !e.hidden && Cell(e) == k)).ToList();

            bool SummonOnStart()
            {
                // Use the activated skill's own grid, excluding cells added for blocked targets.
                var range = OwnRange();
                var free = range.Where(Free).OrderBy(k => k).ToList();
                if (free.Count == 0) return false;
                var enemies = b.enemies.Where(e => e.alive && !e.hidden && Body.BodyInRange(e, range))
                    .Select(Cell).Distinct().ToList();
                int Distance(int k) => enemies.Count == 0 ? 0 : enemies.Min(e =>
                    Math.Max(Math.Abs(k / Constants.COLS - e / Constants.COLS),
                             Math.Abs(k % Constants.COLS - e % Constants.COLS)));
                foreach (var group in free.GroupBy(Distance).OrderBy(g => g.Key))
                {
                    var cells = group.ToList();
                    while (cells.Count > 0)
                    {
                        int cell = cells.Count == 1 ? cells[0] : b.rng.Pick(cells);
                        if (Spawn(cell)) return true;
                        cells.Remove(cell);
                    }
                }
                return false;
            }

            void Summon(int? hint = null)
            {
                if (!Up(owner)) return;
                if (live.Count < TokenLimit)
                {
                    if (!hint.HasValue)
                    {
                        if (SummonOnStart()) return;
                    }
                    else
                    {
                        if (Spawn(hint.Value)) return;
                        var free = OwnRange().Where(Free).OrderBy(k => k).ToList();
                        var occupied = EnemyTiles(free);
                        if (free.Count > 0 && Spawn(b.rng.Pick(occupied.Count > 0 ? occupied : free))) return;
                    }
                }
                var low = live.OrderBy(t => t.hpRatio).ThenBy(t => t.id).FirstOrDefault();
                if (low != null) Reset(low);
            }

            void BrushAttack()
            {
                brushUntil = b.time + Param("extra_duration");
                double amount = owner.s.atk * Param("atk_scale");
                var tokens = live.Where(Up).ToArray();
                var cells = tokens.SelectMany(t => Targeting.AbsoluteRangeKeys(wide, t.tileR, t.tileC, t.dir, 0));
                var targets = b.EnemiesInKeys(cells.Distinct(), owner, new UnitProfile { canHitFly = true });
                foreach (var e in targets.Distinct()) if (e.alive) Arts(owner, e, amount);
                foreach (var t in tokens) if (Up(t)) Arts(owner, t, amount);
            }
            void Arts(Unit source, Unit target, double amount) =>
                b.DealDamage(source, target, b.MakeDamage(M("amount", amount, "type", "arts",
                    "isSkill", true, "tags", Tags("skill", "dusk:brush"))));

            void Rebirth(Unit t, bool byOwner, bool nearby)
            {
                if (!byOwner && !b.rng.Chance(Param("revive_prob"))) return;
                if (byOwner)
                {
                    b.AddBuff(owner, M("key", SpeedKey, "refresh", "stack", "maxStacks", Param("aspd_stacks"),
                        "mods", M("aspd", Param("aspd"))));
                    if (!nearby)
                    {
                        var occupied = EnemyTiles(OwnRange().Where(Free).OrderBy(k => k).ToList());
                        if (occupied.Count > 0 && Spawn(b.rng.Pick(occupied))) return;
                    }
                }
                Spawn(Cell(t));
            }
            void Death(object ctx)
            {
                var u = Get(ctx, "unit") as Unit;
                bool killed = Equals(Get(ctx, "reason"), "killed");
                if (u == owner)
                {
                    generation++;
                    foreach (var t in live.ToArray()) b.Retreat(t, "expired", true);
                    b.SetExtraRange(owner, null);
                }
                else if (u != null && live.Contains(u))
                {
                    bool revive = killed && Up(owner) && Shaping;
                    bool nearby = revive && b.enemies.Any(e => e.alive && !e.hidden && Body.BodyInRange(e, u.rangeKeySet));
                    if (killed && Up(owner)) Burst(u);
                    live.Remove(u);
                    grids.Remove(u);
                    if (Washing) SyncExtraRange();
                    if (revive && Up(owner)) Rebirth(u, Get(ctx, "killer") == owner, nearby);
                }
                else if (killed && u?.side == "enemy" && Up(owner) && Body.BodyInRange(u, OwnRange()))
                {
                    // Resolve chained kills after the current reset has finished replacing its token.
                    int hint = Cell(u), epoch = generation;
                    b.After(0.1, (_, __) => { if (generation == epoch) Summon(hint); }, owner);
                }
            }

            public void Install()
            {
                // Apply the trait to the owner's arts hit, never to a summon or friendly target.
                if (blockedScale != 1)
                    b.On("hit", (ctx, _) =>
                    {
                        var hit = (HitCtx)ctx;
                        if (hit.source == owner && hit.dmg?.type == "arts" && hit.target?.side == "enemy"
                            && hit.target.blockedBy != null && live.Contains(hit.target.blockedBy))
                            hit.dmg.amount *= blockedScale;
                    }, 0, owner);
                b.On("death", (ctx, _) => Death(ctx), 0, owner);
                b.On("skillStart", (ctx, _) =>
                {
                    if (Get(ctx, "unit") != owner) return;
                    if (live.Count == 0) SummonOnStart();
                    else
                    {
                        foreach (var t in live) SetRange(t);
                        foreach (var t in live.ToArray()) Reset(t);
                    }
                    // Resolve the two skill summons after the normal talent triggers.
                    if (Shaping)
                        for (int i = 0; i < Param("summon_count"); i++) Summon();
                }, 0, owner);
                b.On("skillEnd", (ctx, _) =>
                {
                    if (Get(ctx, "unit") != owner) return;
                    foreach (var t in live) SetRange(t);
                    if (owner.skill.id == Wash) SyncExtraRange();
                    if (owner.skill.id == Form) b.RemoveBuff(owner, SpeedKey);
                }, 0, owner);
                b.On("damaged", (ctx, _) =>
                {
                    var hit = (DamagedCtx)ctx;
                    if (!Active || hit.amount <= 0 || hit.target?.side != "enemy" || !hit.target.alive) return;
                    if (hit.source != owner && !live.Contains(hit.source)) return;
                    if (live.Any(t => Body.BodyInRange(hit.target, t.rangeKeySet)))
                        Stack(hit.target, "res", "resFlat", -Num(Get(ink, "res_down"), 6), double.PositiveInfinity);
                }, 0, owner);
                owner.skill.AddTriggerRange((_, __) => L(new TriggerRangeEntry { keys = Blocked(), profile = owner.profile }), true);
                b.On("tick", (_, __) => SyncExtraRange(), 0, owner);
                if (owner.skill.id == Brush)
                {
                    b.On("attack", (ctx, _) =>
                    {
                        var attacker = Get(ctx, "attacker") as Unit;
                        if (attacker == owner && Active) BrushAttack();
                        else if (b.time < brushUntil && live.Contains(attacker) && Get(ctx, "targets") is List<Unit> targets)
                            foreach (var enemy in targets.Where(e => e.alive && e.side == "enemy"))
                                Arts(attacker, enemy, owner.s.atk * Param("extra_scale"));
                    }, 0, owner);
                }
                if (owner.skill.id != Form) return;
                Unit FormTarget() => live.Where(Up).OrderBy(t => t.hp).ThenBy(t => t.id).FirstOrDefault();
                owner.profile.exclusiveTarget = () => Shaping ? FormTarget() : null;
                b.On("beforeAttack", (ctx, _) =>
                {
                    var c = (BeforeAttackCtx)ctx;
                    if (c.attacker != owner || !Shaping) return;
                    var t = FormTarget();
                    if (t == null) return;
                    c.targets = new List<Unit> { t };
                    Burst(t, Param("burst_bonus"));
                }, 0, owner);
            }
        }
    }
}
