// Stronghold.Sim / Buffs.cs
//
// 逐行移植自原工程 server/sim/buffs.js（Buff 模型、修正键、状态表、免疫）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>一条 buff。字段与原实现的描述符一一对应。</summary>
    public sealed class Buff
    {
        public string key = "buff";
        public object source;
        public string pack;
        public double duration = double.PositiveInfinity;
        public double timeLeft = double.PositiveInfinity;
        public int stacks = 1;
        public int maxStacks = 1;
        public string refresh = "replace";
        public Dictionary<string, double> mods;
        public Dictionary<string, bool> flags;
        public BuffHook onTick;
        public double interval;
        public double _acc;
        /// <summary>本次 onTick 的 dt（JS 的 ctx.dt；BuffHook 没有 ctx，dt 挂在 buff 上）。</summary>
        public double tickDt;
        public BuffHook onExpire;
        public BuffHook onRemove;
        public List<object> tags = new List<object>();
        public double shield;
        public double shieldHits;
        public object shieldType;          // 'phys' | 'arts' | 'true' | 'elemental' | List | null
        public bool persist;
        public string status;
        public object visible = false;     // JS: b.visible ?? false（保留原值，读处用真值判断）
        public bool Visible => Json.Truthy(visible);
        public Dictionary<string, object> data = new Dictionary<string, object>(StringComparer.Ordinal);
        public int seq;
        // ---- PRTS 伤判效果（0.3.2）：按 injuryPriority 再按实际获得顺序结算 ----
        /// <summary>自定义伤判回调（`buff.injury(event)`）：可改 amount、调用 dodge/block、defer 清理。</summary>
        public BuffInjuryHook injury;
        /// <summary>只观察、不能改这一次伤害（`buff.observeInjury(event)`）。</summary>
        public BuffInjuryHook observeInjury;
        /// <summary>`damageReduction[type]`：PRTS 伤害减免（同名取最强，不同名叠减）。</summary>
        public Dictionary<string, double> damageReduction;
        /// <summary>减伤分组名；缺省 = own key。</summary>
        public string reductionGroup;
        public double injuryPriority;
        /// <summary>护盾消耗完仍保留这条 buff（否则自动移除）。</summary>
        public bool keepEmptyShield;
    }

    public delegate void BuffHook(Buff buff, object battle, Unit unit);

    /// <summary>`buff.injury(event)` / `observeInjury(event)` 的事件：金额、闪避/格挡尝试与延迟清理。</summary>
    public sealed class InjuryEvent
    {
        public Unit target;
        /// <summary>伤害来源（`hs`：sourceless 时为 null；内容层 byEnemyDamage 读它）。</summary>
        public Unit source;
        public DamageInfo dmg;
        public Buff buff;
        public string type;
        public double amount;
        public bool cancelled;
        public string outcome;
        public Func<double?, bool> dodge;
        public Func<double?, bool> block;
        public Action<Action> defer;
    }

    public delegate void BuffInjuryHook(Buff buff, object battle, InjuryEvent ev);

    /// <summary>Buff 需要宿主提供的最小能力（Battle 之后实现）：移除某条 buff。</summary>
    public interface IBuffHost
    {
        void RemoveBuff(Unit unit, Buff buff);
    }

    /// <summary>状态模板（buffs.js 的 STATUS 条目）。</summary>
    public sealed class StatusTemplate
    {
        public Dictionary<string, bool> flags;
        public Func<double?, Dictionary<string, double>> mods;
        /// <summary>常量 mods（buffs.js 里直接写对象而非函数的状态）：与 <see cref="mods"/> 二选一。</summary>
        public Dictionary<string, double> staticMods;
        public bool enemyOnlyMods;
        public string immune;
        public double? valued;            // "同名效果取最高" 的默认值
        public bool palsy, resist, attract;
        /// <summary>applyStrongest 的“普通不可见 buff”（不是目录状态）。</summary>
        public bool plain;
        public double buffInterval;       // resist 的每 5 秒衰减
        public BuffHook buffOnTick;
    }

    /// <summary>aggregateMods 的结果。</summary>
    public sealed class AggMods
    {
        public Dictionary<string, double> add = new Dictionary<string, double>(StringComparer.Ordinal);
        public Dictionary<string, double> mul = new Dictionary<string, double>(StringComparer.Ordinal);
        public Dictionary<string, bool> flags = new Dictionary<string, bool>(StringComparer.Ordinal);
        public double shield;
        public double permRangeExtend;
    }

    public static class Buffs
    {
        public static readonly string[] ADD_KEYS =
        {
            "atkFlat", "atkPct", "atkFinal", "defFlat", "defPct", "hpFlat", "hpPct", "resFlat", "aspd", "batPct", "blockCnt",
            "rangeExtend", "artsAttackAddition", "defIgnoreFlat", "defIgnorePct", "resIgnoreFlat", "resIgnorePct", "dodgePhys", "dodgeArts",
            "spRecoveryFlat", "maxTargets", "taunt", "hpRegen", "hpRegenRatio", "spCostFlat", "moveFlat", "massFlat",
            "blockRadiusScale",
        };

        public static readonly string[] MUL_KEYS =
        {
            "atkMul", "defMul", "hpMul", "resMul", "moveMul", "dmgDealtMul", "dmgTakenMul", "physTakenMul", "artsTakenMul",
            "trueTakenMul", "elemTakenMul", "elementalTakenMul", "healingDealtMul", "healingTakenMul", "spRecoveryMul", "redeployMul",
            "atkScaleMul", "physDealtMul", "artsDealtMul", "costMul",
        };

        public static readonly string[] FLAG_KEYS =
        {
            "stun", "freeze", "sleep", "silence", "disarm", "stealth", "invulnerable", "unblockable", "levitate", "fear",
            "cold", "reveal", "bind", "noHeal", "untargetable", "blockFly", "noMove", "noSp", "burstLock", "hidden",
            "noBlock", "tremble", "hitCount", "hitCountArts", "attract", "float", "noDisplace", "isolated", "camou", "liftoff",
            "selfBound", "healFree", "stealthOff", "exile", "groundbind",
        };

        static Dictionary<string, bool> F(params string[] keys)
        {
            var d = new Dictionary<string, bool>(StringComparer.Ordinal);
            foreach (var k in keys) d[k] = true;
            return d;
        }
        static Dictionary<string, double> M(string k, double v)
            => new Dictionary<string, double>(StringComparer.Ordinal) { [k] = v };

        public static readonly Dictionary<string, StatusTemplate> STATUS = new Dictionary<string, StatusTemplate>(StringComparer.Ordinal)
        {
            ["stun"] = new StatusTemplate { flags = F("stun", "noBlock"), immune = "stun" },
            ["freeze"] = new StatusTemplate { flags = F("freeze", "stun"), staticMods = M("resFlat", -Constants.FREEZE_RES_DOWN), enemyOnlyMods = true, immune = "frozen" },
            ["cold"] = new StatusTemplate { flags = F("cold"), staticMods = M("aspd", Constants.COLD_ASPD) },
            ["sleep"] = new StatusTemplate { flags = F("sleep", "noBlock"), immune = "sleep" },
            ["slow"] = new StatusTemplate { mods = v => M("moveMul", 1 - Clamp01(v ?? 0.5)), valued = 0.5 },
            ["sluggish"] = new StatusTemplate { staticMods = M("moveMul", 0.2) },
            ["bind"] = new StatusTemplate { flags = F("bind", "noMove"), staticMods = M("moveMul", 0) },
            ["fragile"] = new StatusTemplate { mods = v => M("dmgTakenMul", 1 + (v ?? 0.3)), valued = 0.3 },
            ["artsFragile"] = new StatusTemplate { mods = v => M("artsTakenMul", 1 + (v ?? 0.3)), valued = 0.3 },
            ["physFragile"] = new StatusTemplate { mods = v => M("physTakenMul", 1 + (v ?? 0.3)), valued = 0.3 },
            ["elemFragile"] = new StatusTemplate { mods = v => M("elementalTakenMul", 1 + (v ?? 0.2)), valued = 0.2 },
            ["silence"] = new StatusTemplate { flags = F("silence"), immune = "silence" },
            ["fear"] = new StatusTemplate { flags = F("fear", "unblockable"), immune = "feared" },
            ["tremble"] = new StatusTemplate { flags = F("tremble"), immune = "feared" },
            ["disarm"] = new StatusTemplate { flags = F("disarm") },
            ["stealth"] = new StatusTemplate { flags = F("stealth") },
            ["camou"] = new StatusTemplate { flags = F("camou") },
            ["reveal"] = new StatusTemplate { flags = F("reveal") },
            ["invulnerable"] = new StatusTemplate { flags = F("invulnerable") },
            ["levitate"] = new StatusTemplate { flags = F("levitate", "stun", "unblockable", "noDisplace"), immune = "levitate" },
            ["groundbind"] = new StatusTemplate { flags = F("groundbind", "noMove"), staticMods = M("moveMul", 0) },
            ["palsy"] = new StatusTemplate { palsy = true, immune = "palsy" },
            ["taunt"] = new StatusTemplate { mods = v => M("taunt", v ?? 1) },
            ["weaken"] = new StatusTemplate { mods = v => M("atkMul", 1 - Clamp01(v ?? 0.3)), valued = 0.3 },
            ["aspdDown"] = new StatusTemplate { mods = v => M("aspd", v ?? -30), valued = -30 },
            ["defDown"] = new StatusTemplate { mods = v => M("defMul", 1 - Clamp01(v ?? 0.3)), valued = 0.3 },
            ["resDown"] = new StatusTemplate { mods = v => M("resFlat", -(v ?? 20)), valued = 20 },
            ["unblockable"] = new StatusTemplate { flags = F("unblockable") },
            ["attract"] = new StatusTemplate { flags = F("attract", "unblockable"), attract = true },
            ["resist"] = new StatusTemplate
            {
                resist = true, mods = _ => null, valued = Constants.RESIST_DEFAULT,
                buffInterval = Constants.RESIST_PALSY_DECAY, buffOnTick = ResistPalsyDecay,
            },
            ["burnBurst"] = new StatusTemplate { flags = F("burstLock") },
            ["neuralBurst"] = new StatusTemplate { flags = F("burstLock") },
            ["necrosisBurst"] = new StatusTemplate { flags = F("burstLock") },
            ["apoptosisBurst"] = new StatusTemplate { flags = F("burstLock") },
            ["erosionBurst"] = new StatusTemplate { flags = F("burstLock") },
        };

        /// <summary>抵抗：每 RESIST_PALSY_DECAY 秒流失 1 层麻痹。</summary>
        static void ResistPalsyDecay(Buff self, object battle, Unit unit)
        {
            var p = unit?.FindBuff("palsy");
            if (p == null) return;
            p.stacks -= 1;
            if (p.stacks <= 0)
            {
                if (battle is IBuffHost host) host.RemoveBuff(unit, p);
            }
            else unit.MarkDirty();
        }

        /// <summary>被抵抗缩短的控制状态。</summary>
        public static readonly HashSet<string> RESIST_STATUSES = new HashSet<string>(StringComparer.Ordinal)
        {
            "stun", "freeze", "cold", "sleep", "fear", "tremble", "attract", "levitate",
            "bind", "silence", "disarm", "sluggish", "slow", "groundbind",
        };

        public static readonly HashSet<string> VISIBLE_STATUS = new HashSet<string>(STATUS.Keys, StringComparer.Ordinal);

        public static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;

        static int _buffSeq;

        /// <summary>归一化一条 buff 描述符（不挂上）。</summary>
        public static Buff MakeBuff(Dictionary<string, object> b)
        {
            object durRaw = SimData.Get(b, "duration");
            double duration = durRaw == null ? double.PositiveInfinity : SimData.Num(durRaw, double.NaN);
            bool durOk = !double.IsNaN(duration) && !double.IsInfinity(duration) || duration == double.PositiveInfinity;
            var mods = SimData.Get(b, "mods") as Dictionary<string, object>;
            Dictionary<string, double> modsD = null;
            if (mods != null)
            {
                modsD = new Dictionary<string, double>(StringComparer.Ordinal);
                foreach (var kv in mods) if (kv.Value is double dv) modsD[kv.Key] = dv;
            }
            return new Buff
            {
                key = SimData.Get(b, "key") is string k ? k : "buff",
                source = SimData.Get(b, "source"),
                pack = SimData.Get(b, "pack") as string,
                duration = durOk ? duration : double.PositiveInfinity,
                timeLeft = durOk ? duration : double.PositiveInfinity,
                stacks = StacksOf(SimData.Get(b, "stacks"), 1),
                maxStacks = StacksOf(SimData.Get(b, "maxStacks"), 1),
                refresh = SimData.Get(b, "refresh") as string ?? "replace",
                mods = modsD,
                flags = (SimData.Get(b, "flags") as Dictionary<string, object>)?.ToDictionary(x => x.Key, x => Json.Truthy(x.Value), StringComparer.Ordinal),
                onTick = SimData.Get(b, "onTick") as BuffHook,
                interval = SimData.Num(SimData.Get(b, "interval"), 0),
                onExpire = SimData.Get(b, "onExpire") as BuffHook,
                onRemove = SimData.Get(b, "onRemove") as BuffHook,
                tags = SimData.Get(b, "tags") as List<object> ?? new List<object>(),
                shield = SimData.Get(b, "shield") is double sh ? sh : (modsD != null && modsD.TryGetValue("shield", out var msh) ? msh : 0),
                shieldHits = SimData.Num(SimData.Get(b, "shieldHits"), 0),
                shieldType = SimData.Get(b, "shieldType"),
                persist = Json.Truthy(SimData.Get(b, "persist")),
                status = SimData.Get(b, "status") as string,
                visible = SimData.Get(b, "visible") ?? false,
                data = SimData.Get(b, "data") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal),
                seq = ++_buffSeq,
            };
        }

        /// <summary>stacks / maxStacks：Infinity 视为无上限（int.MaxValue），其余向下取整并至少为 1。</summary>
        static int StacksOf(object v, int d)
        {
            if (!(v is double n) || double.IsNaN(n)) return d;
            if (double.IsPositiveInfinity(n)) return int.MaxValue;
            if (n < 1) return 1;
            return (int)Math.Floor(n);
        }

        /// <summary>聚合一组 buff 的修正。</summary>
        public static AggMods AggregateMods(List<Buff> buffs)
        {
            var a = new AggMods();
            double dodgePhysN = 0, dodgePhysP = 0, dodgePhysMiss = 1;
            double dodgeArtsN = 0, dodgeArtsP = 0, dodgeArtsMiss = 1;
            for (int i = 0; i < buffs.Count; i++)
            {
                var b = buffs[i];
                int st = b.stacks;
                if (b.mods != null)
                    foreach (var kv in b.mods)
                    {
                        if (!(kv.Value is double v)) continue;
                        if (double.IsNaN(v) || double.IsInfinity(v)) continue;
                        string k = kv.Key;
                        if (k == "shield") continue;
                        if (k.EndsWith("Mul", StringComparison.Ordinal))
                        {
                            a.mul.TryGetValue(k, out double cur);
                            if (!a.mul.ContainsKey(k)) cur = 1;
                            a.mul[k] = cur * (st == 1 ? v : DetMath.Powi(v, st));
                        }
                        else if ((k == "dodgePhys" || k == "dodgeArts") && v > 0)
                        {
                            double p = Math.Min(1, v);
                            if (k == "dodgePhys")
                            {
                                if (dodgePhysN == 0) { dodgePhysN = st; dodgePhysP = p; dodgePhysMiss = DetMath.Powi(1 - p, st); }
                                else { dodgePhysN += st; dodgePhysMiss *= DetMath.Powi(1 - p, st); }
                            }
                            else
                            {
                                if (dodgeArtsN == 0) { dodgeArtsN = st; dodgeArtsP = p; dodgeArtsMiss = DetMath.Powi(1 - p, st); }
                                else { dodgeArtsN += st; dodgeArtsMiss *= DetMath.Powi(1 - p, st); }
                            }
                        }
                        else
                        {
                            a.add.TryGetValue(k, out double cur);
                            a.add[k] = cur + v * st;
                            if (k == "rangeExtend" && b.persist && double.IsPositiveInfinity(b.duration))
                                a.permRangeExtend += v * st;
                        }
                    }
                if (b.flags != null) foreach (var kv in b.flags) if (kv.Value) a.flags[kv.Key] = true;
                if (b.shield > 0) a.shield += b.shield;
            }
            if (dodgePhysN > 0) a.add["dodgePhys"] = (a.add.TryGetValue("dodgePhys", out var dp0) ? dp0 : 0) + (dodgePhysN == 1 ? dodgePhysP : 1 - dodgePhysMiss);
            if (dodgeArtsN > 0) a.add["dodgeArts"] = (a.add.TryGetValue("dodgeArts", out var da0) ? da0 : 0) + (dodgeArtsN == 1 ? dodgeArtsP : 1 - dodgeArtsMiss);
            return a;
        }
    }
}
