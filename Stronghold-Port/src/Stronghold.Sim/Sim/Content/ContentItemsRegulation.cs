// Stronghold.Sim / Content/ContentItemsRegulation.cs
//
// 逐行移植自原工程 server/sim/content/items/battle.js 的规程·序列Ⅰ装备 buff（BY_BUFF 里 act3autochess_* 的键）。
// 这些键在默认数据里不存在，只在版本数据中出现。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class ContentItems
    {
        static readonly HashSet<string> RIOT = new HashSet<string>(StringComparer.Ordinal) { "stun", "freeze", "fear" };

        static ContentItems()
        {
            RegisterRegulationBuffs();
        }

        static bool Proc(DamageInfo dmg) => IsProc(dmg);
        static bool Addition(DamageInfo dmg) => dmg != null
            && (Damage.DamageAttackType(dmg) == "ADDITION" || (dmg.tags != null && dmg.tags.Contains("addition")));

        static Unit Pick(Battle b, List<Unit> list)
            => list == null || list.Count == 0 ? null : list[(int)Math.Floor(b.rng.Next() * list.Count)];

        static bool HardControl(Unit t)
        {
            if (t == null) return false;
            var f = t.s?.flags;
            if (f != null && ((f.TryGetValue("freeze", out var fz) && Json.Truthy(fz))
                              || (f.TryGetValue("fear", out var fr) && Json.Truthy(fr)))) return true;
            foreach (var bf in t.buffs)
                if ((bf.status ?? bf.key) == "stun") return true;
            return false;
        }

        static List<string> ActiveBondIdsOf(Battle b, object pid)
        {
            var ps = b.GetPlayer(pid);
            var outp = new List<string>();
            if (ps?.bonds == null) return outp;
            foreach (var kv in ps.bonds)
                if (kv.Value is Dictionary<string, object> st && Json.Truthy(KitShared.Get(st, "active"))) outp.Add(kv.Key);
            return outp;
        }

        static void RegisterRegulationBuffs()
        {
            EXTRA_BUFFS["act3autochess_equip_acarm126_global_buff"] = Rainbow;
            EXTRA_BUFFS["act3autochess_equip_acarm127_global_buff"] = SnowCloak;
            EXTRA_BUFFS["act3autochess_equip_acarm136_ability"] = FirstAidKit;
            EXTRA_BUFFS["act3autochess_equip_acarm132_global_buff"] = TurboGlove;
            EXTRA_BUFFS["act3autochess_equip_acarm138_global_buff"] = UrsusBreather;
            EXTRA_BUFFS["act3autochess_equip_acarm131_global_buff"] = MultiSupplement;
            EXTRA_BUFFS["act3autochess_equip_acarm133_global_buff"] = IberiaBoneBlade;
            EXTRA_BUFFS["act3autochess_equip_acarm134_ability"] = LethaniaDrum;
            EXTRA_BUFFS["act3autochess_equip_acarm137_global_buff"] = ReliableWatch;
            EXTRA_BUFFS["act3autochess_equip_acarm140_global_buff"] = (_, __, ___, ____) => { };
            EXTRA_BUFFS["act3autochess_equip_acarm141_global_buff"] = MercNameplate;
            EXTRA_BUFFS["act3autochess_equip_acarm158_global_buff"] = BottledReaction;
            EXTRA_BUFFS["act3autochess_equip_acarm144_global_buff"] = DisputerBaton;
            EXTRA_BUFFS["act3autochess_equip_acarm143_ability"] = DisputerGas;
            EXTRA_BUFFS["act3autochess_equip_acarm147_global_buff"] = UnyieldingField;
            EXTRA_BUFFS["act3autochess_equip_acarm149_global_buff"] = KineticAccelerator;
            EXTRA_BUFFS["act3autochess_equip_acarm150_global_buff"] = KineticCrossbow;
            EXTRA_BUFFS["act3autochess_equip_acarm152_global_buff"] = BeakOfAbsorption;
            EXTRA_BUFFS["act3autochess_equip_acarm153_global_buff"] = HeartOfAbsorption;
            EXTRA_BUFFS["act3autochess_equip_acarm156_global_buff"] = PegasusGlory;
            EXTRA_BUFFS["act3autochess_equip_acarm145_ability"] = RiotGear;
            EXTRA_BUFFS["act3autochess_equip_acarm148_global_buff"] = GuardianWard;
            EXTRA_BUFFS["act3autochess_equip_acarm145_global_buff"] = (_, __, ___, ____) => { };
            EXTRA_BUFFS["act3autochess_equip_acarm148_ability"] = (_, __, ___, ____) => { };
            EXTRA_BUFFS["act3autochess_equip_acarm151_ability"] = (_, __, ___, ____) => { };
            EXTRA_BUFFS["act3autochess_equip_acarm154_global_buff"] = (_, __, ___, ____) => { };
        }

        // 虹彩活血饮料：无法被治疗 + 生命回复速度（不被禁疗阻断的 regen）。
        static void Rainbow(Battle b, Unit u, Dictionary<string, object> p, ItemScope S)
        {
            double v = Num(G(p, "value"));
            if (!(v > 0)) return;
            S.Stat("rainbow", KitShared.M("hpRegen", v), KitShared.M("flags", KitShared.M("noHeal", true)));
        }

        // 雪祀之衣：阻挡数 / 嘲讽。
        static void SnowCloak(Battle b, Unit u, Dictionary<string, object> p, ItemScope S)
        {
            var mods = new Dictionary<string, object>(StringComparer.Ordinal);
            if (Num(G(p, "block_cnt")) != 0) mods["blockCnt"] = Num(G(p, "block_cnt"));
            if (Num(G(p, "taunt_level")) != 0) mods["taunt"] = Num(G(p, "taunt_level"));
            if (mods.Count > 0) S.Stat("snow", mods);
        }

        // 聚合急救箱：攻击范围内每名友军第一次跌破阈值时按自身最大生命治疗一次。
        static void FirstAidKit(Battle b, Unit u, Dictionary<string, object> p, ItemScope S)
        {
            double thr = Num(G(p, "check_hp_ratio"), 0.5);
            double healR = Num(G(p, "hp_ratio"));
            if (!(healR > 0)) return;
            var seen = new HashSet<int>();
            S.Every(0.25, (bb, __) =>
            {
                if (!ContentSupport.OnField(u)) return;
                foreach (var a in bb.allyUnits)
                {
                    if (!ContentSupport.IsOp(a) || !Equals(a.ownerId, u.ownerId) || !ContentSupport.OnField(a) || seen.Contains(a.id)) continue;
                    if (!ContentSupport.InRange(u, a) || !(a.hpRatio < thr)) continue;
                    seen.Add(a.id);
                    bb.Heal(u, a, a.s.maxHp * healR);
                }
            }, true);
        }

        // 灵巧涡轮手套：每次受伤清空层数；每秒 +attack_speed，上限 atk_speed_layer_max。
        static void TurboGlove(Battle b, Unit u, Dictionary<string, object> p, ItemScope S)
        {
            double step = Num(G(p, "attack_speed"));
            double cap = Math.Max(1, Math.Floor(Num(G(p, "atk_speed_layer_max"), 20)));
            if (step == 0) return;
            double n = 0;
            int seq = u.deploySeq;
            string key = S.Key("glove");
            void Apply()
            {
                if (n > 0)
                    S.Buff(u, KitShared.M("key", key, "mods", KitShared.M("aspd", step * n),
                        "persist", true, "allowDead", true, "refresh", "replace"));
                else b.RemoveBuff(u, key);
            }
            S.Every(1, (bb, __) =>
            {
                if (!ContentSupport.OnField(u)) return;
                if (u.deploySeq != seq) { seq = u.deploySeq; n = 0; }
                if (n < cap) { n++; Apply(); }
            });
            S.On("damaged", (ctx, __) =>
            {
                var c = (DamagedCtx)ctx;
                if (!ReferenceEquals(c.target, u) || !(c.amount > 0) || Damage.IsHpLoss(c.dmg) || n == 0) return;
                n = 0;
                Apply();
            });
            S.On("deploy", (ctx, __) =>
            {
                if (!ReferenceEquals(KitShared.Get(ctx, "unit"), u)) return;
                seq = u.deploySeq;
                n = 0;
                Apply();
            });
        }

        // 乌萨斯呼吸器：每次部署 +block_cnt_cell / atk_cell，上限 layer_max。
        static void UrsusBreather(Battle b, Unit u, Dictionary<string, object> p, ItemScope S)
        {
            double block = Num(G(p, "block_cnt_cell"));
            double atk = Num(G(p, "atk_cell"));
            double cap = Math.Max(1, Math.Floor(Num(G(p, "layer_max"), 1)));
            double n = 0;
            int? seq = null;
            void Apply()
            {
                var mods = KitShared.M("blockCnt", block * n);
                foreach (var kv in ContentSupport.DirectMods(atk * n)) mods[kv.Key] = kv.Value;
                S.Stat("breath", mods);
            }
            void Add(int s)
            {
                if (seq == s) return;
                seq = s;
                if (n < cap) n++;
                Apply();
            }
            if (ContentSupport.OnField(u)) Add(u.deploySeq);
            S.On("deploy", (ctx, __) =>
            {
                if (ReferenceEquals(KitShared.Get(ctx, "unit"), u)) Add(u.deploySeq);
            });
        }

        // 多功能补剂：每次非装备伤害给自身已激活盟约加临时层（按盟约封顶，撤离时扣回）。
        static void MultiSupplement(Battle b, Unit u, Dictionary<string, object> p, ItemScope S)
        {
            double add = Math.Floor(Num(G(p, "temp_stack_count_add")));
            double cap = Math.Floor(Num(G(p, "temp_stack_count_max")));
            if (!(add > 0) || !(cap > 0)) return;
            var got = new Dictionary<string, double>(StringComparer.Ordinal);
            OnDamageEnemies(S, u, (t, c) =>
            {
                if (IsProc(c.dmg)) return;
                var ps = b.GetPlayer(u.ownerId);
                if (ps?.bonds == null) return;
                foreach (var id in ContentSupport.UnitBonds(b, u))
                {
                    if (!ContentSupport.BondActive(b, u.ownerId, id)) continue;
                    if (!(ps.bonds.TryGetValue(id, out var raw) && raw is Dictionary<string, object> bond)) continue;
                    double have = got.TryGetValue(id, out var gv) ? gv : 0;
                    double n = Math.Min(add, cap - have);
                    if (n <= 0) continue;
                    bond["layers"] = Num(KitShared.Get(bond, "layers")) + n;
                    got[id] = have + n;
                }
            });
            S.OnDispose(() =>
            {
                var ps = b.GetPlayer(u.ownerId);
                if (ps?.bonds == null) return;
                foreach (var kv in got)
                    if (ps.bonds.TryGetValue(kv.Key, out var raw) && raw is Dictionary<string, object> bond)
                        bond["layers"] = Math.Max(0, Num(KitShared.Get(bond, "layers")) - kv.Value);
                got.Clear();
            });
        }

        // 伊比利亚骨刺刀：每次非装备伤害追加 1 + double_damage 段法术伤害。
        static void IberiaBoneBlade(Battle b, Unit u, Dictionary<string, object> p, ItemScope S)
        {
            double sc = Num(G(p, "atk_scale"));
            double hits = 1 + Math.Max(0, Math.Floor(Num(G(p, "double_damage"))));
            if (!(sc > 0) || !(hits > 0)) return;
            OnDamageEnemies(S, u, (t, c) =>
            {
                if (IsProc(c.dmg) || Addition(c.dmg)) return;
                for (int i = 0; i < hits && t.alive; i++)
                    b.DealDamage(u, t, b.MakeDamage(KitShared.M("amount", u.s.atk * sc, "type", "arts",
                        "tags", ProcTags("bone"))));
            });
        }

        // 莱塔尼亚小鼓：攻击范围内有单位倒下时恢复 sp（不含自身倒下）。
        static void LethaniaDrum(Battle b, Unit u, Dictionary<string, object> p, ItemScope S)
        {
            double sp = Num(G(p, "sp"));
            if (!(sp > 0)) return;
            S.On("death", (ctx, __) =>
            {
                var v = KitShared.Get(ctx, "unit") as Unit;
                if (v == null || ReferenceEquals(v, u) || !ContentSupport.OnField(u) || u.skill == null) return;
                if (!ContentSupport.InRange(u, v)) return;
                u.skill.GainSp(sp, "item");
            });
        }

        // 可靠怀表：技能消耗倍率 / 下限；技能期间攻速按基础攻速的比例降低。
        static void ReliableWatch(Battle b, Unit u, Dictionary<string, object> p, ItemScope S)
        {
            if (u.skill == null || !(u.skill.baseSpCost > 0)) return;
            double scale = Num(G(p, "sp_cost_scale"), 1);
            double minCost = Math.Floor(Num(G(p, "sp_cost_min")));
            double frac = Num(G(p, "attack_speed"));
            if (scale > 0 && scale != 1)
            {
                u.skill.spCostMul *= scale;
                S.OnDispose(() => { if (u.skill != null) u.skill.spCostMul /= scale; });
            }
            double raw = Math.Floor(u.skill.baseSpCost * u.skill.spCostMul);
            if (minCost > 0 && raw < minCost) S.Stat("spmin", KitShared.M("spCostFlat", minCost - raw));
            if (frac == 0) return;
            string key = S.Key("slow");
            S.Every(0.5, (bb, __) =>
            {
                if (u.skill != null && u.skill.active)
                    S.Buff(u, KitShared.M("key", key, "duration", 0.6,
                        "mods", KitShared.M("aspd", (u.@base.TryGetValue("aspd", out var av) ? av : 100) * frac),
                        "refresh", "replace"));
                else bb.RemoveBuff(u, key);
            }, true);
        }

        // 佣兵名牌：按玩家已激活盟约数加 ATK / 最大生命，上限 max_layer。
        static void MercNameplate(Battle b, Unit u, Dictionary<string, object> p, ItemScope S)
        {
            double atk = Num(G(p, "atk")), hp = Num(G(p, "hp"));
            double cap = Math.Max(0, Math.Floor(Num(G(p, "max_layer"), 8)));
            if (atk == 0 && hp == 0) return;
            S.Every(0.5, (bb, __) =>
            {
                double n = Math.Min(cap, ActiveBondIdsOf(bb, u.ownerId).Count);
                if (n > 0) S.Stat("bonds", ContentSupport.DirectMods(atk * n, 0, hp * n));
                else bb.RemoveBuff(u, S.Key("bonds"));
            }, true);
        }

        // 瓶装烈性反应：对处于元素爆发（burstLock）的目标伤害 ×damage_scale。
        static void BottledReaction(Battle b, Unit u, Dictionary<string, object> p, ItemScope S)
        {
            double sc = Num(G(p, "damage_scale"), 1);
            if (sc == 1) return;
            S.On("hit", (ctx, __) =>
            {
                var c = (HitCtx)ctx;
                if (!ReferenceEquals(c.source, u) || c.target == null || c.dmg == null || c.dmg.type == "element" || IsProc(c.dmg)) return;
                var flags = c.target.s?.flags;
                if (flags != null && flags.TryGetValue("burstLock", out var bl) && Json.Truthy(bl)) c.dmg.mul *= sc;
            });
        }

        // 驱逐者警棍：对晕眩 / 冻结 / 恐惧目标伤害 ×damage_scale。
        static void DisputerBaton(Battle b, Unit u, Dictionary<string, object> p, ItemScope S)
        {
            double sc = Num(G(p, "damage_scale"), 1);
            if (sc == 1) return;
            S.On("hit", (ctx, __) =>
            {
                var c = (HitCtx)ctx;
                if (!ReferenceEquals(c.source, u) || c.target == null || c.dmg == null || c.dmg.type == "element" || IsProc(c.dmg)) return;
                if (HardControl(c.target)) c.dmg.mul *= sc;
            });
        }

        // 驱逐者瓦斯：攻击范围内敌人的晕眩 / 冻结 / 恐惧时长 ×(1 + one_minus_status_resistance)。
        static void DisputerGas(Battle b, Unit u, Dictionary<string, object> p, ItemScope S)
        {
            double extra = Num(G(p, "one_minus_status_resistance"));
            if (extra == 0) return;
            S.On("beforeStatus", (ctx, __) =>
            {
                var c = (Dictionary<string, object>)ctx;
                string status = c.TryGetValue("status", out var sv) ? sv as string : null;
                var target = KitShared.Get(c, "target") as Unit;
                if (status == null || !RIOT.Contains(status) || target == null || target.side != "enemy") return;
                if (!ContentSupport.OnField(u) || !ContentSupport.InRange(u, target)) return;
                double d = Num(KitShared.Get(c, "duration"), double.NaN);
                if (!(d > 0) || double.IsInfinity(d)) return;
                c["duration"] = d * (1 + extra);
            });
        }

        // 不退者力场：阻挡数 +block_cnt；按当前阻挡数加最大生命 / 防御。
        static void UnyieldingField(Battle b, Unit u, Dictionary<string, object> p, ItemScope S)
        {
            double block = Num(G(p, "block_cnt"));
            double hp = Num(G(p, "hp_cell")), def = Num(G(p, "def_cell"));
            if (block != 0) S.Stat("block", KitShared.M("blockCnt", block));
            S.Every(0.5, (bb, __) =>
            {
                int n = ContentSupport.OnField(u) && u.blocking != null ? u.blocking.Count : 0;
                if (n > 0 && (hp != 0 || def != 0)) S.Stat("cell", ContentSupport.DirectMods(0, def * n, hp * n));
                else bb.RemoveBuff(u, S.Key("cell"));
            }, true);
        }

        // 动能加速器：攻击 / 治疗叠攻速；融合的轰击弩满层后按概率溅射。
        static void KineticAccelerator(Battle b, Unit u, Dictionary<string, object> p, ItemScope S)
        {
            double step = Num(G(p, "attack_speed"));
            double cap = Math.Max(1, Math.Floor(Num(G(p, "layer_max"), 60)));
            bool splash = p != null && p.ContainsKey("have_splash_damage") && Num(G(p, "have_splash_damage")) != 0;
            if (step == 0 && !splash) return;
            double n = 0;
            double ready = double.NegativeInfinity;
            string key = S.Key("kine");
            void Grow()
            {
                if (step == 0 || n >= cap) return;
                n++;
                S.Buff(u, KitShared.M("key", key, "mods", KitShared.M("aspd", step * n),
                    "persist", true, "allowDead", true, "refresh", "replace"));
            }
            void Burst()
            {
                if (!splash || n < cap || b.time < ready || !(Num(G(p, "prob")) > 0 && b.rng.Next() < Num(G(p, "prob")))) return;
                ready = b.time + Num(G(p, "splash_cd"), 0.5);
                var cands = b.EnemiesInKeys(u.rangeKeys, u, u.profile);
                var target = Pick(b, cands);
                if (target == null) return;
                double amt = u.s.atk * Num(G(p, "atk_scale"), 1);
                double r = Num(G(p, "range_radius"), 1.5);
                foreach (var e in b.EnemiesInRadius(target.x, target.y, r))
                {
                    if (e == null || !e.alive) continue;
                    b.DealDamage(u, e, b.MakeDamage(KitShared.M("amount", amt, "type", "phys",
                        "tags", ProcTags("kine"))));
                }
            }
            S.On("attack", (ctx, __) =>
            {
                if (!ReferenceEquals(KitShared.Get(ctx, "attacker"), u)) return;
                if (n >= cap) Burst();
                else Grow();
            });
            if (splash) return;
            S.On("heal", (ctx, __) =>
            {
                var c = (HealCtx)ctx;
                if (!ReferenceEquals(c.source, u) || c.opts != null && c.opts.regen || !(c.amount > 0)) return;
                Grow();
            });
        }

        // 动能单手弩：命中时按概率把该次伤害 ×atk_scale。
        static void KineticCrossbow(Battle b, Unit u, Dictionary<string, object> p, ItemScope S)
        {
            double pr = Num(G(p, "prob")), sc = Num(G(p, "atk_scale"), 1);
            if (!(pr > 0) || sc == 1) return;
            S.On("hit", (ctx, __) =>
            {
                var c = (HitCtx)ctx;
                if (!ReferenceEquals(c.source, u) || c.dmg == null || c.dmg.type == "element" || IsProc(c.dmg)) return;
                if (b.rng.Next() < pr) c.dmg.mul *= sc;
            });
        }

        static bool CanDouble(Unit u, Dictionary<string, object> p)
            => p != null && p.ContainsKey("can_double") && Num(G(p, "can_double")) != 0 && u.skill != null && u.skill.active;

        // 汲取者之喙：把造成的伤害按 heal_scale 治疗自身（技能中可翻倍）。
        static void BeakOfAbsorption(Battle b, Unit u, Dictionary<string, object> p, ItemScope S)
        {
            double sc = Num(G(p, "heal_scale"));
            if (!(sc > 0)) return;
            OnDamageEnemies(S, u, (t, c) =>
            {
                if (IsProc(c.dmg)) return;
                double amt = c.amount * sc * (CanDouble(u, p) ? 2 : 1);
                if (amt > 0) b.Heal(u, u, amt, new HealOpts { self = true, lifesteal = true });
            });
        }

        // 汲取者之心：atk / 攻速常驻；每秒流失最大生命比例（可翻倍，并且技能中无法被治疗）。
        static void HeartOfAbsorption(Battle b, Unit u, Dictionary<string, object> p, ItemScope S)
        {
            double atk = Num(G(p, "atk")), aspd = Num(G(p, "attack_speed")), ratio = Num(G(p, "hp_ratio_base"));
            string key = S.Key("noheal");
            S.Every(0.5, (bb, __) =>
            {
                double m = CanDouble(u, p) ? 2 : 1;
                var mods = ContentSupport.DirectMods(atk * m);
                if (aspd != 0) mods["aspd"] = aspd * m;
                if (atk != 0 || aspd != 0) S.Stat("core", mods);
                if (m == 2) S.Buff(u, KitShared.M("key", key, "duration", 0.6,
                    "flags", KitShared.M("noHeal", true), "refresh", "replace"));
                else bb.RemoveBuff(u, key);
            }, true);
            if (!(ratio > 0)) return;
            S.Every(1, (bb, __) =>
            {
                if (!ContentSupport.OnField(u)) return;
                double want = u.s.maxHp * ratio * (CanDouble(u, p) ? 2 : 1);
                double room = u.hp - 1;
                if (room > 0) bb.LoseHp(u, Math.Min(want, room));
            });
        }

        // 天马之耀：每次非装备命中追加真实伤害，并按最大生命比例回复。
        static void PegasusGlory(Battle b, Unit u, Dictionary<string, object> p, ItemScope S)
        {
            double sc = Num(G(p, "atk_scale"));
            double regen = Num(G(p, "hp_recovery_per_sec_by_max_hp_ratio"));
            if (regen != 0) S.Stat("regen", KitShared.M("hpRegenRatio", regen));
            if (!(sc > 0)) return;
            OnDamageEnemies(S, u, (t, c) =>
            {
                // 0.4.2：追加伤害（ADDITION）不再触发，且本次追加本身标记为 ADDITION（避免与盟约骑手互触）
                if (IsProc(c.dmg) || Addition(c.dmg)) return;
                b.DealDamage(u, t, b.MakeDamage(KitShared.M("amount", u.s.atk * sc, "type", "true",
                    "attackType", "ADDITION", "tags", ProcTags("pegasus"))));
            });
        }

        sealed class RiotState { public bool busy; }

        // 驱逐者防暴装备：技能期间把范围内刚上的硬控按概率传给 1.5 格内另一个敌人。
        static void RiotGear(Battle b, Unit u, Dictionary<string, object> p, ItemScope S)
        {
            double pr = Num(G(p, "prob"));
            double dur = Num(G(p, "ab_buff_duration"), 3);
            if (!(pr > 0) || !(dur > 0)) return;
            var store = ContentSupport.BattleStore(b, "items:riot", () => new RiotState()) as RiotState;
            S.On("statusApplied", (ctx, __) =>
            {
                var c = (Dictionary<string, object>)ctx;
                if (store == null || store.busy || !Json.Truthy(KitShared.Get(c, "entered"))) return;
                string status = KitShared.Get(c, "status") as string;
                var target = KitShared.Get(c, "target") as Unit;
                if (status == null || !RIOT.Contains(status) || target == null || target.side != "enemy") return;
                if (!ContentSupport.OnField(u) || u.skill == null || !u.skill.active || !ContentSupport.InRange(u, target)) return;
                if (!(b.rng.Next() < pr)) return;
                var near = b.EnemiesInRadius(target.x, target.y, 1.5)
                    .Where(e => !ReferenceEquals(e, target) && e != null && e.alive).ToList();
                var t2 = Pick(b, near);
                if (t2 == null) return;
                store.busy = true;
                try { b.ApplyStatus(t2, status, new StatusOpts { duration = dur, source = u }); }
                finally { store.busy = false; }
            });
        }

        // 不退者卫护系统：技能开始时把 range_radius 内敌人拉向自身。
        static void GuardianWard(Battle b, Unit u, Dictionary<string, object> p, ItemScope S)
        {
            double dur = Num(G(p, "attract_duration"));
            double r = Num(G(p, "range_radius"));
            if (!(dur > 0) || !(r > 0)) return;
            S.On("skillStart", (ctx, __) =>
            {
                if (!ReferenceEquals(KitShared.Get(ctx, "unit"), u) || !ContentSupport.OnField(u)) return;
                foreach (var e in b.EnemiesInRadius(u.x, u.y, r))
                    if (e != null && e.alive)
                        b.ApplyStatus(e, "attract", new StatusOpts
                        {
                            duration = dur, source = u, point = KitShared.M("x", u.x, "y", u.y),
                        });
            });
        }
    }
}
