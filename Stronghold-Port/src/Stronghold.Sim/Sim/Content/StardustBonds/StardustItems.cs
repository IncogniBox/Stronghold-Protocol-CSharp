// Stronghold.Sim / Content/StardustBonds/StardustItems.cs
//
// 「规程·序列Ⅰ（重返星尘）」新增装备的战斗侧：
//   雷姆必拓罐头：每 5 秒获得 1 层护盾；持有护盾时攻击额外造成自身生命上限 10%/15% 的物理伤害
//   崩解源石：造成伤害时使目标防御力 -20 / -30（每层），至多 5 层
//   同行者：穿甲/穿抗由数据 buff 提供，这里不重复。
//   美梦成真（策略标记）：攻击同时伤害身前一格的敌我单位。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class StardustItems
    {
        const string TAG_ORE = "item:stardust:quassusore";
        const string TAG_GREENS = "item:stardust:greencan";
        const string TAG_SPLASH = "item:stardust:meimeng";
        const string TAG_MANIA = "item:stardust:maniaamp";
        const string TAG_HIGASHI_BLADE = "item:stardust:higashiblade";
        const string TAG_DREAMGIFT = "item:stardust:dreamgift";
        const string TAG_URSUS_RIBBON = "item:stardust:ursusribbon";
        const string TAG_TARA_BALLAD = "item:stardust:taraballad";
        const string TAG_RHINE_FLOW = "item:stardust:rhineflow";
        const string TAG_DEEPSEA_MODEL = "item:stardust:deepseamodel";

        static object G(object o, string k) => KitShared.Get(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);
        static string Str(object v) => Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);

        public static void Install(Battle b)
        {
            if (b?.allyUnits == null || !StardustBonds.IsStardust(b)) return;
            foreach (var u in b.allyUnits.ToList())
            {
                if (u == null || u.kind != "op" || u.items == null) continue;
                for (int idx = 0; idx < u.items.Count; idx++)
                {
                    object raw = u.items[idx];
                    string key = ContentSupport.ItemKeyOf(b, raw);
                    bool golden = ContentSupport.IsGoldenId(raw);
                    bool inherited = u.deviceInheritedStart >= 0 && idx >= u.deviceInheritedStart;
                    double ratio = inherited ? Math.Max(0, u.deviceInheritedRatio) : 0;
                    double g = inherited ? InheritGoldenFactor(b, raw, golden) : 1;
                    switch (key)
                    {
                        case "chess_item_stardust_greencan":
                            InstallGreens(b, u, inherited ? InhReg(0.10, g, ratio) : (golden ? 0.15 : 0.10));
                            break;
                        case "chess_item_stardust_quassusore":
                            InstallOre(b, u, inherited ? InhReg(20, g, ratio) : (golden ? 30 : 20));
                            break;
                        case "chess_item_stardust_maniaamp":
                            InstallManiaAmp(b, u, inherited ? InhReg(0.06, g, ratio) : (golden ? 0.10 : 0.06));
                            break;
                        case "chess_item_stardust_higashiblade":
                            InstallHigashiBlade(b, u);
                            break;
                        case "chess_item_stardust_companion":
                            InstallCompanion(b, u, raw, inherited, g, ratio, idx);
                            break;
                        case "chess_item_stardust_dreamgift":
                            InstallDreamGift(b, u, inherited ? InhReg(0.2, g, ratio) : 0.2,
                                inherited ? InhReg(0.8, g, ratio) : 0.8,
                                inherited ? InhBonus(0.5, g, ratio) : 1.5);
                            break;
                        case "chess_item_stardust_reunionstand":
                            InstallReunionStand(b, u, inherited ? InhDiscrete(20, g, ratio) : 20,
                                inherited ? InhDiscrete(2, g, ratio) : 2);
                            break;
                        case "chess_item_stardust_ursusribbon":
                            InstallUrsusRibbon(b, u, inherited ? InhReg(0.36, g, ratio) : 0.36);
                            break;
                        case "chess_item_stardust_taraballad":
                            InstallTaraBallad(b, u, inherited ? InhReg(1, g, ratio) : 1,
                                inherited ? InhBonus(0.3, g, ratio) : 1.3);
                            break;
                        case "chess_item_stardust_rhineflow":
                            InstallRhineFlow(b, u, raw, inherited ? InhBonus(0.5, g, ratio) : 1.5, idx, inherited);
                            break;
                        case "chess_item_stardust_deepseamodel":
                            InstallDeepSeaModel(b, u, inherited ? InhReg(80, g, ratio) : 80,
                                inherited ? InhReg(30, g, ratio) : 30, idx, inherited);
                            break;
                    }
                }
                if (u.stardustSplash) InstallSplash(b, u);
            }
        }

        // ---- 源石辅助仪继承缩放助手（基础版本数值 × 进阶系数 g，再按继承比例 r） ----
        static double InhReg(double v, double g, double r) => v * g * (1 + r);
        static double InhDiscrete(double v, double g, double r) => v * g * Math.Floor(r + 1e-9);
        static double InhBonus(double bonus, double g, double r) => 1 + bonus * g * (1 + r);

        static double InheritGoldenFactor(Battle b, object raw, bool goldenById)
        {
            string sid = Str(raw);
            var rec = ContentSupport.ItemRecord(b, sid);
            bool golden = goldenById || (rec != null && Json.Truthy(G(rec, "isGolden")));
            return golden ? 2 : 1;
        }

        static Dictionary<string, object> InheritBaseRecord(Battle b, object raw)
        {
            string sid = Str(raw);
            var rec = ContentSupport.ItemRecord(b, sid);
            bool golden = ContentSupport.IsGoldenId(sid) || (rec != null && Json.Truthy(G(rec, "isGolden")));
            string baseId = rec != null ? G(rec, "baseId") as string : null;
            if (string.IsNullOrEmpty(baseId) || baseId == sid)
            {
                if (golden && sid.EndsWith("_b", StringComparison.Ordinal))
                {
                    string cand = sid.Substring(0, sid.Length - 2) + "_a";
                    if (ContentSupport.ItemRecord(b, cand) != null) baseId = cand;
                }
                else baseId = sid;
            }
            return ContentSupport.ItemRecord(b, baseId) ?? rec;
        }

        // ---- 哥伦比亚木雕：攻击无视目标一定比例的防御力与法术抗性（数值取数据 bb） ----
        static void InstallCompanion(Battle b, Unit u, object raw, bool inherited, double g, double ratio, int idx)
        {
            double dp = 0, rp = 0;
            if (inherited)
            {
                var baseRec = InheritBaseRecord(b, raw);
                var p0 = ContentItems.Bp(baseRec, "act3autochess_equip_acarm140_global_buff");
                if (p0 == null) return;
                dp = InhReg(Num(G(p0, "def_penetrate")), g, ratio);
                rp = InhReg(Num(G(p0, "magic_resist_penetrate")), g, ratio);
            }
            else
            {
                var rec = ContentSupport.ItemRecord(b, Str(raw));
                var p = ContentItems.Bp(rec, "act3autochess_equip_acarm140_global_buff");
                if (p == null) return;
                dp = Num(G(p, "def_penetrate"));
                rp = Num(G(p, "magic_resist_penetrate"));
            }
            var mods = new Dictionary<string, object>(StringComparer.Ordinal);
            if (dp != 0) mods["defIgnorePct"] = dp;
            if (rp != 0) mods["resIgnorePct"] = rp;
            if (mods.Count == 0) return;
            ContentSupport.PassiveBuff(b, u, "item:stardust:companion:" + Str(raw) + (inherited ? "#" + idx : ""), mods);
        }

        // ---- 梦城堡仙女赠礼：造成伤害时按概率使目标沉睡并使本次伤害提升 ----
        static void InstallDreamGift(Battle b, Unit u, double prob, double sleepDur, double dmgMul)
        {
            b.On("hit", (ctx, _) =>
            {
                var hc = ctx as HitCtx;
                if (hc?.source == null || !ReferenceEquals(hc.source, u)) return;
                var t = hc.target;
                if (t == null || t.side != "enemy" || !t.alive || hc.dmg == null) return;
                if (hc.dmg.cancel || !KitShared.IsMainHit(hc.dmg)) return;
                if (hc.dmg.tags != null && hc.dmg.tags.Contains(TAG_DREAMGIFT)) return;
                if (!(b.rng.Next() < prob)) return;
                hc.dmg.mul *= dmgMul;
                if (t.alive)
                    b.ApplyStatus(t, "sleep", new StatusOpts { duration = sleepDur, source = u });
            }, 0, u);
        }

        // ---- 整合运动立牌柜：战斗开始时自身已激活盟约临时层数增加；击倒敌人时转化临时层数为固定层数 ----
        static void InstallReunionStand(Battle b, Unit u, double addTemp, double convert)
        {
            bool Enabled() => Json.Truthy(G(b?.flags, "layerGainsEnabled"));
            void OnStart()
            {
                if (!Enabled() || u.ownerId == null || !(addTemp > 0)) return;
                foreach (var id in ContentSupport.UnitBonds(b, u))
                    if (ContentSupport.BondActive(b, u.ownerId, id))
                        BondsRegulation.AddTempLayers(b, u.ownerId, id, addTemp);
            }
            if (b.started) OnStart();
            b.On("battleStart", (_, __) => OnStart(), 0, u);
            b.On("death", (ctx, _) =>
            {
                if (!Enabled() || u.ownerId == null || !(convert > 0)) return;
                if (!Equals(G(ctx, "reason"), "killed")) return;
                if (!(G(ctx, "unit") is Unit dead) || dead.side != "enemy") return;
                var killer = G(ctx, "killer") as Unit;
                var who = killer != null && killer.kind == "token" ? killer.ownerUnit : killer;
                if (!ReferenceEquals(who, u) || !ContentSupport.OnField(u)) return;
                foreach (var id in ContentSupport.UnitBonds(b, u))
                {
                    if (!ContentSupport.BondActive(b, u.ownerId, id)) continue;
                    ConvertTempToFixed(b, u.ownerId, id, convert);
                }
            }, 0, u);
        }

        static void ConvertTempToFixed(Battle b, object pid, string bondId, double n)
        {
            if (!(n > 0) || string.IsNullOrEmpty(bondId)) return;
            var pp = b.PP(pid);
            if (pp?.tempLayerGains == null) return;
            if (!pp.tempLayerGains.TryGetValue(bondId, out var raw)) return;
            double have = Math.Floor(Num(raw));
            if (!(have >= 1)) return;
            double take = Math.Min(have, Math.Floor(n));
            double added = b.AddLayers(pid, bondId, take, "item:reunionstand");
            if (!(added > 0)) return;
            double left = Num(raw) - added;
            if (left > 0) pp.tempLayerGains[bondId] = left;
            else pp.tempLayerGains.Remove(bondId);
        }

        // ---- 乌萨斯学生绸缎带：每有一名同盟约的其他在场干员，技能开启期间每次攻击额外造成一次一定比例攻击力物理伤害 ----
        static void InstallUrsusRibbon(Battle b, Unit u, double ratioPerAlly)
        {
            b.On("hit", (ctx, _) =>
            {
                var hc = ctx as HitCtx;
                if (hc?.source == null || !ReferenceEquals(hc.source, u)) return;
                var t = hc.target;
                if (t == null || t.side != "enemy" || !t.alive || hc.dmg == null) return;
                if (hc.dmg.cancel || !hc.dmg.isAttack) return;
                if (hc.dmg.tags != null && hc.dmg.tags.Contains(TAG_URSUS_RIBBON)) return;
                if (u.skill == null || !u.skill.active || !ContentSupport.OnField(u)) return;
                var mine = ContentSupport.UnitBonds(b, u);
                if (mine.Count == 0) return;
                int n = 0;
                foreach (var a in ContentSupport.PlayerOps(b, u.ownerId, true))
                {
                    if (ReferenceEquals(a, u)) continue;
                    if (ContentSupport.UnitBonds(b, a).Any(x => mine.Contains(x))) n++;
                }
                if (n <= 0) return;
                double amount = u.s.atk * ratioPerAlly;
                if (!(amount > 0) || double.IsNaN(amount) || double.IsInfinity(amount)) return;
                for (int i = 0; i < n && t.alive; i++)
                    b.DealDamage(u, t, b.MakeDamage(M(
                        "amount", amount, "type", "phys", "isAttack", false, "isSkill", false,
                        "canDodge", false, "tags", KitShared.Tags(TAG_URSUS_RIBBON))));
            }, 0, u);
        }

        // ---- 塔拉歌谣集：自身及周围八格干员每秒回复技力；技能开启期间造成的伤害提升 ----
        static void InstallTaraBallad(Battle b, Unit u, double spPerSec, double skillDmgMul)
        {
            b.Every(1, (bb, __) =>
            {
                if (u == null || !u.alive || !u.deployed || !ContentSupport.OnField(u)) return;
                var targets = new List<Unit> { u };
                foreach (var a in ContentSupport.AlliesAround(bb, u, ContentSupport.N8))
                    if (a != null && ContentSupport.IsOp(a)) targets.Add(a);
                foreach (var t in targets)
                {
                    var sk = t.skill;
                    if (sk == null || sk.noSkill || sk.kind == "passive") continue;
                    sk.GainSp(spPerSec, "item:taraballad");
                }
            });
            b.On("hit", (ctx, _) =>
            {
                var hc = ctx as HitCtx;
                if (hc?.source == null || !ReferenceEquals(hc.source, u)) return;
                if (hc.dmg == null || hc.dmg.cancel) return;
                if (hc.dmg.tags != null && hc.dmg.tags.Contains(TAG_TARA_BALLAD)) return;
                if (u.skill == null || !u.skill.active) return;
                hc.dmg.mul *= skillDmgMul;
            }, 0, u);
        }

        // ---- “莱茵生命流”：自身受到伤害 -24%，对其他干员造成的治疗效果提升 ----
        static void InstallRhineFlow(Battle b, Unit u, object raw, double healMul, int idx, bool inherited)
        {
            ContentSupport.PassiveBuff(b, u, TAG_RHINE_FLOW + ":" + Str(raw) + (inherited ? "#" + idx : ""),
                M("dmgTakenMul", 0.76));
            b.On("heal", (ctx, _) =>
            {
                var hc = ctx as HealCtx;
                if (hc?.source == null || hc.target == null || !ReferenceEquals(hc.source, u)) return;
                if (ReferenceEquals(hc.target, u) || hc.target.side != "ally") return;
                if (!(hc.amount > 0) || double.IsNaN(hc.amount) || double.IsInfinity(hc.amount)) return;
                hc.amount *= healMul;
            }, 0, u);
        }

        // ---- 深海猎人模型：每次部署后一段时间内，自身及周围 4 格的【深海猎人】干员攻击速度提升 ----
        static void InstallDeepSeaModel(Battle b, Unit u, double aspd, double duration, int idx, bool inherited)
        {
            string key = TAG_DEEPSEA_MODEL + ":" + u.id + (inherited ? "#" + idx : "");
            b.Every(0.5, (bb, __) =>
            {
                if (u == null || !u.alive || !u.deployed || !ContentSupport.OnField(u)) return;
                if (bb.time - u.deployedAt > duration + 1e-9) return;
                var targets = new List<Unit> { u };
                foreach (var a in ContentSupport.AlliesAround(bb, u))
                    if (a != null && ContentSupport.IsOp(a) && ContentSupport.IsMember(bb, a, StardustBonds.DEEP_SEA)) targets.Add(a);
                foreach (var t in targets)
                    bb.AddBuff(t, M("key", key, "duration", 0.6, "mods", M("aspd", aspd), "refresh", "replace", "source", u));
            });
        }

        // ---- 东国断打刀：部署后 25 秒内每秒流失 1% 最大生命值 ----
        static void InstallHigashiBlade(Battle b, Unit u)
        {
            const string AT = "stardust:higashiblade:deployAt";
            void Mark()
            {
                if (u != null && u.alive && u.deployed) u.mem[AT] = b.time;
            }
            Mark();
            b.On("battleStart", (_, __) => Mark(), 0, u);
            b.On("deploy", (c, _) => { if (G(c, "unit") is Unit x && ReferenceEquals(x, u)) Mark(); }, 0, u);
            b.Every(1, (_, __) =>
            {
                if (u == null || !u.alive || !u.deployed || !ContentSupport.OnField(u)) return;
                if (!(u.mem.TryGetValue(AT, out var raw) && raw is double start)) return;
                if (b.time > start + 25 + 1e-6) return;
                double loss = u.s.maxHp * 0.01;
                if (loss > 0)
                    b.LoseHp(u, loss, new LoseHpOpts { sourceless = true, tags = new List<string> { TAG_HIGASHI_BLADE } });
            });
        }

        // ---- 激发针剂：攻击命中时追加本次伤害 6%/10% 的狂躁损伤（element/burn） ----
        static void InstallManiaAmp(Battle b, Unit u, double scale)
        {
            if (!(scale > 0)) return;
            b.On("hit", (ctx, _) =>
            {
                var hc = ctx as HitCtx;
                if (hc?.source == null || !ReferenceEquals(hc.source, u)) return;
                var t = hc.target;
                if (t == null || t.side != "enemy" || !t.alive || hc.dmg == null) return;
                if (hc.dmg.cancel || !KitShared.IsMainHit(hc.dmg)) return;
                if (hc.dmg.type == "element") return;
                if (hc.dmg.tags != null && hc.dmg.tags.Contains(TAG_MANIA)) return;
                double amount = hc.dmg.amount * scale;
                if (!(amount > 0) || double.IsNaN(amount) || double.IsInfinity(amount)) return;
                b.DealDamage(u, t, b.MakeDamage(M(
                    "amount", amount, "type", "element", "element", "burn",
                    "canDodge", false, "tags", KitShared.Tags(TAG_MANIA))));
            }, 0, u);
        }

        // ---- 雷姆必拓罐头：每 5 秒获得 1 层护盾；持有护盾时攻击额外造成自身生命上限 10%/15% 物理伤害 ----
        static void InstallGreens(Battle b, Unit u, double scale)
        {
            const string SHIELD_KEY = "item:stardust:greencan:shield";
            b.Every(5, (bb, __) =>
            {
                if (u == null || !u.alive || !u.deployed || !ContentSupport.OnField(u)) return;
                var cur = u.FindBuff(SHIELD_KEY);
                if (cur != null) { cur.shieldHits += 1; u.MarkDirty(); }
                else bb.AddBuff(u, M("key", SHIELD_KEY, "shieldHits", 1.0,
                    "visible", true, "keepEmptyShield", true, "duration", double.PositiveInfinity));
            });
            if (!(scale > 0)) return;
            b.On("hit", (ctx, _) =>
            {
                var hc = ctx as HitCtx;
                if (hc?.source == null || !ReferenceEquals(hc.source, u)) return;
                var t = hc.target;
                if (t == null || t.side != "enemy" || !t.alive || hc.dmg == null) return;
                if (hc.dmg.cancel || !KitShared.IsMainHit(hc.dmg)) return;
                if (hc.dmg.tags != null && hc.dmg.tags.Contains(TAG_GREENS)) return;
                bool hasShield = false;
                if (u.buffs != null)
                    foreach (var bf in u.buffs)
                        if (bf != null && (bf.shield > 0 || bf.shieldHits > 0)) { hasShield = true; break; }
                if (!hasShield) return;
                double amount = u.s.maxHp * scale;
                if (!(amount > 0) || double.IsNaN(amount) || double.IsInfinity(amount)) return;
                b.DealDamage(u, t, b.MakeDamage(M(
                    "amount", amount,
                    "type", "phys",
                    "canDodge", false,
                    "tags", KitShared.Tags(TAG_GREENS))));
            }, 0, u);
        }

        // ---- 美梦成真：每次攻击同时伤害身前一格地块的敌我单位 ----
        static void InstallSplash(Battle b, Unit u)
        {
            b.On("hit", (ctx, _) =>
            {
                var hc = ctx as HitCtx;
                if (hc?.source == null || !ReferenceEquals(hc.source, u)) return;
                var t = hc.target;
                if (t == null || t.side != "enemy" || !t.alive || hc.dmg == null) return;
                if (hc.dmg.cancel || !KitShared.IsMainHit(hc.dmg)) return;
                if (hc.dmg.tags != null && hc.dmg.tags.Contains(TAG_SPLASH)) return;
                var front = ContentSupport.FrontTile(u, 1);
                var hit = b.UnitAt(front.Item1, front.Item2);
                if (hit == null || !hit.alive || ReferenceEquals(hit, t)) return;
                b.DealDamage(u, hit, b.MakeDamage(M(
                    "amount", hc.dmg.amount,
                    "type", string.IsNullOrEmpty(hc.dmg.type) ? "phys" : hc.dmg.type,
                    "canDodge", false,
                    "tags", KitShared.Tags(TAG_SPLASH))));
            }, 0, u);
        }

        // ---- 崩解源石：每次造成伤害叠一层防御削减（至多 5 层） ----
        static void InstallOre(Battle b, Unit u, double flat)
        {
            if (!(flat > 0)) return;
            b.On("hit", (ctx, _) =>
            {
                var hc = ctx as HitCtx;
                if (hc?.source == null || !ReferenceEquals(hc.source, u)) return;
                var t = hc.target;
                if (t == null || t.side != "enemy" || !t.alive || hc.dmg == null) return;
                if (hc.dmg.cancel || !KitShared.IsMainHit(hc.dmg)) return;
                if (hc.dmg.tags != null && hc.dmg.tags.Contains(TAG_ORE)) return;
                string mk = "stardust:ore:" + u.id;
                int stacks = t.mem.TryGetValue(mk, out var sv) && sv is double sd ? (int)sd : 0;
                if (stacks >= 5) return;
                stacks++;
                t.mem[mk] = (double)stacks;
                double pct = Math.Min(0.95, stacks * flat / Math.Max(1.0, t.s.def));
                b.ApplyStatus(t, "defDown", new StatusOpts { duration = 6, value = pct, source = u });
            }, 0, u);
        }
    }
}
