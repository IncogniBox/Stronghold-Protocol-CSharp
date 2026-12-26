// Stronghold.Sim / Skills.cs
//
// 逐行移植自原工程 server/sim/skills.js（技能运行时：SP、充能、触发规则、种类、SkillSpec 解释）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>技能运行时对 Battle 的最小依赖面（Battle 移植后实现）。</summary>
    public interface ISkillBattle
    {
        double time { get; }
        object Safe(Func<object> fn, string label, Unit unit);
        void Ev(List<object> parts);
        bool HasHook(string name);
        object Emit(string name, object ctx);
        Buff AddBuff(Unit u, Dictionary<string, object> desc);
        void RemoveBuff(Unit u, string key);
        void RefreshRange(Unit u);
        void After(double delay, Action fn, Unit owner);
        List<Unit> EnemiesInKeys(IEnumerable<int> keys, Unit attacker, UnitProfile profile);
        List<Unit> AllyTargetsInKeys(IEnumerable<int> keys, Unit attacker);
        bool HasAllyTargets { get; }
        List<Unit> InjuredAlliesInKeys(IEnumerable<int> keys, Unit healer, bool includeElement);
        bool AnyEnemyInKeys(IEnumerable<int> keys, Unit unit);
        IEnumerable<Unit> Enemies { get; }
        bool RangeChanged(Unit u);
        List<Unit> BlockedTargets(Unit u, UnitProfile profile);
    }

    /// <summary>trigger addTriggerRange 的 { keys, profile } 条目。</summary>
    public sealed class TriggerRangeEntry
    {
        public List<int> keys;
        public UnitProfile profile;
    }

    /// <summary>spec.targeting。</summary>
    public sealed class TargetingSpec
    {
        public object rangeGrid;
        public object rangeExtend;
        public bool noRangeExtend;
        public bool showOwnRange;
        public object maxTargets, priority, allInRange, canHitFly;
    }

    /// <summary>trigger（字符串或对象）。</summary>
    public sealed class TriggerSpec
    {
        public string rule;
        public object grid;
        public object rangeGrid;
        public bool allies;
        public bool enemies;
        public object hpAtMost;
    }

    /// <summary>SkillSpec（kit 提供的技能描述）。</summary>
    public sealed class SkillSpec
    {
        public string id, name, kind, spType;
        public object duration, ammo, spCost, initSp, charges, maxCharges;
        public object trigger;                 // string 或 TriggerSpec
        public Dictionary<string, object> mods;
        public Dictionary<string, object> flags;
        public TargetingSpec targeting;
        public Dictionary<string, object> attack;
        public bool? heal;
        public bool? allyTargets;
        public bool activateOnDeploy;
        /// <summary>充能型技能「充能至上限自动开启」（祥子 S1 之类）：层数攒满的下一帧由引擎直接释放，不看敌人。</summary>
        public bool autoAtMaxCharges;
        public Func<SkillCtx, object> onStart, onEnd, onTick, onHit, onAttack;
        /// <summary>content/generic.js 的反弹伤害描述（引擎不读，由 generic kit 的 install 使用）。</summary>
        public GenericCounter counter;
    }

    /// <summary>spec 回调收到的 ctx。</summary>
    public sealed class SkillCtx
    {
        public ISkillBattle battle;
        public Unit unit;
        public SkillRuntime skill;
        public Dictionary<string, object> bb;
        public Unit target;
        public double dealt;
        public List<Unit> targets;
        public double dt;
        public string reason;
        public bool noAmmo;
        public double x, y;
        public double? heal;
    }

    public sealed class SkillRuntime : ISkillState
    {
        static readonly HashSet<string> TICK_RULES = new HashSet<string>(StringComparer.Ordinal)
        { "SP_FULL", "SEARCH", "CUSTOM_RANGE", "SKILL_RANGE", "ACTIVE_RANGE", "GDGLOW_SKILL_2" };

        static readonly UnitProfile TRIGGER_PROFILE = new UnitProfile { canHitFly = true };

        static readonly HashSet<int> ALL_TILES = new HashSet<int>(Enumerable.Range(0, Constants.ROWS * Constants.COLS));

        const double SKILL_ANIM_WINDOW = 0.5;

        public ISkillBattle battle;
        public Unit unit;
        public Dictionary<string, object> def;
        public SkillSpec spec;
        public Dictionary<string, object> bb;
        public string id, name;
        string _kind = "instant";
        public double duration;
        public double ammo;
        public double baseSpCost;
        public double initSp;
        public double maxCharges;
        public string spType;
        public string rule;
        public object triggerGrid;
        public bool triggerAllies, triggerEnemies;
        public double triggerHpAtMost;
        public bool? healSkill;
        public bool manual;
        public double opReadyAt = double.NegativeInfinity;
        public double nextCastAt = double.NegativeInfinity;
        double _spCostMul = 1;
        public double sp { get; set; }
        public double charges;
        public bool active { get; set; }
        public double timeLeft;
        public double ammoLeft, ammoMax;
        public bool pending;
        public double activations;
        public double lastStart = double.NegativeInfinity;
        string _buffKey;
        List<int> _trigKeys;
        /// <summary>作废 CUSTOM_RANGE 触发格的缓存（queries.js _refreshRange）。</summary>
        public void ResetTrigKeys() => _trigKeys = null;
        HashSet<int> _trigSet;
        int _trigTile = int.MinValue;
        string _trigDir;
        double _trigExt = double.NaN;
        public List<Func<ISkillBattle, Unit, IEnumerable<object>>> triggerRanges = new List<Func<ISkillBattle, Unit, IEnumerable<object>>>();
        public HashSet<Func<ISkillBattle, Unit, IEnumerable<object>>> attackTriggerRanges = new HashSet<Func<ISkillBattle, Unit, IEnumerable<object>>>();
        public bool noSkill { get; set; }
        /// <summary>Fever 期间，Fever 前就在释放的持续技能暂停计时。</summary>
        public bool feverPaused;
        /// <summary>content 的「无法释放」拦截器（kits 的 2_06 莎草：没有可锁定友军时拒绝一切释放路径）。</summary>
        public Func<bool> activateGuard;
        bool _beforeAttack;

        public string kind => _kind;
        public bool isTimed => _kind == "duration" || _kind == "ammo" || _kind == "toggle";
        bool HealOn => healSkill == true;

        static bool Fin(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
        static bool Flag(Unit u, string k) => u != null && u.s.flags.TryGetValue(k, out var v) && v;

        static double NumOr(object v, double dflt) => Json.Num(v, dflt);

        public SkillRuntime(ISkillBattle battle, Unit unit, Dictionary<string, object> def, SkillSpec spec, Dictionary<string, object> bb = null)
        {
            this.battle = battle;
            this.unit = unit;
            this.def = def ?? new Dictionary<string, object>();
            this.spec = spec;
            this.bb = bb ?? new Dictionary<string, object>();
            var s = spec;
            var d = this.def;

            id = (s?.id) ?? (d.TryGetValue("id", out var did) ? Convert.ToString(did, System.Globalization.CultureInfo.InvariantCulture) : null) ?? "skill";
            name = (s?.name) ?? (d.TryGetValue("name", out var dn) ? Convert.ToString(dn, System.Globalization.CultureInfo.InvariantCulture) : null) ?? "";
            _kind = s?.kind ?? "instant";
            double durS = NumOr(s?.duration, double.NaN);
            double durD = NumOr(Json.Get(d, "duration"), 0);
            duration = Fin(durS) ? durS : (durD > 0 ? durD : 0);
            ammo = Math.Max(0, Math.Floor(Json.Truthy(s?.ammo) ? NumOr(s.ammo, 0) : 0));
            double spcS = NumOr(s?.spCost, double.NaN);
            baseSpCost = Math.Max(0, Fin(spcS) ? spcS : NumOr(Json.Get(d, "spCost"), 0));
            double ins = NumOr(s?.initSp, double.NaN);
            initSp = Math.Max(0, Fin(ins) ? ins : NumOr(Json.Get(d, "initSp"), 0));
            object chargeSrc = s?.charges ?? Json.Get(d, "maxCharges") ?? 1.0;
            maxCharges = Math.Max(1, Math.Floor(Limits.BoundedCount(chargeSrc, Limits.FieldCap("skill.maxCharges"), 1)));
            spType = s?.spType ?? (d.TryGetValue("spType", out var spt) ? spt as string : null) ?? "time";

            string trigRule = null;
            TriggerSpec trig = null;
            if (s?.trigger is string ts) trigRule = ts;
            else if (s?.trigger is TriggerSpec tso) trig = tso;
            else if (d.TryGetValue("trigger", out var dt) && dt is Dictionary<string, object> dtd)
            {
                trig = new TriggerSpec
                {
                    rule = Json.Get(dtd, "rule") as string,
                    grid = Json.Get(dtd, "grid"),
                    rangeGrid = Json.Get(dtd, "rangeGrid"),
                    allies = Json.Truthy(Json.Get(dtd, "allies")),
                    enemies = Json.Truthy(Json.Get(dtd, "enemies")),
                    hpAtMost = Json.Get(dtd, "hpAtMost"),
                };
            }
            rule = (trigRule ?? trig?.rule ?? "DEFAULT").ToUpperInvariant();
            if (rule == "ALWAYS") rule = "SP_FULL";
            if (rule == "MANUAL") rule = "NEVER";
            if (rule.StartsWith("CUSTOM_RANGE", StringComparison.Ordinal)) rule = "CUSTOM_RANGE";
            triggerGrid = trig?.grid ?? trig?.rangeGrid
                ?? (d.TryGetValue("trigger", out var dtg) && dtg is Dictionary<string, object> dtgd ? Json.Get(dtgd, "grid") : null);
            triggerAllies = trig?.allies ?? false;
            triggerEnemies = trig?.enemies ?? false;
            double hpAt = NumOr(trig?.hpAtMost, double.NaN);
            triggerHpAtMost = Fin(hpAt) && hpAt > 0 ? hpAt : 1;
            healSkill = s?.heal
                ?? (unit.profile == null ? (bool?)null : unit.profile.dmgType == "heal" && unit.profile.heal != null);
            manual = (d.TryGetValue("skillType", out var st) ? st as string ?? "MANUAL" : "MANUAL").ToUpperInvariant() == "MANUAL";
            opReadyAt = double.NegativeInfinity;
            nextCastAt = double.NegativeInfinity;
            if (_kind == "passive") baseSpCost = 0;
            _spCostMul = 1;
            sp = 0;
            charges = 0;
            active = false;
            timeLeft = 0;
            ammoLeft = 0;
            ammoMax = 0;
            pending = false;
            activations = 0;
            lastStart = double.NegativeInfinity;
            _buffKey = "skill:" + unit.id;
            triggerRanges = new List<Func<ISkillBattle, Unit, IEnumerable<object>>>();
            attackTriggerRanges = new HashSet<Func<ISkillBattle, Unit, IEnumerable<object>>>();
            noSkill = spec == null;
        }

        /// <summary>战斗中改触发规则与格子（薇薇安娜 S3）。</summary>
        public void SetTrigger(string triggerRule, object grid = null)
        {
            rule = (triggerRule ?? "DEFAULT").ToUpperInvariant();
            triggerGrid = grid is List<object> g && g.Count > 0 ? grid : null;
            _trigKeys = null;
            _trigSet = null;
        }

        /// <summary>追加 DEFAULT 触发范围；返回注销函数。</summary>
        public Action AddTriggerRange(Func<ISkillBattle, Unit, IEnumerable<object>> fn, bool attackOnly = false)
        {
            if (fn == null) return () => { };
            triggerRanges.Add(fn);
            if (attackOnly) attackTriggerRanges.Add(fn);
            return () =>
            {
                attackTriggerRanges.Remove(fn);
                int i = triggerRanges.IndexOf(fn);
                if (i >= 0) triggerRanges.RemoveAt(i);
            };
        }

        /// <summary>内容触发范围内是否有敌人。</summary>
        bool ExtraTriggerSatisfied(bool allowAttackOnly = true)
        {
            var b = battle;
            var u = unit;
            foreach (var fn in triggerRanges)
            {
                if (!allowAttackOnly && attackTriggerRanges.Contains(fn)) continue;
                object listObj = b.Safe(() => fn(b, u), "skill.triggerRange", u);
                if (!(listObj is IEnumerable<object> list)) continue;
                foreach (var x in list)
                {
                    List<int> keys = null;
                    UnitProfile prof = TRIGGER_PROFILE;
                    if (x is List<int> ik) keys = ik;
                    else if (x is Unit xu && xu.side == "ally" && xu.alive && xu.deployed && !xu.hidden) keys = xu.rangeKeys;
                    else if (x is TriggerRangeEntry te && te.keys != null) { keys = te.keys; if (te.profile != null) prof = te.profile; }
                    if (keys != null && keys.Count > 0 && (b.EnemiesInKeys(keys, u, prof).Count > 0 || AllyTargetIn(keys))) return true;
                }
            }
            return false;
        }

        /// <summary>登记过的“友方目标”（铁钳号·原型机）是否在 keys 上。</summary>
        bool AllyTargetIn(IEnumerable<int> keys)
        {
            if (keys == null || !allyTargetsOk) return false;
            return battle.HasAllyTargets && battle.AllyTargetsInKeys(keys, unit).Count > 0;
        }

        /// <summary>本技能是否会作用于登记的友方目标（可被其触发）。</summary>
        public bool allyTargetsOk
        {
            get
            {
                if (HealOn || noSkill || _kind == "passive") return false;
                var s = spec;
                if (s.allyTargets.HasValue) return s.allyTargets.Value;
                var p = unit.profile;
                if (p != null && p.noAttack) return false;
                if (s.attack != null && Json.Truthy(Json.Get(s.attack, "noAttack"))) return false;
                return isTimed || s.attack != null;
            }
        }

        public double spCost
        {
            get
            {
                double c = Math.Floor(baseSpCost * spCostMul + unit.s.spCostFlat);
                return Fin(c) ? Math.Max(0, c) : baseSpCost;
            }
        }

        /// <summary>SP 消耗倍率（内容可写；非法值按 1，立刻重算 SP/充能）。</summary>
        public double spCostMul
        {
            get => _spCostMul;
            set
            {
                _spCostMul = Fin(value) && value >= 0 ? value : 1;
                if (unit != null) Normalize();
            }
        }

        public bool ready => !noSkill && _kind != "passive" && charges >= 1;

        SkillCtx Ctx() => new SkillCtx { battle = battle, unit = unit, skill = this, bb = bb };

        object Call(Func<SkillCtx, object> fn, string label, SkillCtx ctx)
        {
            if (fn == null) return null;
            return battle.Safe(() => fn(ctx), label, unit);
        }

        void CallOnStart(string reason) { var c = Ctx(); c.reason = reason; Call(spec.onStart, "skill.onStart", c); }
        void CallOnEnd(string reason) { var c = Ctx(); c.reason = reason; Call(spec.onEnd, "skill.onEnd", c); }
        void CallOnTick(double dt) { var c = Ctx(); c.dt = dt; Call(spec.onTick, "skill.onTick", c); }

        /// <summary>官方技力（充能 × 消耗 + 当前条）。</summary>
        public double spTotal
        {
            get
            {
                if (noSkill || _kind == "passive") return 0;
                double cost = spCost;
                return charges >= maxCharges ? maxCharges * cost : charges * cost + sp;
            }
        }

        /// <summary>把官方技力设为 total（重建充能，不触发获得）。</summary>
        public void SetSpTotal(double total)
        {
            if (noSkill || _kind == "passive" || (active && isTimed) || !Fin(total)) return;
            sp = 0;
            charges = 0;
            GainSp(Math.Max(0, total), "init", true, true);
            if (spCost <= 0) charges = maxCharges;
        }

        /// <summary>每次（重新）部署时调用；carry 是联防携带的技力。</summary>
        public void Reset(double? carrySp = null)
        {
            active = false;
            pending = false;
            timeLeft = 0;
            ammoLeft = 0;
            ammoMax = 0;
            charges = 0;
            sp = 0;
            _trigKeys = null;
            _trigSet = null;
            opReadyAt = double.NegativeInfinity;
            nextCastAt = double.NegativeInfinity;
            if (noSkill) return;
            if (_kind == "passive") { StartPassive(); return; }
            sp = 0;
            GainSp(carrySp.HasValue && Fin(carrySp.Value) ? carrySp.Value : initSp, "init", true, true);
            if (spCost <= 0) charges = maxCharges;
            if (spec.activateOnDeploy) Activate("deploy");
        }

        void StartPassive()
        {
            active = true;
            ApplyMods();
            CallOnStart("passive");
            if (!noSkill && !(duration > 0))
            {
                var b = battle;
                var u = unit;
                b.Ev(new List<object> { "skill", (double)u.id, 1.0 });
                u.skillAnimUntil = b.time + SKILL_ANIM_WINDOW;
                b.After(SKILL_ANIM_WINDOW, () => { if (u.alive) b.Ev(new List<object> { "skill", (double)u.id, 0.0 }); }, u);
            }
        }

        static bool ChangesRange(TargetingSpec tg)
            => tg != null && (Json.Truthy(tg.rangeGrid) || Json.Truthy(tg.rangeExtend) || tg.noRangeExtend);

        void ApplyMods()
        {
            var s = spec;
            if (s.mods != null || s.flags != null)
            {
                battle.AddBuff(unit, new Dictionary<string, object>
                {
                    ["key"] = _buffKey, ["mods"] = s.mods, ["flags"] = s.flags,
                    ["tags"] = new List<object> { "skill" },
                });
            }
            if (ChangesRange(s.targeting)) battle.RefreshRange(unit);
        }

        void RemoveMods()
        {
            battle.RemoveBuff(unit, _buffKey);
            if (ChangesRange(spec.targeting)) battle.RefreshRange(unit);
        }

        /// <summary>加 SP（会触发 spGain 钩子）。持续/弹药/开关技能运行中忽略。</summary>
        public double GainSp(double amount, string reason = "time", bool silent = false, bool ignoreLock = false)
        {
            if (noSkill || _kind == "passive" || !(amount > 0)) return 0;
            if (active && isTimed && reason != "init" && !ignoreLock) return 0;
            if (reason != "init" && !ignoreLock && Flag(unit, "noSp")) return 0;
            double cost = spCost;
            if (charges >= maxCharges && sp >= cost) return 0;
            double amt = amount;
            var b = battle;
            if (!silent && b.HasHook("spGain"))
            {
                var ctx = new Dictionary<string, object>
                {
                    ["unit"] = unit, ["amount"] = amt, ["reason"] = reason, ["skill"] = this,
                };
                b.Emit("spGain", ctx);
                double ca = NumOr(Json.Get(ctx, "amount"), 0);
                amt = Fin(ca) ? ca : 0;
                if (!(amt > 0)) return 0;
                if (_kind == "passive" || noSkill) return 0;
                cost = spCost;
                if (charges >= maxCharges && sp >= cost) return 0;
            }
            if (cost <= 0) return 0;
            sp += amt;
            while (sp > cost - 1e-9 && charges < maxCharges)
            {
                charges++;
                if (charges < maxCharges) sp = Math.Max(0, sp - cost);
                else sp = cost;
            }
            if (charges >= maxCharges) sp = cost;
            return amt;
        }

        /// <summary>SP 消耗变化后重建不变量。</summary>
        void Normalize()
        {
            if (noSkill || _kind == "passive") return;
            double cost = spCost;
            if (cost <= 0) { if (sp > 0) { sp = 0; charges = maxCharges; } return; }
            while (sp > cost - 1e-9 && charges < maxCharges)
            {
                charges++;
                sp = charges < maxCharges ? Math.Max(0, sp - cost) : cost;
            }
            if (sp > cost) sp = cost;
        }

        /// <summary>每帧更新：持续时间、SP 回复、按帧触发的规则。</summary>
        public void Tick(double dt)
        {
            if (noSkill) return;
            var u = unit;
            if (_kind != "passive" && sp > spCost) Normalize();
            if (active && _kind != "passive")
            {
                if (spec.onTick != null) CallOnTick(dt);
                if ((_kind == "duration" || (_kind == "ammo" && Fin(timeLeft))) && !feverPaused)
                {
                    timeLeft -= dt;
                    if (timeLeft <= 1e-9) End("duration");
                }
            }
            else if (active && _kind == "passive" && spec.onTick != null) CallOnTick(dt);
            if (spType == "time" && !(active && isTimed) && !Flag(u, "noSp") && u.alive && u.deployed && !u.hidden)
            {
                double rate = u.s.spRecovery;
                if (rate > 0) GainSp(rate * dt, "time");
            }
            if (!u.canAct) return;
            // 卫戍协议/帮助：技能时长过半且攻击范围内有敌人时手动关闭（进入临死模式等）
            if (rule == "AUTO_STOP" && active && timeLeft < duration / 2 && !OpCooling() && !Flag(u, "silence"))
            {
                if (battle.RangeChanged(u)) battle.RefreshRange(u);
                if (battle.AnyEnemyInKeys(u.rangeKeys, u))
                {
                    opReadyAt = battle.time + Constants.AUTO_OP_COOLDOWN;
                    End("manual");
                }
            }
            if (pending && triggerAllies && rule != "SKILL_RANGE" && !AllyTriggerSatisfied())
            {
                End("withdrawn");
                AddCharge(1);
            }
            // 充能型技能「充能至上限自动开启」：层数攒满即释放一次（不看敌人；SP 只来自攻击，充满时必然刚交过手）。
            if (spec.autoAtMaxCharges && !active && !isTimed && maxCharges > 1
                && charges >= maxCharges - 1e-9 && !Flag(u, "silence") && !OpCooling())
            {
                if (Activate("DEFAULT", false)) Console.WriteLine($"[skill] auto@max {unit.defId} {id} t={battle.time:0.00}");
                return;
            }
            if (!ready || Flag(u, "silence")) return;
            if (active && isTimed) return;
            if (pending || OpCooling()) return;
            if (!isTimed && spec.attack == null && battle.time < nextCastAt - 1e-9) return;
            if (TICK_RULES.Contains(rule))
            {
                if (TickRuleSatisfied()) Activate(rule, false);
            }
            else if (rule != "TAKE_DAMAGE" && rule != "NEVER")
            {
                var prof = u.profile;
                if (prof != null && (prof.noAttack || (prof.noAttackUnlessSkill && !active)))
                {
                    if (DefaultCondition(null)) Activate("DEFAULT", false);
                }
                else if (triggerRanges.Count > 0 && !HealOn && ExtraTriggerSatisfied(false)) Activate("DEFAULT", false);
            }
        }

        /// <summary>MANUAL 技能的自动操作是否在冷却中。</summary>
        bool OpCooling() => manual && battle.time < opReadyAt - 1e-9;

        public bool opCooling => OpCooling();

        /// <summary>触发格在当前格/朝向下的绝对格键（带缓存）。</summary>
        List<int> TriggerKeys()
        {
            var u = unit;
            int tile = u.tileR * Constants.COLS + u.tileC;
            double ext = rule == "ACTIVE_RANGE" && !(spec.targeting != null && spec.targeting.noRangeExtend) ? u.s.baseRangeExtend : 0;
            if (_trigKeys == null || _trigTile != tile || _trigDir != u.dir || _trigExt != ext)
            {
                _trigKeys = Targeting.AbsoluteRangeKeys(triggerGrid, u.tileR, u.tileC, u.dir, ext);
                _trigSet = new HashSet<int>(_trigKeys);
                _trigTile = tile;
                _trigDir = u.dir;
                _trigExt = ext;
            }
            return _trigKeys;
        }

        // ---- 内容层读触发条件（op-tocka 等自选 kit 的「技能可开启时」） ----
        public bool TickRuleSatisfiedPublic() => TickRuleSatisfied();
        public bool AllyTriggerSatisfiedPublic() => AllyTriggerSatisfied();
        public bool DefaultConditionPublic() => DefaultCondition(null);
        public HashSet<int> TriggerKeySet() { TriggerKeys(); return new HashSet<int>(_trigSet); }

        /// <summary>trigger.allies：触发格上有可治疗、受损且 HP 比例 ≤ hpAtMost 的友军。</summary>
        bool AllyTriggerSatisfied()        {
            var b = battle;
            var u = unit;
            IEnumerable<int> keys;
            if (triggerGrid != null) { TriggerKeys(); keys = _trigSet; }
            else keys = u.baseRangeKeys ?? u.rangeKeys;
            double lim = triggerHpAtMost + 1e-9;
            return b.InjuredAlliesInKeys(keys, u, false).Any(a => a.hpRatio <= lim);
        }

        bool TickRuleSatisfied()
        {
            var b = battle;
            var u = unit;
            if (rule == "SP_FULL") return true;
            if (rule == "SEARCH") return DefaultCondition(null);
            if (rule == "CUSTOM_RANGE")
            {
                if (triggerGrid == null) return DefaultCondition(null);
                var keys = TriggerKeys();
                return b.EnemiesInKeys(keys, u, TRIGGER_PROFILE).Count > 0 || AllyTargetIn(_trigSet);
            }
            if (rule == "SKILL_RANGE")
            {
                if (triggerAllies) return AllyTriggerSatisfied();
                if (triggerGrid == null) return DefaultCondition(null);
                return b.AnyEnemyInKeys(TriggerKeys(), u) || AllyTargetIn(_trigSet);
            }
            if (rule == "ACTIVE_RANGE") return DefaultCondition(triggerGrid != null ? TriggerKeys() : null);
            if (rule == "GDGLOW_SKILL_2")
            {
                if (HealOn)
                    return b.InjuredAlliesInKeys(ALL_TILES, u, u.profile != null && u.profile.heal != null && u.profile.heal.elementHealRatio > 0).Count > 0;
                return b.Enemies.Any(e => Targeting.CanTargetEnemy(u, e, TRIGGER_PROFILE)) || AllyTargetIn(ALL_TILES);
            }
            return false;
        }

        /// <summary>DEFAULT 条件：初始范围内有敌人/待治疗友军（或登记友方目标），或被阻挡的敌人，或内容触发范围。</summary>
        bool DefaultCondition(IEnumerable<int> range = null)
        {
            var b = battle;
            var u = unit;
            if (b.RangeChanged(u)) b.RefreshRange(u);
            var keys = range ?? u.baseRangeKeys ?? u.rangeKeys;
            if (keys != null)
            {
                if (HealOn)
                {
                    bool elem = u.profile != null && u.profile.heal != null && u.profile.heal.elementHealRatio > 0;
                    if (b.InjuredAlliesInKeys(keys, u, elem).Count > 0) return true;
                    if (triggerEnemies && b.EnemiesInKeys(keys, u, TRIGGER_PROFILE).Count > 0) return true;
                }
                else if (b.EnemiesInKeys(keys, u, u.profile).Count > 0 || AllyTargetIn(keys)) return true;
            }
            if (!HealOn && u.profile != null && u.profile.fortress)
            {
                var here = new List<int> { u.tileR * Constants.COLS + u.tileC };
                if (b.EnemiesInKeys(here, u, u.profile).Count > 0 || AllyTargetIn(here)) return true;
            }
            if (!HealOn && u.blocking.Count > 0 && b.BlockedTargets(u, u.profile).Count > 0) return true;
            return !HealOn && triggerRanges.Count > 0 && ExtraTriggerSatisfied();
        }

        /// <summary>普通攻击/治疗前由攻击循环调用；返回技能是否触发。</summary>
        public bool OnAboutToAttack()
        {
            if (!ready || Flag(unit, "silence")) return false;
            if (active && isTimed) return false;
            if (rule == "TAKE_DAMAGE" || rule == "NEVER" || TICK_RULES.Contains(rule)) return false;
            if (pending || OpCooling()) return false;
            if (triggerAllies ? !AllyTriggerSatisfied() : !DefaultCondition(null)) return false;
            _beforeAttack = true;
            try { return Activate("DEFAULT", false); }
            finally { _beforeAttack = false; }
        }

        /// <summary>TAKE_DAMAGE 触发 + 受击回 SP。</summary>
        public void OnDamaged()
        {
            if (noSkill) return;
            if (spType == "hurt" && !(active && isTimed)) GainSp(1, "hurt");
            if (rule == "TAKE_DAMAGE" && ready && !pending && !(active && isTimed) && unit.canAct && !Flag(unit, "silence") && !OpCooling())
                Activate("TAKE_DAMAGE", false);
        }

        /// <summary>立即释放（消耗一层充能）。</summary>
        public bool Activate(string reason = "manual", bool free = false)
        {
            if (activateGuard != null && !activateGuard()) return false;
            if (noSkill || _kind == "passive") return false;
            if (!free && !ready) return false;
            if (active && isTimed) return false;
            var u = unit;
            if (!u.alive || !u.deployed) return false;
            if (!free)
            {
                bool wasFull = charges >= maxCharges;
                charges--;
                if (maxCharges == 1 || wasFull) sp = 0;
            }
            activations++;
            lastStart = battle.time;
            var b = battle;
            if (manual) opReadyAt = b.time + Constants.AUTO_OP_COOLDOWN;
            if (isTimed)
            {
                active = true;
                timeLeft = _kind == "duration" ? Math.Max(0.01, duration) : (_kind == "ammo" && duration > 0 ? duration : double.PositiveInfinity);
                ammoLeft = _kind == "ammo" ? Math.Max(1, ammo) : 0;
                ammoMax = ammoLeft;
                ApplyMods();
            }
            else
            {
                active = true;
                pending = spec.attack != null;
                if (spec.mods != null || spec.flags != null || spec.targeting != null) ApplyMods();
            }
            b.Ev(new List<object> { "skill", (double)u.id, 1.0 });
            u.skillAnimUntil = b.time + SKILL_ANIM_WINDOW;
            CallOnStart(reason);
            if (b.HasHook("skillStart"))
                b.Emit("skillStart", new Dictionary<string, object> { ["unit"] = u, ["skill"] = this, ["reason"] = reason });
            if (active && ammoLeft > ammoMax) ammoMax = ammoLeft;
            if (!isTimed && !pending)
            {
                End("instant");
                if (!active && spec.attack == null && !_beforeAttack && u.alive && u.s.interval > 0) nextCastAt = b.time + u.s.interval;
            }
            return true;
        }

        /// <summary>一次攻击/治疗后调用。noAmmo：本次不消耗弹药。</summary>
        public void OnAttackPerformed(List<Unit> targets, bool usedOverride, bool noAmmo = false)
        {
            if (noSkill) return;
            var b = battle;
            bool skillAttack = active && (isTimed || (usedOverride && pending));
            if (active && spec.onAttack != null)
            {
                var ctx = Ctx();
                ctx.targets = targets;
                ctx.noAmmo = noAmmo;
                b.Safe(() => spec.onAttack(ctx), "skill.onAttack", unit);
                noAmmo = ctx.noAmmo;
            }
            if (active && _kind == "ammo" && noAmmo)
            {
                // 不消耗弹药
            }
            else if (active && _kind == "ammo")
            {
                ammoLeft--;
                if (b.HasHook("ammoUsed"))
                    b.Emit("ammoUsed", new Dictionary<string, object> { ["unit"] = unit, ["left"] = ammoLeft, ["skill"] = this });
                if (ammoLeft <= 0) End("ammo");
            }
            else if (usedOverride && pending && !isTimed)
            {
                pending = false;
                End("instant");
            }
            if (spType == "attack" && !skillAttack && !(active && isTimed)) GainSp(1, "attack");
        }

        /// <summary>结束当前技能（onEnd 在移除 mods/范围之前跑）。</summary>
        public void End(string reason = "end")
        {
            if (!active || (_kind == "passive" && reason != "death")) return;
            var u = unit;
            var b = battle;
            active = false;
            pending = false;
            timeLeft = 0;
            ammoLeft = 0;
            ammoMax = 0;
            double n = activations;
            CallOnEnd(reason);
            if (active || activations != n) return;
            RemoveMods();
            if (b.HasHook("skillEnd"))
                b.Emit("skillEnd", new Dictionary<string, object> { ["unit"] = u, ["skill"] = this, ["reason"] = reason });
            if (_kind != "passive") b.Ev(new List<object> { "skill", (double)u.id, 0.0 });
        }

        /// <summary>下一次攻击使用的覆盖，或 null。</summary>
        public Dictionary<string, object> AttackOverride()
        {
            if (!active) return null;
            if (isTimed || _kind == "passive") return spec.attack;
            return pending ? spec.attack : null;
        }

        public TargetingSpec TargetingOverride()
        {
            if (!active || spec.targeting == null) return null;
            if (!isTimed && _kind != "passive" && !pending) return null;
            return spec.targeting;
        }

        // ---- 供内容使用 ----
        public void AddAmmo(double n)
        {
            if (!active || _kind != "ammo" || !Fin(n)) return;
            ammoLeft += n;
            if (ammoLeft > ammoMax) ammoMax = ammoLeft;
        }

        public void Extend(double seconds)
        {
            if (active && Fin(timeLeft) && Fin(seconds)) timeLeft += seconds;
        }

        public void AddCharge(double n = 1)
        {
            if (!Fin(n)) return;
            charges = Math.Max(0, Math.Min(maxCharges, charges + n));
            if (charges >= maxCharges) sp = spCost;
        }

        public void Stop() => End("stopped");
    }
}
