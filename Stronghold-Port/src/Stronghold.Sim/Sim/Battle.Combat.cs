// Stronghold.Sim / Battle.Combat.cs
//
// 逐行移植自原工程 server/sim/battle/combat.js：伤害 / 治疗 / 生命流失（damage.js 管线的受保护入口）、投射物、
// 强制攻击；同时把 Battle 接到 `IDamageBattle` 上（damage.js 的 Battle 面）。
//
// `addProjectile` 直接进 `projectiles`（server/sim/projectiles.js 的 ProjectileSystem 在 Projectiles.cs）；
// `forceAttack` 已接 IAiBattle（queries / deploy 那一面在 Battle.Lifecycle.cs 实现）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>loseHp 的选项。</summary>
    public sealed class LoseHpOpts
    {
        public Unit source;
        /// <summary>`credit`：击杀 / 伤害归属（缺省 = source）。0.4 的 物理流失 来源是被付与目标自身，归属是标记方。</summary>
        public Unit credit;
        public bool silent, sourceless, noHitLimit;
        public List<string> tags;
        public DamageInfo from;
        /// <summary>`type`：phys / arts 会按目标 DEF / RES 再减伤；true（缺省）是调用方已算好的量。</summary>
        public string type = "true";
    }

    public sealed partial class Battle : IDamageBattle, IMatchCombatBattleLike
    {
        /// <summary>`battle.errors`（MatchCombat._collectSimErrors 的读面）。</summary>
        List<Dictionary<string, object>> IMatchCombatBattleLike.Errors => errors;
        /// <summary>限伤覆盖（NaN = 用 BOSS_HIT_LIMIT）。</summary>
        public double bossHitLimit = double.NaN;
        public Stronghold.Sim.Rng rng = Stronghold.Sim.Rng.Create(1);

        // ---- IDamageBattle ----
        double IDamageBattle.time => time;
        string IDamageBattle.kind => kind;
        double IDamageBattle.bossHitLimit => bossHitLimit;
        Stronghold.Sim.Rng IDamageBattle.rng => rng;
        void IDamageBattle.Ev(params object[] tuple) => Ev(new List<object>(tuple));
        void IDamageBattle.RemoveBuffAt(Unit u, int i) => RemoveBuffAt(u, i);
        void IDamageBattle.ApplyStatus(Unit target, string key, StatusOpts opts) => ApplyStatus(target, key, opts);

        public void SkillsOnDamaged(Unit target)
        {
            if (target != null && target.side == "ally" && target.skill != null) target.skill.OnDamaged();
        }

        public double DealDamage(Unit source, Unit target, DamageInfo dmg)
        {
            try { return Damage.DealDamage(this, source, target, dmg); }
            catch (Exception e) { InternalError("dealDamage", e); return 0; }
        }

        public double Heal(Unit source, Unit target, double amount, HealOpts opts = null)
        {
            try { return Damage.Heal(this, source, target, amount, opts); }
            catch (Exception e) { InternalError("heal", e); return 0; }
        }

        /// <summary>无视 DEF/RES、闪避与护盾的生命流失（流失）；可能致死。</summary>
        public double LoseHp(Unit target, double amount, LoseHpOpts opts = null)
        {
            opts = opts ?? new LoseHpOpts();
            string lossType = opts.type ?? "true";
            if (lossType != "phys" && lossType != "arts" && lossType != "true")
                throw new ArgumentException("HP loss supports phys, arts or true", nameof(opts));
            if (target == null || !target.alive || !(amount > 0)) return 0;
            // 0.4：phys / arts 的流失按目标 DEF / RES 再减伤（含 5% 下限）；true 是调用方已算好的量。
            double lost = lossType == "phys" || lossType == "arts"
                ? Damage.MitigateIgn(amount, lossType, target.s, 0, 0, 0, 0, 0)
                : amount;
            if (!(lost > 0) || double.IsNaN(lost) || double.IsInfinity(lost)) return 0;
            // 限伤：传递给首领的一条流失也是一次命中
            if (!opts.noHitLimit && Damage.LeaderHitCancelled(this, target, lost)) return 0;
            var tags = new List<string> { "hpLoss" };
            void AddTags(IEnumerable<string> list)
            {
                if (list == null) return;
                foreach (var x in list) if (!tags.Contains(x)) tags.Add(x);
            }
            if (opts.from != null) AddTags(opts.from.tags);
            AddTags(opts.tags);
            var dmg = new DamageInfo
            {
                type = lossType, tags = tags, noSp = true, silent = opts.silent,
                sourceless = opts.sourceless || (opts.from != null && opts.from.sourceless),
            };
            return Damage.ApplyHpLoss(this, opts.source, target, lost, dmg, null, hpLoss: true, credit: opts.credit ?? opts.source);
        }

        public double ReduceElement(Unit target, double amount, string element = null)
            => Damage.ReduceElement(target, amount, element);

        public DamageInfo MakeDamage(Dictionary<string, object> d) => Damage.MakeDamageInfo(d);

        /// <summary>投射物系统（projectiles.js）。</summary>
        public ProjectileSystem projectiles;

        public Projectile AddProjectile(Projectile p) => projectiles.Add(p);

        public UnitProfile EffectiveProfile(Unit u) => Ai.EffectiveProfile(u);

        /// <summary>用当前 profile 立刻攻击一次（内容层“立即攻击” / 反击）。</summary>
        public bool ForceAttack(Unit u, List<Unit> targets = null, bool noAmmo = false)
        {
            if (u == null || !u.alive || u.profile == null) return false;
            var ai = (object)this as IAiBattle;
            if (ai == null) return false; // 等 Battle 实现 IAiBattle
            var prof = Ai.EffectiveProfile(u);
            var t = targets ?? Ai.AcquireTargets(ai, u, prof);
            if (t == null || t.Count == 0) return false;
            double n0 = u.stats.attacks;
            Ai.PerformAttack(ai, u, prof, t, noAmmo ? new AttackOpts { noAmmo = true } : null);
            return u.stats.attacks > n0;
        }
    }
}
