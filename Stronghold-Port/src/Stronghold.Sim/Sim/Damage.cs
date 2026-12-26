// Stronghold.Sim / Damage.cs
//
// 逐行移植自原工程 server/sim/damage.js（伤害管线、元素损伤/爆发、护盾吸收、治疗）。
//
// 与原实现的唯一结构差异：JS 里的 `battle` 是具体对象，这里用 IDamageBattle 接口声明 damage.js 实际用到的那一组
// 战斗能力（emit / hooks / _ev / fx / _pp / addBuff / _removeBuffAt / applyStatus / kill / dealDamage / …）。
// Battle 移植后实现同一接口，调用点逐行对应。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>战斗层向 damage.js 暴露的能力面（与 damage.js 里 `battle.*` 的调用一一对应）。</summary>
    public interface IDamageBattle
    {
        double time { get; }
        string kind { get; }
        double bossHitLimit { get; }        // NaN = 未设置（用 BOSS_HIT_LIMIT 默认）
        Rng rng { get; }
        bool HasHook(string name);
        object Emit(string name, object ctx);
        void Ev(params object[] tuple);
        void Fx(string name, Dictionary<string, object> payload);
        PlayerBattleStats PP(object playerId);
        Buff AddBuff(Unit u, Buff b);
        void RemoveBuffAt(Unit u, int index);
        void ApplyStatus(Unit target, string key, StatusOpts opts);
        void Kill(Unit target, Unit source);
        void SyncBossHp(Unit target);
        void InternalError(string where, Exception e);
        double DealDamage(Unit source, Unit target, DamageInfo dmg);
        void SkillsOnDamaged(Unit target);
        /// <summary>`noteLeaderDamage(credit, dealt)`：首领/隐秘场里按干员累计真正扣掉的血量池伤害。</summary>
        void NoteLeaderDamage(Unit credit, double dealt);
    }

    /// <summary>一位棋手在本场的战绩 / 统计（battle._perPlayer[playerId]，damage.js 的 _pp 也读它）。</summary>
    public sealed class PlayerBattleStats
    {
        // 伤害管线写这三个
        public double damageDealt, bossDamage, healingDone;
        // deploy / economy / result 用
        public double killed, total, killedInTotal, leakedInTotal, coins, deaths;
        /// <summary>HUD 胶囊的已解决数（killedInTotal + leakedInTotal，封顶 total）与 creditedKills。</summary>
        public double resolved, creditedKills;
        public bool perfect = true;
        public List<object> leaked = new List<object>();
        public Dictionary<string, object> layerGains = new Dictionary<string, object>(StringComparer.Ordinal);
        /// <summary>规程：本场临时盟约层数（休整期转换用，战斗结束随战果带出）。</summary>
        public Dictionary<string, object> tempLayerGains = new Dictionary<string, object>(StringComparer.Ordinal);
        public List<object> unitsEnd = new List<object>();
        public List<object> unitStats = new List<object>();
        /// <summary>战斗 → 休整期的通用标记（support/index.js setBattleMark）。</summary>
        public Dictionary<string, object> marks;
    }

    /// <summary>共享血池（BOSS）。</summary>
    public interface IBossPool
    {
        double hp { get; set; }
        double maxHp { get; }
        void Damage(object playerId, double amount);
    }

    /// <summary>applyStatus 的选项。</summary>
    public sealed class StatusOpts
    {
        public double? duration, value;
        public Unit source;
        public bool force;
        // status.js applyStatus 的其余选项
        public string refresh;
        public object point;          // 诱导：数组 [r, c] 或 {x, y} 或 null（= 来源脚下）
        public bool resistApplied;    // 这次已经是抵抗后的时长（寒冷→冻结）
        public double? stackAs;       // "同名效果取最高" 的叠加优先级
        public bool reenter;          // 脉冲式重施（不计 entered=false）
        public bool ignoreSelect;     // 无视 起飞 的对地规避
    }

    /// <summary>heal 的选项。</summary>
    public sealed class HealOpts
    {
        /// <summary>`mode`：regen（生命回复，不算治疗）/ restore（恢复：跳过禁疗、治疗钩子与来源统计）。</summary>
        public string mode;
        public bool self, regen, ignoreHealFree, overheal, silent;
        /// <summary>内容层区分治疗来源的标记（hot 持续治疗 / skillHeal 技能治疗 / aura 光环治疗）。</summary>
        public bool hot, skillHeal, aura;
        /// <summary>映耀：这次治疗是「治疗转移」的回响（不再二次转移）。</summary>
        public bool reflect;
        /// <summary>0.4.2 汲取者吸血：遥 S2 的溅射会跳过这类治疗（§37.427）。</summary>
        public bool lifesteal;
        public double? overhealDuration;
        /// <summary>治疗来源标记（content 的 heal 钩子读；JS 的 opts.tags）。</summary>
        public List<string> tags;
    }

    /// <summary>DamageInfo（makeDamageInfo 的输出）。</summary>
    public sealed class DamageInfo
    {
        public bool _norm = true;
        public double amount;
        public string type = "phys";
        public string element;
        public double atkScale = 1;
        public double defIgnoreFlat, defIgnorePct, resIgnoreFlat, resIgnorePct, mul = 1;
        bool _canDodge;
        bool _canDodgeSet;
        /// <summary>
        /// 可闪避。与原实现 makeDamageInfo 一致：默认按 type 推导（phys/arts 可闪避，true/element 不可）；
        /// 显式赋值（对象初始化器 / MakeDamageInfo）会标记为已设置，DealDamage 不再改写。
        /// </summary>
        public bool canDodge
        {
            get => _canDodge;
            set { _canDodge = value; _canDodgeSet = true; }
        }
        internal bool CanDodgeSet => _canDodgeSet;
        /// <summary>未显式设置时按 JS makeDamageInfo 的默认补上 canDodge（phys / arts 可闪避）。</summary>
        internal void ApplyCanDodgeDefault()
        {
            if (!_canDodgeSet) _canDodge = type == "phys" || type == "arts";
        }
        public bool isSkill, isSplash, isAttack, isProjectile;
        /// <summary>0.4 `attackType`：NONE / NORMAL / SPLASH / BUFF / ADDITION（伤害分类，独立于 isAttack 标签）。</summary>
        public string attackType;
        /// <summary>0.4 `applyWay`：NONE / MELEE / RANGED / ALL（作用方式，独立于来源的行动方式）。</summary>
        public string applyWay;
        public List<string> tags = new List<string>();
        public bool cancel, noSp, ignoreSleep, ignoreSelect, sourceless, silent;
        /// <summary>`dodgeMode`：ignore（不尝试闪避）/ normal / uncancellable。</summary>
        public string dodgeMode;
        /// <summary>`calculation`：resolved（已算好，跳过减伤与来源倍率）/ precomputed（跳过来源计算钩子）。</summary>
        public string calculation;
        /// <summary>`ignoreCancelReasons`：这些原因触发取消时被忽略（原生遮挡掩码）。</summary>
        public List<string> ignoreCancelReasons;
        public bool missed;
        /// <summary>0.4 `origin`：伤害来源的附加描述（由 dealHPLose 等写入；makeDamageInfo 原样带出）。</summary>
        public object origin;
        /// <summary>奥术法阵：这次伤害已经判定过「失去特殊能力」（items/battle.js）。</summary>
        public bool arcaneSilence;
        public double attackId;
        public Unit traitAlly;
        public List<double> redirectCuts;
        /// <summary>坚守：这次伤害由队员分担（share 标记 / 已分流的比例）。</summary>
        public bool steadShare;
        public double steadCut;
        public bool steadThorn;
    }

    // ---- hook 上下文 ----
    /// <summary>原版 `ctx.stopPropagation = true`：中止本次 emit 的后续 handler（typed 上下文用）。</summary>
    public interface IStoppableCtx { bool stopPropagation { get; set; } }
    public sealed class HitCtx : IStoppableCtx
    {
        public Unit source, target, credit; public DamageInfo dmg;
        public bool stopPropagation { get; set; }
    }
    public sealed class DodgeCtx { public Unit source, target; public DamageInfo dmg; public bool cancelled; }
    public sealed class BlockCtx { public Unit source, target, credit; public DamageInfo dmg; public bool cancelled; }
    public sealed class HpDamageCtx
    {
        public Unit source, target, credit;
        public DamageInfo dmg;
        public double amount;
        /// <summary>`transfer.js`：这一击的转移预留（从护盾后的实际量里扣）。</summary>
        public TransferGroup transfers;
    }

    public sealed class TransferEntry
    {
        public double Amount;
        public string Tag;
        public Action<double, List<string>> Apply;
    }

    public sealed class TransferGroup
    {
        public double Base;
        public readonly List<TransferEntry> Entries = new List<TransferEntry>();
    }
    public sealed class DamagedCtx { public Unit source, target, credit; public DamageInfo dmg; public double amount; public string type; }
    public sealed class HpChangedCtx { public Unit source, target, credit; public DamageInfo dmg; public string kind; public double amount, hpRemoved, delta; }
    public sealed class DamageAppliedCtx { public Unit source, target, credit; public DamageInfo dmg; public string kind; public double amount, hpRemoved; }
    public sealed class HealAppliedCtx { public Unit source, target, credit; public string kind; public double amount, hpRestored; public HealOpts opts; }
    public sealed class FatalCtx { public Unit unit, source, credit; public DamageInfo dmg; public double amount; public bool prevented; }
    public sealed class HealCtx { public Unit source, target; public double amount; public HealOpts opts; }
    public sealed class ElementHitCtx { public Unit source, target; public DamageInfo dmg; public Unit credit; }
    public sealed class ElementDamageCtx { public Unit source, target, credit; public DamageInfo dmg; public string kind; public double amount, gaugeAdded; }
    public sealed class ElementAppliedCtx { public Unit source, target, credit; public DamageInfo dmg; public double amount; }
    public sealed class ElementBurstCtx { public Unit source, target; public string element; }

    public static class Damage
    {
        public const double BOSS_HIT_LIMIT = 300000;
        public const int PALSY_MAX = 3;
        public static readonly string[] ELEMENT_ORDER = { "neural", "erosion", "burn", "apoptosis", "necrosis" };

        /// <summary>元素爆发配置（constants.js 的 ELEMENT）。</summary>
        public sealed class ElementCfg
        {
            public double burstDamage; public string burstType;
            public double resDown, stun, duration, dps, atkDownPct, weaken, spLossPerSec, defDown;
            public double damage; public string type; public double elemDamage;
            public string dpsType; public double elemDps; public double palsy;
        }

        public static readonly Dictionary<string, ElementCfg> ELEMENT = new Dictionary<string, ElementCfg>(StringComparer.Ordinal)
        {
            ["burn"] = new ElementCfg
            {
                burstDamage = 1200, burstType = "arts", resDown = 20, duration = 10,
                damage = 1200, type = "arts", elemDamage = 7000,
            },
            ["neural"] = new ElementCfg
            {
                burstDamage = 1000, burstType = "true", stun = 10, duration = 10,
                damage = 1000, type = "true", elemDamage = 6000, palsy = 3,
            },
            ["apoptosis"] = new ElementCfg
            {
                dps = 100, duration = 15, dpsType = "arts", spLossPerSec = 1,
                elemDps = 800, weaken = 0.5,
            },
            ["erosion"] = new ElementCfg
            {
                damage = 800, type = "phys", defDown = 100, duration = 10,
                elemDamage = 5000,
            },
            ["necrosis"] = new ElementCfg { dps = 100, duration = 12, atkDownPct = 0.2 },
        };

        static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
        static bool Flag(Unit u, string k) => u != null && u.s.flags.TryGetValue(k, out var v) && v;

        /// <summary>活着且还有 HP（BOSS：看血池）。</summary>
        public static bool HasHp(Unit u)
            => u != null && u.alive && (u.bossPool is IBossPool pool ? pool.hp > 0 : u.hp > 0);

        /// <summary>归一化 DamageInfo 描述。</summary>
        public static DamageInfo MakeDamageInfo(Dictionary<string, object> d)
        {
            d = d ?? new Dictionary<string, object>();
            string type = SimData.Get(d, "type") as string ?? "phys";
            object amt = SimData.Get(d, "amount");
            double amount = amt is double ad && !double.IsNaN(ad) && !double.IsInfinity(ad) ? ad : SimData.Num(amt, 0);
            var outp = new DamageInfo
            {
                amount = amount,
                type = type,
                element = SimData.Get(d, "element") as string,
                atkScale = SimData.Get(d, "atkScale") is double s0 ? s0 : 1,
                defIgnoreFlat = SimData.Get(d, "defIgnoreFlat") is double s1 ? s1 : 0,
                defIgnorePct = SimData.Get(d, "defIgnorePct") is double s2 ? s2 : 0,
                resIgnoreFlat = SimData.Get(d, "resIgnoreFlat") is double s3 ? s3 : 0,
                resIgnorePct = SimData.Get(d, "resIgnorePct") is double s4 ? s4 : 0,
                mul = SimData.Get(d, "mul") is double s5 ? s5 : 1,
                canDodge = SimData.Get(d, "dodgeMode") is string dm0 ? dm0 != "ignore"
                    : SimData.Get(d, "canDodge") is bool cd ? cd : type != "element",
                isSkill = Json.Truthy(SimData.Get(d, "isSkill")),
                isSplash = Json.Truthy(SimData.Get(d, "isSplash")),
                isAttack = Json.Truthy(SimData.Get(d, "isAttack")),
                isProjectile = Json.Truthy(SimData.Get(d, "isProjectile")),
                tags = (SimData.Get(d, "tags") as List<object> ?? new List<object>()).ConvertAll(x => x as string).FindAll(x => x != null),
                noSp = Json.Truthy(SimData.Get(d, "noSp")),
                ignoreSleep = Json.Truthy(SimData.Get(d, "ignoreSleep")),
                ignoreSelect = Json.Truthy(SimData.Get(d, "ignoreSelect")),
                sourceless = Json.Truthy(SimData.Get(d, "sourceless")),
                attackId = SimData.Num(SimData.Get(d, "attackId"), 0),
                traitAlly = SimData.Get(d, "traitAlly") as Unit,
                dodgeMode = SimData.Get(d, "dodgeMode") as string,
                origin = SimData.Get(d, "origin"),
                calculation = SimData.Get(d, "calculation") as string,
                ignoreCancelReasons = (SimData.Get(d, "ignoreCancelReasons") as List<object>)
                    ?.ConvertAll(x => x as string).FindAll(x => x != null),
            };
            if (outp.dodgeMode != null) outp.canDodge = outp.dodgeMode != "ignore";
            outp.attackType = SimData.Get(d, "attackType") as string;
            outp.applyWay = SimData.Get(d, "applyWay") as string;
            outp.attackType = outp.attackType ?? DamageAttackType(outp);
            outp.applyWay = outp.applyWay ?? DamageApplyWay(outp);
            return outp;
        }

        /// <summary>0.4 helpers.js `damageAttackType`：显式 attackType 优先，否则按 isSplash / dot 标签推断。</summary>
        public static string DamageAttackType(DamageInfo dmg)
        {
            if (dmg == null) return "NORMAL";
            if (!string.IsNullOrEmpty(dmg.attackType)) return dmg.attackType;
            if (dmg.isSplash) return "SPLASH";
            if (dmg.tags != null && dmg.tags.Exists(t => t == "dot" || t == "necrosis" || t == "apoptosis")) return "BUFF";
            return "NORMAL";
        }

        /// <summary>0.4 helpers.js `damageApplyWay`：显式 applyWay 优先，否则按 isProjectile / isAttack 推断。</summary>
        public static string DamageApplyWay(DamageInfo dmg)
        {
            if (dmg == null) return "NONE";
            if (!string.IsNullOrEmpty(dmg.applyWay)) return dmg.applyWay;
            return dmg.isProjectile ? "RANGED" : dmg.isAttack ? "MELEE" : "NONE";
        }

        /// <summary>官方 periodic_damage：无来源真实持续伤害（tag dot/periodic）。</summary>
        public static DamageInfo PeriodicDamage(double amount)
            => new DamageInfo
            {
                amount = amount, type = "true", canDodge = false, sourceless = true,
                attackType = "BUFF", applyWay = "NONE",
                tags = new List<string> { "dot", "periodic" },
            };

        public static bool IsHpLoss(DamageInfo dmg) => dmg != null && dmg.tags != null && dmg.tags.Contains("hpLoss");

        /// <summary>记录一次转移比例；受击者保留 1−Σ。</summary>
        public static double ApplyRedirectCut(DamageInfo dmg, double ratio)
        {
            double r = double.IsNaN(ratio) ? 0 : ratio < 0 ? 0 : ratio > 1 ? 1 : ratio;
            if (!(r > 0) || dmg == null) return 0;
            if (dmg.redirectCuts == null) dmg.redirectCuts = new List<double>();
            double prevSum = 0;
            foreach (var x in dmg.redirectCuts) prevSum += x;
            double prevKeep = prevSum >= 1 ? 0 : 1 - prevSum;
            dmg.redirectCuts.Add(r);
            double nextSum = prevSum + r;
            double nextKeep = nextSum >= 1 ? 0 : 1 - nextSum;
            if (prevKeep > 1e-12) dmg.mul *= nextKeep / prevKeep;
            else dmg.mul *= 0;
            return r;
        }

        /// <summary>这次转移应从（已扣减的）伤害里分走的量。</summary>
        public static double RedirectShare(double amount, double own, List<double> cuts)
        {
            var list = cuts ?? new List<double>();
            double sum = 0;
            foreach (var x in list) sum += x;
            double o = own > 0 ? own : 0;
            if (!(amount > 0) || !(o > 0) || !(sum > 0)) return 0;
            double keep = 1 - sum;
            if (keep > 1e-12) return amount / keep * o;
            return amount * (o / sum);
        }

        public static bool SleepBlocks(Unit target, Unit source, DamageInfo dmg)
            => Flag(target, "sleep") && !dmg.ignoreSleep && !(source != null && source.profile != null && source.profile.hitSleep);

        public static bool LiftoffEvades(Unit target, Unit source, DamageInfo dmg)
            => Flag(target, "liftoff") && !dmg.ignoreSelect && Targeting.EvadesGround(source, target);

        /// <summary>0.4 helpers.js `attackInput`：arts 伤害先加上目标的 `artsAttackAddition`。</summary>
        public static double AttackInput(double amount, string type, UnitStats targetStats)
            => amount + (type == "arts" && !double.IsNaN(targetStats.artsAttackAddition) && !double.IsInfinity(targetStats.artsAttackAddition)
                ? targetStats.artsAttackAddition : 0);

        /// <summary>纯减伤公式。</summary>
        public static double Mitigate(double amount, string type, UnitStats target, double elementalRes)
        {
            if (type == "phys")
            {
                double D = target.def;
                double eff = Math.Max(0, D * (1 - Clamp01(0)) - 0);
                return Math.Max(amount - eff, Constants.MIN_DAMAGE_RATIO * amount);
            }
            if (type == "arts")
            {
                double R = target.res;
                double eff = Math.Max(0, R);
                return Math.Max(amount * (1 - Math.Min(100, eff) / 100), Constants.MIN_DAMAGE_RATIO * amount);
            }
            if (type == "elemental")
            {
                double D = Math.Max(0, Math.Min(100, double.IsNaN(elementalRes) || double.IsInfinity(elementalRes) ? 0 : elementalRes));
                return Math.Max(amount * (1 - D / 100), Constants.MIN_DAMAGE_RATIO * amount);
            }
            return amount;
        }

        /// <summary>带穿透的减伤（dealDamage 用）。</summary>
        public static double MitigateIgn(double amount, string type, UnitStats target, double defIgnPct, double defIgnFlat,
            double resIgnPct, double resIgnFlat, double elementalRes)
        {
            if (type == "phys")
            {
                // PRTS 0.3.2：**先**减固定穿透，**再**按百分比穿透（旧实现顺序相反）。
                double D = target.def;
                double eff = Math.Max(0, D - defIgnFlat) * (1 - Clamp01(defIgnPct));
                return Math.Max(amount - eff, Constants.MIN_DAMAGE_RATIO * amount);
            }
            if (type == "arts")
            {
                double R = target.res;
                double eff = Math.Max(0, R - resIgnFlat) * (1 - Clamp01(resIgnPct));
                return Math.Max(amount * (1 - Math.Min(100, eff) / 100), Constants.MIN_DAMAGE_RATIO * amount);
            }
            if (type == "elemental")
            {
                double D = Math.Max(0, Math.Min(100, double.IsNaN(elementalRes) || double.IsInfinity(elementalRes) ? 0 : elementalRes));
                return Math.Max(amount * (1 - D / 100), Constants.MIN_DAMAGE_RATIO * amount);
            }
            return amount;
        }

        /// <summary>首领限伤：Boss/隐秘场里对领袖的一次 ≥ BOSS_HIT_LIMIT 的命中被整次取消。</summary>
        public static bool LeaderHitCancelled(IDamageBattle battle, Unit target, double amount)
        {
            double limit = battle != null && !double.IsNaN(battle.bossHitLimit) ? battle.bossHitLimit : BOSS_HIT_LIMIT;
            if (!(limit > 0) || target == null || !target.isBoss) return false;
            if (battle.kind != "boss" && battle.kind != "hidden") return false;
            if (!(Math.Ceiling(amount) >= limit)) return false;
            battle.Fx("hitCap", new Dictionary<string, object>
            {
                ["x"] = target.x, ["y"] = target.y, ["id"] = (double)target.id, ["n"] = Math.Ceiling(amount),
            });
            return true;
        }

        /// <summary>红字判定：最终 ≥ 期望 × 1.5。</summary>
        public static string OfficialDamageMark(double finalAmount, double expectedAmount)
        {
            double fin = double.IsNaN(finalAmount) || double.IsInfinity(finalAmount) ? 0 : Math.Max(0, finalAmount);
            double exp = double.IsNaN(expectedAmount) || double.IsInfinity(expectedAmount) ? 0 : Math.Max(0, expectedAmount);
            return fin + 1e-9 >= exp * 1.5 ? "r" : null;
        }

        public static double OfficialExpectedAmount(DamageInfo dmg, string type, UnitStats ts, Unit target)
        {
            double ep = type == "elemental" ? SimData.Num(SimData.Get(target.def, "epDamageResistance"), 0) : 0;
            double baseAmt = MitigateIgn(dmg.amount, type, ts, 0, 0, 0, 0, ep);
            double mul = double.IsNaN(dmg.mul) || double.IsInfinity(dmg.mul) ? 1 : dmg.mul;
            double exp = baseAmt * mul;
            return !double.IsNaN(exp) && !double.IsInfinity(exp) && exp > 0 ? exp : 0;
        }

        /// <summary>
        /// `calculateBaseDamage`：减伤公式 + 实例倍率 + 来源倍率。目标的受伤倍率 / 减免 / 护盾在有序伤判效果里结算，
        /// 不再在这里乘（0.3.2 的分阶段顺序）。
        /// </summary>
        public static double CalculateBaseDamage(DamageInfo dmg, string type, UnitStats ts, UnitStats ss, Unit target)
        {
            double final;
            if (dmg.calculation == "resolved")
            {
                final = dmg.amount;
            }
            else
            {
                double ep = type == "elemental" ? SimData.Num(SimData.Get(target.def, "epDamageResistance"), 0) : 0;
                final = MitigateIgn(dmg.amount, type, ts,
                    dmg.defIgnorePct + (ss != null ? ss.defIgnorePct : 0),
                    dmg.defIgnoreFlat + (ss != null ? ss.defIgnoreFlat : 0),
                    dmg.resIgnorePct + (ss != null ? ss.resIgnorePct : 0),
                    dmg.resIgnoreFlat + (ss != null ? ss.resIgnoreFlat : 0), ep);
            }
            double mul = dmg.mul;
            if (ss != null && dmg.calculation != "resolved")
                mul *= ss.dmgDealtMul * (type == "phys" ? ss.physDealtMul : type == "arts" ? ss.artsDealtMul : 1);
            final *= mul;
            if (!(final > 0) || double.IsNaN(final) || double.IsInfinity(final)) final = 0;
            return final;
        }

        /// <summary>`estimateTargetDamage`：限伤 / 显示用的估算（仍用目标聚合倍率）。</summary>
        public static double EstimateTargetDamage(double baseAmount, string type, UnitStats ts)
        {
            double mul = (type == "elemental" ? 1 : ts.dmgTakenMul)
                * (type == "phys" ? ts.physTakenMul : type == "arts" ? ts.artsTakenMul
                    : type == "elemental" ? ts.elementalTakenMul : ts.trueTakenMul);
            double final = baseAmount * mul;
            return final > 0 && !double.IsNaN(final) && !double.IsInfinity(final) ? final : 0;
        }

        sealed class InjuryResult
        {
            public double Amount;
            public bool Cancelled;
            public string Outcome;
            public bool NotifyZero;
            public readonly List<Action> After = new List<Action>();
        }

        public static bool IgnoresDamageCancellation(DamageInfo dmg, string reason)
        {
            if (dmg == null) return false;
            if (reason == "dodge")
            {
                string mode = dmg.dodgeMode ?? (dmg.canDodge ? "normal" : "ignore");
                if (mode == "uncancellable" || mode == "ignore") return true;
                if (dmg.dodgeMode == null && !dmg.canDodge) return true;
            }
            return dmg.ignoreCancelReasons != null && dmg.ignoreCancelReasons.Contains(reason);
        }

        /// <summary>0.4 helpers.js `damageDodgeMode`：跳过闪避 ≠ 闪避的取消被拒绝。</summary>
        public static string DamageDodgeMode(DamageInfo dmg)
        {
            string mode = dmg.dodgeMode ?? (dmg.canDodge ? "normal" : "ignore");
            if (mode == "ignore") return mode;
            return IgnoresDamageCancellation(dmg, "dodge") ? "uncancellable" : mode;
        }

        /// <summary>0.4 helpers.js `cancelDamage`：取消这次伤害；miss 始终记下，被掩码拒绝时返回 false。</summary>
        public static bool CancelDamage(DamageInfo dmg, string reason)
        {
            if (reason == "miss") dmg.missed = true;
            if (IgnoresDamageCancellation(dmg, reason)) return false;
            dmg.cancel = true;
            return true;
        }

        /// <summary>
        /// `injuryEffects`（0.3.2）：目标身上的护盾 / 减免 / 受伤倍率 / 闪避 / 自定义伤判，按 injuryPriority 再按
        /// 实际获得顺序结算。观察者即使前面取消了这次伤害也仍按序收到快照。
        /// </summary>
        static InjuryResult InjuryEffects(IDamageBattle battle, Unit target, DamageInfo dmg, double amount, string type,
            string dodgeMode, Action<bool, double> onDodge, Action<bool> onBlock, Unit source = null)
        {
            var result = new InjuryResult { Amount = amount };
            double rest = amount;
            bool changed = false, cancelled = false, notifyZero = false;
            string outcome = amount > 0 ? null : "zero";
            bool blockUncancellable = IgnoresDamageCancellation(dmg, "block");

            bool Succeeds(double? probability)
            {
                if (probability == null) return true;
                double p = probability.Value;
                return !double.IsNaN(p) && !double.IsInfinity(p) && p > 0
                    && battle.rng.Next() < Math.Min(1, p);
            }
            bool Block(double? probability)
            {
                if (cancelled || !(rest > 0) || !Succeeds(probability)) return false;
                cancelled = !blockUncancellable;
                if (cancelled) { rest = 0; outcome = "blocked"; }
                onBlock?.Invoke(cancelled);
                return true;
            }
            bool Dodge(double? probability)
            {
                if (cancelled || !(rest > 0) || dodgeMode == "ignore") return false;
                if (!Succeeds(probability)) return false;
                double before = rest;
                cancelled = dodgeMode != "uncancellable";
                if (cancelled) { rest = 0; outcome = "dodged"; }
                onDodge?.Invoke(cancelled, before);
                return true;
            }

            string takenKey = type == "phys" ? "physTakenMul" : type == "arts" ? "artsTakenMul"
                : type == "elemental" ? "elementalTakenMul" : "trueTakenMul";
            var buffs = target.buffs
                .Where(b => b.injury != null || b.observeInjury != null
                    || (b.damageReduction != null && b.damageReduction.TryGetValue(type, out var dr) && dr > 0)
                    || b.shieldHits > 0 || b.shield > 0
                    || (b.mods != null && ((b.mods.TryGetValue("dodgePhys", out var dp) && dp > 0)
                        || (b.mods.TryGetValue("dodgeArts", out var da) && da > 0)
                        || b.mods.ContainsKey("dmgTakenMul") || b.mods.ContainsKey(takenKey))))
                .OrderByDescending(b => b.injuryPriority)
                .ThenBy(b => b.seq)
                .ToList();

            // PRTS 伤害减免：同名（reductionGroup，缺省 key）取最强，不同名叠加。
            var strongest = new Dictionary<string, (Buff buff, double value)>(StringComparer.Ordinal);
            foreach (var buff in buffs)
            {
                if (buff.damageReduction == null || !buff.damageReduction.TryGetValue(type, out var v)) continue;
                if (double.IsNaN(v) || double.IsInfinity(v) || !(v > 0)) continue;
                string name = buff.reductionGroup ?? buff.key;
                if (!strongest.TryGetValue(name, out var held) || v > held.value) strongest[name] = (buff, v);
            }
            var reductions = new HashSet<Buff>(strongest.Values.Select(x => x.buff));

            foreach (var buff in buffs)
            {
                // 前面的回调可能已经移除这条 buff：快照里残留的条目跳过。
                if (!target.buffs.Contains(buff)) continue;
                if (rest > 0 && !cancelled)
                {
                    double Mod(string key) => buff.mods != null && buff.mods.TryGetValue(key, out var v) ? v : 1;
                    double multiplier = (type == "elemental" ? 1 : Mod("dmgTakenMul")) * Mod(takenKey);
                    for (int i = 0; i < buff.stacks; i++) rest *= multiplier;
                    if (double.IsNaN(rest) || double.IsInfinity(rest) || rest < 0) rest = 0;
                    if (reductions.Contains(buff)) rest = Math.Max(0, rest - buff.damageReduction[type]);

                    bool absorbs = buff.shieldType == null
                        || (buff.shieldType is List<object> types ? types.Contains(type) : Equals(buff.shieldType, type));
                    double beforeShield = rest;
                    bool consumed = false;
                    if (rest > 0 && absorbs && buff.shieldHits > 0)
                    {
                        buff.shieldHits--;
                        rest = 0;
                        changed = consumed = true;
                    }
                    else if (rest > 0 && absorbs && buff.shield > 0)
                    {
                        double take = Math.Min(buff.shield, rest);
                        buff.shield -= take;
                        rest -= take;
                        if (buff.shield <= 1e-9) buff.shield = 0;
                        changed = consumed = true;
                    }
                    if (consumed && !(rest > 0))
                    {
                        if (blockUncancellable) rest = beforeShield;
                        else { cancelled = true; outcome = "blocked"; notifyZero = true; }
                        onBlock?.Invoke(!blockUncancellable);
                    }
                    if (consumed && !buff.keepEmptyShield && !(buff.shield > 0) && !(buff.shieldHits > 0)
                        && buff.mods == null && buff.flags == null && buff.injury == null
                        && buff.observeInjury == null && buff.damageReduction == null)
                    {
                        int index = target.buffs.IndexOf(buff);
                        if (index >= 0) battle.RemoveBuffAt(target, index);
                    }
                    if (rest > 0 && buff.injury != null)
                    {
                        var ev = new InjuryEvent
                        {
                            target = target, source = source, dmg = dmg, buff = buff, type = type, amount = rest,
                            dodge = Dodge, block = Block,
                            defer = cb => { if (cb != null) result.After.Add(cb); },
                        };
                        try { buff.injury(buff, battle, ev); }
                        catch (Exception e) { battle.InternalError("injury", e); }
                        rest = cancelled ? 0 : (double.IsNaN(ev.amount) || double.IsInfinity(ev.amount) ? 0 : Math.Max(0, ev.amount));
                    }
                    // 闪避只认 buff 自己声明的概率：没有这个键就是 0（不能走 `Mod` 的缺省 1）。
                    double DodgeMod(string key) => buff.mods != null && buff.mods.TryGetValue(key, out var v) ? v : 0;
                    double probability = type == "phys" ? DodgeMod("dodgePhys") : type == "arts" ? DodgeMod("dodgeArts") : 0;
                    if (rest > 0 && !cancelled && probability > 0)
                        for (int i = 0; i < buff.stacks; i++)
                            if (Dodge(probability)) break;
                    if (!(rest > 0) && outcome == null) outcome = "zero";
                }
                if (buff.observeInjury != null)
                {
                    var ev = new InjuryEvent
                    {
                        target = target, source = source, dmg = dmg, buff = buff, type = type, amount = rest,
                        cancelled = cancelled, outcome = outcome,
                    };
                    try { buff.observeInjury(buff, battle, ev); }
                    catch (Exception e) { battle.InternalError("injury.observe", e); }
                }
            }
            if (changed) target.MarkDirty();
            result.Amount = rest;
            result.Cancelled = cancelled;
            result.Outcome = outcome;
            result.NotifyZero = notifyZero;
            return result;
        }

        static double SettleEffects(IDamageBattle battle, InjuryResult result, Func<double, double> apply)
        {
            try
            {
                return result.Cancelled && !result.NotifyZero ? 0 : apply(result.Amount);
            }
            finally
            {
                foreach (var cb in result.After)
                {
                    try { cb(); }
                    catch (Exception e) { battle.InternalError("injury.cleanup", e); }
                }
            }
        }

        /// <summary>
        /// `reserveTransfer`：从 `ctx.amount`（护盾后的实际量）里给一个转移组预留一份。同一个 tag 只预留一次；
        /// 所有预留结束后，`apply` 以完整的标签谱系运行（防止同一次转移互相回访）。
        /// </summary>
        public static double ReserveTransfer(HpDamageCtx ctx, double ratio, string tag, Action<double, List<string>> apply)
        {
            if (ctx == null || !(ctx.amount > 0) || !(ratio > 0) || apply == null || tag == null) return 0;
            var group = ctx.transfers ??= new TransferGroup { Base = ctx.amount };
            if (group.Entries.Any(e => e.Tag == tag)) return 0;
            double amount = Math.Min(ctx.amount, group.Base * Math.Min(1, ratio));
            ctx.amount -= amount;
            group.Entries.Add(new TransferEntry { Amount = amount, Tag = tag, Apply = apply });
            return amount;
        }

        /// <summary>`applyTransfers`：预留完成后逐条执行，标签谱系 = 原伤害标签 ∪ 各转移标签（读 ctx.dmg）。</summary>
        public static void ApplyTransfers(IDamageBattle battle, HpDamageCtx ctx)
        {
            var entries = ctx?.transfers?.Entries;
            if (entries == null || entries.Count == 0) return;
            var tags = new List<string>();
            if (ctx.dmg != null && ctx.dmg.tags != null)
                foreach (var tag in ctx.dmg.tags) if (!tags.Contains(tag)) tags.Add(tag);
            foreach (var entry in entries) if (!tags.Contains(entry.Tag)) tags.Add(entry.Tag);
            foreach (var entry in entries)
            {
                try { entry.Apply(entry.Amount, tags); }
                catch (Exception e) { battle.InternalError("transfer", e); }
            }
        }

        /// <summary>完整伤害管线（0.3.2 分阶段）。返回实际扣除的 HP。</summary>
        public static double DealDamage(IDamageBattle battle, Unit source, Unit target, DamageInfo dmgIn)
        {
            if (target == null || !target.alive || target.removed || target.hidden || !target.deployed) return 0;
            var dmg = dmgIn ?? MakeDamageInfo(null);
            if (!dmg.CanDodgeSet) dmg.ApplyCanDodgeDefault(); // makeDamageInfo 的默认：phys / arts 可闪避
            if (dmg.type == "element") return ApplyElement(battle, source, target, dmg);
            var hs = dmg.sourceless ? null : source;
            var ts = target.s;
            if (Flag(target, "invulnerable") || SleepBlocks(target, hs, dmg) || LiftoffEvades(target, hs, dmg)) return 0;
            if (battle.HasHook("hit"))
            {
                battle.Emit("hit", new HitCtx { source = hs, target = target, dmg = dmg, credit = source });
                if (dmg.cancel || !target.alive || !target.deployed) return 0;
                if (dmg.type == "element") return ApplyElement(battle, source, target, dmg);
                ts = target.s;
                if (Flag(target, "invulnerable") || SleepBlocks(target, hs, dmg)) return 0;
            }
            string type = dmg.type;
            if (dmg.calculation != "resolved")
            {
                // PRTS 伤害分类：precomputed 省略来源计算事件，resolved 连计算一起省略。
                if (source != null && dmg.calculation != "precomputed" && battle.HasHook("damageCalculate"))
                {
                    battle.Emit("damageCalculate", new HitCtx { source = hs, target = target, dmg = dmg, credit = source });
                    if (dmg.cancel || !target.alive || !target.deployed) return 0;
                }
                if (battle.HasHook("damageCalculateTarget"))
                {
                    battle.Emit("damageCalculateTarget", new HitCtx { source = hs, target = target, dmg = dmg, credit = source });
                    if (dmg.cancel || !target.alive || !target.deployed) return 0;
                }
                if (dmg.type == "element") return ApplyElement(battle, source, target, dmg);
                ts = target.s;
                // `attackInput`：arts 伤害先加上目标的 `artsAttackAddition`（0.4 的 Logos 标记等）。
                dmg.amount = AttackInput(dmg.amount, type, ts);
                if (Flag(target, "invulnerable") || SleepBlocks(target, hs, dmg)) return 0;
            }
            var ss = source != null && !dmg.sourceless ? source.s : null;
            double final = CalculateBaseDamage(dmg, type, ts, ss, target);
            if (battle.HasHook("damageOutput"))
            {
                var ctx = new HpDamageCtx { source = hs, target = target, dmg = dmg, credit = source, amount = final };
                battle.Emit("damageOutput", ctx);
                final = double.IsNaN(ctx.amount) || double.IsInfinity(ctx.amount) ? 0 : Math.Max(0, ctx.amount);
                if (dmg.cancel || !target.alive || !target.deployed) return 0;
            }
            double expected = OfficialExpectedAmount(dmg, type, ts, target);
            if (source != null && battle.HasHook("damageBeforeApply"))
            {
                var ctx = new HpDamageCtx { source = hs, target = target, dmg = dmg, credit = source, amount = final };
                battle.Emit("damageBeforeApply", ctx);
                final = double.IsNaN(ctx.amount) || double.IsInfinity(ctx.amount) ? 0 : Math.Max(0, ctx.amount);
                if (dmg.cancel || !target.alive || !target.deployed) return 0;
                ts = target.s;
            }
            if (battle.HasHook("damageApplying"))
            {
                var ctx = new HpDamageCtx { source = hs, target = target, dmg = dmg, credit = source, amount = final };
                battle.Emit("damageApplying", ctx);
                final = double.IsNaN(ctx.amount) || double.IsInfinity(ctx.amount) ? 0 : Math.Max(0, ctx.amount);
                if (dmg.cancel || !target.alive || !target.deployed) return 0;
                ts = target.s;
            }
            double estimate = EstimateTargetDamage(final, type, ts);
            if (estimate > 0 && LeaderHitCancelled(battle, target, estimate)) return 0;

            string dodgeMode = DamageDodgeMode(dmg);
            var effect = InjuryEffects(battle, target, dmg, final, type, dodgeMode,
                onDodge: (wasCancelled, amountBefore) =>
                {
                    bool red = wasCancelled && OfficialDamageMark(amountBefore, expected) == "r";
                    battle.Fx("dodge", red
                        ? new Dictionary<string, object> { ["x"] = target.x, ["y"] = target.y, ["id"] = (double)target.id, ["num"] = "m" }
                        : new Dictionary<string, object> { ["x"] = target.x, ["y"] = target.y, ["id"] = (double)target.id });
                    if (battle.HasHook("dodge"))
                        battle.Emit("dodge", new DodgeCtx { source = source, target = target, dmg = dmg, cancelled = wasCancelled });
                },
                source: hs,
                onBlock: wasCancelled =>
                {
                    if (battle.HasHook("block"))
                        battle.Emit("block", new BlockCtx { source = source, target = target, dmg = dmg, credit = source, cancelled = wasCancelled });
                });
            return SettleEffects(battle, effect, amount =>
            {
                double hp = amount;
                if (hp > 0 && battle.HasHook("hpDamage"))
                {
                    var hctx = new HpDamageCtx { source = hs, target = target, amount = hp, dmg = dmg, credit = source };
                    battle.Emit("hpDamage", hctx);
                    if (!double.IsNaN(hctx.amount) && !double.IsInfinity(hctx.amount))
                        hp = Math.Max(0, Math.Min(hp, hctx.amount));
                    hctx.amount = hp;
                    ApplyTransfers(battle, hctx);
                    if (!double.IsNaN(hctx.amount) && !double.IsInfinity(hctx.amount))
                        hp = Math.Max(0, Math.Min(hp, hctx.amount));
                }
                string mark = OfficialDamageMark(hp, expected);
                return ApplyHpLoss(battle, source, target, hp, dmg, mark);
            });
        }

        /// <summary>扣 HP 并走 damaged / fatal / kill 记账（loseHp 也走这里）。</summary>
        public static double ApplyHpLoss(IDamageBattle battle, Unit source, Unit target, double amount, DamageInfo dmg, string mark,
            bool hpLoss = false, Unit credit = null)
        {
            if (!target.alive) return 0;
            double dealt = 0;
            var hs = dmg != null && dmg.sourceless ? null : source;
            var cr = credit ?? source;
            // PRTS 特殊生命值（hitCount）：只改 HP 变化量，不改计算 / 伤判 / 伤害触发的 rider。
            double hpAmount = amount;
            if (amount > 0)
            {
                bool hitCount = Flag(target, "hitCount");
                bool hitCountArts = Flag(target, "hitCountArts");
                if (hitCount || hitCountArts)
                    hpAmount = hitCount || dmg?.type == "arts" || dmg?.type == "true" ? 1 : 0;
            }
            if (target.bossPool is IBossPool pool)
            {
                double before = pool.hp;
                object pid = cr != null && cr.side == "ally" ? cr.ownerId : null;
                if (hpAmount > 0)
                {
                    try { pool.Damage(pid, hpAmount); }
                    catch (Exception e)
                    {
                        battle.InternalError("bossPool.damage", e);
                        pool.hp = Math.Max(0, pool.hp - hpAmount);
                    }
                }
                dealt = Math.Max(0, before - pool.hp);
                if (double.IsNaN(dealt) || double.IsInfinity(dealt)) dealt = 0;
                if (pid != null)
                {
                    var pp = battle.PP(pid);
                    if (pp != null) pp.bossDamage += dealt;
                }
                battle.SyncBossHp(target);
                // `dealt` 是血量池的真实降幅（重算场只记超出已确认的部分）；排名不进结果字段。
                if (dealt > 0) battle.NoteLeaderDamage(cr, dealt);
            }
            else
            {
                double before = target.hp;
                target.hp -= hpAmount;
                if (target.hp <= 0)
                {
                    target.hp = 0;
                    if (battle.HasHook("fatal"))
                    {
                        var fctx = new FatalCtx { unit = target, source = hs, credit = cr, dmg = dmg, amount = amount, prevented = false };
                        battle.Emit("fatal", fctx);
                        if (fctx.prevented && target.alive && target.hp < 1) target.hp = Math.Min(1, target.s.maxHp);
                    }
                }
                dealt = Math.Max(0, before - Math.Max(0, target.hp));
            }
            if (cr != null && cr.side != target.side)
            {
                cr.stats.dmg += dealt;
                if (cr.side == "ally" && cr.ownerId != null)
                {
                    var pp = battle.PP(cr.ownerId);
                    if (pp != null) pp.damageDealt += dealt;
                }
            }
            target.stats.taken += dealt;
            target.lastHitAt = battle.time;
            if (dmg != null && !dmg.silent && amount >= 0.5)
            {
                string shown = dmg.type == "element" ? dmg.element : dmg.type == "elemental" ? (dmg.element ?? "true") : dmg.type;
                if (mark == "r") battle.Ev("dmg", (double)target.id, Math.Floor(amount + 0.5), shown, "r");
                else battle.Ev("dmg", (double)target.id, Math.Floor(amount + 0.5), shown);
            }
            string kind = hpLoss ? "hpLoss" : "damage";
            if (dealt > 0 && battle.HasHook("hpChanged"))
                battle.Emit("hpChanged", new HpChangedCtx
                {
                    source = hs, target = target, credit = cr, dmg = dmg, kind = kind,
                    amount = amount, hpRemoved = dealt, delta = -dealt,
                });
            if (kind == "damage" && amount > 0)
            {
                if (battle.HasHook("modifierApplied"))
                    battle.Emit("modifierApplied", new DamageAppliedCtx
                    {
                        source = hs, target = target, credit = cr, dmg = dmg, kind = kind,
                        amount = amount, hpRemoved = dealt,
                    });
                if (battle.HasHook("damageApplied"))
                    battle.Emit("damageApplied", new DamageAppliedCtx
                    {
                        source = hs, target = target, credit = cr, dmg = dmg, kind = kind,
                        amount = amount, hpRemoved = dealt,
                    });
            }
            if (battle.HasHook("damaged"))
                battle.Emit("damaged", new DamagedCtx { source = hs, target = target, amount = amount, type = dmg != null ? dmg.type : "true", dmg = dmg, credit = cr });
            if (target.side == "ally" && target.skill != null && dmg != null && !dmg.noSp && dmg.type != "element")
                battle.SkillsOnDamaged(target);
            bool dead = target.bossPool is IBossPool bp ? bp.hp <= 0 : target.hp <= 0;
            if (dead && target.alive) battle.Kill(target, cr);
            return dealt;
        }

        /// <summary>元素量表是否处于爆发冷却 / 正在结算。</summary>
        public static bool BurstLocked(Unit target)
        {
            var p = target.burstPending;
            if (p != null) foreach (var kv in p) if (kv.Value) return true;
            return Flag(target, "burstLock");
        }

        static Buff BurstLockOf(Unit u)
        {
            Buff best = null;
            foreach (var b in u.buffs)
                if (b.flags != null && b.flags.TryGetValue("burstLock", out var bl) && bl && (best == null || b.timeLeft > best.timeLeft)) best = b;
            return best;
        }

        /// <summary>客户端显示用的元素视图 [el, fill, cooldownEnd, cooldownDur]；没有则 null。</summary>
        public static object[] ElementView(Unit u, double now)
        {
            var e = u.elem;
            if (e == null) return null;
            var lockB = Flag(u, "burstLock") ? BurstLockOf(u) : null;
            if (lockB != null)
            {
                string el = lockB.key.EndsWith("Burst", StringComparison.Ordinal) ? lockB.key.Substring(0, lockB.key.Length - 5) : "burn";
                double dur = !double.IsNaN(lockB.duration) && !double.IsInfinity(lockB.duration) && lockB.duration > 0 ? lockB.duration : 0;
                double left = !double.IsNaN(lockB.timeLeft) && !double.IsInfinity(lockB.timeLeft) ? Math.Max(0, lockB.timeLeft) : 0;
                return new object[] { e.ContainsKey(el) ? el : "burn", 1.0, Math.Floor((now + left) * 100 + 0.5) / 100, Math.Floor(dur * 100 + 0.5) / 100 };
            }
            string best = null;
            double bv = 0;
            foreach (var k in ELEMENT_ORDER)
            {
                double v = e.TryGetValue(k, out var vv) ? vv : 0;
                if (v > bv) { bv = v; best = k; }
            }
            if (best == null) return null;
            double fill = Math.Min(0.99, Math.Max(0.01, Math.Floor((bv / u.gaugeMax) * 100 + 1e-9) / 100));
            return new object[] { best, fill, 0.0, 0.0 };
        }

        /// <summary>一次元素命中能进量表的比例。</summary>
        public static double ElementIntake(Unit target)
        {
            double res = target != null ? SimData.Num(SimData.Get(target.def, "epResistance"), 0) : 0;
            return target.s.elemTakenMul * Math.Max(Constants.MIN_DAMAGE_RATIO, 1 - Clamp01(res / 100));
        }

        /// <summary>元素量表累积 + 爆发。</summary>
        public static double ApplyElement(IDamageBattle battle, Unit source, Unit target, DamageInfo dmg)
        {
            string el = dmg.element;
            if (el == null || !target.elem.ContainsKey(el)) return 0;
            if (!HasHp(target)) return 0;
            if (Flag(target, "invulnerable") || SleepBlocks(target, source, dmg)) return 0;
            if (LiftoffEvades(target, dmg.sourceless ? null : source, dmg)) return 0;
            if (BurstLocked(target)) return 0;
            if (battle.HasHook("elementHit"))
            {
                battle.Emit("elementHit", new ElementHitCtx { source = source, target = target, dmg = dmg, credit = source });
                if (dmg.cancel || !target.alive || !target.deployed || BurstLocked(target)) return 0;
                if (dmg.type != "element") return DealDamage(battle, source, target, dmg);
            }
            double max = target.gaugeMax;
            double amt = dmg.amount * dmg.mul * ElementIntake(target);
            if (!(amt > 0) || double.IsNaN(amt) || double.IsInfinity(amt)) return 0;
            double before = target.elem[el];
            target.elem[el] = Math.Min(max, before + amt);
            battle.Ev("dmg", (double)target.id, Math.Floor(amt + 0.5), el);
            if (source != null) source.stats.elem += amt;
            if (battle.HasHook("modifierApplied"))
                battle.Emit("modifierApplied", new ElementDamageCtx
                {
                    source = source, credit = source, target = target, dmg = dmg,
                    kind = "elementDamage", amount = amt, gaugeAdded = target.elem[el] - before,
                });
            if (battle.HasHook("damaged"))
                battle.Emit("damaged", new DamagedCtx { source = source, target = target, amount = amt, type = "element", dmg = dmg });
            if (battle.HasHook("elementApplied"))
                battle.Emit("elementApplied", new ElementAppliedCtx
                {
                    source = source, credit = source, target = target, dmg = dmg, amount = amt,
                });
            if (target.elem[el] >= max && target.alive) ElementBurst(battle, source, target, el);
            return amt;
        }

        /// <summary>元素爆发入口。</summary>
        public static void ElementBurst(IDamageBattle battle, Unit source, Unit target, string el)
        {
            if (!ELEMENT.ContainsKey(el) || !target.alive || BurstLocked(target)) return;
            if (target.burstPending == null) target.burstPending = new Dictionary<string, bool>(StringComparer.Ordinal);
            target.burstPending[el] = true;
            try { ResolveBurst(battle, source, target, el); }
            finally { target.burstPending[el] = false; }
        }

        static void ResolveBurst(IDamageBattle battle, Unit source, Unit target, string el)
        {
            var cfg = ELEMENT[el];
            target.elem[el] = target.gaugeMax;
            void Reset()
            {
                foreach (var k in ELEMENT_ORDER) if (target.elem.ContainsKey(k)) target.elem[k] = 0;
            }
            battle.Fx("burst", new Dictionary<string, object>
            {
                ["x"] = target.x, ["y"] = target.y, ["id"] = (double)target.id, ["element"] = el,
            });
            if (battle.HasHook("elementBurst")) battle.Emit("elementBurst", new ElementBurstCtx { source = source, target = target, element = el });
            if (!target.alive) { Reset(); return; }
            var tags = new List<string> { "burst", el };
            double Hit(double amount, string type)
                => battle.DealDamage(source, target, new DamageInfo
                {
                    // 0.4：爆发的 HP 伤害是普通无来源伤害，不再强制不可闪避（phys / arts 可闪避，true 不可）。
                    amount = amount, type = type, element = el, sourceless = true, tags = new List<string>(tags),
                });
            Buff Lock(double duration, Dictionary<string, double> mods = null, Dictionary<string, bool> flags = null,
                BuffHook onTick = null, double interval = 0)
            {
                if (!(duration > 0)) { Reset(); return null; }
                var allFlags = new Dictionary<string, bool>(StringComparer.Ordinal) { ["burstLock"] = true };
                if (flags != null) foreach (var kv in flags) allFlags[kv.Key] = kv.Value;
                var b = new Buff
                {
                    key = el + "Burst", duration = duration, timeLeft = duration, visible = true,
                    onExpire = (bf, bt, un) => Reset(), onRemove = (bf, bt, un) => Reset(),
                    mods = mods, flags = allFlags, onTick = onTick, interval = interval,
                };
                return battle.AddBuff(target, b);
            }

            if (el == "necrosis")
            {
                Lock(cfg.duration, new Dictionary<string, double> { ["atkMul"] = 1 - cfg.atkDownPct }, null,
                    (bf, bt, un) => battle.DealDamage(source, target, new DamageInfo
                    {
                        amount = cfg.dps, type = "true", sourceless = true,
                        tags = new List<string> { "burst", "necrosis" },
                    }), 1);
                return;
            }
            bool enemy = target.side == "enemy";
            if (el == "burn")
            {
                double resDown = enemy ? 20 : 20;
                Lock(cfg.duration, new Dictionary<string, double> { ["resFlat"] = -resDown });
                if (enemy) Hit(cfg.elemDamage, "elemental"); else Hit(cfg.damage, cfg.type);
            }
            else if (el == "neural")
            {
                Lock(enemy ? 10 : 10);
                if (enemy)
                {
                    battle.ApplyStatus(target, "palsy", new StatusOpts { value = cfg.palsy, source = source });
                    if (target.alive) Hit(cfg.elemDamage, "elemental");
                }
                else
                {
                    battle.ApplyStatus(target, "stun", new StatusOpts { duration = cfg.stun, source = source, force = true });
                    if (target.alive) Hit(cfg.damage, cfg.type);
                }
            }
            else if (el == "apoptosis")
            {
                if (enemy)
                {
                    double weaken = cfg.weaken;
                    Lock(cfg.duration, new Dictionary<string, double> { ["atkMul"] = 1 - weaken }, null, (bf, bt, un) =>
                    {
                        double left = Math.Max(0, bf.timeLeft);
                        bf.mods = new Dictionary<string, double> { ["atkMul"] = 1 - weaken * left / cfg.duration };
                        target.MarkDirty();
                        Hit(cfg.elemDps, "elemental");
                    }, 1);
                }
                else
                {
                    Lock(15, null, new Dictionary<string, bool> { ["silence"] = true, ["noSp"] = true }, (bf, bt, un) =>
                    {
                        var sk = target.skill;
                        if (sk != null && !sk.noSkill && sk.kind != "passive" && !(sk.active && sk.isTimed) && sk.spTotal > 0)
                            sk.SetSpTotal(Math.Max(0, sk.spTotal - 1));
                        Hit(cfg.dps, cfg.dpsType);
                    }, 1);
                }
            }
            else if (el == "erosion")
            {
                Lock(enemy ? 8 : 10);
                battle.AddBuff(target, new Buff
                {
                    key = "erosionDown", refresh = "stack", stacks = 1, maxStacks = 1000000,
                    mods = new Dictionary<string, double> { ["defFlat"] = -(enemy ? 120 : 100) }, visible = true,
                });
                if (enemy) Hit(cfg.elemDamage, "elemental"); else Hit(cfg.damage, cfg.type);
            }
        }

        /// <summary>麻痹 buff（最多 PALSY_MAX 层）。</summary>
        public static Buff PalsyBuff(double n)
        {
            double finite = double.IsNaN(n) || double.IsInfinity(n) ? 1 : n;
            int stacks = (int)Math.Max(1, Math.Min(PALSY_MAX, Math.Floor(finite)));
            return new Buff
            {
                key = "palsy", refresh = "stack", stacks = stacks, maxStacks = PALSY_MAX, visible = true, status = "palsy",
            };
        }

        /// <summary>元素治疗：降低 el（不传则全部元素）。返回总移除量。</summary>
        public static double ReduceElement(Unit target, double amount, string el = null)
        {
            double removed = 0;
            if (target == null || target.elem == null || BurstLocked(target) || !(amount > 0)) return 0;
            var els = el != null ? new List<string> { el } : new List<string>(target.elem.Keys);
            foreach (var k in els)
            {
                double cur = target.elem.TryGetValue(k, out var v) ? v : 0;
                double take = Math.Min(cur, amount);
                if (take > 0) { target.elem[k] = cur - take; removed += take; }
            }
            return removed;
        }

        /// <summary>治疗管线。返回实际回复量。</summary>
        public static double Heal(IDamageBattle battle, Unit source, Unit target, double amount, HealOpts opts = null)
        {
            opts = opts ?? new HealOpts();
            if (target == null || !target.alive || target.removed || !target.deployed || target.bossPool != null) return 0;
            bool restore = opts.mode == "restore";
            bool self = ReferenceEquals(source, target) || opts.self;
            bool through = source != null && source.profile != null && source.profile.healThrough != null && source.profile.healThrough(source, target);
            if (!restore && !self && ((Flag(target, "noHeal") && !through) || (target.profile != null && target.profile.noHeal))) return 0;
            bool regen = opts.regen || opts.mode == "regen";
            bool bypassModifiers = regen || restore;
            if (Flag(target, "healFree") && !bypassModifiers && !opts.ignoreHealFree && !through) return 0;
            double amt = bypassModifiers ? amount : amount * (source != null ? source.s.healingDealtMul : 1) * target.s.healingTakenMul;
            if (!(amt > 0) || double.IsNaN(amt) || double.IsInfinity(amt)) return 0;
            if (!restore && battle.HasHook("heal"))
            {
                var ctx = new HealCtx { source = source, target = target, amount = amt, opts = opts };
                battle.Emit("heal", ctx);
                if (!regen) amt = !double.IsNaN(ctx.amount) && !double.IsInfinity(ctx.amount) ? Math.Max(0, ctx.amount) : 0;
                if (!target.alive || !target.deployed) return 0;
            }
            double max = target.s.maxHp;
            double actual = Math.Max(0, Math.Min(amt, max - target.hp));
            target.hp = Math.Min(max, target.hp + actual);
            if (!restore && opts.overheal && amt > actual)
            {
                var cur = target.FindBuff("overheal");
                double val = Math.Min(max, (cur != null ? cur.shield : 0) + (amt - actual));
                battle.AddBuff(target, new Buff
                {
                    key = "overheal", shield = val,
                    duration = opts.overhealDuration ?? double.PositiveInfinity,
                    timeLeft = opts.overhealDuration ?? double.PositiveInfinity,
                });
            }
            if (source != null && !restore)
            {
                source.stats.heal += actual;
                if (source.side == "ally" && source.ownerId != null)
                {
                    var pp = battle.PP(source.ownerId);
                    if (pp != null) pp.healingDone += actual;
                }
            }
            if (actual > 0 && battle.HasHook("hpChanged"))
                battle.Emit("hpChanged", new HpChangedCtx
                {
                    source = source, credit = source, target = target,
                    kind = restore ? "restore" : regen ? "regen" : "heal",
                    amount = actual, hpRemoved = 0, delta = actual,
                });
            if (!bypassModifiers && amt > 0 && battle.HasHook("modifierApplied"))
                battle.Emit("modifierApplied", new HealAppliedCtx
                {
                    source = source, credit = source, target = target, kind = "heal",
                    amount = amt, hpRestored = actual, opts = opts,
                });
            if (actual >= 0.5 && !opts.silent) battle.Ev("heal", (double)target.id, Math.Floor(actual + 0.5));
            return actual;
        }
    }
}
