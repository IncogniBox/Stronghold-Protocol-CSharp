// Stronghold.Sim / Content/StardustBonds/AveMujicaBond.cs
//
// 颂乐人偶（aveMujica）战斗侧（对齐工坊包 ave-mujica 的完整实现）：
//   4 人：成员攻击无视 10% 防御力与法术抗性。
//   5 人：盟约的所有效果翻倍。
//   祐天寺若麦/Amoris：成员攻击力 +(10+0.05×层数)%（非成员按祥子分享比例获得）；自身天赋「毋畏爱意」再给成员 +8%
//   八幡海铃/Timoris：成员攻击时 (10+0.04×层数)% 概率使目标停顿 0.5 秒；成员对停顿/恐惧目标伤害 ×(1+dmg_up)
//      （她自身天赋「应召而至」的 21%/3 秒停顿单独结算，与盟约停顿并存）
//   若叶睦/Mortis：成员攻击额外造成 (10+0.03×层数)% 攻击力的凋亡损伤；在场时成员生命上限 +max_hp
//   丰川祥子/Oblivionis：非成员获得 Amoris/Timoris/Mortis 的效果；复合攻击范围；范围内干员攻速 +12
//   三角初华/Doloris：治疗颂乐人偶成员时累积 Fever；范围内成员攻击附带 bonus_scale×攻击力 法术伤害
//   丰川祥子「颂乐音符」：普攻/技能攻击以音符结算（按攻击间隔持续演奏，无目标也照奏），场上每个音符提供 def_pen/res_pen，至多 max_stack 层
//   Fever：共享 450，满后挂起，等任意成员下一次开技能才触发 20 秒；期间成员无视技力持续开技能（切换类除外），结束后强制结束。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    static class AveMujicaBond
    {
        const string TAG = "bond:avemujica";
        const string KEY_ATK = "bond:aveMujica:atk";
        const string KEY_HP = "bond:aveMujica:hp";
        const string KEY_IGNORE = "bond:aveMujica:ignore";
        const string KEY_ASPD = "bond:aveMujica:aspd";

        public const string AMORIS = "char_4185_amoris";
        public const string TIMORIS = "char_4186_tmoris";
        public const string MORTIS = "char_4183_mortis";
        public const string OBLVNS = "char_4182_oblvns";
        public const string DOLRIS = "char_4184_dolris";

        static object G(object o, string k) => KitShared.Get(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);
        static string Str(object v) => v == null ? null : Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);

        public static void Install(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members)
        {
            if (b == null || members == null || members.Count == 0) return;
            var all = members.Where(u => u != null && u.kind == "op").ToList();
            if (all.Count == 0) return;
            var set = new HashSet<Unit>(all);

            string CharOf(Unit u) => Str(G(u.def, "charId"));
            bool Has(string charId) => all.Any(u => CharOf(u) == charId);
            Unit FieldRole(string charId) => all.FirstOrDefault(u => CharOf(u) == charId && ContentSupport.OnField(u));
            double Layers() => ContentSupport.BondLayers(b, pid, StardustBonds.AVEMUJICA);
            double Mult() => ContentSupport.BondTier(b, pid, StardustBonds.AVEMUJICA) >= 5 ? 2 : 1;
            double Share() => (Num(G(bb, "oblivionis_share_base"), 0.10)
                + Num(G(bb, "oblivionis_share_per_stack"), 0.0001) * Layers()) * Mult();

            var fever = new AveMujicaFever(b, pid, bb, all, set);
            var notes = new AveMujicaNotes(b, pid, all, set, fever);
            fever.Install();

            // ---- 团队 buff：Amoris 攻击 / Mortis 生命 / 祥子复合范围 + 攻速 ----
            void ApplyTeam()
            {
                double L = Layers(), mult = Mult();
                double amorisPct = (Num(G(bb, "amoris_atk_base"), 0.10)
                    + Num(G(bb, "amoris_atk_per_stack"), 0.0005) * L) * mult;
                var amoris = FieldRole(AMORIS);
                // 若麦「毋畏爱意」后半：在场时 Ave Mujica 成员攻击力 +bb.atk（当前天赋是 8%）。
                double amorisTalentAtk = amoris != null ? AveMujicaData.TalentNum(amoris, "毋畏爱意", "atk") : 0;
                var ob = FieldRole(OBLVNS);
                double share = ob != null ? Share() : 0;
                foreach (var u in ContentSupport.PlayerOps(b, pid))
                {
                    if (u == null || u.kind != "op") continue;
                    bool mine = set.Contains(u);
                    double atk = amoris == null ? 0 : (mine ? amorisPct : (share > 0 ? amorisPct * share : 0));
                    if (mine) atk += amorisTalentAtk;
                    if (atk > 0) ContentSupport.PassiveBuff(b, u, KEY_ATK, ContentSupport.DirectMods(atk: atk));
                    else b.RemoveBuff(u, KEY_ATK);
                }

                if (ContentSupport.BondTier(b, pid, StardustBonds.AVEMUJICA) >= 4)
                {
                    double defIgn = Num(G(bb, "def_ignore"), 0.10) * mult;
                    // 防御与法抗分别读数据（缺 res_ignore 时沿用 def_ignore，兼容只有一条的旧数据）。
                    double resIgn = Num(G(bb, "res_ignore"), Num(G(bb, "def_ignore"), 0.10)) * mult;
                    foreach (var u in set)
                        ContentSupport.PassiveBuff(b, u, KEY_IGNORE,
                            ContentSupport.DirectMods(extra: M("defIgnorePct", defIgn, "resIgnorePct", resIgn)));
                }
                else
                {
                    foreach (var u in set) b.RemoveBuff(u, KEY_IGNORE);
                }

                var mortis = FieldRole(MORTIS);
                double hp = mortis != null ? AveMujicaData.TalentNum(mortis, "毋畏死亡", "max_hp") : 0;
                foreach (var u in set)
                {
                    if (hp > 0) ContentSupport.PassiveBuff(b, u, KEY_HP, ContentSupport.DirectMods(hp: hp));
                    else b.RemoveBuff(u, KEY_HP);
                }

                if (ob != null && ob.baseRangeKeys != null && ob.baseRangeKeys.Count > 0)
                {
                    var baseSet = new HashSet<int>(ob.baseRangeKeys);
                    var extra = new HashSet<int>();
                    foreach (var m in set)
                    {
                        if (ReferenceEquals(m, ob) || !ContentSupport.OnField(m)) continue;
                        var keys = m.baseRangeKeys;
                        if (keys == null || keys.Count == 0) continue;
                        bool overlap = false;
                        for (int i = 0; i < keys.Count && !overlap; i++) overlap = baseSet.Contains(keys[i]);
                        if (overlap) foreach (var k in keys) extra.Add(k);
                    }
                    b.SetExtraRange(ob, extra.Count > 0 ? extra : null);
                    // 详情卡的攻击范围取自 liveRangeGrid（`unitStatsEntry.range`），而 BuildRange 故意不含
                    // extraRangeKeys —— 所以像工坊实现那样，把「延伸后的实际范围」按当前朝向反算回相对网格写回去。
                    // 纯展示字段（战斗结算走 rangeKeySet），祥子的 kit 也不读它。
                    if (ob.rangeKeys != null && ob.rangeKeys.Count > 0)
                    {
                        var seenGrid = new HashSet<string>();
                        var grid = new List<object>();
                        foreach (var k in ob.rangeKeys)
                        {
                            int r = k / Constants.COLS, c = k % Constants.COLS;
                            var loc = Dir.ToLocal(r - ob.tileR, c - ob.tileC, ob.dir);
                            if (!seenGrid.Add(loc.r + "," + loc.c)) continue;
                            grid.Add(new List<object> { (double)loc.r, (double)loc.c });
                        }
                        if (grid.Count > 0) ob.liveRangeGrid = grid;
                    }
                    foreach (var u in ContentSupport.PlayerOps(b, pid))
                    {
                        if (u == null || u.kind != "op") continue;
                        // 参考实现只给**在场**干员加攻速（allOps 带 fieldOnly）；撤退/阵亡者不享受。
                        if (ContentSupport.OnField(u) && ContentSupport.InRange(ob, u))
                            ContentSupport.PassiveBuff(b, u, KEY_ASPD, M("aspd", 12.0));
                        else b.RemoveBuff(u, KEY_ASPD);
                    }
                }
                else
                {
                    var obAll = all.FirstOrDefault(u => CharOf(u) == OBLVNS);
                    if (obAll != null) b.SetExtraRange(obAll, null);
                    foreach (var u in ContentSupport.PlayerOps(b, pid)) b.RemoveBuff(u, KEY_ASPD);
                }
            }

            ApplyTeam();
            BondsCore.OnLayers(b, pid, StardustBonds.AVEMUJICA, ApplyTeam);
            b.On("deploy", (c, _) =>
            {
                if (G(c, "unit") is Unit x && Equals(x.ownerId, pid)) ApplyTeam();
            });
            b.On("death", (c, _) =>
            {
                if (G(c, "unit") is Unit x && Equals(x.ownerId, pid)) ApplyTeam();
            });
            b.On("battleStart", (_, __) => ApplyTeam());
            b.Every(0.5, (_, __) => ApplyTeam());

            // ---- 攻击命中：Timoris 停顿 / Mortis 凋亡 / Doloris 附伤 / Fever +2 ----
            b.On("hit", (ctx, _) =>
            {
                var hc = ctx as HitCtx;
                if (hc?.source == null || hc.target == null || hc.dmg == null) return;
                var u = hc.source;
                if (hc.target.side != "enemy" || !hc.target.alive) return;
                if (hc.dmg.cancel || !hc.dmg.isAttack) return;
                if (HasTag(hc.dmg, TAG)) return;

                bool mine = set.Contains(u);
                var ob = FieldRole(OBLVNS);
                double share = mine ? 1 : (ob != null ? Share() : 0);
                if (!(share > 0)) return;
                double L = Layers(), mult = Mult();

                var timoris = FieldRole(TIMORIS);
                if (timoris != null)
                {
                    double p = (Num(G(bb, "timoris_prob_base"), 0.10)
                        + Num(G(bb, "timoris_prob_per_stack"), 0.0004) * L) * mult * share;
                    if (p > 0 && b.rng.Chance(Math.Min(1, p)))
                    {
                        // 官方：盟约这段停顿算在海铃名下（她的「毋畏恐惧」只在自身造成的恐惧/停顿时 +2）。
                        b.ApplyStatus(hc.target, "sluggish", new StatusOpts
                        {
                            duration = Num(G(bb, "timoris_stun"), 0.5), source = timoris,
                        });
                    }
                }

                var mortis = FieldRole(MORTIS);
                if (mortis != null)
                {
                    double scale = (Num(G(bb, "mortis_apoptosis_base"), 0.10)
                        + Num(G(bb, "mortis_apoptosis_per_stack"), 0.0003) * L) * mult * share;
                    if (scale > 0)
                        b.DealDamage(u, hc.target, b.MakeDamage(M(
                            "amount", u.s.atk * scale,
                            "type", "element", "element", "apoptosis",
                            "canDodge", false, "tags", KitShared.Tags(TAG))));
                }

                var doloris = FieldRole(DOLRIS);
                if (mine && doloris != null && ContentSupport.InRange(doloris, u))
                {
                    double bs = AveMujicaData.TalentNum(doloris, "毋畏悲伤", "bonus_scale");
                    if (bs > 0)
                        b.DealDamage(u, hc.target, b.MakeDamage(M(
                            "amount", doloris.s.atk * bs, "type", "arts",
                            "canDodge", false, "tags", KitShared.Tags(TAG))));
                }

                fever.Gain(2); // 成员每次普通攻击造成伤害 +2
            });

            // ---- 海铃：成员对停顿/恐惧目标伤害 ×(1+dmg_up) ----
            b.On("hit", (ctx, _) =>
            {
                var hc = ctx as HitCtx;
                if (hc?.source == null || hc.target == null || hc.dmg == null) return;
                if (hc.target.side != "enemy" || !set.Contains(hc.source)) return;
                if (!(hc.dmg.mul > 0)) return;
                bool debuffed = hc.target.FindBuff("sluggish") != null || hc.target.FindBuff("fear") != null;
                if (!debuffed) return;
                var timoris = FieldRole(TIMORIS);
                double up = timoris != null ? AveMujicaData.TalentNum(timoris, "毋畏恐惧", "dmg_up") : 0;
                if (up > 0) hc.dmg.mul *= 1 + up;
            });

            // ---- 祥子：造成任意伤害 Fever +3 ----
            var obUnit = all.FirstOrDefault(u => CharOf(u) == OBLVNS);
            if (obUnit != null)
            {
                double n = AveMujicaData.TalentNum(obUnit, "毋畏遗忘", "fever");
                if (n > 0)
                {
                    b.On("hit", (ctx, _) =>
                    {
                        var hc = ctx as HitCtx;
                        if (hc?.source == null || hc.target == null || hc.dmg == null) return;
                        if (!ReferenceEquals(hc.source, obUnit) || !ContentSupport.OnField(obUnit)) return;
                        if (hc.target.side != "enemy" || hc.dmg.cancel) return;
                        if (HasTag(hc.dmg, TAG)) return;
                        fever.Gain(n);
                    });
                }
            }

            // ---- 海铃「应召而至」：她造成的伤害 21% 概率让目标停顿 3 秒（与上面盟约的统一停顿并存） ----
            var tmUnit = all.FirstOrDefault(u => CharOf(u) == TIMORIS);
            if (tmUnit != null)
            {
                double tp = AveMujicaData.TalentNum(tmUnit, "应召而至", "prob");
                double td = AveMujicaData.TalentNum(tmUnit, "应召而至", "sluggish_dur", 3);
                if (tp > 0 && td > 0)
                {
                    // S2「无人生还」的持续伤害（tag am:timoris）每秒命中范围内所有敌人；
                    // 业主 2026-12-05：每个敌人**各自独立**判定，且每个敌人每秒最多判定 1 次。
                    var lastS2Judge = new Dictionary<int, double>();
                    b.On("hit", (ctx, _) =>
                    {
                        var hc = ctx as HitCtx;
                        if (hc?.source == null || hc.target == null || hc.dmg == null) return;
                        if (!ReferenceEquals(hc.source, tmUnit) || !ContentSupport.OnField(tmUnit)) return;
                        if (hc.target.side != "enemy" || !hc.target.alive || hc.dmg.cancel) return;
                        if (!(hc.dmg.mul > 0) || HasTag(hc.dmg, TAG)) return;
                        if (HasTag(hc.dmg, "am:timoris"))
                        {
                            if (lastS2Judge.TryGetValue(hc.target.id, out var lt) && b.time - lt < 1.0 - 1e-9) return;
                            lastS2Judge[hc.target.id] = b.time;
                        }
                        double p = tp;
                        // 官方：S2「无存之所」期间停顿概率 ×talent_scale（满级 2.2）。
                        if (tmUnit.skill != null && tmUnit.skill.active && tmUnit.skill.id == "skchr_tmoris_2")
                        {
                            var rawDef = G(tmUnit.def, "raw") as Dictionary<string, object> ?? tmUnit.def;
                            double scale = KitShared.Num(KitShared.Get(KitShared.SkillBbOf(rawDef, "skchr_tmoris_2"), "talent_scale"), 1);
                            if (scale > 1) p *= scale;
                        }
                        if (!b.rng.Chance(Math.Min(1, p))) return;
                        b.ApplyStatus(hc.target, "sluggish", new StatusOpts { duration = td, source = tmUnit });
                    });
                }

                // 海铃「毋畏恐惧」：她造成的恐惧/停顿各使 Fever +bb.fever（官方 tmoris_t_2[fear] / [sluggish]）。
                // 只认海铃为来源：她自己的「应召而至」停顿、S2 恐惧、以及盟约那段记在她名下的停顿都走这里。
                double tmFever = AveMujicaData.TalentNum(tmUnit, "毋畏恐惧", "fever");
                if (tmFever > 0)
                {
                    b.On("statusApplied", (ctx, _) =>
                    {
                        if (!(ctx is Dictionary<string, object> c)) return;
                        if (!ReferenceEquals(G(c, "source"), tmUnit) || !ContentSupport.OnField(tmUnit)) return;
                        var st = G(c, "status") as string;
                        if (st != "fear" && st != "sluggish") return;
                        if (!(G(c, "target") is Unit t) || t.side != "enemy") return;
                        fever.Gain(tmFever);
                    });
                }
            }

            // ---- 若叶睦「另一个她」后半：Ave Mujica 成员攻击时 prob 概率使替身持续时间缩短 delta_time 秒 ----
            var mortisUnit = all.FirstOrDefault(u => CharOf(u) == MORTIS);
            if (mortisUnit != null)
            {
                double dollProb = AveMujicaData.TalentNum(mortisUnit, "另一个“她”", "prob");
                double dollCut = AveMujicaData.TalentNum(mortisUnit, "另一个“她”", "delta_time", 1);
                if (dollProb > 0 && dollCut > 0)
                {
                    b.On("hit", (ctx, _) =>
                    {
                        var hc = ctx as HitCtx;
                        if (hc?.source == null || hc.target == null || hc.dmg == null) return;
                        if (!hc.dmg.isAttack || !set.Contains(hc.source)) return;
                        if (!ContentSupport.OnField(mortisUnit)) return;
                        if (!(mortisUnit.trait.TryGetValue("doll", out var dollOn) && Json.Truthy(dollOn))) return;
                        if (hc.target.side != "enemy" || !hc.target.alive) return;
                        if (!(dollProb >= 1) && !b.rng.Chance(Math.Min(1, dollProb))) return;
                        // 替身是 `trait:substitute` 这条带时限的 buff：直接扣剩余时间，归零后由 buff 结算走 Leave()。
                        var sub = mortisUnit.FindBuff("trait:substitute");
                        if (sub != null && !double.IsPositiveInfinity(sub.timeLeft))
                            sub.timeLeft = Math.Max(0, sub.timeLeft - dollCut);
                    });
                }
            }

            notes.Install();
        }

        static bool HasTag(DamageInfo d, string tag)
            => d?.tags != null && d.tags.Contains(tag);
    }

    /// <summary>成员特质表读取（u.def.talents 里的名字 + bb）。</summary>
    static class AveMujicaData
    {
        static object G(object o, string k) => KitShared.Get(o, k);
        static string Str(object v) => v == null ? null : Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);

        public static string CharOf(Unit u) => u == null ? null : Str(G(u.def, "charId"));

        public static Dictionary<string, object> Talent(Unit u, string name)
        {
            if (u?.def == null || !(G(u.def, "talents") is List<object> list)) return null;
            foreach (var raw in list)
            {
                if (raw is not Dictionary<string, object> t) continue;
                if (!Equals(Str(G(t, "name")), name)) continue;
                return G(t, "bb") as Dictionary<string, object>;
            }
            return null;
        }

        public static double TalentNum(Unit u, string name, string key, double dflt = 0)
            => KitShared.Num(G(Talent(u, name), key), dflt);
    }

    /// <summary>
    /// 颂乐人偶 Fever（对齐工坊包 avemujica 的共享团队值）：
    ///   上限 450，整场保留；成员普攻 +2、祥子任意伤害 +3、初华治疗成员 +5、
    ///   若麦在场每秒 +3、海铃造成停顿 +2、睦受伤 +3（初华在场 ×2、5 人 ×2）。
    ///   满 450 挂起，等成员下一次开技能再触发 20 秒 Fever：打断当前技能并免费重开，期间每 0.5 秒持续开/延长，
    ///   结束时强制结束 Fever 开启的持续技能。
    /// </summary>
    sealed class AveMujicaFever
    {
        public const double MAX = 450, DURATION = 20;
        const string OBLVNS_S3 = "skchr_oblvns_3";

        readonly Battle b;
        readonly object pid;
        readonly Dictionary<string, object> bb;
        readonly List<Unit> all;
        readonly HashSet<Unit> set;
        readonly PlayerState ps;

        bool hasOblvns;

        public AveMujicaFever(Battle b, object pid, Dictionary<string, object> bb, List<Unit> all, HashSet<Unit> set)
        {
            this.b = b; this.pid = pid; this.bb = bb; this.all = all; this.set = set;
            ps = ContentSupport.Player(b, pid);
        }

        public bool Active => ps != null && ps.feverActive;
        public double Remaining => ps == null || !ps.feverActive ? 0 : Math.Max(0, ps.feverUntil - b.time);

        public void Install()
        {
            if (ps == null || ps.hasFever) return;
            ps.hasFever = true;
            ps.fever = 0;
            ps.feverActive = false;
            ps.feverPending = false;
            ps.feverUntil = 0;
            hasOblvns = all.Any(u => AveMujicaData.CharOf(u) == AveMujicaBond.OBLVNS);

            // 初华治疗成员 +5
            b.On("heal", (ctx, _) =>
            {
                var hc = ctx as HealCtx;
                if (hc?.source == null || hc.target == null) return;
                if (!set.Contains(hc.target) || !ContentSupport.OnField(hc.source)) return;
                if (AveMujicaData.CharOf(hc.source) != AveMujicaBond.DOLRIS) return;
                Gain(AveMujicaData.TalentNum(hc.source, "毋畏悲伤", "fever"));
            });

            // 若麦在场每秒 +3
            b.Every(1, (_, __) =>
            {
                var amoris = all.FirstOrDefault(u => AveMujicaData.CharOf(u) == AveMujicaBond.AMORIS && ContentSupport.OnField(u));
                if (amoris != null) Gain(AveMujicaData.TalentNum(amoris, "毋畏爱意", "fever_per_sec"));
            });

            // 睦自身受伤 +3
            b.On("damaged", (ctx, _) =>
            {
                var d = ctx as DamagedCtx;
                if (d?.target == null || d.dmg == null) return;
                if (d.dmg.tags != null && d.dmg.tags.Contains("bond:avemujica")) return;
                if (AveMujicaData.CharOf(d.target) != AveMujicaBond.MORTIS || !ContentSupport.OnField(d.target)) return;
                Gain(AveMujicaData.TalentNum(d.target, "毋畏死亡", "cnt"));
            });

            // 官方 Fever 规则：满 450 后**不立刻触发**，挂起（pending），等任意成员下一次开技能时才进入 Fever。
            b.On("skillStart", (ctx, _) =>
            {
                if (ps == null || !ps.feverPending || ps.feverActive) return;
                if (!(ctx is Dictionary<string, object> c)) return;
                if (!(G(c, "unit") is Unit who)) return;
                if (!set.Contains(who) || !ContentSupport.OnField(who)) return;
                StartFever();
            });

            // S3 免死：Fever + S3 生效时，成员致命伤不撤退；Fever 结束后退场。
            if (hasOblvns)
            {
                b.On("fatal", (ctx, _) =>
                {
                    var fc = ctx as FatalCtx;
                    if (fc?.unit == null || fc.prevented || !ps.feverActive) return;
                    if (!set.Contains(fc.unit) || !ContentSupport.OnField(fc.unit)) return;
                    var ob = FieldRole(AveMujicaBond.OBLVNS);
                    if (ob?.skill == null || !ob.skill.active || ob.skill.id != OBLVNS_S3) return;
                    fc.prevented = true;
                    ps.feverSaved.Add(fc.unit);
                }, -3000);
                b.On("death", (c, _) =>
                {
                    if (G(c, "unit") is Unit x) ps.feverSaved.Remove(x);
                });
            }

            // 条读数每 0.1 秒刷新一次（与快照同频），技能开关仍按 0.5 秒节拍。
            b.Every(0.1, (_, __) =>
            {
                if (ps.feverActive) UpdateBars();
            }, null, null);

            // Fever 驱动：每 0.5 秒开/延长技能；结束后强制结束并结算免死退场。
            b.Every(0.5, (bt, __) =>
            {
                if (ps.feverActive && bt.time >= ps.feverUntil - 1e-9)
                {
                    ps.feverActive = false;
                    ps.fever = 0;
                    ps.feverPending = false;
                    ps.feverUntil = 0;
                }
                if (ps.feverActive)
                {
                    OpenSkills();
                    UpdateBars();
                }
                else
                {
                    CloseSkills();
                    ClearBars();
                    if (ps.feverSaved.Count > 0)
                    {
                        foreach (var u in ps.feverSaved.ToList())
                            if (u != null && u.alive && u.deployed) b.Retreat(u, "fever", false, true);
                        ps.feverSaved.Clear();
                    }
                }
            }, null, null);
        }

        public void Gain(double n)
        {
            if (ps == null || n <= 0 || ps.feverActive || ps.feverPending) return;
            bool doloris = all.Any(u => AveMujicaData.CharOf(u) == AveMujicaBond.DOLRIS && ContentSupport.OnField(u));
            // 三角初华「毋畏悲伤」：本 mod 的数据是「获得的 Fever +(base + per_stack×层数)」的**加算**；
            // 工坊包的数据给的是 `fever_ratio` 倍率（带这个键时仍按倍率走）。
            double gain = n;
            if (doloris)
            {
                if (G(bb, "fever_ratio") != null)
                    gain *= Num(G(bb, "fever_ratio"), 2);
                else
                    gain += Num(G(bb, "doloris_fever_base"), 0)
                        + Num(G(bb, "doloris_fever_per_stack"), 0)
                        * ContentSupport.BondLayers(b, pid, StardustBonds.AVEMUJICA);
            }
            ps.fever = Math.Min(MAX, ps.fever + gain * Mult());
            // 官方：满 450 只是挂起，等成员下一次开技能才真正进入 Fever（见 Install 的 skillStart）。
            if (ps.fever >= MAX - 1e-9)
            {
                ps.fever = MAX;
                ps.feverPending = true;
            }
        }

        /// <summary>真正进入 Fever：清空读数、20 秒，并驱动成员技能（触发那一刻先打断再重开）。</summary>
        void StartFever()
        {
            ps.feverPending = false;
            ps.fever = 0;
            ps.feverActive = true;
            ps.feverUntil = b.time + DURATION;
            InterruptSkills();
            OpenSkills();
            UpdateBars();
            // 与 Web 端一致：Fever 触发时锚定一名在场成员，发品红团队光环（fx kind `fever`）
            var anchor = FieldMembers().FirstOrDefault();
            if (anchor != null)
                b.Fx("fever", KitShared.M("id", (double)anchor.id, "x", anchor.x, "y", anchor.y, "duration", DURATION));
        }

        double Mult() => ContentSupport.BondTier(b, pid, StardustBonds.AVEMUJICA) >= 5 ? 2 : 1;
        static object G(object o, string k) => KitShared.Get(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);

        Unit FieldRole(string charId)
            => all.FirstOrDefault(u => AveMujicaData.CharOf(u) == charId && ContentSupport.OnField(u));

        IEnumerable<Unit> FieldMembers()
            => set.Where(u => u != null && ContentSupport.OnField(u));

        static bool Castable(Unit u)
            => u?.skill != null && !u.skill.noSkill && u.skill.kind != "passive" && u.skill.kind != "toggle";

        void InterruptSkills()
        {
            foreach (var u in FieldMembers())
                if (Castable(u) && u.skill.active) u.skill.End("fever-interrupt");
            ps.feverCast.Clear();
        }

        void OpenSkills()
        {
            foreach (var u in FieldMembers())
            {
                if (!Castable(u)) continue;
                var sk = u.skill;
                if (sk.active && sk.isTimed)
                {
                    if (!double.IsNaN(sk.timeLeft) && !double.IsInfinity(sk.timeLeft))
                    {
                        double left = Math.Max(0, ps.feverUntil - b.time);
                        if (sk.timeLeft < left) sk.Extend(left - sk.timeLeft);
                    }
                }
                else sk.Activate("fever", true);
                ps.feverCast.Add(u);
            }
        }

        void CloseSkills()
        {
            var list = new List<Unit>(ps.feverCast);
            ps.feverCast.Clear();
            foreach (var u in list)
                if (u?.skill != null && u.skill.active) u.skill.End("fever");
        }

        void UpdateBars()
        {
            double fill = Math.Max(0, Math.Min(1, (ps.feverUntil - b.time) / DURATION));
            foreach (var u in FieldMembers()) u.mem["feverBar"] = fill;
            ps.feverFull = new[] { AveMujicaBond.AMORIS, AveMujicaBond.TIMORIS, AveMujicaBond.MORTIS,
                AveMujicaBond.OBLVNS, AveMujicaBond.DOLRIS }.All(r => FieldRole(r) != null);
        }

        void ClearBars()
        {
            foreach (var u in set) u.mem.Remove("feverBar");
            ps.feverFull = false;
        }
    }

    /// <summary>
    /// 丰川祥子「颂乐音符」：以音符承担普攻/技能攻击的伤害，并给成员提供穿透。
    /// 「可以持续攻击」：按自身攻击间隔独立演奏（无目标也照奏、补攻技力），引擎自身命中伤害置零。
    /// 音符为自建飞行实体（自由扩张/追踪/命中结算/出范围消失），存活数量即穿透层数（至多 max_stack 层）。
    /// </summary>
    sealed class AveMujicaNotes
    {
        const double NOTE_UPDATE = 0.4, ACQUIRE_R = 1.5, HIT_R = 0.35, OUT_LIMIT = 1.0, LIFE = 12.0;
        /// <summary>一技能起手时给 8 枚音符找共同目标的半径（2 格，官方是「对攻击范围内的一名敌人」）。</summary>
        const double S1_CAST_R = 2.0;
        const double NOTE_DT = 1.0 / 30, SWEEP = 20.0 * Math.PI / 180.0, RANGED_MUL = 0.8;
        const string PEN_KEY = "bond:aveMujica:note";
        const string OBLVNS_S1 = "skchr_oblvns_1";
        const string OBLVNS_S2 = "skchr_oblvns_2";
        const string OBLVNS_S3 = "skchr_oblvns_3";

        sealed class NoteProfile
        {
            public string freeKind; // "sine" / "straight"
            public double amp, xSpeed, minFree, trackSpeed, turn;
        }

        sealed class Note
        {
            public int id;
            public double x, y, dirX, dirY;
            public Unit src, target;
            public double atk, scale;
            public bool arts, melee;
            public string prefer;
            /// <summary>客户端画这枚音符用的官方拖尾 prefab（天赋持续攻击 / S2 / S3 各不相同）。</summary>
            public string trail;
            /// <summary>演奏者当前时装（客户端据此把拖尾 key 换成 `_&lt;fx&gt;` 变体）。</summary>
            public string skin;
            /// <summary>S2 钢琴音色：命中后穿过敌人，可继续命中其它目标（同一目标只结算一次）。</summary>
            public bool pierce, straight;
            public HashSet<int> hitIds;
            public double nextHit, passby = 0.5, speedMul = 1;
            public NoteProfile prof;
            public string mode = "free";
            public bool fxShot;
            public double born, nextUpdate, freeSince;
            public double sox, soy, sax, say, ssign, st0;
            public double? outSince;
            // 上一次向客户端推送「飞行位置」的时间与坐标（音符本体 + 短轨迹的表现）。
            public double fxT, fxX, fxY;
        }

        sealed class AttackProfile
        {
            public bool mixed;
            public int half, hits;
            public double scale;
            public bool arts;
            // S2 双音色：钢琴 = 物理+穿透+攻击力加成；风琴 = 法术+攻速加成、音符更慢。
            public bool pierce;
            public double atkMul = 1, intervalMul = 1, speedMul = 1, passby = 0.5;
        }

        static readonly NoteProfile ProfLoose = new NoteProfile { freeKind = "sine", amp = 0.3, xSpeed = 1.3, minFree = 0.1, trackSpeed = 2.0, turn = 7.0 / 30.0 };
        static readonly NoteProfile ProfAim = new NoteProfile { freeKind = "straight", amp = 0, xSpeed = 2.0, minFree = 0.1, trackSpeed = 2.0, turn = 1.0 / 6.0 };
        static readonly NoteProfile ProfSkill = new NoteProfile { freeKind = "sine", amp = 0.5, xSpeed = 0.8, minFree = 0.8, trackSpeed = 1.3, turn = 1.0 / 4.0 };
        /// <summary>一技能的 8 枚音符：直线飞出、按 ±angle 均匀展开成有序扇面（官方是「由大到小依次飞出」，不是各自随机拐弯）。</summary>
        static readonly NoteProfile ProfS1Fan = new NoteProfile { freeKind = "straight", amp = 0, xSpeed = 2.0, minFree = 0.45, trackSpeed = 2.0, turn = 1.0 / 8.0 };

        readonly Battle b;
        readonly object pid;
        readonly List<Unit> all;
        readonly HashSet<Unit> set;
        readonly AveMujicaFever fever;
        readonly List<Note> notes = new List<Note>();
        int noteSeq;
        /// <summary>祥子 S2 当前音色：false=钢琴（初始），true=风琴。每次关闭技能后交换。</summary>
        readonly Dictionary<int, bool> s2Organ = new Dictionary<int, bool>();
        bool S2Organ(Unit u) => u != null && s2Organ.TryGetValue(u.id, out var v) && v;

        /// <summary>按战斗实例找音符系统：一技能的 8 枚音符交给同一套官方索敌（各自找目标，不锁同一敌人）。</summary>
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Battle, AveMujicaNotes> BY_BATTLE
            = new System.Runtime.CompilerServices.ConditionalWeakTable<Battle, AveMujicaNotes>();

        public static bool TryPlayS1(Battle battle, Unit unit, double[] scales, double angleDeg)
            => battle != null && BY_BATTLE.TryGetValue(battle, out var notes) && notes.PlayS1(unit, scales, angleDeg);

        /// <summary>官方一技能「演奏出 8 个音符」：以自身朝向为中心 ±angleDeg 扇形飞出，每枚各自按天赋索敌。
        /// 官方是 `MultiRangedAttack`（triggerDelta = 0.1 秒）——音符**依次**飞出，不是同时。</summary>
        bool PlayS1(Unit u, double[] scales, double angleDeg)
        {
            if (u == null || !ContentSupport.OnField(u) || scales == null || scales.Length == 0) return false;
            // 官方「对攻击范围内的一名敌人依次演奏 8 个音符」：8 枚共用同一个目标；
            // 初始方向在 ±angle 内**均匀展开**成扇面（不是每枚随机角度），配合 0.1s 间隔依次飞出。
            var tgt = NearestEnemy(u.x, u.y, S1_CAST_R);
            int n = scales.Length;
            for (int i = 0; i < n; i++)
            {
                int k = i;
                // 官方顺序：最大的一枚在上、最小的在下 —— 角度从 +angle 递减到 -angle。
                double ang = n <= 1 ? 0 : angleDeg - 2 * angleDeg * i / (n - 1);
                if (k == 0)
                {
                    PlayS1Note(u, k, scales[k], angleDeg, tgt, ang);
                    continue;
                }
                b.After(k * 0.1, (_, __) =>
                {
                    if (ContentSupport.OnField(u)) PlayS1Note(u, k, scales[k], angleDeg, tgt, ang);
                }, u);
            }
            return true;
        }

        void PlayS1Note(Unit u, int i, double scale, double angleDeg, Unit tgt, double exactAngleDeg)
            => PlayNote(u, tgt, ProfS1Fan, scale, true, null, S1Trail(i), angleDeg, false, 1, 1, 0.5, exactAngleDeg);

        /// <summary>官方客户端拆包：一技能 8 枚音符各有一条专属拖尾（第 1 枚无序号，其余 _02.._08）。</summary>
        static string S1Trail(int i) => i == 0 ? "oblvns_skill_01_trail" : "oblvns_skill_01_trail_0" + (i + 1);

        static object G(object o, string k) => KitShared.Get(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);

        public AveMujicaNotes(Battle b, object pid, List<Unit> all, HashSet<Unit> set, AveMujicaFever fever)
        {
            this.b = b; this.pid = pid; this.all = all; this.set = set; this.fever = fever;
        }

        Unit FieldRole(string charId)
            => all.FirstOrDefault(u => AveMujicaData.CharOf(u) == charId && ContentSupport.OnField(u));

        public void Install()
        {
            BY_BATTLE.Remove(b);
            BY_BATTLE.Add(b, this);
            // 祥子的攻击伤害全部由「持续攻击」演奏的音符结算：引擎自身的命中伤害置零（多段也置零）。
            // 按角色判定而不是安装时的 Unit 实例：若麦单独上场时本盟约也要安装「持续攻击」。
            b.On("hit", (ctx, _) =>
            {
                var hc = ctx as HitCtx;
                if (hc?.source == null || hc.target == null || hc.dmg == null) return;
                if (AveMujicaData.CharOf(hc.source) != AveMujicaBond.OBLVNS || hc.target.side != "enemy") return;
                if (hc.dmg.cancel || !hc.dmg.isAttack) return;
                if (hc.dmg.tags != null && hc.dmg.tags.Contains("am:note")) return;
                if (!ContentSupport.OnField(hc.source)) return;
                hc.dmg.mul = 0;
            });

            // 引擎「这一拍真的开火了」的时间戳：同一拍里持续攻击不再补技力（避免双份）。
            var lastEngine = new Dictionary<int, double>();
            b.On("attack", (ctx, _) =>
            {
                var c = ctx as Dictionary<string, object>;
                var a = c != null ? G(c, "attacker") as Unit : null;
                if (a == null || Json.Truthy(G(c, "isSkill"))) return;
                var ch = AveMujicaData.CharOf(a);
                if (ch == AveMujicaBond.OBLVNS || ch == AveMujicaBond.AMORIS)
                    lastEngine[a.id] = b.time;
            });

            // 「可以持续攻击」：按自身攻击间隔演奏音符 —— 引擎这一拍没出手（无目标）也照奏，并补 1 点攻技力。
            var lastFire = new Dictionary<int, double>();
            bool feverWas = false;
            b.Every(NOTE_DT, (bt, _) =>
            {
                // 业主确认：S2 双音色按 Fever 切换 —— 初始钢琴，每次 Fever 开始时换成另一种音色并保持。
                bool fv = fever.Active;
                if (fv && !feverWas)
                {
                    var p = FieldRole(AveMujicaBond.OBLVNS);
                    if (ContentSupport.OnField(p)) s2Organ[p.id] = !S2Organ(p);
                }
                feverWas = fv;

                var obNow = FieldRole(AveMujicaBond.OBLVNS);
                if (ContentSupport.OnField(obNow))
                {
                    var ap = ActiveSkillAttack(obNow);
                    double iv = obNow.s.interval > 0 ? obNow.s.interval : 1.3;
                    // 风琴音色：技能期间攻击速度提高 ⇒ 音符演奏间隔缩短。
                    if (ap != null && ap.intervalMul > 1e-9) iv /= ap.intervalMul;
                    double prev = lastFire.TryGetValue(obNow.id, out var lf) ? lf : double.NegativeInfinity;
                    if (bt.time - prev >= iv)
                    {
                        bool foe = EnemyInRange(obNow);
                        // wiki：攻击范围内不存在敌人时，前方一格通行类型 = 无 ⇒ 不发射
                        if (foe || FrontPassable(obNow))
                        {
                            bool engine = lastEngine.TryGetValue(obNow.id, out var et) && et > prev;
                            lastFire[obNow.id] = bt.time;
                            if (ap != null && ap.mixed) PlayMixed(obNow, ap);
                            else if (ap != null)
                            {
                                // 官方 S2：平时 1 枚；Fever 期间为当前音色的二连击。
                                int times = ap.hits > 1 && !fever.Active ? 1 : ap.hits;
                                for (int i = 0; i < times; i++)
                                    PlayNote(obNow, null, ProfSkill, ap.scale, ap.arts, null, null, 20,
                                        ap.pierce, ap.atkMul, ap.speedMul, ap.passby);
                            }
                            else
                            {
                                PlayNote(obNow, null, inSkill(obNow) ? ProfSkill : (foe ? ProfAim : ProfLoose), 1, false, null);
                            }
                            lastEngine.Remove(obNow.id);
                            if (!engine) { Swing(obNow); GainAttackSp(obNow); }
                        }
                    }
                }

                // 若麦：「持续攻击」只补动作与技力，伤害仍由引擎与 kit 承担。
                foreach (var u in all)
                {
                    if (u == null || AveMujicaData.CharOf(u) != AveMujicaBond.AMORIS || !ContentSupport.OnField(u)) continue;
                    if (!u.canAct) continue;
                    if (u.s.flags.TryGetValue("disarm", out var dis) && dis) continue;
                    double iv = u.s.interval > 0 ? u.s.interval : 1.3;
                    double prev = lastFire.TryGetValue(u.id, out var lf) ? lf : double.NegativeInfinity;
                    if (bt.time - prev < iv) continue;
                    bool engine = lastEngine.TryGetValue(u.id, out var et) && et > prev;
                    lastFire[u.id] = bt.time;
                    if (!engine) { Swing(u); GainAttackSp(u); }
                }
            });

            // 音符实体：自由移动 / 追踪、命中结算、出范围消失（对齐工坊包 ave-mujica 的自建弹道）。
            b.Every(NOTE_DT, (bt, _) => TickNotes(bt.time));

            b.Every(0.25, (bt, _) => ApplyPen(bt.time));
            // 一技能「可充能 2 次，技能自动开启」：**充能至 2 层上限**且有敌人时自动释放。
            // kit 里已有同样的循环，但它用 rangeKeys 判敌人；盟约这里按音符同款半径索敌兜底，
            // 避免某些部署/换装数据下 rangeKeys 取不到敌人而永远不释放。
            b.Every(0.1, (bt, _) =>
            {
                var ob = FieldRole(AveMujicaBond.OBLVNS);
                if (!ContentSupport.OnField(ob)) return;
                var sk = ob.skill;
                if (sk == null || sk.noSkill || sk.active) return;
                if (sk.id != OBLVNS_S1 || !(sk.maxCharges > 1.5)) return;
                if (sk.charges < sk.maxCharges - 1e-9) return;
                if (ob.hasFlag("silence") || !EnemyInRange(ob)) return;
                sk.Activate("DEFAULT", false);
            });
            b.On("deploy", (c, _) =>
            {
                if (G(c, "unit") is Unit x && AveMujicaData.CharOf(x) == AveMujicaBond.OBLVNS)
                {
                    s2Organ.Remove(x.id);
                    ApplyPen(b.time);
                }
            });
            ApplyPen(b.time);
        }

        static bool inSkill(Unit u) => u != null && u.skill != null && u.skill.active;

        /// <summary>「持续攻击」的出手表现：即使没有目标也补一次 atk，让客户端播放该干员的攻击动作。
        /// 祥子例外——她的攻击**全部**由音符表现，播普通攻击动作是错的（业主 2026-12-07）；只补技力。</summary>
        void Swing(Unit u)
        {
            if (u == null || !ContentSupport.OnField(u)) return;
            if (AveMujicaData.CharOf(u) == AveMujicaBond.OBLVNS) return;
            string vis = u.profile?.projectile;
            if (string.IsNullOrEmpty(vis) || vis == "none") vis = "none";
            b.Ev(new List<object> { "atk", (double)u.id, 0.0, vis });
        }

        /// <summary>当前生效技能的攻击档：S2 按音色区分钢琴/风琴；S3 钢琴(物理)+风琴(法术) 各 half 枚；否则 null。</summary>
        AttackProfile ActiveSkillAttack(Unit u)
        {
            if (!inSkill(u) || u.skill.bb == null) return null;
            var bb = u.skill.bb;
            if (u.skill.id == OBLVNS_S2)
            {
                // 官方 S2「满月的舞会」：
                //   钢琴（初始）：攻击力 +atkMul，音符更快，命中后穿过敌人，物理伤害；
                //   风琴：攻击速度 +aspd，音符更慢，法术伤害。
                bool organ = S2Organ(u);
                int s2hits = Math.Max(1, (int)Math.Floor(Num(G(bb, "hits"), 2)));
                return new AttackProfile
                {
                    mixed = false, hits = s2hits, scale = 1,
                    arts = organ, pierce = !organ,
                    atkMul = organ ? 1 : Num(G(bb, "atkMul"), 1.75),
                    intervalMul = organ ? 1 + Num(G(bb, "aspd"), 110) / 100.0 : 1,
                    speedMul = organ ? 0.75 : 1.4,
                    passby = Num(G(bb, "passby_delay"), 0.5),
                };
            }
            int hits = Math.Max(1, (int)Math.Floor(Num(G(bb, "hits"), 1)));
            double scale = Num(G(bb, "atk_scale"), 1);
            if (u.skill.id == OBLVNS_S3 || (G(bb, "dmgType") == null && hits >= 2))
                return new AttackProfile { mixed = true, half = Math.Max(1, hits / 2), scale = scale };
            if (hits <= 1 && Math.Abs(scale - 1) < 1e-6) return null;
            return new AttackProfile { mixed = false, hits = hits, scale = scale, arts = true };
        }

        /// <summary>这枚音符该用官方哪条拖尾（业主 2026-12-07：天赋持续攻击必须是 `oblvns_talent_trail`，
        /// 不能复用一技能的粉色乐谱；S2 / S3 各用自己技能组里由官方客户端提取的拖尾）。</summary>
        string NoteTrail(Unit u, NoteProfile prof, bool arts)
        {
            // 官方两条基础弹道不同：普攻（锁到敌人）= `projectile_chr_oblvns` → attack_01_trail；
            // 天赋「持续攻击」（范围内无敌人也向前演奏）= `projectile_chr_oblvns_talent` → talent_trail。
            if (!ReferenceEquals(prof, ProfSkill)) return ReferenceEquals(prof, ProfAim) ? "oblvns_attack_01_trail" : "oblvns_talent_trail";
            bool s3 = u.skill != null && u.skill.active && u.skill.id == OBLVNS_S3;
            if (s3) return arts ? "oblvns_skill_03_trail" : "oblvns_skill_03_trail_02";
            bool s2 = u.skill != null && u.skill.active && u.skill.id == OBLVNS_S2;
            // 官方 S2 拆包：快速（钢琴）= `_02`，慢速（风琴）= `oblvns_skill_02_trail`。
            if (s2) return S2Organ(u) ? "oblvns_skill_02_trail" : "oblvns_skill_02_trail_02";
            return "oblvns_skill_01_trail";
        }

        /// <summary>演奏一枚音符（出生不带追踪目标；S3 例外，按 prefer 规则预先选目标）。
        /// `trail`/`angleDeg` 由一技能（官方 S1 自有 ±15° 扇形与第 1..8 枚专属拖尾）覆盖；
        /// `pierce`/`atkMul`/`speedMul` 由 S2 钢琴音色覆盖。</summary>
        void PlayNote(Unit u, Unit t, NoteProfile prof, double scale, bool arts, string prefer,
            string trail = null, double angleDeg = 20, bool pierce = false, double atkMul = 1,
            double speedMul = 1, double passby = 0.5, double exactAngleDeg = double.NaN)
        {
            if (u == null || !ContentSupport.OnField(u)) return;
            var f = FacingVec(u);
            double a = double.IsNaN(exactAngleDeg)
                ? (b.rng.Next() * 2 - 1) * angleDeg * Math.PI / 180.0
                : exactAngleDeg * Math.PI / 180.0;
            double ca = Math.Cos(a), sa = Math.Sin(a);
            var dir = Norm2(f.x * ca - f.y * sa, f.x * sa + f.y * ca);
            var n = new Note
            {
                id = ++noteSeq, x = u.x, y = u.y, dirX = dir.x, dirY = dir.y,
                src = u, atk = u.s.atk * atkMul, scale = scale, arts = arts, prefer = prefer,
                melee = u.blocking != null && u.blocking.Count > 0,
                pierce = pierce, hitIds = pierce ? new HashSet<int>() : null,
                nextHit = b.time, passby = passby, speedMul = speedMul,
                prof = prof, trail = trail ?? NoteTrail(u, prof, arts), skin = u.skin,
                mode = "free", target = t, born = b.time,
                nextUpdate = b.time + NOTE_UPDATE, freeSince = b.time,
                sox = u.x, soy = u.y, sax = dir.x, say = dir.y,
                ssign = b.rng.Next() < 0.5 ? -1 : 1, st0 = b.time,
                fxShot = t != null,
                fxX = u.x, fxY = u.y, fxT = b.time - NOTE_FX_DT,
            };
            notes.Add(n);
            EmitNoteFx(n);
        }

        /// <summary>客户端音符表现（sim fx）：出生位置的小爆闪（命中时同样用它）。</summary>
        void EmitNoteFx(Note n)
            => b.Fx("amNoteBurst", M("x", n.x, "y", n.y, "kind", n.arts ? "arts" : "phys"));

        /// <summary>音符位置推送间隔：与模拟帧一致（30Hz）—— 15Hz 时客户端两帧样本间只有约 2 个渲染帧，
        /// 样本间隔稍有抖动就会看出"抽帧"感（对齐官方客户端的逐帧连续轨迹）。
        /// 取半帧是为了避开浮点误差：`t - fxT` 与 1/30 累加后可能小 1e-16，严格比较会每隔一帧丢一次样本，实际掉到 15Hz。</summary>
        const double NOTE_FX_DT = 1.0 / 60;

        /// <summary>
        /// 音符飞行中的位置（客户端据此画音符本体 + 短轨迹）。官方客户端由自带面板按音符实时坐标绘制；
        /// 服务端战斗没有那块面板，所以按音符自身轨迹推送位置，攻击范围内没有目标时也有可见的音符。
        /// </summary>
        void EmitNoteFly(Note n, double t)
        {
            if (t - n.fxT < NOTE_FX_DT) return;
            if (Math.Abs(n.x - n.fxX) + Math.Abs(n.y - n.fxY) < 0.02) return;
            b.Fx("amNoteFly", M("id", (double)n.id, "x", n.x, "y", n.y, "fx", n.fxX, "fy", n.fxY,
                "kind", n.arts ? "arts" : "phys", "trail", n.trail, "skin", n.skin));
            n.fxX = n.x; n.fxY = n.y; n.fxT = t;
        }

        /// <summary>
        /// 音符结束表现：`hit` = 命中，客户端在命中点短暂停留后淡出；`expire` = 自然消失（出范围 / 超时 / 祥子离场），直接淡出。
        /// 客户端拿不到结束原因时只能靠「位置停止推送」收掉，表现是突然消失。
        /// </summary>
        void EmitNoteEnd(Note n, bool hit, Unit tgt = null)
        {
            var p = M("id", (double)n.id, "kind", hit ? "hit" : "expire", "x", n.x, "y", n.y);
            if (tgt != null) p["tgt"] = (double)tgt.id;
            b.Fx("amNoteEnd", p);
        }

        /// <summary>穿透音符擦过敌人（音符继续飞）：只播命中特效，不结束音符。</summary>
        void EmitNoteHit(Note n, Unit tgt)
        {
            var p = M("id", (double)n.id, "x", n.x, "y", n.y);
            if (tgt != null) p["tgt"] = (double)tgt.id;
            b.Fx("amNoteHit", p);
        }

        void PlayMixed(Unit u, AttackProfile ap)
        {
            var pRes = BestInRange(u, "res");
            var pDef = BestInRange(u, "def");
            for (int i = 0; i < ap.half; i++) PlayNote(u, pRes, ProfSkill, ap.scale, false, "res");
            for (int i = 0; i < ap.half; i++) PlayNote(u, pDef, ProfSkill, ap.scale, true, "def");
        }

        /// <summary>音符每帧推进：索敌 / 自由移动（扩张正弦或直行）/ 追踪 / 命中结算 / 出范围消失。</summary>
        void TickNotes(double t)
        {
            var ob = FieldRole(AveMujicaBond.OBLVNS);
            bool inField = ContentSupport.OnField(ob);
            for (int i = notes.Count - 1; i >= 0; i--)
            {
                var n = notes[i];
                if (!inField && n.mode != "track") { EmitNoteEnd(n, false); notes.RemoveAt(i); continue; }
                // 非 S3 的音符每帧都试一次索敌（半径内最近 / 被任意成员阻挡）；S3 按 prefer 规则在状态更新时重选。
                // 钢琴穿透音符不索敌、不追踪，保持直行，靠下面的接触判定逐个穿透。
                if (n.mode == "free" && n.prefer == null && !n.pierce && t + 1e-9 >= n.nextHit
                    && (n.target == null || !n.target.alive || n.target.hidden))
                    n.target = NearestEnemy(n.x, n.y, ACQUIRE_R, n.hitIds);
                while (t + 1e-9 >= n.nextUpdate)
                {
                    n.nextUpdate += NOTE_UPDATE;
                    if (n.mode == "free")
                    {
                        if (n.target != null && (!n.target.alive || n.target.hidden)) n.target = null;
                        if (n.target == null && !n.pierce && t + 1e-9 >= n.nextHit)
                            n.target = n.prefer != null ? BestInRange(ob, n.prefer) : NearestEnemy(n.x, n.y, ACQUIRE_R, n.hitIds);
                        if (n.target != null && !n.pierce && t - n.freeSince >= n.prof.minFree) n.mode = "track";
                    }
                    else if (n.target == null || !n.target.alive || n.target.hidden)
                    {
                        // 追踪目标失效 ⇒ 以当前运动方向重新进入自由移动。
                        n.mode = "free";
                        n.freeSince = t;
                        n.target = null;
                        n.sox = n.x; n.soy = n.y; n.sax = n.dirX; n.say = n.dirY;
                        n.ssign = b.rng.Next() < 0.5 ? -1 : 1; n.st0 = t;
                    }
                }

                // 音符第一次锁定目标时补一次飞向目标的音符表现（出生时无目标的那部分）。
                if (n.target != null && !n.fxShot) { n.fxShot = true; EmitNoteFx(n); }

                if (n.mode == "track")
                {
                    var w = Norm2(n.target.x - n.x, n.target.y - n.y);
                    double k = n.prof.turn;
                    var d = Norm2(n.dirX * (1 - k) + w.x * k, n.dirY * (1 - k) + w.y * k);
                    n.dirX = d.x; n.dirY = d.y;
                    n.x += n.dirX * n.prof.trackSpeed * n.speedMul * NOTE_DT;
                    n.y += n.dirY * n.prof.trackSpeed * n.speedMul * NOTE_DT;
                    double dx = n.target.x - n.x, dy = n.target.y - n.y;
                    if (dx * dx + dy * dy <= HIT_R * HIT_R)
                    {
                        // 命中：音符是伤害承担者（普攻的即时伤害已在 hit 钩子里置 0，不会双倍）。
                        if (n.src != null && n.src.alive)
                        {
                            double mul = (n.melee ? 1 : RANGED_MUL) * (n.scale > 0 ? n.scale : 1);
                            b.DealDamage(n.src, n.target, b.MakeDamage(M(
                                "amount", n.atk * mul, "type", n.arts ? "arts" : "phys", "isAttack", true,
                                "tags", KitShared.Tags("am:note"))));
                        }
                        if (n.pierce)
                        {
                            // 钢琴音色：穿过敌人继续直行，同一目标不重复结算；间隔 passby_delay 后再索敌。
                            // 命中特效仍按每次擦过的敌人播（音符本身继续飞）。
                            EmitNoteHit(n, n.target);
                            n.hitIds?.Add(n.target.id);
                            n.target = null;
                            n.mode = "free";
                            n.straight = true;
                            n.freeSince = t;
                            n.nextHit = t + Math.Max(0.1, n.passby);
                            n.outSince = null;
                            continue;
                        }
                        EmitNoteEnd(n, true, n.target);
                        notes.RemoveAt(i);
                        continue;
                    }
                }
                else if (!n.straight && n.prof.freeKind == "sine")
                {
                    double s = n.prof.xSpeed * n.speedMul * (t - n.st0);
                    double per = Math.Min(3, Math.Floor(s / (2 * Math.PI)) + 1);
                    double ly = n.prof.amp * per * Math.Sin(s) * n.ssign;
                    double px = n.sox + n.sax * s - n.say * ly;
                    double py = n.soy + n.say * s + n.sax * ly;
                    var d = Norm2(px - n.x, py - n.y);
                    n.dirX = d.x; n.dirY = d.y;
                    n.x = px; n.y = py;
                }
                else
                {
                    n.x += n.dirX * n.prof.xSpeed * n.speedMul * NOTE_DT;
                    n.y += n.dirY * n.prof.xSpeed * n.speedMul * NOTE_DT;
                }

                // 钢琴音色穿透：直行途中接触到的敌人逐个结算（同一目标只吃一次，
                // 且每 passby_delay 秒最多新增一个目标，避免一瞬间穿过一整排）。
                if (n.pierce && n.nextHit <= t + 1e-9 && n.src != null && n.src.alive)
                {
                    Unit victim = null;
                    foreach (var e in b.enemies)
                    {
                        if (e == null || !e.alive || e.hidden) continue;
                        if (n.hitIds != null && n.hitIds.Contains(e.id)) continue;
                        double ex = e.x - n.x, ey = e.y - n.y;
                        if (ex * ex + ey * ey <= HIT_R * HIT_R) { victim = e; break; }
                    }
                    if (victim != null)
                    {
                        double pmul = (n.melee ? 1 : RANGED_MUL) * (n.scale > 0 ? n.scale : 1);
                        b.DealDamage(n.src, victim, b.MakeDamage(M(
                            "amount", n.atk * pmul, "type", "phys", "isAttack", true,
                            "tags", KitShared.Tags("am:note"))));
                        n.hitIds?.Add(victim.id);
                        n.nextHit = t + Math.Max(0.1, n.passby);
                        EmitNoteHit(n, victim);
                    }
                }

                // 音符在飞：把当前位置推给客户端（音符本体 + 短轨迹）。
                EmitNoteFly(n, t);

                // 在祥子攻击范围外且连续 1s 无追踪目标 ⇒ 消失；安全上限 12s。
                bool inRange = inField && ob.rangeKeySet != null
                    && ob.rangeKeySet.Contains((int)Math.Floor(n.y + 0.5) * Constants.COLS + (int)Math.Floor(n.x + 0.5));
                if (n.target == null && !inRange)
                {
                    if (n.outSince == null) n.outSince = t;
                    else if (t - n.outSince.Value >= OUT_LIMIT) { EmitNoteEnd(n, false); notes.RemoveAt(i); continue; }
                }
                else n.outSince = null;
                if (t - n.born >= LIFE) { EmitNoteEnd(n, false); notes.RemoveAt(i); }
            }
        }

        bool EnemyInRange(Unit u)
        {
            foreach (var e in b.enemies)
                if (e != null && e.alive && !e.hidden && ContentSupport.InRange(u, e)) return true;
            return false;
        }

        bool FrontPassable(Unit u)
        {
            var (fr, fc) = ContentSupport.FrontTile(u, 1);
            if (!b.grid.InBounds(fr, fc)) return false;
            var tile = b.grid.Tile(fr, fc);
            return tile != null && tile.pass != "NONE";
        }

        /// <summary>音符的索敌候选：自身半径内最近的敌人，或被任意成员阻挡的敌人（不受距离限制）。
        /// `exclude` 用于钢琴穿透音符：已经结算过的目标不再重复选择。</summary>
        Unit NearestEnemy(double x, double y, double r, HashSet<int> exclude = null)
        {
            Unit best = null;
            double bd = double.PositiveInfinity, r2 = r * r;
            foreach (var e in b.enemies)
            {
                if (e == null || !e.alive || e.hidden) continue;
                if (exclude != null && exclude.Contains(e.id)) continue;
                double dx = e.x - x, dy = e.y - y, d2 = dx * dx + dy * dy;
                if (d2 > r2 && !(e.blockedBy != null && IsMember(e.blockedBy))) continue;
                if (d2 <= bd) { bd = d2; best = e; }
            }
            return best;
        }

        static (double x, double y) Norm2(double x, double y)
        {
            double l = Math.Sqrt(x * x + y * y);
            return l <= 1e-9 ? (1, 0) : (x / l, y / l);
        }

        static (double x, double y) FacingVec(Unit u)
        {
            var (fr, fc) = ContentSupport.FrontTile(u, 1);
            return Norm2(fc - u.tileC, fr - u.tileR);
        }

        static bool IsMember(Unit u)
        {
            string c = AveMujicaData.CharOf(u);
            return c == AveMujicaBond.OBLVNS || c == AveMujicaBond.DOLRIS || c == AveMujicaBond.AMORIS
                || c == AveMujicaBond.TIMORIS || c == AveMujicaBond.MORTIS;
        }

        static void GainAttackSp(Unit u)
        {
            if (u.skill == null || u.skill.spType != "attack") return;
            if (u.skill.active && u.skill.isTimed) return;
            u.skill.GainSp(1, "attack");
        }

        void ApplyPen(double t)
        {
            var ob = FieldRole(AveMujicaBond.OBLVNS);
            var tb = ob != null ? AveMujicaData.Talent(ob, "颂乐音符") : null;
            double capN = tb != null ? Math.Max(0, Math.Floor(Num(G(tb, "max_stack"), 0))) : 0;
            double defPen = tb != null ? Num(G(tb, "def_pen"), 0) : 0;
            double resPen = tb != null ? Num(G(tb, "res_pen"), 0) : 0;
            int n = capN > 0 ? (int)Math.Min(capN, notes.Count) : 0;
            if (ContentSupport.Player(b, pid) is PlayerState psn) psn.feverNotes = n;
            var mods = new Dictionary<string, object>(StringComparer.Ordinal);
            if (n > 0 && defPen > 0) mods["defIgnorePct"] = n * defPen;
            if (n > 0 && resPen > 0) mods["resIgnorePct"] = n * resPen;
            foreach (var u in all)
            {
                if (u == null || !set.Contains(u)) continue;
                if (mods.Count > 0 && ContentSupport.OnField(u)) ContentSupport.PassiveBuff(b, u, PEN_KEY, mods);
                else b.RemoveBuff(u, PEN_KEY);
            }
        }

        Unit BestInRange(Unit u, string pick)
        {
            Unit best = null;
            double bv = double.NegativeInfinity;
            foreach (var e in b.enemies)
            {
                if (e == null || !e.alive || e.hidden || !ContentSupport.InRange(u, e)) continue;
                double v = pick == "res" ? e.s.res : e.s.def;
                if (v > bv) { bv = v; best = e; }
            }
            return best;
        }
    }
}
