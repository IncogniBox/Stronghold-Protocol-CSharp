// Stronghold.Sim / Kits/KitShared.cs
//
// 逐行移植自原工程 server/sim/content/kits/shared/tier1.js 的**公共 helper**（num / talentBb / up / cheb /
// onHitBy / statBuff / installAura / makeZone / skillRec / batMod …）。kit 文件（Tier1.cs …）与它们一一对应。
//
// 结构差异：
//   · JS 的 ctx 是对象字面量；这里按 hook 逐个用引擎的强类型 ctx（HitCtx / DamagedCtx / BeforeAttackCtx …）
//     或 Dictionary<string,object>，与引擎发射时一致。
//   · JS 的 mods 是普通对象；这里统一 Dictionary<string,object>（Buffs.MakeBuff 读的就是它）。
//   · 技能 spec 的 onStart/onTick/… 收到的 ctx.battle 是 ISkillBattle；content 需要的那组能力走 IContentBattle
//     （Battle 实现），与 generic.js 的移植方式一致。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Stronghold.Sim
{
    public static class KitShared
    {
        /// <summary>“周围8格” = Chebyshev ring 1 ⇒ Euclidean radius covering the 8 neighbours。</summary>
        public const double RING1 = 1.5;

        /// <summary>庇护（同名效果取最高）。</summary>
        public const string PROTECT = "protect";

        /// <summary>跨一个 tick 的庇护保持（每 tick 刷新）。</summary>
        public const double PROTECT_TICK_HOLD = 1.5 * Constants.TICK;

        /// <summary>shared/plugins/steps.js 的 STEP_PER_TICK。</summary>
        public const double STEP_PER_TICK = 8;

        static readonly Dictionary<string, object> EMPTY = new Dictionary<string, object>(StringComparer.Ordinal);
        static readonly List<object> NO_LIST = new List<object>();

        public static object Get(object o, string k)
            => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;

        public static Dictionary<string, object> Obj(object o, string k)
            => Get(o, k) as Dictionary<string, object>;

        public static List<object> ListOf(object o, string k)
            => Get(o, k) as List<object>;

        /// <summary>键值对表（同 Professions.P）。</summary>
        public static Dictionary<string, object> M(params object[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        public static List<object> L(params object[] items) => new List<object>(items);

        public static List<object> Tags(params string[] xs) => xs.Select(x => (object)x).ToList();

        /// <summary>finite number 或 d（黑板里可能是字符串）。</summary>
        public static double Num(object v, double d = 0)
        {
            if (v is double x) return double.IsNaN(x) || double.IsInfinity(x) ? d : x;
            if (v is int i) return i;
            if (v is string s && s.Trim().Length > 0
                && double.TryParse(s, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var r)
                && !double.IsNaN(r) && !double.IsInfinity(r)) return r;
            return d;
        }

        public static double? NumOrNull(object v)
        {
            if (v is double x) return double.IsNaN(x) || double.IsInfinity(x) ? (double?)null : x;
            if (v is int i) return i;
            if (v is string s && s.Trim().Length > 0
                && double.TryParse(s, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var r)
                && !double.IsNaN(r) && !double.IsInfinity(r)) return r;
            return null;
        }

        // -------------------------------------------------------------------------------------------------------------
        // 黑板读取

        /// <summary>命名天赋 i（data 里 index ≠ -1 的那些，按顺序）。</summary>
        public static Dictionary<string, object> TalentAt(Dictionary<string, object> chess, int i)
        {
            var list = ListOf(chess, "talents");
            if (list == null) return null;
            int n = 0;
            foreach (var t in list)
            {
                if (!(t is Dictionary<string, object> td)) continue;
                if (td.TryGetValue("index", out var idx) && Num(idx, 0) == -1) continue;
                if (n == i) return td;
                n++;
            }
            return null;
        }

        public static Dictionary<string, object> TalentBb(Dictionary<string, object> chess, int i = 0)
            => Obj(TalentAt(chess, i), "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);

        public static object TalentGrid(Dictionary<string, object> chess, int i = 0)
            => Get(TalentAt(chess, i), "rangeGrid");

        /// <summary>隐藏模组天赋（index −1，精锐才有）的合并黑板。</summary>
        public static Dictionary<string, object> ModuleBb(Dictionary<string, object> chess)
        {
            var o = new Dictionary<string, object>(StringComparer.Ordinal);
            var list = ListOf(chess, "talents");
            if (list == null) return o;
            foreach (var t in list)
            {
                if (!(t is Dictionary<string, object> td)) continue;
                if (Num(Get(td, "index"), 0) != -1) continue;
                var bb = Obj(td, "bb");
                if (bb == null) continue;
                foreach (var kv in bb) o[kv.Key] = kv.Value;
            }
            return o;
        }

        /// <summary>特性黑板（精锐含模组的特性升级）。</summary>
        public static Dictionary<string, object> TraitBb(Dictionary<string, object> chess)
            => Obj(Get(chess, "trait"), "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);

        /// <summary>精英模组已激活（金色棋子）。</summary>
        public static bool ModuleOn(Dictionary<string, object> chess) => Json.Truthy(Get(Get(chess, "module"), "active"));

        // -------------------------------------------------------------------------------------------------------------
        // 单位谓词

        public static bool Up(Unit u) => u != null && u.alive && u.deployed;

        public static double PosKey(Unit u) => JsRound(u.y) * Constants.COLS + JsRound(u.x);

        static bool HasHitArea(Unit u)
            => u != null && u.def != null && u.def.ContainsKey("hitArea") && u.def["hitArea"] is Dictionary<string, object>;

        static double JsRound(double v) => Math.Floor(v + 0.5);

        /// <summary>两单位间的 Chebyshev 格距（巨型敌人从它占的最近一格算）。</summary>
        public static double Cheb(Unit a, Unit b)
        {
            if (HasHitArea(b)) return Body.BodyTileReach((IBodyUnit)b, (int)JsRound(a.y), (int)JsRound(a.x));
            if (HasHitArea(a)) return Body.BodyTileReach((IBodyUnit)a, (int)JsRound(b.y), (int)JsRound(b.x));
            return Math.Max(Math.Abs(JsRound(a.y) - JsRound(b.y)), Math.Abs(JsRound(a.x) - JsRound(b.x)));
        }

        public static bool DmgHasTag(DamageInfo d, string tag) => d != null && d.tags != null && d.tags.Contains(tag);

        /// <summary>普通攻击命中主目标（无溅射、无链跳）。</summary>
        public static bool IsMainHit(DamageInfo dmg)
            => dmg != null && dmg.isAttack && !dmg.isSplash && !(dmg.tags != null && dmg.tags.Contains("chain"));

        /// <summary>“受到攻击时”反击的判定：敌方来源、任意种类，但不是流失 / 元素损伤 / 无来源 / 反击自身。</summary>
        public static bool ByEnemyAttack(DamagedCtx ctx)
        {
            var s = ctx.source; var d = ctx.dmg;
            if (s == null || s.side != "enemy" || d == null || d.sourceless || ctx.type == "element" || Damage.IsHpLoss(d)) return false;
            return !(d.tags != null && (d.tags.Contains("counter") || d.tags.Contains("reflect")));
        }

        /// <summary>0.4 `byEnemyDamage`：伤判事件里来自真实敌方的普通 HP 伤害（不筛行动/描述标签，排除流失 / 元素损伤 / 无来源）。</summary>
        public static bool ByEnemyDamage(InjuryEvent ctx)
        {
            var s = ctx.source; var d = ctx.dmg;
            return s != null && s.side == "enemy" && d != null && !d.sourceless
                && ctx.type != "element" && !Damage.IsHpLoss(d);
        }

        /// <summary>能触发受击回复 SP 的伤害（不是流失、不是元素损伤、伤害量 > 0）。</summary>
        public static bool HurtSpDamage(DamagedCtx ctx)
            => ctx.dmg != null && !ctx.dmg.noSp && ctx.type != "element" && ctx.amount > 0;

        /// <summary>限时技能运行中（不许回 SP）。</summary>
        public static bool SkillBusy(Unit u) => u != null && u.skill != null && u.skill.active && u.skill.isTimed;

        /// <summary>加 SP；限时技能运行中不加（AK：技能期间不获得 SP）。</summary>
        public static double GiveSp(Unit u, double n, string reason = "talent")
        {
            if (u == null || u.skill == null || u.skill.noSkill || SkillBusy(u) || !(n > 0)) return 0;
            return u.skill.GainSp(n, reason);
        }

        // -------------------------------------------------------------------------------------------------------------
        // hook 包装

        public static Hook OnHitBy(Battle battle, Unit unit, Action<HitCtx> fn, double priority = 0)
            => battle.On("hit", (ctx, _) => { var c = (HitCtx)ctx; if (ReferenceEquals(c.source, unit) && c.target != null && c.target.side == "enemy") fn(c); }, priority, unit);

        public static Hook OnHitOn(Battle battle, Unit unit, Action<HitCtx> fn, double priority = 0)
            => battle.On("hit", (ctx, _) => { var c = (HitCtx)ctx; if (ReferenceEquals(c.target, unit)) fn(c); }, priority, unit);

        public static Hook OnDamagedOn(Battle battle, Unit unit, Action<DamagedCtx> fn, double priority = 0)
            => battle.On("damaged", (ctx, _) => { var c = (DamagedCtx)ctx; if (ReferenceEquals(c.target, unit)) fn(c); }, priority, unit);

        /// <summary>庇护的 mods：物理与法术受伤 ×(1 − v)。</summary>
        public static Dictionary<string, object> ProtectMods(double v)
            => M("physTakenMul", 1 - v, "artsTakenMul", 1 - v);

        /// <summary>给 target 挂共享庇护 PROTECT（同名取最高）。</summary>
        public static void HoldProtect(Battle battle, Unit target, double value, double duration, Unit source = null)
        {
            if (!(value > 0)) return;
            battle.ApplyStrongest(target, PROTECT, duration, value, _ => new Dictionary<string, double>(StringComparer.Ordinal)
            {
                ["physTakenMul"] = 1 - value, ["artsTakenMul"] = 1 - value,
            }, source);
        }

        // -------------------------------------------------------------------------------------------------------------
        // 区域查询

        /// <summary>grid 内可选中的敌人（null ⇒ 当前范围），优先目标在前。</summary>
        public static List<Unit> EnemiesInGrid(Battle battle, Unit unit, object grid,
            int n = 0, string priority = null, bool canHitFly = true, bool groundOnly = false)
        {
            var keys = grid != null
                ? Targeting.AbsoluteRangeKeys(grid, unit.tileR, unit.tileC, unit.dir, 0)
                : unit.rangeKeys;
            var prof = new UnitProfile { canHitFly = canHitFly, groundOnly = groundOnly };
            var list = battle.EnemiesInKeys(keys, unit, prof);
            Targeting.SortEnemyTargets(battle, unit, list, priority ?? (unit.profile != null ? unit.profile.priority : null));
            return n > 0 && list.Count > n ? list.GetRange(0, n) : list;
        }

        /// <summary>已部署的友军（不含装置），格子落在 grid（null ⇒ 当前范围）里。</summary>
        public static List<Unit> AlliesInGridOf(Battle battle, Unit unit, object grid = null)
        {
            HashSet<int> set = grid != null
                ? new HashSet<int>(Targeting.AbsoluteRangeKeys(grid, unit.tileR, unit.tileC, unit.dir, 0))
                : (unit.rangeKeySet ?? new HashSet<int>(unit.rangeKeys ?? new List<int>()));
            var outp = new List<Unit>();
            foreach (var a in battle.allyUnits)
                if (a.alive && a.deployed && !a.hidden && a.kind != "device"
                    && set.Contains(a.tileR * Constants.COLS + a.tileC) && battle.AllySelectable(a, unit))
                    outp.Add(a);
            return outp;
        }

        /// <summary>当前范围内有没有可选中的敌人。</summary>
        public static bool EnemyInRange(Battle battle, Unit unit)
            => battle.EnemiesInKeys(unit.rangeKeys, unit, new UnitProfile { canHitFly = true }).Count > 0;

        public static List<string> Bonds(Dictionary<string, object> def)
        {
            var outp = new List<string>();
            var list = ListOf(def, "bonds");
            if (list == null) return outp;
            foreach (var x in list) if (x is string s) outp.Add(s);
            return outp;
        }

        // -------------------------------------------------------------------------------------------------------------
        // 一次性 / 常驻 buff

        static readonly ConditionalWeakTable<Battle, HashSet<string>> ONCE
            = new ConditionalWeakTable<Battle, HashSet<string>>();

        /// <summary>整场战斗对 key 只跑一次（多单位共用的事件处理器）。</summary>
        public static void Once(Battle battle, string key, Action fn)
        {
            if (battle == null) return;
            var set = ONCE.GetValue(battle, _ => new HashSet<string>(StringComparer.Ordinal));
            if (!set.Add(key)) return;
            fn();
        }

        /// <summary>永久天赋属性 buff（死亡 / 再部署后仍保留）。</summary>
        public static void StatBuff(Battle battle, Unit unit, string key, Dictionary<string, double> mods)
        {
            var m = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in mods)
            {
                double v = kv.Value;
                if (double.IsNaN(v) || double.IsInfinity(v) || v == 0) continue;
                if (kv.Key.EndsWith("Mul", StringComparison.Ordinal) && v == 1) continue;
                m[kv.Key] = v;
            }
            if (m.Count == 0) return;
            battle.AddBuff(unit, M("key", key, "mods", m, "persist", true, "allowDead", true, "tags", Tags("talent")));
        }

        public static void StatBuff(Battle battle, Unit unit, string key, params (string key, double v)[] mods)
        {
            var d = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var kv in mods) d[kv.key] = kv.v;
            StatBuff(battle, unit, key, d);
        }

        /// <summary>只要 cond() 成立就保持 buff key（每 tick 检查）。</summary>
        public static void ToggleBuff(Battle battle, Unit unit, string key, Func<bool> cond,
            Dictionary<string, object> mods, Dictionary<string, object> extra = null)
            => ToggleBuff(battle, unit, key, cond, () => mods, extra);

        public static void ToggleBuff(Battle battle, Unit unit, string key, Func<bool> cond,
            params (string key, double v)[] mods)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in mods) d[kv.key] = kv.v;
            ToggleBuff(battle, unit, key, cond, () => d);
        }

        /// <summary>只要 cond() 成立就保持 buff key（每 tick 检查）。</summary>
        public static void ToggleBuff(Battle battle, Unit unit, string key, Func<bool> cond,
            Func<Dictionary<string, object>> mods, Dictionary<string, object> extra = null)
        {
            void Check()
            {
                bool want = Up(unit) && cond();
                var has = unit.FindBuff(key);
                if (want && has == null)
                {
                    var d = M("key", key, "mods", mods(), "tags", Tags("talent"));
                    if (extra != null) foreach (var kv in extra) d[kv.Key] = kv.Value;
                    battle.AddBuff(unit, d);
                }
                else if (!want && has != null) battle.RemoveBuff(unit, key);
            }
            battle.On("tick", (_, __) => Check(), 0, unit);
            battle.On("battleStart", (_, __) => Check(), 0, unit);
            battle.On("deploy", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                if (ReferenceEquals(Get(c, "unit"), unit) && battle.started) Check();
            }, 0, unit);
        }

        /// <summary>光环：每 interval s 给通过 select 的友军挂 key（同名不叠加，最强值胜出）。</summary>
        public static void InstallAura(Battle battle, Unit unit, string key, Func<Unit, bool> select,
            Func<Unit, Dictionary<string, object>> mods, double value = 0, double interval = 0.5)
        {
            battle.Every(interval, (b, __) =>
            {
                if (!Up(unit)) return;
                foreach (var a in battle.AlliesFor(unit))
                {
                    if (!select(a)) continue;
                    var cur = a.FindBuff(key);
                    if (cur != null && !ReferenceEquals(cur.source, unit)
                        && Json.Num(Get(cur.data, "v"), 0) > value && cur.timeLeft > 0.05) continue;
                    battle.AddBuff(a, M("key", key, "duration", interval + 0.1, "mods", mods(a),
                        "source", unit, "data", M("v", value), "tags", Tags("aura")));
                }
            }, unit, null, true);
        }

        /// <summary>cond() 成立时额外自然回 SP（每秒 +perSec）。</summary>
        public static void SpTimeBonus(Battle battle, Unit unit, double perSec, Func<bool> cond)
        {
            if (!(perSec > 0)) return;
            battle.On("spGain", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                if (ReferenceEquals(Get(c, "unit"), unit) && (Get(c, "reason") as string) == "time" && cond())
                    c["amount"] = Json.Num(Get(c, "amount"), 0) + perSec * battle.dt;
            }, 0, unit);
        }

        /// <summary>模组「攻击范围内敌人的隐匿效果失效」。</summary>
        public static void InstallReveal(Battle battle, Unit unit, double interval = 0.2)
        {
            battle.Every(interval, (b, __) =>
            {
                if (!Up(unit) || unit.rangeKeySet == null) return;
                foreach (var e in battle.enemies)
                {
                    if (!e.alive || e.hidden || !e.s.flags.TryGetValue("stealth", out var st) || !st) continue;
                    if (!Body.BodyInRange((IBodyUnit)e, unit.rangeKeySet)) continue;
                    bool was = e.s.flags.TryGetValue("reveal", out var rv) && rv;
                    if (battle.ApplyStatus(e, "reveal", new StatusOpts { duration = interval + 0.1, source = unit }) && !was)
                        battle.Fx("reveal", M("x", e.x, "y", e.y, "id", (double)e.id));
                }
            }, unit);
        }

        /// <summary>持续区域（孢子 / 炼金单元）：立即脉冲一次，之后每 interval s，共 round(duration/interval) 次。</summary>
        public static Sched MakeZone(Battle battle, Unit caster, double x, double y, double radius, double duration,
            string skill, Action<Battle> onPulse, Action<Battle> onEnd = null, double interval = 1)
        {
            double total = Math.Max(1, JsRound(duration / interval));
            double n = 0;
            battle.Fx("zone", M("x", x, "y", y, "radius", radius, "dur", duration, "id", (double)caster.id, "skill", skill));
            return battle.Every(interval, (b, sc) =>
            {
                onPulse(b);
                n++;
                if (n >= total) { sc.Cancel(); onEnd?.Invoke(b); }
            }, null, null, true);
        }

        /// <summary>召唤物可以落的格：在场地内且未被预留。</summary>
        public static bool SummonTileFree(Battle battle, double r, double c)
            => IsInt(r) && IsInt(c) && battle.grid.InRect((int)r, (int)c) && !battle.IsReservedTile((int)r, (int)c);

        static bool IsInt(double v) => !double.IsNaN(v) && !double.IsInfinity(v) && Math.Floor(v) == v;

        /// <summary>单位周围（Chebyshev ring 1，按朝向旋转）第一个满足 ok 的空格。</summary>
        public static int[] FreeTileAround(Battle battle, Unit unit, Func<int, int, bool> ok)
        {
            var order = new[] { (0, 1), (1, 1), (-1, 1), (1, 0), (-1, 0), (0, -1), (1, -1), (-1, -1) };
            foreach (var (dr, dc) in order)
            {
                var t = Dir.OffsetTile(unit.tileR, unit.tileC, dr, dc, unit.dir);
                if (!SummonTileFree(battle, t.r, t.c)) continue;
                if (ok(t.r, t.c)) return new[] { t.r, t.c };
            }
            return null;
        }

        // -------------------------------------------------------------------------------------------------------------
        // 技能记录 / 数值

        /// <summary>一次性的即时技能带充能 ⇒ 'charges'。</summary>
        public static string InstantKind(Dictionary<string, object> def)
            => Num(Get(Get(def, "skill"), "maxCharges"), 1) > 1 ? "charges" : "instant";

        /// <summary>原始棋子记录里 skillId 对应的技能记录（选中的 chess.skill 或 chess.skills[]）。</summary>
        public static Dictionary<string, object> SkillRec(Dictionary<string, object> chess, string skillId)
        {
            var cur = Obj(chess, "skill");
            if (cur != null)
            {
                string id = Get(cur, "skillId") as string ?? Get(cur, "id") as string;
                if (id == skillId) return cur;
            }
            var list = ListOf(chess, "skills");
            if (list == null) return null;
            foreach (var s in list)
                if (s is Dictionary<string, object> sd && (Get(sd, "skillId") as string) == skillId) return sd;
            return null;
        }

        public static Dictionary<string, object> SkillBbOf(Dictionary<string, object> chess, string skillId)
            => Obj(SkillRec(chess, skillId), "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);

        static readonly System.Text.RegularExpressions.Regex RX_BAT_SHORTEN
            = new System.Text.RegularExpressions.Regex("间隔[^，。；]*缩短", System.Text.RegularExpressions.RegexOptions.Compiled);

        /// <summary>
        /// Skill 黑板 base_attack_time → 该棋子基础攻击间隔的 batPct。正值且描述是「缩短」⇒ 是新的间隔比例；
        /// 否则按秒的平直增减（相对基础攻击间隔），下限 −0.9。
        /// </summary>
        public static double BatMod(object v, Dictionary<string, object> chess = null, string desc = "")
        {
            double x = Num(v, 0);
            if (x == 0 || double.IsNaN(x)) return 0;
            if (x > 0 && x < 1 && RX_BAT_SHORTEN.IsMatch(desc ?? "")) return x - 1;
            double bat = Num(Get(Get(chess, "stats"), "bat"), 1);
            if (bat == 0) bat = 1;
            return Math.Max(-0.9, x / bat);
        }

        /// <summary>
        /// shared/plugins/steps.js stepOf（key 决定官方最小正值）：非正 / 非有限原样；短于官方最小值的抬到
        /// max(一个 tick, 官方最小值/10)；表里查不到该键时只抬低于十分之一 tick 的步长。带 fallback 版本见 Steps.StepOf。
        /// </summary>
        public static double StepOf(string key, object value, double fallback)
            => Steps.StepOf(key, value, fallback, true);

        /// <summary>单个 spec 的 mods（键值对）。</summary>
        public static Dictionary<string, object> Mods(params object[] kv) => M(kv);

        /// <summary>把 (key, double) 数组转 mods 表。</summary>
        public static Dictionary<string, object> ModsOf(params (string key, double v)[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var (k, v) in kv) d[k] = v;
            return d;
        }

        /// <summary>技能 spec 里能拿到的 content 能力（Battle 实现 IContentBattle）。</summary>
        public static IContentBattle CB(object battle) => battle as IContentBattle;

        /// <summary>构造一条伤害（与 makeDamageInfo 同键）。</summary>
        public static DamageInfo Dmg(double amount, string type, bool isSkill, bool canDodge, params string[] tags)
            => Damage.MakeDamageInfo(M(
                "amount", amount, "type", type, "isSkill", isSkill, "canDodge", canDodge,
                "tags", Tags(tags)));

        /// <summary>
        /// 0.4 shared/lord.js：领主 LOR-X 模组的法术附加伤害。在 damageCalculate 上给每次对敌伤害追加一条
        /// ADDITION 法术伤害（precomputed，不会再次触发计算钩子）。固定倍率带 `lord:rider` 标签并跳过自身伤害；
        /// 函数倍率由调用方自行排除（例如 3_02 排除 ayerBlade）。
        /// </summary>
        public static void LordArtsAddition(Battle battle, Unit unit, double scale, params string[] extraTags)
        {
            if (!(scale > 0)) return;
            var tags = LordRiderTags(extraTags);
            tags.Add("lord:rider");
            battle.On("damageCalculate", (ctx, _) =>
            {
                var c = (HitCtx)ctx;
                if (!ReferenceEquals(c.source, unit) || c.target == null || !c.target.alive || c.target.side != "enemy") return;
                if (!Damage.HasHp(c.target)) return;
                if (c.dmg != null && c.dmg.tags != null && c.dmg.tags.Contains("lord:rider")) return;
                LordRide(battle, unit, c.target, scale, tags);
            }, 0, unit);
        }

        /// <summary>函数倍率版本（0.4 `scale(c)`）：拿到整条伤害上下文（含 target），返回 0 则不追加。</summary>
        public static void LordArtsAddition(Battle battle, Unit unit, Func<HitCtx, double> scale, params string[] extraTags)
        {
            if (scale == null) return;
            var tags = LordRiderTags(extraTags);
            battle.On("damageCalculate", (ctx, _) =>
            {
                var c = (HitCtx)ctx;
                if (!ReferenceEquals(c.source, unit) || c.target == null || !c.target.alive || c.target.side != "enemy") return;
                if (!Damage.HasHp(c.target)) return;
                double ratio = scale(c);
                if (!(ratio > 0)) return;
                LordRide(battle, unit, c.target, ratio, tags);
            }, 0, unit);
        }

        static List<string> LordRiderTags(string[] extraTags)
        {
            var tags = new List<string> { "module", "addition" };
            if (extraTags != null) tags.AddRange(extraTags);
            return tags;
        }

        static void LordRide(Battle battle, Unit unit, Unit target, double ratio, List<string> tags)
            => battle.DealDamage(unit, target, Damage.MakeDamageInfo(M(
                "amount", unit.s.atk * ratio, "type", "arts",
                "attackType", "ADDITION", "applyWay", "NONE", "calculation", "precomputed",
                "tags", tags.ConvertAll(x => (object)x))));

        public static Dictionary<string, object> D(params object[] kv) => M(kv);

        static readonly ConditionalWeakTable<object, Dictionary<string, object>> EXTRA
            = new ConditionalWeakTable<object, Dictionary<string, object>>();

        /// <summary>JS 伤害对象可随意挂属性（如 2_05 的 dmg.haroldCut）；这里按对象身份给一张扩展表。</summary>
        public static Dictionary<string, object> Extra(object o)
            => EXTRA.GetValue(o, _ => new Dictionary<string, object>(StringComparer.Ordinal));

        public static double ExtraNum(object o, string key, double d = 0)
            => Extra(o).TryGetValue(key, out var v) ? Num(v, d) : d;

        public static void SetExtra(object o, string key, object v) => Extra(o)[key] = v;
    }
}
