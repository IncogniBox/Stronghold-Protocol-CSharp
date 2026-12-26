// Stronghold.Sim / Battle.Spawns.cs
//
// 逐行移植自原工程 server/sim/battle/spawns.js：出兵队列、路线与格子的归属、spawnEnemy，以及场上的敌人
// （隐藏、共享 BOSS 血池、场地夹取、列表压缩）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public sealed partial class Battle
    {
        /// <summary>外加 / 下一位的序号（spawnSeq / deploySeq 用）。</summary>
        public int _spawnSeq, _deploySeq;
        /// <summary>待出场队列（按 time 升序；构造器 / 波次推进写入）。</summary>
        public List<Dictionary<string, object>> _pending = new List<Dictionary<string, object>>();
        /// <summary>本场的路线表（normalizeRoute 后的对象）。</summary>
        public List<Dictionary<string, object>> routes = new List<Dictionary<string, object>>();
        Dictionary<string, object> _defRoute;
        bool _defRouteDone;
        /// <summary>敌人数值覆盖（data / 模组）。</summary>
        public Dictionary<string, Dictionary<string, object>> enemyOverrides = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        public IBossPool sharedBoss;
        public string modeId;
        /// <summary>被抬高的格（device platform）：deploy 的 ground 判定读它。</summary>
        public HashSet<int> _elevated = new HashSet<int>();
        /// <summary>开战部署进行中（联防 carry 延后恢复）。</summary>
        public bool _startDeploying;
        /// <summary>已永久移场、等 step 末尾释放 hook 的单位。</summary>
        public List<Unit> _toRelease = new List<Unit>();
        public bool _enemiesDirty;
        public double killed, killedInTotal, leakedCount, leakedInTotal, total;
        HashSet<int> _pathRoutesUsed;
        object _pathTiles;
        int _pathTilesVer = int.MinValue;

        static readonly Dictionary<string, object> FALLBACK_ENEMY = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["type"] = "enemy", ["id"] = "enemy_unknown", ["key"] = "enemy_unknown", ["name"] = "未知敌人",
            ["rank"] = "NORMAL", ["maxHp"] = 2000.0, ["atk"] = 200.0, ["def"] = 100.0, ["res"] = 0.0,
            ["aspd"] = 100.0, ["bat"] = 2.0, ["rangeRadius"] = 0.0, ["moveSpeed"] = 1.0, ["massLevel"] = 1.0,
            ["lpr"] = 1.0, ["motion"] = "WALK", ["applyWay"] = "MELEE", ["dmgType"] = "phys",
            ["immune"] = new HashSet<string>(StringComparer.Ordinal), ["tauntLevel"] = 0.0, ["blockCnt"] = 1.0,
            ["epResistance"] = 0.0, ["epDamageResistance"] = 0.0, ["hpRecoveryPerSec"] = 0.0,
            ["notCountInTotal"] = false, ["tags"] = new List<object>(), ["abilities"] = new List<object>(),
            ["skills"] = new List<object>(), ["talent"] = new Dictionary<string, object>(StringComparer.Ordinal),
            ["spine"] = "unknown", ["avatar"] = "unknown",
        };

        // =============================================================================================================
        // 队列

        public void QueueSpawn(Dictionary<string, object> s, bool precount)
        {
            double t = BattleUtil.Fin(Get(s, "time"), double.NaN);
            if (double.IsPositiveInfinity(t)) return; // "never"
            double cap = Constants.MAX_ALIVE_ENEMIES;
            double count = Math.Min(cap, Math.Max(1, Math.Floor(BattleUtil.Fin(Get(s, "count") ?? 1.0, 1))));
            if (count == 0) count = 1;
            double interval = Math.Max(0, BattleUtil.Fin(Get(s, "interval"), 0));
            string enemyKey = Get(s, "enemyKey") as string;
            var def = data?.GetEnemy(enemyKey);
            for (int i = 0; i < (int)count; i++)
            {
                var p = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["time"] = Math.Max(0, BattleUtil.Fin(Get(s, "time"), 0)) + i * interval,
                    ["enemyKey"] = enemyKey,
                    ["routeIndex"] = Get(s, "routeIndex") is double ri ? ri : 0.0,
                    ["route"] = Get(s, "route"),
                    ["mods"] = Get(s, "mods"),
                    ["sourcePlayerId"] = Get(s, "sourcePlayerId"),
                    ["bounty"] = Get(s, "bounty"),
                    ["tag"] = Get(s, "tag"),
                    ["ownerPlayerId"] = Get(s, "ownerPlayerId"),
                    ["pos"] = Get(s, "pos"),
                    ["seq"] = (double)++_spawnSeq,
                    ["countInTotal"] = Get(s, "countInTotal"),
                };
                bool notTotal = def != null && Json.Truthy(Get(def, "notCountInTotal"));
                object cti = p["countInTotal"];
                bool counted = cti is bool cb ? cb : !(notTotal || Equals(p["tag"], "boss") || Equals(p["tag"], "part"));
                p["counted"] = counted;
                // inTotal：这一关自己排的、计入的敌人（HUD 胶囊）；运行期出场的永远不在里面
                p["inTotal"] = counted;
                if (precount && counted)
                {
                    total++;
                    object owner = p["ownerPlayerId"] ?? OwnerForTile(p["pos"] as List<object>
                        ?? RouteStart(RouteFor((int)BattleUtil.Fin(p["routeIndex"], 0), p["route"] as Dictionary<string, object>)));
                    var pp = PP(owner);
                    if (pp != null) pp.total++;
                    p["precounted"] = true;
                }
                _pending.Add(p);
            }
        }

        public void ProcessSpawns()
        {
            double now = time + 1e-9;
            while (_pending.Count > 0 && BattleUtil.Fin(_pending[0]["time"], 0) <= now) // loop-cap: pending spawn queue
            {
                var p = _pending[0];
                _pending.RemoveAt(0);
                p["_scheduled"] = true;
                Safe(() => SpawnEnemy(p["enemyKey"] as string, p), "spawnEnemy");
            }
        }

        public Dictionary<string, object> RouteFor(int idx, Dictionary<string, object> explicitRoute = null)
        {
            if (explicitRoute != null) return SimData.NormalizeRoute(explicitRoute);
            if (idx >= 0 && idx < routes.Count) return routes[idx];
            if (routes.Count > 0) return routes[0];
            return DefaultRoute();
        }

        Dictionary<string, object> DefaultRoute()
        {
            if (_defRouteDone) return _defRoute;
            _defRouteDone = true;
            var starts = grid.SpecialTiles("start");
            var ends = grid.SpecialTiles("end");
            _defRoute = starts.Count > 0 && ends.Count > 0
                ? new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["motion"] = "WALK",
                    ["start"] = new List<object> { (double)starts[0].r, (double)starts[0].c },
                    ["end"] = new List<object> { (double)ends[0].r, (double)ends[0].c },
                    ["checkpoints"] = new List<object>(),
                }
                : null;
            return _defRoute;
        }

        /// <summary>格 [r, c] 属于哪位棋手（共享场地按半场分，分界线固定 c = 11）。</summary>
        public object OwnerForTile(object tile)
        {
            if (players.Count == 0) return null;
            if (players.Count == 1 || tile == null) return players[0].playerId;
            double c;
            if (tile is List<object> arr && arr.Count > 1 && arr[1] is double cd) c = cd;
            else if (tile is Dictionary<string, object> td && td.TryGetValue("c", out var cv)) c = BattleUtil.Fin(cv, 0);
            else return players[0].playerId;
            string half = c >= 11 ? "R" : "L";
            foreach (var p in players) if (p.half == half) return p.playerId;
            return players[0].playerId;
        }

        static List<object> RouteStart(Dictionary<string, object> route)
            => route != null && route.TryGetValue("start", out var s) ? s as List<object> : null;

        // =============================================================================================================
        // spawnEnemy

        public Unit SpawnEnemy(string enemyKey, Dictionary<string, object> opts = null)
        {
            opts = opts ?? new Dictionary<string, object>(StringComparer.Ordinal);
            double cap = Constants.MAX_ALIVE_ENEMIES;
            if (enemies.Count >= cap && AliveEnemies().Count >= cap)
            {
                HandlerError("spawnEnemy", null, new Exception("more than " + cap + " living enemies; spawn of " + enemyKey + " refused"));
                return null;
            }
            Dictionary<string, object> def = null;
            if (Get(opts, "def") is Dictionary<string, object> inlineDef)
            {
                try
                {
                    def = Equals(Get(inlineDef, "type"), "enemy") && Get(inlineDef, "immune") is HashSet<string>
                        ? inlineDef : SimData.NormalizeEnemy(enemyKey, inlineDef);
                }
                catch (Exception ex) { HandlerError("spawnEnemy.def", null, ex); }
            }
            if (def == null && enemyKey != null) def = data?.GetEnemy(enemyKey);
            if (def == null)
            {
                Log("unknown enemy " + enemyKey);
                def = new Dictionary<string, object>(FALLBACK_ENEMY, StringComparer.Ordinal)
                {
                    ["id"] = enemyKey, ["key"] = enemyKey,
                };
            }
            string defKey = Get(def, "key") as string ?? enemyKey;
            // JS 用属性查找（键可以是 undefined）；C# 的 Dictionary 不接受 null 键
            Dictionary<string, object> ov = null;
            if (defKey != null) enemyOverrides.TryGetValue(defKey, out ov);
            if (ov == null && enemyKey != null) enemyOverrides.TryGetValue(enemyKey, out ov);
            if (ov != null && Get(ov, "stats") is Dictionary<string, object> st)
            {
                    def = new Dictionary<string, object>(def, StringComparer.Ordinal)
                    {
                        ["maxHp"] = Math.Max(1, BattleUtil.Fin(Get(st, "maxHp") ?? Get(st, "hp"), BattleUtil.Fin(Get(def, "maxHp"), 0))),
                        ["atk"] = Math.Max(0, BattleUtil.Fin(Get(st, "atk"), BattleUtil.Fin(Get(def, "atk"), 0))),
                        ["def"] = Math.Max(0, BattleUtil.Fin(Get(st, "def"), BattleUtil.Fin(Get(def, "def"), 0))),
                        ["res"] = Math.Max(0, BattleUtil.Fin(Get(st, "res"), BattleUtil.Fin(Get(def, "res"), 0))),
                        ["moveSpeed"] = Math.Max(0, BattleUtil.Fin(Get(st, "moveSpeed"), BattleUtil.Fin(Get(def, "moveSpeed"), 0))),
                        ["bat"] = Math.Max(0.1, BattleUtil.Fin(Get(st, "bat"), BattleUtil.Fin(Get(def, "bat"), 0))),
                        ["aspd"] = BattleUtil.Fin(Get(st, "aspd"), BattleUtil.Fin(Get(def, "aspd"), 0)),
                        ["rangeRadius"] = Math.Max(0, BattleUtil.Fin(Get(st, "rangeRadius"), BattleUtil.Fin(Get(def, "rangeRadius"), 0))),
                        ["massLevel"] = BattleUtil.Fin(Get(st, "massLevel"), BattleUtil.Fin(Get(def, "massLevel"), 0)),
                        ["lpr"] = BattleUtil.Fin(Get(st, "lpr"), BattleUtil.Fin(Get(def, "lpr"), 0)),
                        ["blockCnt"] = Math.Max(1, BattleUtil.Fin(Get(st, "blockCnt"), BattleUtil.Fin(Get(def, "blockCnt"), 0))),
                    };
            }
            var route = Get(opts, "route") is Dictionary<string, object> rr ? SimData.NormalizeRoute(rr)
                : RouteFor((int)BattleUtil.Fin(Get(opts, "routeIndex") ?? 0.0, 0));
            var R = rect as Rect ?? Geo.NORMAL_RECT;
            var defaultStart = new List<object> { (double)R.r0, (double)R.c1 };
            var start = Get(opts, "pos") as List<object> ?? RouteStart(route) ?? defaultStart;
            if (start.Count < 2 || !(start[0] is double) || !(start[1] is double)) start = RouteStart(route) ?? defaultStart;
            {
                // 出场点夹进场地（与 _clampPos 同一组边界）
                double sr = Math.Max(R.r0 - 0.5, Math.Min(R.r1 + 0.5, BattleUtil.Fin(start[0], 0)));
                double sc = Math.Max(R.c0 - 0.5, Math.Min(R.c1 + 0.5, BattleUtil.Fin(start[1], 0)));
                start = new List<object> { sr, sc };
            }
            double Mm(object v, bool posOnly = false)
            {
                double n = BattleUtil.Fin(v, 1);
                return n < 0 || (posOnly && n <= 0) ? 1 : n;
            }
            var m0 = Get(opts, "mods") as Dictionary<string, object>;
            double hpMul = Mm(Get(m0, "hpMul"), true), atkMul = Mm(Get(m0, "atkMul")), defMul = Mm(Get(m0, "defMul"));
            double resMul = Mm(Get(m0, "resMul")), speedMul = Mm(Get(m0, "speedMul"));
            string defMotion = Get(def, "motion") as string;
            var e = new Unit(new UnitInit
            {
                id = ++_idSeq, side = "enemy", kind = "enemy", def = def,
                defId = Get(def, "key") as string ?? enemyKey, name = Get(def, "name") as string,
                x = BattleUtil.Fin(start[1], 0), y = BattleUtil.Fin(start[0], 0), motion = defMotion,
                baseStats = new Dictionary<string, double>(StringComparer.Ordinal)
                {
                    ["maxHp"] = BattleUtil.Fin(Get(def, "maxHp"), 0) * hpMul,
                    ["atk"] = BattleUtil.Fin(Get(def, "atk"), 0) * atkMul,
                    ["def"] = BattleUtil.Fin(Get(def, "def"), 0) * defMul,
                    ["res"] = BattleUtil.Fin(Get(def, "res"), 0) * resMul,
                    ["aspd"] = BattleUtil.Fin(Get(def, "aspd"), 0),
                    ["bat"] = BattleUtil.Fin(Get(def, "bat"), 0),
                    ["blockCnt"] = 0,
                    ["moveSpeed"] = BattleUtil.Fin(Get(def, "moveSpeed"), 0) * speedMul,
                    ["spRecovery"] = 0,
                    ["tauntLevel"] = BattleUtil.Fin(Get(def, "tauntLevel"), 0),
                    ["massLevel"] = BattleUtil.Fin(Get(def, "massLevel"), 0),
                    ["hpRecoveryPerSec"] = BattleUtil.Fin(Get(def, "hpRecoveryPerSec"), 0),
                    ["rangeRadius"] = BattleUtil.Fin(Get(def, "rangeRadius"), 0),
                },
            });
            e.alive = true;
            e.deployed = true;
            e.blockWeight = BattleUtil.Fin(Get(def, "blockCnt") ?? 1.0, 1);
            e.lpr = BattleUtil.Fin(Get(def, "lpr"), 0);
            e.mods = Get(opts, "mods") as Dictionary<string, object>;
            e.tag = Get(opts, "tag");
            e.bounty = Get(opts, "bounty") as Dictionary<string, object>;
            e.sourcePlayerId = Get(opts, "sourcePlayerId");
            e.ownerId = Get(opts, "ownerPlayerId") ?? OwnerForTile(start);
            e.spawnX = e.x;
            e.spawnY = e.y;
            e.spawnSeq = ++_spawnSeq;
            e.deploySeq = ++_deploySeq;
            e.deployedAt = time;
            e.atkCd = 0;
            e.pauseUntil = double.NegativeInfinity;
            e.atkStandUntil = double.NegativeInfinity;
            e.unbalanceUntil = double.NegativeInfinity;
            e.atkStandCutAt = double.NegativeInfinity;
            e.swing = false;
            e.profile = new UnitProfile
            {
                noAttack = Equals(Get(def, "dmgType"), "none"),
                maxTargets = 1, atkScale = 1, dmgType = null, blockFree = false,
            };
            // 0.4：自绘地图的闭环巡逻线已删除；路线走完即按漏怪处理
            var rt = new Route();
            if (route != null)
                rt.legs = Ai.CompileRoute(route, (R.r0, R.r1, R.c0, R.c1));
            e.route = rt;
            if (rt.legs.Count == 0)
            {
                var ends = grid.SpecialTiles("end");
                if (ends.Count > 0)
                    rt.legs.Add(new Leg { t = "move", r = ends[0].r, c = ends[0].c, final = true });
            }
            object cit = Get(opts, "countInTotal");
            bool notCounted = Json.Truthy(Get(def, "notCountInTotal"));
            e.counted = cit is bool cb2 ? cb2 : !(notCounted || Equals(e.tag, "boss") || Equals(e.tag, "part"));
            // 联防：运行期出现的敌人不是漏怪者送进来的（不计费）
            if (kind == "unite" && !Json.Truthy(Get(opts, "_scheduled"))) e.uniteRuntime = true;
            e.inTotal = Json.Truthy(Get(opts, "inTotal")) && e.counted;
            if (e.inTotal && !(Json.Truthy(Get(opts, "_precounted")) || Json.Truthy(Get(opts, "precounted"))))
            {
                total++;
                var pp = PP(e.ownerId);
                if (pp != null) pp.total++;
            }
            if (Equals(e.tag, "boss"))
            {
                e.isBoss = true;
                if (sharedBoss != null) { e.bossPool = sharedBoss; SyncBossHp(e); }
            }
            e.hp = e.bossPool != null ? e.hp : e.s.maxHp;
            units.Add(e);
            enemies.Add(e);
            Ev(new List<object> { "spawn", Snapshot.UnitInfo(e) });
            if (HasHook("deploy")) Emit("deploy", new Dictionary<string, object>(StringComparer.Ordinal) { ["unit"] = e, ["initial"] = false });
            if (HasHook("enemySpawn")) Emit("enemySpawn", new Dictionary<string, object>(StringComparer.Ordinal) { ["enemy"] = e });
            return e;
        }

        // =============================================================================================================
        // 场上的敌人

        public void SetHidden(Unit e, bool on)
        {
            if (e.hidden == on) return;
            e.hidden = on;
            if (on) Unblock(e);
            Fx(on ? "disappear" : "appear", new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["x"] = e.x, ["y"] = e.y, ["id"] = (double)e.id,
            });
        }

        public void SyncBossHp(Unit e)
        {
            var pool = e.bossPool as IBossPool;
            if (pool == null) return;
            double pmax = pool.maxHp;
            if (!double.IsNaN(pmax) && !double.IsInfinity(pmax) && pmax > 0 && e.@base["maxHp"] != pmax)
            {
                e.@base["maxHp"] = pmax;
                e.MarkDirty();
            }
            double ratio = pool.maxHp > 0
                ? (double.IsNaN(pool.hp) || double.IsInfinity(pool.hp) ? 1 : Math.Max(0, pool.hp) / pool.maxHp) : 0;
            e.hp = e.s.maxHp * Math.Min(1, ratio);
        }

        public void BossSync()
        {
            if (sharedBoss == null) return;
            foreach (var e in enemies)
                if (e.alive && e.bossPool != null)
                {
                    SyncBossHp(e);
                    if (((IBossPool)e.bossPool).hp <= 0) Kill(e, null);
                }
        }

        public void ClampPos(Unit e)
        {
            var R = rect as Rect ?? Geo.NORMAL_RECT;
            double m = 0.5 - Constants.FIELD_EDGE_INSET;
            if (e.x < R.c0 - m) e.x = R.c0 - m;
            if (e.x > R.c1 + m) e.x = R.c1 + m;
            if (e.y < R.r0 - m) e.y = R.r0 - m;
            if (e.y > R.r1 + m) e.y = R.r1 + m;
        }

        public void CompactEnemies()
        {
            if (!_enemiesDirty) return;
            enemies = enemies.FindAll(e => e.alive);
            _enemiesDirty = false;
        }
    }
}
