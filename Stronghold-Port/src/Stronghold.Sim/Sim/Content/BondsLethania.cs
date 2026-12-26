// Stronghold.Sim / Content/BondsLethania.cs
//
// 逐行移植自原工程 server/sim/content/bonds/regulation.js installLethania 与 bonds/lethania.js：
// 【莱塔尼亚】干员/召唤物加攻，敌人阵亡时在尸体格召唤“一个小节 / 一个乐部”，
// 召唤物是会寻路的追猎者（四向地面 BFS，攻击范围内停下）。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class BondsRegulation
    {
        const string K_LETHANIA = "act3autochess_bond_eff_lethania";
        const string NOTE = "enemy_9025_aclts";
        const string CHORUS = "enemy_9026_acltm";
        const double EPS = 1e-9;

        /// <summary>追猎者的寻路状态（存在 unit.mem.lethaniaRoute）。</summary>
        sealed class PursuitRoute
        {
            public List<(int r, int c)> path;
            public Unit target;
            public int goalKey;
            public bool idle;
            public int version;
            public int index;
            public string firstAxis;
        }

        static void InstallLethania(Battle b, object pid, string effectId, List<Unit> members)
        {
            var bb = BbOf(b, pid, "lethaniaShip", effectId, K_LETHANIA);
            bool power = BondsCore.Reached(b, pid, "lethaniaShip", G(bb, "power_bond_char_cnt"));
            void Apply()
            {
                var mods = ContentSupport.DirectMods(
                    Num(G(bb, "atk_base")) + Num(G(bb, "atk_per_stack")) * ContentSupport.BondLayers(b, pid, "lethaniaShip"));
                foreach (var u in members) ContentSupport.PassiveBuff(b, u, "bond:lethania", mods);
                foreach (var u in b.allyUnits)
                    if (Equals(u.ownerId, pid) && u.kind == "token" && (u.defId == NOTE || u.defId == CHORUS))
                        ContentSupport.PassiveBuff(b, u, "bond:lethania", mods);
            }
            Apply();
            BondsCore.OnLayers(b, pid, "lethaniaShip", Apply);

            int AliveNotes()
                => b.allyUnits.Count(u => Equals(u.ownerId, pid) && u.alive && u.kind == "token"
                                          && (u.defId == NOTE || u.defId == CHORUS));

            void SummonOne(Unit anchor)
            {
                double cap = power ? Num(G(bb, "summon_cnt_max_2"), 20) : Num(G(bb, "summon_cnt_max_1"), 10);
                // [ASSUMED] 上限按场上的音符数算，不是本场累计召唤数。
                if (AliveNotes() >= cap || anchor == null) return;
                double L = ContentSupport.BondLayers(b, pid, "lethaniaShip");
                double p = Math.Min(Num(G(bb, "summon_prob_max"), 1),
                    Num(G(bb, "summon_prob_base"), 1) + Num(G(bb, "summon_prob_per_stack")) * L);
                if (!(b.Rng() < p)) return;
                string id = NOTE;
                if (power)
                {
                    double big = Math.Min(Num(G(bb, "big_prob_max"), 1),
                        Num(G(bb, "big_prob_base")) + Num(G(bb, "big_prob_per_stack")) * L);
                    if (b.Rng() < big) id = CHORUS;
                }
                var raw = b.data?.RawEnemy(id);
                if (raw == null) return;
                var R = b.rect;
                int deathTile = Targeting.TileKeyOf(anchor);
                if (deathTile < 0) return;
                int row = Math.Max(R.r0, Math.Min(R.r1, deathTile / Constants.COLS));
                int col = Math.Max(R.c0, Math.Min(R.c1, deathTile % Constants.COLS));
                var u = SummonPursuer(b, pid, id, raw, row, col);
                if (u == null) return;
                if (id == NOTE) CaptureLethaniaBirthMode(b, u);

                var tb = G(raw, "talents") is Dictionary<string, object> tal ? G(tal, "bb") as Dictionary<string, object> : null;
                double aspd = Num(G(tb, "Aura.base_attack_speed"));
                if (aspd > 0) ContentSupport.PassiveBuff(b, u, "bond:lethania:aura", KitShared.M("aspd", aspd));
                double ratio = Num(G(tb, "Bleeding.hp_ratio"));
                double iv = Num(G(tb, "Bleeding.interval"), 1);
                if (ratio > 0 && iv > 0)
                    b.Every(iv, (_, __) =>
                    {
                        if (!u.alive) return;
                        b.LoseHp(u, ratio * u.s.maxHp, new LoseHpOpts
                        {
                            source = u, type = "true", tags = new List<string> { "bond:lethania:bleed" },
                        });
                    }, u);
                Apply();
            }

            b.On("death", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                var u = G(c, "unit") as Unit;
                if (u == null || Convert.ToString(G(c, "reason")) != "killed") return;
                if (u.side == "enemy") { SummonOne(u); return; }
                if (power && u.side == "ally" && u.kind == "op" && Equals(u.ownerId, pid)) SummonOne(u);
            }, 0);
        }

        // -------------------------------------------------------------------------------------------------------------
        // 召唤

        static Dictionary<string, object> LethaniaSummonDef(string id, Dictionary<string, object> raw)
        {
            var stats = G(raw, "stats") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            bool ranged = Convert.ToString(G(raw, "applyWay"), CultureInfo.InvariantCulture).ToUpperInvariant() == "RANGED"
                          && Num(G(stats, "rangeRadius")) > 0;
            double radius = Math.Max(0, ranged ? Num(G(stats, "rangeRadius")) : Num(G(stats, "rawRangeRadius")));
            return new Dictionary<string, object>(raw, StringComparer.Ordinal)
            {
                ["id"] = id,
                ["name"] = G(raw, "name") ?? id,
                ["profession"] = ranged ? "CASTER" : "WARRIOR",
                ["attackKind"] = ranged ? "ranged" : "melee",
                ["dmgType"] = G(stats, "dmgType") ?? "arts",
                ["canHitFly"] = ranged,
                ["rangeGrid"] = new List<object> { new List<object> { 0.0, 0.0 } },
            };
        }

        static Unit SummonPursuer(Battle b, object pid, string id, Dictionary<string, object> raw, int row, int col)
        {
            var stats = G(raw, "stats") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            bool ranged = Convert.ToString(G(raw, "applyWay"), CultureInfo.InvariantCulture).ToUpperInvariant() == "RANGED"
                          && Num(G(stats, "rangeRadius")) > 0;
            double radius = Math.Max(0, ranged ? Num(G(stats, "rangeRadius")) : Num(G(stats, "rawRangeRadius")));
            double moveSpeed = Math.Max(0, Num(G(stats, "moveSpeed")));
            double blockCnt = Math.Max(0, Num(G(stats, "blockCnt")));
            var trait = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["attack"] = ranged ? "ranged" : "melee",
                ["dmgType"] = "arts",
                ["projectile"] = ranged ? "bolt" : "none",
                ["canHitFly"] = ranged,
                ["attackRangeRadius"] = radius,
            };
            if (ranged) trait["strictAttackRange"] = true;
            var kit = KitShared.M("trait", trait,
                "install", (Action<Battle, Unit>)((b2, u) => InstallPursuit(b2, u)));
            return b.SpawnToken(pid, id, row, col, KitShared.M(
                "def", LethaniaSummonDef(id, raw),
                "anySource", true,
                "lethaniaPursuit", true,
                "position", KitShared.M("x", (double)col, "y", (double)row),
                "stats", KitShared.M("moveSpeed", moveSpeed, "rangeRadius", radius, "blockCnt", blockCnt),
                "kit", kit));
        }

        // -------------------------------------------------------------------------------------------------------------
        // 追猎者（lethania.js）

        static bool Flag(Unit u, string k)
            => u?.s?.flags != null && u.s.flags.TryGetValue(k, out var v) && Json.Truthy(v);

        static int JsRound(double v) => (int)Math.Floor(v + 0.5);

        static void InstallPursuit(Battle b, Unit unit)
        {
            unit.mem["lethaniaPursuit"] = true;
            b._lethaniaPursuers = true; // blocking.js 只在出现过追猎者的场次扫描连续实体
            unit.motion = "GROUND";
            b.On("tick", (ctx, _) =>
            {
                double dt = ctx is Dictionary<string, object> cd && cd.TryGetValue("dt", out var dv) ? Num(dv) : b.dt;
                MoveTowardTarget(b, unit, dt);
            }, 0, unit);
        }

        static List<Unit> TargetableEnemies(Battle b, Unit unit)
            => b.enemies.Where(e => e != null && e.alive && Targeting.CanTargetEnemy(unit, e, unit.profile)).ToList();

        static double PursuitRadius(Unit u)
            => u.@base != null && u.@base.TryGetValue("rangeRadius", out var r) ? r : 0;

        static bool InAttackRange(Unit unit, Unit enemy, double x, double y)
        {
            double radius = PursuitRadius(unit);
            double collider = Body.HitRect((IBodyUnit)enemy) != null ? 0 : 0.1;
            return enemy != null && Body.BodyDist((IBodyUnit)enemy, x, y) <= radius + collider + EPS;
        }

        static List<Unit> BirthCellTargets(Battle b, Unit unit, int row, int col)
        {
            double radius = PursuitRadius(unit);
            if (!(radius > 0) || double.IsNaN(radius) || double.IsInfinity(radius) || !b.grid.InRect(row, col))
                return new List<Unit>();
            return b.FoesInColliderRadius(col, row, radius)
                .Where(e => Body.BodyOnTile((IBodyUnit)e, row, col) && Targeting.CanTargetEnemy(unit, e, unit.profile))
                .ToList();
        }

        static List<Unit> BirthLocalTargets(Battle b, Unit unit)
        {
            if (unit.mem == null || !Json.Truthy(unit.mem.TryGetValue("lethaniaBirthMode", out var bm) ? bm : null)) return null;
            var cell = unit.mem.TryGetValue("lethaniaBirthCell", out var cv) ? cv as int[] : null;
            if (cell == null) return null;
            var targets = BirthCellTargets(b, unit, cell[0], cell[1]);
            if (targets.Count > 0) return targets;
            unit.mem["lethaniaBirthMode"] = false;
            unit.mem["lethaniaBirthTargetIds"] = new List<int>();
            return null;
        }

        /// <summary>记录音符出生格与初始目标，并立刻挡下一个合法可挡的敌人。</summary>
        static void CaptureLethaniaBirthMode(Battle b, Unit unit)
        {
            var targets = BirthCellTargets(b, unit, unit.tileR, unit.tileC);
            unit.mem["lethaniaBirthCell"] = new[] { unit.tileR, unit.tileC };
            unit.mem["lethaniaBirthTargetIds"] = targets.Select(e => e.id).ToList();
            unit.mem["lethaniaBirthMode"] = targets.Count > 0;
            if (targets.Count > 0) AssignBirthBlock(b, unit, targets);
        }

        static bool AssignBirthBlock(Battle b, Unit unit, List<Unit> targets)
        {
            Unit best = null;
            double bestD2 = double.PositiveInfinity;
            foreach (var enemy in targets)
            {
                if (enemy.blockedBy != null || Flag(enemy, "unblockable") || Flag(enemy, "levitate")
                    || Flag(enemy, "fear") || Flag(enemy, "sleep")) continue;
                double weight = enemy.blockWeight ?? 1;
                if (!b.BlockerFor(unit, enemy, weight)) continue;
                double dx = enemy.x - unit.x, dy = enemy.y - unit.y;
                double d2 = dx * dx + dy * dy;
                bool fly = enemy.isFlying;
                double scale = fly ? 1 + unit.s.blockRadiusScale : 1;
                double radius2 = fly ? Constants.BLOCK_RADIUS_SQ.fly * scale * scale : Constants.BLOCK_RADIUS_SQ.ground;
                if (d2 < radius2 && d2 < bestD2) { best = enemy; bestD2 = d2; }
            }
            if (best == null) return false;
            best.blockedBy = unit;
            unit.blocking.Add(best);
            best.moving = false;
            if (b.HasHook("blocked"))
                b.Emit("blocked", new Dictionary<string, object>(StringComparer.Ordinal) { ["blocker"] = unit, ["enemy"] = best });
            return true;
        }

        static (double x, double y) AttackPointInTile(Unit enemy, int r, int c)
        {
            var R = Body.HitRect((IBodyUnit)enemy);
            double tx = R != null ? Math.Max(R.Value.x0, Math.Min(R.Value.x1, c)) : enemy.x;
            double ty = R != null ? Math.Max(R.Value.y0, Math.Min(R.Value.y1, r)) : enemy.y;
            return (Math.Max(c - 0.5 + 1e-6, Math.Min(c + 0.5 - 1e-6, tx)),
                Math.Max(r - 0.5 + 1e-6, Math.Min(r + 0.5 - 1e-6, ty)));
        }

        static bool CanAttackFromTile(Unit unit, Unit enemy, int r, int c)
        {
            var (x, y) = AttackPointInTile(enemy, r, c);
            return InAttackRange(unit, enemy, x, y);
        }

        static PursuitRoute FindGroundRoute(Battle b, Unit unit, Dictionary<int, Unit> goals, bool idle = false)
        {
            int startR = unit.tileR, startC = unit.tileC;
            if (!b.grid.GroundPassable(startR, startC)) return null;
            int start = startR * Constants.COLS + startC;
            int n = Constants.ROWS * Constants.COLS;
            var prev = new int[n];
            for (int i = 0; i < n; i++) prev[i] = -2;
            var queue = new int[n];
            int head = 0, tail = 0;
            prev[start] = -1;
            queue[tail++] = start;
            int goal = -1;
            int[] fourR = { 1, 0, -1, 0 }, fourC = { 0, 1, 0, -1 };
            while (head < tail)
            {
                int key = queue[head++];
                int r = key / Constants.COLS, c = key % Constants.COLS;
                if (goals.ContainsKey(key)) { goal = key; break; }
                for (int d = 0; d < 4; d++)
                {
                    int nr = r + fourR[d], nc = c + fourC[d];
                    if (!b.grid.InRect(nr, nc)) continue;
                    int next = nr * Constants.COLS + nc;
                    if (prev[next] != -2 || !b.grid.GroundPassable(nr, nc)) continue;
                    prev[next] = key;
                    queue[tail++] = next;
                }
            }
            if (goal < 0) return null;
            var reversed = new List<(int r, int c)>();
            for (int k = goal; k >= 0; k = prev[k]) reversed.Add((k / Constants.COLS, k % Constants.COLS));
            reversed.Reverse();
            var first = reversed.Count > 1 ? reversed[1] : (r: -1, c: -1);
            string firstAxis = reversed.Count > 1 ? (first.r != startR ? "y" : "x") : null;
            return new PursuitRoute
            {
                path = reversed, target = goals[goal], goalKey = goal, idle = idle,
                version = b.grid.version, index = reversed.Count > 1 ? 1 : 0, firstAxis = firstAxis,
            };
        }

        static PursuitRoute FindAttackPosition(Battle b, Unit unit, List<Unit> targets)
        {
            var goals = new Dictionary<int, Unit>();
            var R = b.rect;
            double radius = PursuitRadius(unit);
            foreach (var enemy in targets)
            {
                var rect = Body.HitRect((IBodyUnit)enemy);
                double reach = radius + (rect != null ? 0 : 0.1);
                double ex = rect != null ? Math.Max(Math.Abs(rect.Value.x0 - enemy.x), Math.Abs(rect.Value.x1 - enemy.x)) : 0;
                double ey = rect != null ? Math.Max(Math.Abs(rect.Value.y0 - enemy.y), Math.Abs(rect.Value.y1 - enemy.y)) : 0;
                int c0 = Math.Max(R.c0, (int)Math.Ceiling(enemy.x - reach - ex - 0.5 - EPS));
                int c1 = Math.Min(R.c1, (int)Math.Floor(enemy.x + reach + ex + 0.5 + EPS));
                int r0 = Math.Max(R.r0, (int)Math.Ceiling(enemy.y - reach - ey - 0.5 - EPS));
                int r1 = Math.Min(R.r1, (int)Math.Floor(enemy.y + reach + ey + 0.5 + EPS));
                for (int r = r0; r <= r1; r++)
                    for (int c = c0; c <= c1; c++)
                        if (CanAttackFromTile(unit, enemy, r, c))
                            goals[r * Constants.COLS + c] = enemy;
            }
            return goals.Count > 0 ? FindGroundRoute(b, unit, goals) : null;
        }

        static PursuitRoute FindIdleRoute(Battle b, Unit unit, double[] target)
        {
            int row = JsRound(target[1]), col = JsRound(target[0]);
            if (!b.grid.GroundPassable(row, col)) return null;
            int goal = row * Constants.COLS + col;
            return FindGroundRoute(b, unit, new Dictionary<int, Unit> { [goal] = null }, true);
        }

        static bool UpdateEmptyFieldTarget(Battle b, Unit unit)
        {
            bool hasLivingEnemy = b.enemies.Any(e => e != null && e.alive && e.deployed);
            bool initialized = Json.Truthy(unit.mem.TryGetValue("lethaniaEmptyInitialized", out var iv) ? iv : null);
            bool had = Json.Truthy(unit.mem.TryGetValue("lethaniaHadEnemies", out var hv) ? hv : null);
            if (hasLivingEnemy)
            {
                if (initialized && !had)
                {
                    unit.mem["lethaniaIdleTarget"] = null;
                    if (unit.mem.TryGetValue("lethaniaRoute", out var rv) && rv is PursuitRoute route && route.idle)
                        unit.mem["lethaniaRoute"] = null;
                }
                unit.mem["lethaniaHadEnemies"] = true;
                unit.mem["lethaniaEmptyInitialized"] = true;
                return true;
            }
            if (had || !initialized)
            {
                unit.mem["lethaniaIdleTarget"] = new[] { (double)unit.tileC, (double)unit.tileR };
                unit.mem["lethaniaHadEnemies"] = false;
                unit.mem["lethaniaEmptyInitialized"] = true;
                unit.mem["lethaniaRoute"] = null;
            }
            return false;
        }

        static bool SetPosition(Battle b, Unit unit, double x, double y)
        {
            int r = JsRound(y), c = JsRound(x);
            if (r != unit.tileR || c != unit.tileC)
            {
                if (!b.grid.GroundPassable(r, c)) return false;
                unit.tileR = r;
                unit.tileC = c;
                unit.ground = b.grid.IsLow(r, c) && !b._elevated.Contains(r * Constants.COLS + c);
                b.RefreshRange(unit);
            }
            unit.x = x;
            unit.y = y;
            return true;
        }

        static void WalkPath(Battle b, Unit unit, PursuitRoute route, double dt)
        {
            double budget = Math.Max(0, unit.s.moveSpeed) * Constants.MOVE_SCALE * Math.Max(0, dt);
            bool moved = false;
            int guard = Constants.ROWS * Constants.COLS + 2;
            while (budget > EPS && guard-- > 0)
            {
                if (route.index >= route.path.Count)
                {
                    if (route.idle) break;
                    if (!InAttackRange(unit, route.target, unit.x, unit.y))
                    {
                        var last = route.path[route.path.Count - 1];
                        var (px, py) = AttackPointInTile(route.target, last.r, last.c);
                        double dx = px - unit.x, dy = py - unit.y;
                        double distance = Math.Sqrt(dx * dx + dy * dy);
                        if (distance <= EPS) break;
                        double step = Math.Min(budget, distance);
                        if (SetPosition(b, unit, unit.x + dx / distance * step, unit.y + dy / distance * step))
                        {
                            moved = true;
                            budget -= step;
                            continue;
                        }
                    }
                    break;
                }
                var (ty, tx) = route.path[route.index];
                double ddx = tx - unit.x, ddy = ty - unit.y;
                double stepX = route.firstAxis == "y" && Math.Abs(ddy) > EPS ? 0 : (Math.Abs(ddx) > EPS ? ddx : 0);
                double stepY = stepX == 0 ? ddy : 0;
                double dist = Math.Abs(stepX) + Math.Abs(stepY);
                if (dist <= EPS)
                {
                    route.index++;
                    route.firstAxis = null;
                    continue;
                }
                double st = Math.Min(budget, dist);
                double nx = unit.x + Math.Sign(stepX) * st;
                double ny = unit.y + Math.Sign(stepY) * st;
                int nr = JsRound(ny), nc = JsRound(nx);
                if ((nr != unit.tileR || nc != unit.tileC) && !b.grid.GroundPassable(nr, nc))
                {
                    double boundary = stepX > 0 ? unit.tileC + 0.5 - EPS : stepX < 0 ? unit.tileC - 0.5 + EPS
                        : stepY > 0 ? unit.tileR + 0.5 - EPS : unit.tileR - 0.5 + EPS;
                    nx = stepX != 0 ? boundary : unit.x;
                    ny = stepY != 0 ? boundary : unit.y;
                    double clamped = Math.Abs(nx - unit.x) + Math.Abs(ny - unit.y);
                    if (clamped > EPS && SetPosition(b, unit, nx, ny)) moved = true;
                    break;
                }
                if (!SetPosition(b, unit, nx, ny)) break;
                moved = true;
                budget -= st;
                if (Math.Abs(unit.x - tx) <= EPS && Math.Abs(unit.y - ty) <= EPS)
                {
                    route.index++;
                    route.firstAxis = null;
                }
            }
            unit.moving = moved;
        }

        static void MoveTowardTarget(Battle b, Unit unit, double dt)
        {
            unit.moving = false;
            if (!unit.alive || !unit.deployed) return;
            bool hasLivingEnemy = UpdateEmptyFieldTarget(b, unit);
            var birthLocal = BirthLocalTargets(b, unit);
            if (birthLocal != null) AssignBirthBlock(b, unit, birthLocal);
            if (!unit.canAct || Flag(unit, "noMove") || unit.blocking.Count > 0 || unit.s.moveSpeed <= 0
                || b.time - unit.lastAttackAt < Constants.ATTACK_ANIM_TIME - EPS) return;
            if (birthLocal != null) { unit.mem["lethaniaRoute"] = null; return; }

            var targets = TargetableEnemies(b, unit);
            if (targets.Any(e => InAttackRange(unit, e, unit.x, unit.y)))
            {
                unit.mem["lethaniaRoute"] = null;
                return;
            }

            var route = unit.mem.TryGetValue("lethaniaRoute", out var rv) ? rv as PursuitRoute : null;
            if (targets.Count == 0)
            {
                if (hasLivingEnemy) return;
                if (!b.grid.GroundPassable(unit.tileR, unit.tileC)) return;
                var idle = unit.mem.TryGetValue("lethaniaIdleTarget", out var it) ? it as double[] : null;
                if (idle == null) return;
                int goalKey = JsRound(idle[1]) * Constants.COLS + JsRound(idle[0]);
                if (route != null && !route.idle) route = null;
                if (route != null && (route.goalKey != goalKey || route.version != b.grid.version)) route = null;
                if (route != null && route.index < route.path.Count)
                {
                    var (nr, nc) = route.path[route.index];
                    if ((nr != unit.tileR || nc != unit.tileC) && !b.grid.GroundPassable(nr, nc)) route = null;
                }
                if (route == null) route = FindIdleRoute(b, unit, idle);
                unit.mem["lethaniaRoute"] = route;
                if (route != null) WalkPath(b, unit, route, dt);
                return;
            }

            if (route != null)
            {
                var last = route.path != null && route.path.Count > 0 ? route.path[route.path.Count - 1] : (r: -1, c: -1);
                if (route.idle || !targets.Contains(route.target) || route.version != b.grid.version
                    || last.r < 0 || !CanAttackFromTile(unit, route.target, last.r, last.c)) route = null;
            }
            if (route != null && route.index < route.path.Count)
            {
                var (nr, nc) = route.path[route.index];
                if ((nr != unit.tileR || nc != unit.tileC) && !b.grid.GroundPassable(nr, nc)) route = null;
            }
            if (route == null) route = FindAttackPosition(b, unit, targets);
            unit.mem["lethaniaRoute"] = route;
            if (route != null) WalkPath(b, unit, route, dt);
        }
    }
}
