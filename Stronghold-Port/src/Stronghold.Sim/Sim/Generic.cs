// Stronghold.Sim / Generic.cs
//
// 逐行移植自原工程 server/sim/content/generic.js：没有手写 kit 的棋子（以及带技能的召唤物）用黑板 + 技能元数据推导出的
// 「通用 kit」。种类判定（passive / duration / ammo / toggle / instant / charges）、黑板键 → SkillSpec（数值加成、
// attack / targeting、命中附带状态 / 元素损伤 / 位移）、文本规则（停止攻击、反击、屏障、流失生命、召唤物部署费用……）、
// 无条件的属性天赋（genericTalents），以及反击伤害的逐单位 hook（installGeneric）。
//
// 结构差异：JS 的 `battle` 是具体对象；这里回调收到的 `SkillCtx.battle` 是 ISkillBattle，需要的那组能力由
// IContentBattle 声明（Battle 实现）。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    /// <summary>content 层（generic.js）需要、技能接口没有声明的那组 Battle 能力。</summary>
    public interface IContentBattle : ISkillBattle, ITargetingBattle
    {
        Rng rng { get; }
        double AddDp(object playerId, double n);
        void Fx(string kind, Dictionary<string, object> p = null);
        double Heal(Unit source, Unit target, double amount, HealOpts opts = null);
        double LoseHp(Unit target, double amount, LoseHpOpts opts = null);
        double DealDamage(Unit source, Unit target, DamageInfo dmg);
        bool ApplyStatus(Unit target, string key, StatusOpts opts = null);
        double Push(Unit e, double force, Dictionary<string, object> opts = null);
        double PullToFront(Unit e, Unit unit, double force);
        List<Unit> FoesInRadius(double x, double y, double r, bool centre = false);
        List<Unit> AlliesInRadius(double x, double y, double r, object ownerId = null, bool includeDevices = false);
    }

    /// <summary>generic.js spec.counter（「受到攻击时…造成…攻击力N%的X伤害」）。</summary>
    public sealed class GenericCounter
    {
        public double scale;
        public string stat;          // atk / def
        public string type;          // phys / arts / true
        public bool around, groundOnly;
        public double cooldown;
        public Action<IContentBattle, Unit, Unit, double> applyElement;
    }

    public static class Generic
    {
        static object Get(object o, string k) => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>generic.js 的 num：有限数字（或数字字符串），否则 null。</summary>
        public static double? Num(object v)
        {
            if (v is double d) return double.IsNaN(d) || double.IsInfinity(d) ? (double?)null : d;
            if (v is string s && s.Length > 0
                && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var r)
                && !double.IsNaN(r) && !double.IsInfinity(r)) return r;
            return null;
        }

        static double? N(Dictionary<string, object> bb, string k) => bb != null && bb.TryGetValue(k, out var v) ? Num(v) : null;

        /// <summary>普通键优先，其次 `attack@` / `skill@`（属性类）。</summary>
        static Func<string, double?> Getter(Dictionary<string, object> bb) => (k) =>
        {
            foreach (var key in new[] { k, "attack@" + k, "skill@" + k })
            {
                var v = N(bb, key);
                if (v != null) return v;
            }
            return null;
        };

        /// <summary>`attack@` 优先（逐次攻击的值），其次普通键 / `skill@`。</summary>
        static Func<string, double?> AttackGetter(Dictionary<string, object> bb) => (k) =>
        {
            foreach (var key in new[] { "attack@" + k, k, "skill@" + k })
            {
                var v = N(bb, key);
                if (v != null) return v;
            }
            return null;
        };

        static readonly Regex ENDLESS = new Regex("持续时间无限|无限持续", RegexOptions.Compiled);
        static readonly Regex STOP_ATTACK = new Regex("(^|[，；。,;])停止(主动)?攻击(敌人)?([，；。,;]|$)", RegexOptions.Compiled);
        static readonly Regex RX_COUNTER = new Regex("受到(敌人的)?攻击时", RegexOptions.Compiled);
        static readonly Regex RX_COUNTER_SELF = new Regex("该(角色|干员|单位)受到攻击时", RegexOptions.Compiled);
        static readonly Regex RX_DEPLOY_AFTER = new Regex("^部署后", RegexOptions.Compiled);
        static readonly Regex RX_SECONDS = new Regex(@"\d+(\.\d+)?秒内", RegexOptions.Compiled);
        static readonly Regex RX_PASSIVE_ARTS = new Regex("攻击[^。；]*(造成|变为|变成)[^。；]*法术伤害|伤害类型变为法术", RegexOptions.Compiled);
        static readonly Regex RX_START_BURST = new Regex("立即[^。]*造成", RegexOptions.Compiled);
        static readonly Regex RX_END_BURST = new Regex("技能结束时[^。]*造成[^。]*攻击力", RegexOptions.Compiled);
        static readonly Regex RX_EXTRA = new Regex(@"额外(造成|附带)[^。；]*?攻击力(\d+(\.\d+)?)%", RegexOptions.Compiled);
        static readonly Regex RX_ALLY_HEAL = new Regex("(恢复|治疗)[^。]*友(方|军)[^。]*生命", RegexOptions.Compiled);
        static readonly Regex RX_ALLY_HEAL_OTHERS = new Regex("其他友(方|军)", RegexOptions.Compiled);
        static readonly Regex RX_ALLY_HEAL_ALL = new Regex("所有友(方|军)", RegexOptions.Compiled);
        static readonly Regex RX_SELF_STUN_END = new Regex("结束后[^，。；]*晕眩", RegexOptions.Compiled);
        static readonly Regex RX_ELEMENT_ATTACH = new Regex("附带", RegexOptions.Compiled);
        static readonly Regex RX_ELEMENT_OF_DAMAGE = new Regex(@"伤害\d+(\.\d+)?%的[^。，；]{0,3}损伤", RegexOptions.Compiled);
        static readonly Regex RX_PULL = new Regex("拖拽", RegexOptions.Compiled);
        static readonly Regex RX_PUSH_WORD = new Regex("推开|击退", RegexOptions.Compiled);
        static readonly Regex RX_DIRECTIONAL = new Regex("攻击方向|朝部署方向|向前|身前方向", RegexOptions.Compiled);
        static readonly Regex RX_AURA = new Regex("攻击范围内[^。；]*敌人", RegexOptions.Compiled);
        static readonly Regex RX_DP = new Regex(@"获得\d+点部署费用", RegexOptions.Compiled);
        static readonly Regex RX_HP_LOSS = new Regex(@"立即流失\d+(\.\d+)?%(的)?当前生命", RegexOptions.Compiled);
        static readonly Regex RX_HEAL_TEXT = new Regex("(恢复|回复)[^。，]*生命", RegexOptions.Compiled);
        static readonly Regex RX_SHIELD = new Regex("屏障", RegexOptions.Compiled);
        static readonly Regex RX_SHIELD_HP = new Regex(@"生命(上限|值)?\d+(\.\d+)?%的屏障", RegexOptions.Compiled);
        static readonly Regex RX_DECAY = new Regex("衰减", RegexOptions.Compiled);
        static readonly Regex RX_COUNTER_AMOUNT = new Regex(@"受到(敌人的)?攻击时[^。]*?(攻击力|防御力)(\d+(\.\d+)?)%的(物理|法术|真实)伤害", RegexOptions.Compiled);
        static readonly Regex RX_COUNTER_AROUND = new Regex("受到(敌人的)?攻击时对周围", RegexOptions.Compiled);
        static readonly Regex RX_COUNTER_GROUND = new Regex("周围的地面敌人", RegexOptions.Compiled);
        static readonly Regex RX_CLAUSE = new Regex(@"^(攻击力|防御力|生命上限|攻击速度)\+(\d+(?:\.\d+)?)(%?)$", RegexOptions.Compiled);
        static readonly Regex RX_CLAUSE_SPLIT = new Regex("[，、,]", RegexOptions.Compiled);

        static readonly (string key, string status)[] STATUS_KEYS =
        {
            ("stun", "stun"), ("cold", "cold"), ("sleep", "sleep"), ("fear", "fear"),
            ("sluggish", "sluggish"), ("root", "bind"), ("unmovable", "bind"),
        };

        static readonly (Regex re, string el)[] ELEMENTS =
        {
            (new Regex("凋亡损伤", RegexOptions.Compiled), "apoptosis"),
            (new Regex("灼燃损伤", RegexOptions.Compiled), "burn"),
            (new Regex("神经损伤", RegexOptions.Compiled), "neural"),
        };

        /// <summary>从技能元数据判定种类。</summary>
        public static string Kind(Dictionary<string, object> sk, Dictionary<string, object> bb = null)
        {
            if (sk == null) return null;
            bb = bb ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var g = Getter(bb);
            if (Get(sk, "kind") is string kd && kd.Length > 0) return kd;
            if ((Get(sk, "skillType") as string) == "PASSIVE") return "passive";
            double spCost = SimData.Num(Get(sk, "spCost"), 0);
            string durType = Get(sk, "durationType") as string;
            double duration = SimData.Num(Get(sk, "duration"), 0);
            // 不耗 SP、没有持续时间 / 弹药 ⇒ 视为常驻（迷迭香的护盾召唤物这类）
            if (!(spCost > 0) && durType != "AMMO" && !(duration > 0)) return "passive";
            if (durType == "AMMO") return "ammo";
            if (duration > 0) return "duration";
            if (duration < 0)
            {
                if (g("trigger_time") != null || g("ammo") != null) return "ammo";
                if (ENDLESS.IsMatch(Convert.ToString(Get(sk, "description") ?? "", CultureInfo.InvariantCulture))) return "toggle";
            }
            return SimData.Num(Get(sk, "maxCharges"), 1) > 1 ? "charges" : "instant";
        }

        static string DmgTypeFromText(string text, string fallback)
        {
            if (text.Contains("法术伤害")) return "arts";
            if (text.Contains("物理伤害")) return "phys";
            if (text.Contains("真实伤害")) return "true";
            return fallback == "heal" || fallback == "none" || fallback == null ? "phys" : fallback;
        }

        /// <summary>单位攻击范围内的敌人，按索敌排序（至多 n 个）。</summary>
        static List<Unit> EnemiesInRange(IContentBattle battle, Unit unit, int n)
        {
            var list = battle.EnemiesInKeys(unit.rangeKeys, unit, new UnitProfile { canHitFly = true });
            Targeting.SortEnemyTargets(battle, unit, list, unit.profile?.priority ?? null);
            return n > 0 && list.Count > n ? list.GetRange(0, n) : list;
        }

        static Dictionary<string, object> ToObj(Dictionary<string, double> d)
        {
            var o = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in d) o[kv.Key] = kv.Value;
            return o;
        }

        /// <summary>从归一化技能 def + 黑板构建 SkillSpec。def（可选）= 归一化单位 def。</summary>
        public static SkillSpec SkillSpecOf(Dictionary<string, object> sk, Dictionary<string, object> bb = null,
            Dictionary<string, object> def = null)
        {
            if (sk == null) return null;
            bb = bb ?? Get(sk, "bb") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var g = Getter(bb);
            var ga = AttackGetter(bb);
            string kind = Kind(sk, bb);
            string desc = Convert.ToString(Get(sk, "description") ?? "", CultureInfo.InvariantCulture);
            // 「受到攻击时…造成…」的数值属于反击效果（干员自己的，或友方的：刺玫「该角色受到攻击时」）
            bool counterCtx = RX_COUNTER.IsMatch(desc);
            bool counterText = counterCtx && !RX_COUNTER_SELF.IsMatch(desc);

            // ---- 自身属性加成 / 目标减益
            var mods = new Dictionary<string, double>(StringComparer.Ordinal);
            var debuff = new Dictionary<string, double>(StringComparer.Ordinal);
            void Set(string k, double? v)
            {
                if (v != null && v != 0) mods[k] = (mods.TryGetValue(k, out var cur) ? cur : 0) + v.Value;
            }
            bool OnEnemies(string stat) => Regex.IsMatch(desc, "(敌人|目标|敌方)[^。；]*" + Regex.Escape(stat) + "-");
            void PctOrFlat(double? v, string pctKey, string flatKey, Dictionary<string, double> target)
            {
                if (v == null || v == 0) return;
                if (Math.Abs(v.Value) > 5) target[flatKey] = (target.TryGetValue(flatKey, out var f) ? f : 0) + v.Value;
                else target[pctKey] = (target.TryGetValue(pctKey, out var p) ? p : 0) + v.Value;
            }
            double? atk = g("atk");
            if (atk != null && atk < 0 && OnEnemies("攻击力")) PctOrFlat(atk, "atkPct", "atkFlat", debuff);
            else PctOrFlat(atk, "atkPct", "atkFlat", mods);
            double? defv = g("def");
            if (defv != null && defv < 0 && OnEnemies("防御力")) PctOrFlat(defv, "defPct", "defFlat", debuff);
            else PctOrFlat(defv, "defPct", "defFlat", mods);
            PctOrFlat(g("max_hp"), "hpPct", "hpFlat", mods);
            Set("aspd", g("attack_speed"));
            double? bat = g("base_attack_time");
            if (bat != null && bat != 0) mods["batPct"] = Math.Max(-0.9, bat.Value);
            double? mr = g("magic_resistance");
            if (mr != null && mr != 0)
            {
                var tgt = mr < 0 && OnEnemies("法术抗性") ? debuff : mods;
                if (Math.Abs(mr.Value) < 1)
                    tgt["resMul"] = (tgt.TryGetValue("resMul", out var rm) ? rm : 1) * Math.Max(0, 1 + mr.Value);
                else tgt["resFlat"] = (tgt.TryGetValue("resFlat", out var rf) ? rf : 0) + mr.Value;
            }
            double? ds = g("damage_scale");
            if (ds != null && ds > 0) mods["dmgDealtMul"] = ds.Value;
            Set("blockCnt", g("block_cnt"));
            Set("taunt", g("taunt_level"));
            double? dr = g("damage_resistance");
            if (dr != null && dr > 0 && dr < 1) mods["dmgTakenMul"] = 1 - dr.Value;
            // 负的回血键描述的是敌人（「受到的治疗和回复效果降低50%」）：永远不做自身流失
            double? hrs = g("hp_recovery_per_sec"), hrr = g("hp_recovery_per_sec_by_max_hp_ratio");
            if (hrs > 0) Set("hpRegen", hrs);
            if (hrr > 0) Set("hpRegenRatio", hrr);
            Set("spRecoveryFlat", g("sp_recovery_per_sec"));
            Set("resIgnoreFlat", g("magic_resist_penetrate_fixed"));
            Set("defIgnoreFlat", g("def_penetrate_fixed"));

            // 效果推导保留原 kind；部署窗口只改生命周期
            bool passive = kind == "passive";
            bool timed = kind == "duration" || kind == "ammo" || kind == "toggle";
            double skDur = SimData.Num(Get(sk, "duration"), 0);
            double? bbDur = N(bb, "duration");
            // 「部署后…在14秒内攻击力+65%」（宴）按每次部署的 duration 技能跑；部署后且 duration 来自技能本身（一击即退）同理
            double ownDuration = bbDur == null && skDur > 0 && RX_DEPLOY_AFTER.IsMatch(desc) ? skDur : 0;
            double passiveTimed = 0;
            if (passive && mods.Count > 0)
                passiveTimed = bbDur > 0 && RX_SECONDS.IsMatch(desc) ? bbDur.Value : ownDuration;
            if (passiveTimed > 0) kind = "duration";

            // ---- targeting / attack 覆盖（passive 不做：它们的倍率描述的是触发效果）
            var targeting = new TargetingSpec();
            bool hasTargeting = false;
            var attack = new Dictionary<string, object>(StringComparer.Ordinal);
            if (passiveTimed > 0 && RX_PASSIVE_ARTS.IsMatch(desc)) attack["dmgType"] = "arts";
            double? mt = ga("max_target");
            if (!passive && mt != null && mt > 0) { targeting.maxTargets = Math.Floor(mt.Value); hasTargeting = true; }
            double? ext = g("ability_range_forward_extend");
            if (!passive && ext != null && ext > 0) { targeting.rangeExtend = Math.Floor(ext.Value + 0.5); hasTargeting = true; }
            if (!passive && Get(sk, "rangeGrid") is List<object> rg && rg.Count > 0) { targeting.rangeGrid = rg; hasTargeting = true; }

            double? atkAt = N(bb, "attack@atk_scale");
            double? atkPlain = N(bb, "atk_scale") ?? N(bb, "skill@atk_scale");
            double? startBurst = timed && atkPlain != null && RX_START_BURST.IsMatch(desc) ? atkPlain : null;
            double? endBurst = timed && atkPlain != null && RX_END_BURST.IsMatch(desc) ? atkPlain : null;
            double? counterScale = counterText && atkPlain != null && atkAt == null ? atkPlain : null;
            // 「额外造成攻击力N%的…伤害」是在攻击之外的追加伤害（烛煌），不是攻击本身的倍率
            bool IsExtra(double? v)
            {
                if (v == null) return false;
                foreach (Match m in RX_EXTRA.Matches(desc))
                    if (Math.Abs(double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) - v.Value * 100) < 1e-6) return true;
                return false;
            }
            // 非医疗干员的「恢复…一名（其他）友方…生命」（古米 / 瑕光）：命中时治疗附近最需要治疗的友方
            bool healerUnit = def != null && ((Get(def, "dmgType") as string) == "heal" || (Get(def, "profession") as string) == "MEDIC");
            double? allyHealScale = ga("heal_scale");
            bool allyHeal = !passive && def != null && !healerUnit && allyHealScale > 0 && RX_ALLY_HEAL.IsMatch(desc);
            bool allyHealOthersOnly = RX_ALLY_HEAL_OTHERS.IsMatch(desc);
            bool allyHealAll = RX_ALLY_HEAL_ALL.IsMatch(desc); // 塞雷娅：治疗技能范围内所有受伤友方
            if (!passive)
            {
                double? aScale = IsExtra(atkAt) ? null : atkAt;
                if (aScale == null && atkAt == null && atkPlain != null && !counterCtx && !IsExtra(atkPlain)
                    && startBurst == null && endBurst == null) aScale = atkPlain;
                if (aScale != null && aScale > 0) attack["atkScale"] = aScale.Value;
                double? hs = ga("heal_scale");
                if (hs != null && hs > 0 && !allyHeal) attack["healScale"] = hs.Value;
                double? times = ga("times");
                if (times != null && times > 1) attack["hits"] = Math.Min(10, Math.Floor(times.Value));
                double? rr = N(bb, "attack@range_radius");
                if (rr != null && rr > 0 && rr < 5) attack["splashRadius"] = rr.Value;
                if (kind == "duration" && STOP_ATTACK.IsMatch(desc) && !desc.Contains("之后")) attack["noAttack"] = true;
            }

            // ---- 状态
            var hitStatuses = new List<(string key, double duration)>();
            var startStatuses = new List<(string key, double duration)>();
            double selfStunOnEnd = 0;
            if (!passive)
                foreach (var (key, status) in STATUS_KEYS)
                {
                    double? onAtk = N(bb, "attack@" + key);
                    double? plain = N(bb, key) ?? N(bb, "skill@" + key);
                    if (onAtk != null && onAtk > 0) hitStatuses.Add((status, onAtk.Value));
                    if (plain != null && plain > 0 && !(onAtk > 0 && plain == onAtk))
                    {
                        if (key == "stun" && RX_SELF_STUN_END.IsMatch(desc)) selfStunOnEnd = plain.Value;
                        else if (timed) startStatuses.Add((status, plain.Value));
                        else if (!(onAtk > 0)) hitStatuses.Add((status, plain.Value));
                    }
                }
            double? prob = g("prob");
            bool RollProb(IContentBattle battle)
                => !(prob != null && prob > 0 && prob < 1) || battle.rng.Chance(prob.Value);

            // ---- 命中 / 反击附带的元素损伤
            string elementEl = null;
            double elementRatio = 0;
            bool elementOfDamage = false;
            double? epr = g("ep_damage_ratio");
            if (epr != null && epr > 0 && RX_ELEMENT_ATTACH.IsMatch(desc) && !desc.Contains("其他友方"))
            {
                foreach (var (re, el) in ELEMENTS)
                    if (re.IsMatch(desc)) { elementEl = el; elementRatio = epr.Value; elementOfDamage = RX_ELEMENT_OF_DAMAGE.IsMatch(desc); break; }
            }
            void ApplyElement(IContentBattle battle, Unit unit, Unit target, double dealt)
            {
                if (elementEl == null || target == null || !target.alive) return;
                double amount = elementOfDamage ? (dealt) * elementRatio : unit.s.atk * elementRatio;
                if (amount > 0)
                    battle.DealDamage(unit, target, new DamageInfo
                    {
                        amount = amount, type = "element", element = elementEl,
                        tags = new List<string> { "skill" },
                    });
            }

            // ---- 位移
            double? forceRaw = g("force");
            bool hasForce = !passive && forceRaw != null;
            double force = forceRaw ?? 0;
            bool pull = RX_PULL.IsMatch(desc)
                || (!RX_PUSH_WORD.IsMatch(desc) && def != null && (Get(def, "subProf") as string) == "hookmaster");
            bool directional = !pull && (RX_DIRECTIONAL.IsMatch(desc) || (def != null && (Get(def, "subProf") as string) == "pusher"));
            bool effectPush = Constants.PUSH_EFFECT_SKILLS.Contains(Convert.ToString(Get(sk, "id") ?? "", CultureInfo.InvariantCulture));
            bool hitElement = elementEl != null && !counterText;

            void HealAlly(IContentBattle battle, Unit unit)
            {
                var injured = battle.InjuredAlliesInKeys(unit.rangeKeys, unit, false);
                if (allyHealAll)
                {
                    foreach (var a in injured)
                        if (!(allyHealOthersOnly && ReferenceEquals(a, unit)))
                            battle.Heal(unit, a, unit.s.atk * allyHealScale.Value);
                    return;
                }
                Unit best = null;
                foreach (var a in injured)
                    if (!(allyHealOthersOnly && ReferenceEquals(a, unit))) { best = a; break; }
                if (best == null)
                {
                    // JS 的过滤是 `!(a.s.flags.noHeal || a.profile?.noHeal)`（noHeal 为真才排除）
                    var cands = battle.AlliesInRadius(unit.x, unit.y, 1.5, null)
                        .Where(a => a.hp < a.s.maxHp && !(allyHealOthersOnly && ReferenceEquals(a, unit))
                                    && (ReferenceEquals(a, unit)
                                        || !((a.s.flags.TryGetValue("noHeal", out var nh2) && nh2)
                                             || (a.profile != null && a.profile.noHeal))))
                        .OrderBy(a => a.hpRatio)
                        .ToList();
                    best = cands.Count > 0 ? cands[0] : null;
                }
                if (best != null) battle.Heal(unit, best, unit.s.atk * allyHealScale.Value);
            }

            Func<SkillHitCtx, object> onHit = null;
            if (hitStatuses.Count > 0 || hasForce || hitElement || allyHeal)
                onHit = (ctx) =>
                {
                    var battle = (IContentBattle)ctx.battle;
                    if (allyHeal) HealAlly(battle, ctx.unit);
                    if (ctx.target == null || !ctx.target.alive) return null;
                    if (hitElement) ApplyElement(battle, ctx.unit, ctx.target, ctx.dealt);
                    if (hitStatuses.Count > 0 && RollProb(battle))
                        foreach (var st in hitStatuses)
                            battle.ApplyStatus(ctx.target, st.key, new StatusOpts { duration = st.duration, source = ctx.unit });
                    if (hasForce && ctx.target.alive && ctx.target.side == "enemy")
                    {
                        var u = ctx.unit;
                        if (pull) battle.PullToFront(ctx.target, u, force);
                        else battle.Push(ctx.target, force, new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["from"] = u,
                            ["dir"] = directional
                                ? new Dictionary<string, object>(StringComparer.Ordinal) { ["x"] = u.fwd.c, ["y"] = u.fwd.r }
                                : null,
                            ["effect"] = effectPush,
                        });
                    }
                    return null;
                };

            // 目标减益：timed 技能期间范围光环，否则命中时给 bb.duration（默认 5 s）
            bool hasDebuff = debuff.Count > 0 && !passive;
            string debuffKey = "generic:debuff:" + (Convert.ToString(Get(sk, "id") ?? "", CultureInfo.InvariantCulture) is string sid && sid.Length > 0 ? sid : "skill");
            bool aura = hasDebuff && timed && RX_AURA.IsMatch(desc);
            double debuffDur = timed ? 5 : (bbDur > 0 ? bbDur.Value : 5);
            var onHitFinal = onHit;
            if (hasDebuff && !aura)
            {
                var baseHit = onHit;
                var debuffMods = ToObj(debuff);
                onHitFinal = (ctx) =>
                {
                    baseHit?.Invoke(ctx);
                    var battle = (IContentBattle)ctx.battle;
                    if (ctx.target != null && ctx.target.alive)
                        battle.AddBuff(ctx.target, new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["key"] = debuffKey, ["duration"] = debuffDur, ["mods"] = debuffMods,
                            ["refresh"] = "extend", ["source"] = ctx.unit,
                        });
                    return null;
                };
            }
            if (onHitFinal != null) attack["onHit"] = onHitFinal;

            double? ammo = null;
            if (kind == "ammo") ammo = Math.Max(1, Math.Floor(g("trigger_time") ?? g("ammo") ?? g("cnt") ?? 8.0));

            var spec = new SkillSpec
            {
                id = Convert.ToString(Get(sk, "id") ?? "", CultureInfo.InvariantCulture),
                name = Convert.ToString(Get(sk, "name") ?? "", CultureInfo.InvariantCulture),
                kind = kind,
                duration = kind == "duration" ? (passiveTimed > 0 ? passiveTimed : skDur)
                    : (kind == "ammo" && skDur > 0 ? skDur : (object)null),
                ammo = ammo,
            };

            if (passiveTimed > 0)
            {
                spec.activateOnDeploy = true;
                spec.spCost = 0.0;
                spec.spType = "none";
                spec.trigger = "NEVER";
            }
            if (mods.Count > 0) spec.mods = ToObj(mods);
            if (hasTargeting) spec.targeting = targeting;
            // instant/charges 在下一次攻击生效：有 mods/targeting 但没有显式 attack 时也要有一个空的
            if (attack.Count == 0 && (kind == "instant" || kind == "charges")
                && (spec.mods != null || spec.targeting != null)) spec.attack = new Dictionary<string, object>(StringComparer.Ordinal);
            if (attack.Count > 0) spec.attack = attack;

            // ---- 部署费用：「立即获得N点部署费用」（冲锋号令 `cost`）—— 施放时我方获得
            double? dpGain = !passive && RX_DP.IsMatch(desc) ? g("cost") : null;
            bool gainsDp = dpGain != null && dpGain > 0;
            // 没有别的效果 AUTO 技能在 SP 满时立即发动（德克萨斯 kit 的 冲锋号令·γ型 就这么做）
            if (gainsDp && (Get(sk, "skillType") as string) == "AUTO" && spec.mods == null && spec.targeting == null && spec.attack == null)
                spec.trigger = "SP_FULL";

            // ---- 开始 / 结束效果
            var starts = new List<Action<SkillCtx>>();
            var ends = new List<Action<SkillCtx>>();
            if (gainsDp)
                starts.Add(ctx =>
                {
                    var battle = (IContentBattle)ctx.battle;
                    battle.AddDp(ctx.unit.ownerId, dpGain.Value);
                    battle.Fx("dp", new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["x"] = ctx.unit.x, ["y"] = ctx.unit.y, ["n"] = dpGain.Value, ["id"] = (double)ctx.unit.id,
                    });
                });
            double? hr = g("hp_ratio");
            if (hr != null && hr > 0 && hr <= 1 && RX_HP_LOSS.IsMatch(desc))
                starts.Add(ctx =>
                {
                    var battle = (IContentBattle)ctx.battle;
                    double loss = ctx.unit.hp * hr.Value;
                    if (loss > 0 && ctx.unit.hp - loss >= 1) battle.LoseHp(ctx.unit, loss, new LoseHpOpts { source = ctx.unit });
                });
            else if (hr != null && hr > 0 && hr <= 1 && RX_HEAL_TEXT.IsMatch(desc) && !desc.Contains("流失"))
                starts.Add(ctx => ((IContentBattle)ctx.battle).Heal(ctx.unit, ctx.unit, ctx.unit.s.maxHp * hr.Value, new HealOpts { self = true }));
            double? shieldRatio = RX_SHIELD.IsMatch(desc)
                ? (g("shield_max_hp_ratio") ?? (RX_SHIELD_HP.IsMatch(desc) ? hr : null))
                : null;
            if (shieldRatio != null && shieldRatio > 0)
            {
                double dur = g("shield_max_duration") ?? bbDur ?? (skDur > 0 ? skDur : 0);
                bool decays = RX_DECAY.IsMatch(desc) && dur > 0;
                double ratio = shieldRatio.Value;
                starts.Add(ctx =>
                {
                    var battle = (IContentBattle)ctx.battle;
                    double total = ctx.unit.s.maxHp * ratio;
                    battle.AddBuff(ctx.unit, new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["key"] = "generic:shield:" + (Convert.ToString(Get(sk, "id") ?? "", CultureInfo.InvariantCulture) is string sid2 && sid2.Length > 0 ? sid2 : "skill"),
                        ["shield"] = total,
                        ["duration"] = dur > 0 ? dur : double.PositiveInfinity,
                        ["visible"] = true,
                        ["interval"] = decays ? 0.5 : 0,
                        ["onTick"] = decays
                            ? (BuffHook)((buff, _, u) =>
                            {
                                buff.shield = Math.Max(0, buff.shield - total * 0.5 / dur);
                                u.MarkDirty();
                            })
                            : null,
                    });
                });
            }
            void Burst(SkillCtx ctx, double scale)
            {
                var battle = (IContentBattle)ctx.battle;
                var unit = ctx.unit;
                string type = DmgTypeFromText(desc, unit.profile?.dmgType ?? "phys");
                foreach (var e in EnemiesInRange(battle, unit, 0))
                {
                    double dealt = battle.DealDamage(unit, e, new DamageInfo
                    {
                        amount = unit.s.atk * scale, type = type, isSkill = true,
                        tags = new List<string> { "skill", "burst" },
                    });
                    ApplyElement(battle, unit, e, dealt);
                }
            }
            if (startBurst != null && startBurst > 0) starts.Add(ctx => Burst(ctx, startBurst.Value));
            if (startStatuses.Count > 0)
            {
                int nmax = mt != null && mt > 0 ? (int)Math.Floor(mt.Value) : 0;
                starts.Add(ctx =>
                {
                    var battle = (IContentBattle)ctx.battle;
                    foreach (var e in EnemiesInRange(battle, ctx.unit, nmax))
                        foreach (var st in startStatuses)
                            battle.ApplyStatus(e, st.key, new StatusOpts { duration = st.duration, source = ctx.unit });
                });
            }
            if (endBurst != null && endBurst > 0)
            {
                double sc = endBurst.Value;
                ends.Add(ctx =>
                {
                    if (ctx.reason != "death" && ctx.unit.alive) Burst(ctx, sc);
                });
            }
            if (selfStunOnEnd > 0)
            {
                double stun = selfStunOnEnd;
                ends.Add(ctx =>
                {
                    if (ctx.reason != "death" && ctx.unit.alive)
                        ((IContentBattle)ctx.battle).ApplyStatus(ctx.unit, "stun", new StatusOpts { duration = stun, source = ctx.unit });
                });
            }
            if (starts.Count > 0) spec.onStart = ctx => { foreach (var f in starts) f(ctx); return null; };
            if (ends.Count > 0) spec.onEnd = ctx => { foreach (var f in ends) f(ctx); return null; };
            if (aura)
            {
                var auraMods = ToObj(debuff);
                spec.onTick = ctx =>
                {
                    var battle = (IContentBattle)ctx.battle;
                    foreach (var e in battle.EnemiesInKeys(ctx.unit.rangeKeys, ctx.unit, new UnitProfile { canHitFly = true }))
                        battle.AddBuff(e, new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["key"] = debuffKey, ["duration"] = 0.5, ["mods"] = auraMods,
                            ["refresh"] = "extend", ["source"] = ctx.unit,
                        });
                    return null;
                };
            }

            // ---- 技能期间的反弹伤害（「受到攻击时对目标造成…攻击力/防御力N%的X伤害」）
            if (counterText && (counterScale != null || elementEl != null))
            {
                var m = RX_COUNTER_AMOUNT.Match(desc);
                var counter = new GenericCounter
                {
                    scale = counterScale ?? 0,
                    stat = m.Success && m.Groups[2].Value == "防御力" ? "def" : "atk",
                    type = m.Success ? DmgTypeFromText(m.Groups[5].Value + "伤害", "phys") : "phys",
                    around = RX_COUNTER_AROUND.IsMatch(desc),
                    groundOnly = RX_COUNTER_GROUND.IsMatch(desc),
                    cooldown = SimData.Num(Get(bb, "aoe_cd"), 0),
                    applyElement = elementEl != null ? (Action<IContentBattle, Unit, Unit, double>)ApplyElement : null,
                };
                spec.counter = counter;
            }
            return spec;
        }

        /// <summary>通用 spec 的逐单位 hook（反弹伤害）。</summary>
        public static Action<Battle, Unit> InstallGeneric(SkillSpec spec)
        {
            var c = spec?.counter;
            if (c == null) return null;
            return (battle, unit) =>
            {
                double readyAt = double.NegativeInfinity;
                battle.On("damaged", (ctxObj, _) =>
                {
                    if (!(ctxObj is DamagedCtx ctx)) return;
                    if (!ReferenceEquals(ctx.target, unit) || !unit.alive || unit.skill == null || !unit.skill.active) return;
                    if (battle.time < readyAt) return;
                    var src = ctx.source;
                    if (src == null || src.side != "enemy" || ctx.dmg == null || !ctx.dmg.isAttack) return;
                    readyAt = battle.time + c.cooldown;
                    double amount = (c.stat == "def" ? unit.s.def : unit.s.atk) * c.scale;
                    var victims = c.around
                        ? battle.FoesInRadius(unit.x, unit.y, 1.5).Where(e => !(c.groundOnly && e.isFlying)).ToList()
                        : (src.alive ? new List<Unit> { src } : new List<Unit>());
                    foreach (var e in victims)
                    {
                        double dealt = amount > 0
                            ? battle.DealDamage(unit, e, new DamageInfo
                            {
                                amount = amount, type = c.type, canDodge = false, isSkill = true,
                                tags = new List<string> { "counter" },
                            })
                            : 0;
                        c.applyElement?.Invoke(battle, unit, e, dealt);
                    }
                }, 0, unit);
            };
        }

        /// <summary>属性天赋能精确应用的那几项：文本里的属性名 → [黑板键, "+N%" 的 mod, "+N" 的 mod]。</summary>
        static readonly Dictionary<string, (string key, string pctMod, string flatMod)> TALENT_STATS =
            new Dictionary<string, (string, string, string)>(StringComparer.Ordinal)
            {
                ["攻击力"] = ("atk", "atkPct", "atkFlat"),
                ["防御力"] = ("def", "defPct", "defFlat"),
                ["生命上限"] = ("max_hp", "hpPct", "hpFlat"),
                ["攻击速度"] = ("attack_speed", null, "aspd"),
            };

        /// <summary>无条件属性天赋的 mods（文本只有属性子句且数值与黑板一致）；否则 null。</summary>
        public static Dictionary<string, double> StatTalentMods(Dictionary<string, object> t)
        {
            string text = Convert.ToString(Get(t, "description") ?? Get(t, "desc") ?? "", CultureInfo.InvariantCulture).Trim();
            var bb = Get(t, "bb") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            if (text.Length == 0) return null;
            var mods = new Dictionary<string, double>(StringComparer.Ordinal);
            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (var rawPart in RX_CLAUSE_SPLIT.Split(text))
            {
                var m = RX_CLAUSE.Match(rawPart.Trim());
                if (!m.Success) return null;
                if (!TALENT_STATS.TryGetValue(m.Groups[1].Value, out var stat)) return null;
                double? v = N(bb, stat.key);
                bool pct = m.Groups[3].Value == "%";
                string mod = pct ? stat.pctMod : stat.flatMod;
                if (v == null || mod == null || used.Contains(stat.key)) return null;
                if (Math.Abs((pct ? v.Value * 100 : v.Value) - double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)) > 1e-6)
                    return null;
                mods[mod] = v.Value;
                used.Add(stat.key);
            }
            foreach (var kv in bb)
                if (!used.Contains(kv.Key) && Num(kv.Value) != 0) return null;
            return mods.Count > 0 ? mods : null;
        }

        /// <summary>通用 kit 能精确应用的天赋（没有自己 kit 的补位干员）。</summary>
        public static List<object> Talents(Dictionary<string, object> def)
        {
            var outp = new List<object>();
            var talents = Get(def, "talents") as List<object>;
            if (talents == null) return outp;
            for (int i = 0; i < talents.Count; i++)
            {
                var mods = StatTalentMods(talents[i] as Dictionary<string, object>);
                if (mods == null) continue;
                string key = "talent:generic:" + i.ToString(CultureInfo.InvariantCulture);
                var modsObj = ToObj(mods);
                var rec = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["install"] = (Action<Battle, Unit>)((battle, unit) =>
                        battle.AddBuff(unit, new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["key"] = key, ["mods"] = modsObj, ["persist"] = true, ["allowDead"] = true,
                            ["tags"] = new List<object> { "talent" },
                        })),
                };
                outp.Add(rec);
            }
            return outp;
        }

        /// <summary>通用 kit：(bb, chess, def?) → Kit。</summary>
        public static Dictionary<string, object> Kit(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def = null)
        {
            var sk = Get(def, "skill") as Dictionary<string, object> ?? SimData.NormalizeSkill(chess);
            if (sk == null)
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["skill"] = null, ["talents"] = new List<object>(), ["generic"] = true,
                };
            var effBb = bb != null && bb.Count > 0 ? bb : Get(sk, "bb") as Dictionary<string, object>;
            var spec = SkillSpecOf(sk, effBb, def);
            var kit = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["skill"] = spec, ["talents"] = new List<object>(), ["generic"] = true,
            };
            var inst = InstallGeneric(spec);
            if (inst != null) kit["install"] = inst;
            return kit;
        }
    }

    public sealed partial class Battle
    {
        Stronghold.Sim.Rng IContentBattle.rng => rng;
        double ITargetingBattle.RemainingDistance(Unit e) => Ai.RemainingDistance(this, e);
    }
}
