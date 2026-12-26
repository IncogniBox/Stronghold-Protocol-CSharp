// Stronghold.Sim / Battle.Queries.cs
//
// 逐行移植自原工程 server/sim/battle/queries.js：每 tick 的敌人格子索引、按格 / 半径 / 可选中性的查询、
// 己方目标（ally targets）、棋手查询，以及己方单位范围的重建。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class Battle
    {
        /// <summary>场上敌人（spawns.js 维护；queries 只读）。</summary>
        public List<Unit> enemies = new List<Unit>();
        /// <summary>范围桶（colliderKeys：普通敌人 0.1 碰撞体覆盖的每一格）。</summary>
        public Dictionary<int, List<Unit>> _eb = new Dictionary<int, List<Unit>>();
        public List<int> _ebUsed = new List<int>();
        /// <summary>格子桶（bodyKeys：站位格 / 巨型敌人的矩形格）。</summary>
        public Dictionary<int, List<Unit>> _et = new Dictionary<int, List<Unit>>();
        public List<int> _etUsed = new List<int>();
        /// <summary>注册成“可被我方当敌人打”的己方单位（setAllyTarget）。</summary>
        public HashSet<Unit> _allyTargets = new HashSet<Unit>();

        static List<Unit> Bucket(Dictionary<int, List<Unit>> map, int k)
        {
            if (!map.TryGetValue(k, out var list)) { list = new List<Unit>(); map[k] = list; }
            return list;
        }

        /// <summary>重建每 tick 的敌人格子索引。</summary>
        public void BuildEnemyIndex()
        {
            foreach (var k in _ebUsed) if (_eb.TryGetValue(k, out var b)) b.Clear();
            _ebUsed.Clear();
            foreach (var k in _etUsed) if (_et.TryGetValue(k, out var b)) b.Clear();
            _etUsed.Clear();
            double rho = Constants.ENEMY_COLLIDER_RADIUS, rho2 = rho * rho;
            foreach (var e in enemies)
            {
                if (!e.alive || e.hidden) continue;
                if (((IBodyUnit)e).hitArea.HasValue)
                {
                    var keys = Body.BodyKeys(e);
                    e._ebMulti = keys.Count > 1;
                    foreach (var k in keys)
                    {
                        var ebk = Bucket(_eb, k);
                        if (ebk.Count == 0) _ebUsed.Add(k);
                        ebk.Add(e);
                        var etk = Bucket(_et, k);
                        if (etk.Count == 0) _etUsed.Add(k);
                        etk.Add(e);
                    }
                    continue;
                }
                // 每 tick 每个敌人：colliderKeys / bodyKeys 内联（同样的格、同样的顺序）
                double x = e.x, y = e.y;
                int tr = (int)DetMath.RoundHalfEven(y), tc = (int)DetMath.RoundHalfEven(x);
                if (tr >= 0 && tr < Constants.ROWS && tc >= 0 && tc < Constants.COLS)
                {
                    int k = tr * Constants.COLS + tc;
                    var etk = Bucket(_et, k);
                    if (etk.Count == 0) _etUsed.Add(k);
                    etk.Add(e);
                }
                int r0 = Math.Max(0, (int)Math.Floor(y - rho + 0.5 + 1e-9));
                int r1 = Math.Min(Constants.ROWS - 1, (int)Math.Ceiling(y + rho - 0.5 - 1e-9));
                int c0 = Math.Max(0, (int)Math.Floor(x - rho + 0.5 + 1e-9));
                int c1 = Math.Min(Constants.COLS - 1, (int)Math.Ceiling(x + rho - 0.5 - 1e-9));
                int n = 0;
                for (int r = r0; r <= r1; r++)
                {
                    double dy = y < r - 0.5 ? r - 0.5 - y : y > r + 0.5 ? y - r - 0.5 : 0;
                    for (int c = c0; c <= c1; c++)
                    {
                        double dx = x < c - 0.5 ? c - 0.5 - x : x > c + 0.5 ? x - c - 0.5 : 0;
                        if (dx > 0 && dy > 0 && dx * dx + dy * dy >= rho2) continue;
                        int k = r * Constants.COLS + c;
                        var ebk = Bucket(_eb, k);
                        if (ebk.Count == 0) _ebUsed.Add(k);
                        ebk.Add(e);
                        n++;
                    }
                }
                e._ebMulti = n > 1;
            }
        }

        /// <summary>范围内（`keys` 绝对格）可选中的敌人：碰撞体与某一格重叠的，每个只列一次。</summary>
        public List<Unit> EnemiesInKeys(IEnumerable<int> keys, Unit attacker, UnitProfile profile)
        {
            if (attacker != null && attacker.profile != null && attacker.profile.rangeTiles)
                return EnemiesOnTiles(keys, attacker, profile);
            var outp = new List<Unit>();
            if (keys == null) return outp;
            HashSet<Unit> seen = null;
            foreach (var k in keys)
            {
                if (!_eb.TryGetValue(k, out var b) || b.Count == 0) continue;
                foreach (var e in b)
                {
                    if (e._ebMulti)
                    {
                        if (seen == null) seen = new HashSet<Unit>();
                        else if (seen.Contains(e)) continue;
                        seen.Add(e);
                    }
                    if (e.alive && Targeting.CanTargetEnemy(attacker, e, profile)) outp.Add(e);
                }
            }
            return outp;
        }

        /// <summary>站在 `keys` 格上的可选敌人（格子判定；巨型敌人只列一次）。</summary>
        public List<Unit> EnemiesOnTiles(IEnumerable<int> keys, Unit attacker, UnitProfile profile)
        {
            var outp = new List<Unit>();
            if (keys == null) return outp;
            foreach (var k in keys)
            {
                if (!_et.TryGetValue(k, out var b) || b.Count == 0) continue;
                foreach (var e in b)
                    if (e.alive && (!((IBodyUnit)e).hitArea.HasValue || !outp.Contains(e))
                        && Targeting.CanTargetEnemy(attacker, e, profile)) outp.Add(e);
            }
            return outp;
        }

        /// <summary>可被己方攻击的“己方目标”（白铁铁钳号等）中站在 `keys` 格上的。</summary>
        public List<Unit> AllyTargetsInKeys(IEnumerable<int> keys, Unit attacker)
        {
            var outp = new List<Unit>();
            if (_allyTargets.Count == 0 || keys == null || attacker == null || _allyTargets.Contains(attacker)) return outp;
            var ks = keys as HashSet<int>
                ?? (ReferenceEquals(keys, attacker.rangeKeys) && attacker.rangeKeySet != null ? attacker.rangeKeySet : new HashSet<int>(keys));
            foreach (var a in _allyTargets)
                if (a.alive && a.deployed && !a.hidden && ks.Contains(a.tileR * Constants.COLS + a.tileC)) outp.Add(a);
            return outp;
        }

        /// <summary>已注册己方目标里距离 (x, y) ≤ r 的（半径形式）。</summary>
        public List<Unit> AllyTargetsInRadius(double x, double y, double r, Unit attacker)
        {
            var outp = new List<Unit>();
            if (_allyTargets.Count == 0 || attacker == null || _allyTargets.Contains(attacker)) return outp;
            double r2 = r * r + 1e-9;
            foreach (var a in _allyTargets)
                if (a.alive && a.deployed && !a.hidden
                    && (a.x - x) * (a.x - x) + (a.y - y) * (a.y - y) <= r2) outp.Add(a);
            return outp;
        }

        public bool SetAllyTarget(Unit unit, bool on = true)
        {
            if (unit == null || unit.side != "ally") return false;
            if (on) _allyTargets.Add(unit);
            else _allyTargets.Remove(unit);
            return true;
        }

        public bool IsAllyTarget(Unit unit) => unit != null && _allyTargets.Contains(unit);

        /// <summary>范围内活着的一名敌人（碰撞体；rangeTiles 用位置格）—— 不论可不可选中。</summary>
        public bool AnyEnemyInKeys(IEnumerable<int> keys, Unit unit = null)
        {
            if (keys == null) return false;
            var idx = unit != null && unit.profile != null && unit.profile.rangeTiles ? _et : _eb;
            foreach (var k in keys)
                if (idx.TryGetValue(k, out var b) && b.Count > 0)
                    foreach (var e in b) if (e.alive && e.deployed) return true;
            return false;
        }

        /// <summary>范围内需要治疗的己方（非装置），按 HP 比例升序。</summary>
        public List<Unit> InjuredAlliesInKeys(IEnumerable<int> keys, Unit healer, bool includeElement = false)
        {
            var outp = new List<Unit>();
            if (keys == null) return outp;
            var set = keys as HashSet<int>
                ?? (healer != null && ReferenceEquals(healer.rangeKeys, keys) && healer.rangeKeySet != null
                    ? healer.rangeKeySet : new HashSet<int>(keys));
            var through = healer != null && healer.profile != null ? healer.profile.healThrough : null;
            foreach (var a in allyUnits)
            {
                if (!a.alive || !a.deployed || a.hidden || a.kind == "device") continue;
                if (!set.Contains(a.tileR * Constants.COLS + a.tileC)) continue;
                if (a != healer && ((FlagOf(a, "noHeal") && !(through != null && through(healer, a)))
                    || (a.profile != null && a.profile.noHeal))) continue;
                bool injured = a.hp < a.s.maxHp - 1e-6;
                bool elem = includeElement && (a.elem["burn"] + a.elem["neural"] + a.elem["necrosis"]
                    + a.elem["apoptosis"] + a.elem["erosion"]) > 0;
                if (injured || elem) outp.Add(a);
            }
            outp.Sort((x, y) => x.hpRatio != y.hpRatio ? x.hpRatio.CompareTo(y.hpRatio) : x.deploySeq.CompareTo(y.deploySeq));
            return outp;
        }

        public Unit LowestHpAllyInRange(Unit unit)
        {
            var l = InjuredAlliesInKeys(unit.rangeKeys, unit);
            return l.Count > 0 ? l[0] : null;
        }

        /// <summary>`unit` 周围 grid（相对格）里、指定阵营的单位。</summary>
        public List<Unit> UnitsInGrid(Unit unit, object grid, string side = null, double extend = 0)
        {
            var defGrid = new List<object> { new List<object> { 0.0, 0.0 } };
            var keys = Targeting.AbsoluteRangeKeys(grid ?? unit.rangeGrid ?? defGrid,
                JsRound(unit.y), JsRound(unit.x), unit.dir, extend);
            string want = side ?? (unit.side == "ally" ? "enemy" : "ally");
            var set = new HashSet<int>(keys);
            var outp = new List<Unit>();
            var list = want == "enemy" ? enemies : allyUnits;
            bool tiles = unit.profile != null && unit.profile.rangeTiles;
            foreach (var x in list)
            {
                if (!x.alive || !x.deployed || x.hidden) continue;
                if (tiles ? Body.BodyInKeys(x, set) : Body.BodyInRange(x, set)) outp.Add(x);
            }
            return outp;
        }

        /// <summary>`unit` 当前范围里的己方（光环）：非孤立、除自己。</summary>
        public List<Unit> AlliesInGrid(Unit unit)
        {
            var set = unit.rangeKeySet ?? new HashSet<int>(unit.rangeKeys ?? new List<int>());
            return allyUnits.Where(a => a.alive && a.deployed && !a.hidden && a.kind != "device"
                && set.Contains(a.tileR * Constants.COLS + a.tileC) && AllySelectable(a, unit)).ToList();
        }

        /// <summary>己方 `by` 的能力能否选中己方 `a`：孤立的（自己除外）不能。</summary>
        public bool AllySelectable(Unit a, Unit by = null)
            => a != null && (a == by || !FlagOf(a, "isolated"));

        /// <summary>己方 `by` 的能力可选的己方（去过孤立）。</summary>
        public List<Unit> AlliesFor(Unit by, object ownerId = null)
            => Allies(ownerId).Where(a => AllySelectable(a, by)).ToList();

        /// <summary>(x, y) 半径 r 内活着的敌人（`centre` = 中点判定）。</summary>
        public List<Unit> EnemiesInRadius(double x, double y, double r, bool centre = false)
        {
            var outp = new List<Unit>();
            double r2 = r * r + 1e-9;
            foreach (var e in enemies)
            {
                if (!e.alive || e.hidden) continue;
                if (((IBodyUnit)e).hitArea.HasValue && !centre) { if (Body.BodyInRadius(e, x, y, r)) outp.Add(e); continue; }
                double dx = e.x - x, dy = e.y - y;
                if (dx * dx + dy * dy <= r2) outp.Add(e);
            }
            return outp;
        }

        /// <summary>半径内可被我方 AOE 选中的敌人（去掉不可选中 / 未揭示的隐匿）。</summary>
        public List<Unit> FoesInRadius(double x, double y, double r, bool centre = false)
        {
            var outp = EnemiesInRadius(x, y, r, centre);
            int n = 0;
            for (int i = 0; i < outp.Count; i++)
            {
                var e = outp[i];
                var f = e.s.flags;
                if ((f.TryGetValue("untargetable", out var ut) && ut)
                    || (f.TryGetValue("stealth", out var st) && st && Targeting.EnemyStealthed(e))) continue;
                outp[n++] = e;
            }
            outp.RemoveRange(n, outp.Count - n);
            return outp;
        }

        /// <summary>按碰撞体判定的半径效果（半径 + 0.1）。</summary>
        public List<Unit> FoesInColliderRadius(double x, double y, double r)
        {
            var outp = FoesInRadius(x, y, r + Constants.ENEMY_COLLIDER_RADIUS);
            int n = 0;
            for (int i = 0; i < outp.Count; i++)
            {
                var e = outp[i];
                if (!((IBodyUnit)e).hitArea.HasValue || Body.BodyInRadius(e, x, y, r)) outp[n++] = e;
            }
            outp.RemoveRange(n, outp.Count - n);
            return outp;
        }

        /// <summary>(x, y) 半径 r 内每一个已部署的己方（无选择规则）。</summary>
        public List<Unit> AlliesInRadius(double x, double y, double r, object ownerId = null, bool includeDevices = false)
        {
            var outp = new List<Unit>();
            double r2 = r * r + 1e-9;
            foreach (var a in allyUnits)
            {
                if (!a.alive || !a.deployed || a.hidden) continue;
                if (!includeDevices && a.kind == "device") continue;
                if (ownerId != null && !Equals(a.ownerId, ownerId)) continue;
                double dx = a.x - x, dy = a.y - y;
                if (dx * dx + dy * dy <= r2) outp.Add(a);
            }
            return outp;
        }

        /// <summary>活着且已部署的己方（干员 + 召唤物），可按棋手过滤。</summary>
        public List<Unit> Allies(object ownerId = null)
            => allyUnits.Where(a => a.alive && a.deployed && a.kind != "device"
                && (ownerId == null || Equals(a.ownerId, ownerId))).ToList();

        public List<Unit> AliveEnemies() => enemies.Where(e => e.alive).ToList();

        public Unit UnitAt(int r, int c)
        {
            _occ.TryGetValue(r * Constants.COLS + c, out var u);
            return u != null && u.alive ? u : null;
        }

        public Unit UnitById(int id) => units.Find(u => u.id == id);

        public TileInfo TileInfo(int r, int c) => grid.Tile(r, c);

        public PlayerState GetPlayer(object playerId) => players.Find(p => Equals(p.playerId, playerId));

        public PlayerBattleStats PP(object playerId)
            => playerId == null ? null
                : _perPlayer.TryGetValue(Convert.ToString(playerId, System.Globalization.CultureInfo.InvariantCulture), out var v) ? v : null;

        // =============================================================================================================
        // ranges

        /// <summary>重算单位的绝对范围格：当前范围 / 初始范围 / 详情卡显示范围。</summary>
        void BuildRange(Unit u)
        {
            var tg = u.skill != null && u.skill.active ? u.skill.spec?.targeting : null;
            var defGrid = new List<object> { new List<object> { 0.0, 0.0 } };
            object grid = (tg != null && Json.Truthy(tg.rangeGrid)) ? tg.rangeGrid : (u.rangeGrid ?? defGrid);
            double ext = (tg != null && tg.noRangeExtend ? 0 : u.s.rangeExtend)
                + (tg != null ? BattleUtil.Fin(tg.rangeExtend, 0) : 0);
            u._rangeExtend = u.s.rangeExtend;
            u._baseExtend = u.s.baseRangeExtend;
            var keys = Targeting.AbsoluteRangeKeys(grid, u.tileR, u.tileC, u.dir, ext);
            var set = new HashSet<int>(keys);
            if (u.extraRangeKeys != null)
                foreach (var k in u.extraRangeKeys)
                    if (set.Add(k)) keys.Add(k);
            u.rangeKeys = keys;
            u.rangeKeySet = set;
            bool own = tg != null && tg.showOwnRange;
            object lg = own ? (u.rangeGrid ?? defGrid) : grid;
            double le = own ? u.s.rangeExtend : ext;
            u.liveRangeGrid = le > 0 ? LoadoutRecord.ExtendedGrid(lg, le) : lg;
            if (u.kind != "device")
                u.baseRangeKeys = Targeting.AbsoluteRangeKeys(u.rangeGrid ?? defGrid, u.tileR, u.tileC, u.dir, u.s.baseRangeExtend);
            if (u.skill != null) u.skill.ResetTrigKeys(); // CUSTOM_RANGE 的触发格是相对格
        }

        /// <summary>上次建范围之后 buff 改过 rangeExtend（总额或永久部分）→ true。</summary>
        public bool RangeChanged(Unit u)
            => u._rangeExtend.HasValue && (u._rangeExtend.Value != u.s.rangeExtend || u._baseExtend != u.s.baseRangeExtend);

        /// <summary>内容改过 rangeGrid / 站位后，重建单位范围。</summary>
        public bool RefreshRange(Unit unit)
        {
            if (unit == null || unit.side != "ally" || !unit.alive || !unit.deployed) return false;
            BuildRange(unit);
            return true;
        }

        /// <summary>不做 alive / deployed 门槛的 BuildRange（players / 对拍直接调 _refreshRange 的口子）。</summary>
        public void RefreshRangeUnchecked(Unit unit) => BuildRange(unit);

        /// <summary>并入单位的额外可打格（蕾缪安的目标、维娜 S3…）；null / 空表清空。</summary>
        public bool SetExtraRange(Unit unit, IEnumerable<int> keys)
        {
            if (unit == null || unit.side != "ally") return false;
            var outp = new List<int>();
            var seen = new HashSet<int>();
            if (keys != null)
                foreach (var k in keys)
                    if (k >= 0 && k < Constants.ROWS * Constants.COLS && seen.Add(k)) outp.Add(k);
            unit.extraRangeKeys = outp.Count > 0 ? outp : null;
            if (unit.alive && unit.deployed) BuildRange(unit);
            return true;
        }
    }
}
