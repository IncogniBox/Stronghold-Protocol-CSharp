// Stronghold.Sim / Targeting.cs
//
// 逐行移植自原工程 server/sim/targeting.js（射程格、可选性过滤与索敌优先级）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>索敌需要宿主提供的最小能力（Battle 之后实现）：到终点的剩余路程。</summary>
    public interface ITargetingBattle
    {
        double RemainingDistance(Unit e);
    }

    public static class Targeting
    {
        static bool Flag(Unit u, string k)
            => u != null && u.s.flags.TryGetValue(k, out var v) && v;

        static bool IsInt(double v) => !double.IsNaN(v) && !double.IsInfinity(v) && Math.Floor(v) == v;

        /// <summary>范围格 → 绝对格键（朝右坐标系旋转 + 越界剔除 + rangeExtend）。</summary>
        public static List<int> AbsoluteRangeKeys(object grid, double r, double c, string dir, double extend = 0)
        {
            var keys = new List<int>();
            var seen = new HashSet<int>();
            string d = Dir.Norm(dir);
            void Add(int dr, int dc)
            {
                var off = Dir.RotateOffset(dr, dc, d);
                double rr = r + off.r, cc = c + off.c;
                if (rr < 0 || rr >= Constants.ROWS || cc < 0 || cc >= Constants.COLS) return;
                int k = (int)rr * Constants.COLS + (int)cc;
                if (seen.Add(k)) keys.Add(k);
            }
            if (!(grid is List<object>) || !IsInt(r) || !IsInt(c)) return keys;
            var cells = LoadoutRecord.ToCells(grid);
            foreach (var cell in cells) Add(cell.r, cell.c);
            if (extend > 0 && !double.IsInfinity(extend))
            {
                var maxByRow = new Dictionary<int, int>();
                foreach (var cell in cells)
                {
                    if (!maxByRow.TryGetValue(cell.r, out int mx) || cell.c > mx) maxByRow[cell.r] = cell.c;
                }
                int maxK = (int)Math.Min(extend, Constants.COLS);
                foreach (var kv in maxByRow)
                    for (int k = 1; k <= maxK; k++) Add(kv.Key, kv.Value + k);
            }
            return keys;
        }

        /// <summary>单位所在格键（四舍六入五成双；越界 −1）。</summary>
        public static int TileKeyOf(Unit u)
        {
            double r = DetMath.RoundHalfEven(u.y), c = DetMath.RoundHalfEven(u.x);
            if (r < 0 || r >= Constants.ROWS || c < 0 || c >= Constants.COLS) return -1;
            return (int)r * Constants.COLS + (int)c;
        }

        /// <summary>隐匿源被阻挡后关闭时挂的 buff 键。</summary>
        public static string StealthOffKey(string sourceKey) => "stealthOff:" + sourceKey;

        /// <summary>敌人的隐匿是否生效：未被反隐、未被阻挡、且不是所有隐匿源都还关着。</summary>
        public static bool EnemyStealthed(Unit e)
        {
            var f = e.s.flags;
            if (!(f.TryGetValue("stealth", out var st) && st) || (f.TryGetValue("reveal", out var rv) && rv) || e.blockedBy != null) return false;
            if (!(f.TryGetValue("stealthOff", out var off) && off)) return true;
            foreach (var b in e.buffs)
                if (b.flags != null && b.flags.TryGetValue("stealth", out var bs) && bs && e.FindBuff(StealthOffKey(b.key)) == null) return true;
            return false;
        }

        /// <summary>我方能否选中敌人（忽略射程）：档案排除 / 空中 / 隐匿 / 沉睡。</summary>
        public static bool CanTargetEnemy(Unit attacker, Unit e, UnitProfile profile)
        {
            if (e == null || !e.alive || e.hidden || !e.deployed) return false;
            var f = e.s.flags;
            bool untargetable = f.TryGetValue("untargetable", out var ut) && ut;
            bool sleep = f.TryGetValue("sleep", out var sl) && sl;
            if (untargetable || (sleep && !(profile != null && profile.hitSleep))) return false;
            if (f.TryGetValue("stealth", out var st) && st && EnemyStealthed(e)) return false;
            if (e.isFlying && !(profile != null && (profile.canHitFly
                || (profile.dollHitsFly && attacker != null && attacker.trait != null
                    && attacker.trait.TryGetValue("doll", out var doll) && Json.Truthy(doll))))) return false;
            if (profile != null && profile.groundOnly && e.isFlying) return false;
            if (profile != null && profile.skipEnemy != null && profile.skipEnemy(e)) return false;
            return true;
        }

        /// <summary>敌人能否选中我方（ranged = 远程/未被阻挡的攻击）。</summary>
        public static bool CanTargetAlly(Unit e, Unit a, bool ranged)
        {
            if (a == null || !a.alive || !a.deployed || a.hidden || a.kind == "device") return false;
            var f = a.s.flags;
            bool untargetable = f.TryGetValue("untargetable", out var ut) && ut;
            bool sleep = f.TryGetValue("sleep", out var sl) && sl;
            if (untargetable || sleep) return false;
            bool stealth = f.TryGetValue("stealth", out var st) && st;
            bool camou = f.TryGetValue("camou", out var cm) && cm;
            if (ranged && (stealth || camou) && (e.blockedBy != a || (e.profile != null && e.profile.blockFree))) return false;
            bool liftoff = f.TryGetValue("liftoff", out var lf) && lf;
            if (liftoff && EvadesGround(e, a)) return false;
            return true;
        }

        /// <summary>敌方范围效果（溅射/爆炸/连锁/区域）能否选中我方。</summary>
        public static bool AreaSelectable(Unit src, Unit a)
        {
            if (!AuraSelectable(src, a)) return false;
            bool liftoff = Flag(a, "liftoff");
            return !(liftoff && EvadesGround(src, a));
        }

        /// <summary>敌方 buff 光环能否覆盖我方（不检查 迷彩、不做对地规避）。</summary>
        public static bool AuraSelectable(Unit src, Unit a)
        {
            if (a == null || !a.alive || !a.deployed || a.hidden || a.kind == "device") return false;
            var f = a.s.flags;
            if (Flag(a, "untargetable") || Flag(a, "sleep") || Flag(a, "stealth")) return false;
            return true;
        }

        /// <summary>起飞的我方是否躲开地面敌人的（范围）选中。</summary>
        public static bool EvadesGround(Unit src, Unit a)
            => a != null && a.s != null && a.s.flags.TryGetValue("liftoff", out var lf) && lf
               && src != null && src.side == "enemy" && !src.isFlying;

        static double JsOr0(double v) => v == 0 || double.IsNaN(v) ? 0 : v;

        /// <summary>优先级键：负数/小值优先（对应 targeting.js 的 PRIORITY_FNS）。</summary>
        static double PriorityKey(string priority, Unit e)
        {
            switch (priority)
            {
                case "fly": return e.isFlying ? 0 : 1;
                case "lowDef": return e.s.def;
                case "highDef": return -e.s.def;
                case "ranged":
                {
                    double rr = e.@base.TryGetValue("rangeRadius", out var rv) ? rv : 0;
                    string applyWay = e.def != null && e.def.TryGetValue("applyWay", out var aw) ? aw as string : null;
                    return rr > 0 && applyWay != "MELEE" ? 0 : 1;
                }
                case "lowestHp": return e.hp;
                case "highestHp": return -e.hp;
                case "lowestHpRatio": return e.hpRatio;
                case "highestAtk": return -e.s.atk;
                case "boss": return e.isBoss ? 0 : 1;
                case "elite":
                {
                    string rank = e.def != null && e.def.TryGetValue("rank", out var rk) ? rk as string : null;
                    return e.isBoss || rank == "ELITE" || rank == "BOSS" ? 0 : 1;
                }
                case "notBurst": return Flag(e, "burstLock") ? 1 : 0;
                case "ground": return e.isFlying ? 1 : 0;
                case "heaviest": return -e.weight;
                default: return double.NaN;
            }
        }

        static bool HasPriority(string priority) => priority == "fly" || priority == "lowDef" || priority == "highDef"
            || priority == "ranged" || priority == "lowestHp" || priority == "highestHp" || priority == "lowestHpRatio"
            || priority == "highestAtk" || priority == "boss" || priority == "elite" || priority == "notBurst"
            || priority == "ground" || priority == "heaviest";

        static int CmpNum(double d) => d < 0 ? -1 : d > 0 ? 1 : 0;

        /// <summary>候选敌人排序：速射对空 > 被自己阻挡 > 特殊优先级 > 仇恨 > 剩余路程 > 出生序。</summary>
        public static List<Unit> SortEnemyTargets(ITargetingBattle battle, Unit attacker, List<Unit> cands, string priority)
        {
            if (cands == null || cands.Count <= 1) return cands;
            bool airFirst = priority == "fly";
            bool isNearest = priority == "nearest", isFarthest = priority == "farthest";
            bool hasPf = priority != null && priority.Length > 0 && HasPriority(priority);
            double P(Unit e)
            {
                if (hasPf) return PriorityKey(priority, e);
                if (isNearest) return Body.BodyDist(e, attacker.x, attacker.y);
                if (isFarthest) return -Body.BodyDist(e, attacker.x, attacker.y);
                return 0;
            }
            var keyed = new List<(Unit e, double b, double p, double t, double d, double s)>();
            foreach (var e in cands)
            {
                keyed.Add((e,
                    e.blockedBy == attacker ? 0 : 1,
                    P(e),
                    -JsOr0(e.s.taunt),
                    battle.RemainingDistance(e),
                    e.spawnSeq));
            }
            var sorted = keyed.OrderBy(k => k, Comparer<(Unit e, double b, double p, double t, double d, double s)>.Create((x, y) =>
            {
                int c = airFirst ? CmpNum(x.p - y.p) : 0;
                if (c != 0) return c;
                c = CmpNum(x.b - y.b); if (c != 0) return c;
                c = CmpNum(x.p - y.p); if (c != 0) return c;
                c = CmpNum(x.t - y.t); if (c != 0) return c;
                c = CmpNum(x.d - y.d); if (c != 0) return c;
                c = CmpNum(x.s - y.s); if (c != 0) return c;
                return 0;
            })).ToList();
            for (int i = 0; i < cands.Count; i++) cands[i] = sorted[i].e;
            return cands;
        }

        /// <summary>敌人选我方：先被阻挡者，再仇恨值（taunt、后部署优先）。</summary>
        public static List<Unit> SortAllyTargets(Unit enemy, List<Unit> cands)
        {
            if (cands == null || cands.Count <= 1) return cands;
            Unit bl = enemy.profile != null && enemy.profile.blockFree ? null : enemy.blockedBy;
            var sorted = cands.OrderBy(x => x, Comparer<Unit>.Create((a, b) =>
            {
                int ba = bl == a ? 0 : 1, bb = bl == b ? 0 : 1;
                int c = ba - bb;
                if (c != 0) return c;
                return CmpNum(AggroCmp(a, b));
            })).ToList();
            for (int i = 0; i < cands.Count; i++) cands[i] = sorted[i];
            return cands;
        }

        /// <summary>仇恨值比较（负 ⇒ a 先）：taunt 高者优先，再后部署者优先。</summary>
        public static double AggroCmp(Unit a, Unit b)
        {
            double ta = JsOr0(a.s.taunt), tb = JsOr0(b.s.taunt);
            if (ta != tb) return tb - ta;
            return JsSeq(b) - JsSeq(a);
        }

        static double JsSeq(Unit u) => u.aggroSeq == 0 || double.IsNaN(u.aggroSeq) ? u.deploySeq : u.aggroSeq;
    }
}
