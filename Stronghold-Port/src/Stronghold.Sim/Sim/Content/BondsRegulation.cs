// Stronghold.Sim / Content/BondsRegulation.cs
//
// 逐行移植自原工程 server/sim/content/bonds/regulation.js 的规程·序列Ⅰ盟约条款。
// 分发按 effectId（规程复用了炎/萨尔贡/谢拉格/叙拉古/卡西米尔，并换了效果 id）。
// 本文件先接入炎/维多利亚/乌萨斯三条；其余效果 id 仍回落到旧安装器。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class BondsRegulation
    {
        const string K_YAN = "act3autochess_bond_eff_yan";
        const string K_YAN_ENEMY = "act3autochess_bond_eff_yan[enemy]";
        const string K_VICTORIA = "act3autochess_bond_eff_victoria";
        const string K_URSUS = "act3autochess_bond_eff_ursus";
        const string K_KJERAG = "act3autochess_bond_eff_kjerag";
        const string K_KJERAG_POWER = "act3autochess_bond_eff_kjerag_power";
        const string K_SIRACUSA = "act3autochess_bond_eff_siracusa";
        const string K_DOC = "act3autochess_bond_eff_doc";
        const string K_SARGON = "act3autochess_bond_eff_sargon";
        const string K_SARGON_POWER = "act3autochess_bond_eff_sargon_power";
        const string K_SARGON_TILE = "act3autochess_bond_eff_sargon_power[tile_listener]";
        const string K_IBERIA = "act3autochess_bond_eff_iberia[enemy]";
        const string K_KAZIMIERZ = "act3autochess_bond_eff_kazimierz";
        const string K_EGIR = "act3autochess_bond_eff_egir";
        const string K_ARCANE = "act3autochess_bond_eff_arcane";
        const string K_ARCANE_ENEMY = "act3autochess_bond_eff_arcane_power[enemy]";
        const string GIANT = "enemy_9024_acsgnt";

        static readonly string[] SIRACUSA_STATUS = { "stun", "fear", "attract", "cold", "palsy", "groundbind" };

        static readonly string[] YAN_ELEMENTS = { "neural", "erosion", "burn", "apoptosis", "necrosis", "neural" };

        static object G(object o, string k) => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;
        static double Num(object v, double d = 0)
        {
            if (v is double x && !double.IsNaN(x) && !double.IsInfinity(x)) return x;
            if (v is string s && s.Trim().Length > 0 && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var p)
                && !double.IsNaN(p) && !double.IsInfinity(p)) return p;
            return d;
        }
        static bool Tagged(DamageInfo dmg, string tag) => dmg != null && dmg.tags != null && dmg.tags.Contains(tag);
        static bool Rider(DamageInfo dmg)
        {
            if (dmg == null || Damage.IsHpLoss(dmg) || dmg.type == "element" || dmg.type == "elemental") return true;
            return Damage.DamageAttackType(dmg) == "ADDITION"
                || dmg.tags != null && (dmg.tags.Contains("addition") || dmg.tags.Contains("dot") || dmg.tags.Contains("periodic"));
        }
        static double Scaled(Dictionary<string, object> bb, string baseKey, string perKey, double L, string maxKey)
        {
            double v = Num(G(bb, baseKey)) + Num(G(bb, perKey)) * L;
            if (maxKey != null && G(bb, maxKey) is double cap && cap != 0) v = Math.Min(v, cap);
            return v;
        }

        /// <summary>规程数据（版本数据）：炎的效果键已换成 act3 系列。</summary>
        public static bool IsVersion(Battle b)
        {
            var rec = ContentSupport.BondRecord(b, "yanShip");
            string key = rec != null && G(rec, "bbStr") is Dictionary<string, object> bs ? G(bs, "key") as string : null;
            return key != null && key.StartsWith("act3autochess", StringComparison.Ordinal);
        }

        static Dictionary<string, object> EffectBb(Battle b, string effectId, string key)
            => ContentSupport.BuffParams(ContentSupport.EffectRecord(b, effectId), key);
        static Dictionary<string, object> BondBb(Battle b, object pid, string bondId, string key)
            => ContentSupport.BuffParams(ContentSupport.PlayerBondRecord(b, pid, bondId), key);
        static Dictionary<string, object> BbOf(Battle b, object pid, string bondId, string effectId, string key)
            => BondBb(b, pid, bondId, key) ?? EffectBb(b, effectId, key) ?? new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- 炎 ----

        static void InstallYan2(Battle b, object pid, string effectId, List<Unit> members)
        {
            var bb = BbOf(b, pid, "yanShip", effectId, K_YAN);
            var enemy = BbOf(b, pid, "yanShip", effectId, K_YAN_ENEMY);
            void Apply()
            {
                var mods = ContentSupport.DirectMods(Num(G(bb, "atk_base")) + Num(G(bb, "atk_per_stack")) * ContentSupport.BondLayers(b, pid, "yanShip"));
                foreach (var u in members) ContentSupport.PassiveBuff(b, u, "bond:yan", mods);
            }
            Apply();
            BondsCore.OnLayers(b, pid, "yanShip", Apply);
            var set = new HashSet<Unit>(members);
            b.On("damaged", (ctx, _) =>
            {
                var c = (DamagedCtx)ctx;
                var u = c.source;
                var t = c.target;
                var dmg = c.dmg;
                if (u == null || !set.Contains(u) || t == null || t.side != "enemy" || !t.alive || Rider(dmg) || Tagged(dmg, "bond:yan")) return;
                if (!BondsCore.Reached(b, pid, "yanShip", G(bb, "power_bond_char_cnt"))) return;
                double scale = Scaled(bb, "ex_atk_scale_base", "ex_atk_scale_per_stack", ContentSupport.BondLayers(b, pid, "yanShip"), "ex_atk_scale_max");
                if (!(scale > 0)) return;
                int roll = (int)Math.Floor(b.rng.Next() * YAN_ELEMENTS.Length);
                string element = YAN_ELEMENTS[Math.Max(0, Math.Min(YAN_ELEMENTS.Length - 1, roll))];
                b.DealDamage(u, t, b.MakeDamage(KitShared.M("type", "element", "element", element,
                    "amount", scale * u.s.atk, "tags", KitShared.Tags("bond:yan"))));
            }, 0);
            if (!BondsCore.Reached(b, pid, "yanShip", G(enemy, "power_bond_char_cnt"))) return;
            double RateOf()
            {
                double L = ContentSupport.BondLayers(b, pid, "yanShip");
                return Scaled(enemy, "ep_break_recover_speed_base", "ep_break_recover_speed_per_stack", L, "ep_break_recover_speed_max");
            }
            // EP_BREAK_RECOVER_SPEED：缩短元素爆发的爆发锁定，而不是量槽填充。
            b.Every(0.5, (_, __) =>
            {
                double rate = RateOf();
                if (!(rate > 0)) return;
                foreach (var e in b.enemies)
                {
                    if (e == null || !e.alive) continue;
                    foreach (var buff in e.buffs)
                        if (buff.flags != null && buff.flags.TryGetValue("burstLock", out var bl) && bl
                            && !double.IsNaN(buff.timeLeft) && !double.IsInfinity(buff.timeLeft))
                            buff.timeLeft -= 0.5 * rate;
                }
            });
        }

        // ---- 维多利亚 ----

        static void InstallVictoria2(Battle b, object pid, string effectId, List<Unit> members)
        {
            var bb = BbOf(b, pid, "victoriaShip", effectId, K_VICTORIA);
            void Apply()
            {
                double mul = Num(G(bb, "base_damage_scale"), 1) + Num(G(bb, "damage_scale_per_stack")) * ContentSupport.BondLayers(b, pid, "victoriaShip");
                foreach (var u in members)
                    if (ContentSupport.ItemsOf(u).Count >= 1)
                        ContentSupport.PassiveBuff(b, u, "bond:victoria", KitShared.M("dmgDealtMul", mul));
            }
            Apply();
            BondsCore.OnLayers(b, pid, "victoriaShip", Apply);
            if (!BondsCore.Reached(b, pid, "victoriaShip", G(bb, "power_bond_char_cnt"))) return;
            var set = new HashSet<Unit>(members);
            b.On("skillStart", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                var unit = G(c, "unit") as Unit;
                if (unit == null || !set.Contains(unit) || ContentSupport.ItemsOf(unit).Count == 0) return;
                double L = ContentSupport.BondLayers(b, pid, "victoriaShip");
                double duration = Scaled(bb, "share_equip_duration_base", "share_equip_duration_per_stack", L, "share_equip_duration_max");
                if (!(duration > 0)) return;
                foreach (var a in ContentSupport.AlliesAround(b, unit, ContentSupport.N8))
                    if (ContentSupport.IsOp(a)) ContentItems.LendItemEffects(b, unit, a, 5, duration);
            }, 0);
        }

        // ---- 乌萨斯 ----

        public static double TempBondLayers(Battle b, object pid, string bondId)
        {
            var pp = b?.PP(pid);
            return pp != null && pp.tempLayerGains.TryGetValue(bondId, out var v) ? Num(v) : 0;
        }

        static void AddTemp(Battle b, object pid, string bondId, double n)
        {
            if (!(n > 0) || string.IsNullOrEmpty(bondId)) return;
            var pp = b?.PP(pid);
            if (pp == null) return;
            double cur = pp.tempLayerGains.TryGetValue(bondId, out var v) ? Num(v) : 0;
            double next = Math.Min(1e4, cur + Math.Floor(n));
            double added = next - cur;
            if (!(added > 0)) return;
            pp.tempLayerGains[bondId] = next;
            b.Emit("tempLayers", KitShared.M("playerId", pid, "bondId", bondId, "amount", added));
        }

        /// <summary>规程兵营 batllestart 的临时层数（bonds/regulation.js addTempLayers）。</summary>
        public static void AddTempLayers(Battle b, object pid, string bondId, double n) => AddTemp(b, pid, bondId, n);

        static void InstallUrsus(Battle b, object pid, string effectId, List<Unit> members)
        {
            var bb = BbOf(b, pid, "ursusShip", effectId, K_URSUS);
            void Apply()
            {
                double L = ContentSupport.BondLayers(b, pid, "ursusShip");
                var mods = ContentSupport.DirectMods(
                    Num(G(bb, "atk_base")) + Num(G(bb, "atk_per_stack")) * L,
                    hp: Num(G(bb, "hp_base")) + Num(G(bb, "hp_per_stack")) * L);
                foreach (var u in members) ContentSupport.PassiveBuff(b, u, "bond:ursus", mods);
            }
            Apply();
            BondsCore.OnLayers(b, pid, "ursusShip", Apply);
            var set = new HashSet<Unit>(members);
            bool six = BondsCore.Reached(b, pid, "ursusShip", G(bb, "power_bond_char_cnt"));
            // 塔露拉等：携带 act3autochess_gar_effect_ursusexbondcnt 特质的在场干员提升击倒叠层数
            double ExtraStack(bool power)
            {
                double extra = 0;
                foreach (var op in ContentSupport.PlayerOps(b, pid, true))
                {
                    foreach (var gidObj in GarrisonsBattle.GarrisonIdsOf(op))
                    {
                        string gid = Convert.ToString(gidObj, System.Globalization.CultureInfo.InvariantCulture);
                        var g = ContentSupport.GarrisonRecord(b, gid);
                        if (g == null || (G(g, "effectKey") as string) != "act3autochess_gar_effect_ursusexbondcnt") continue;
                        var gbb = G(g, "bb") as Dictionary<string, object>;
                        extra += Num(G(gbb, power ? "ex_bond_cnt[power]" : "ex_bond_cnt"));
                    }
                }
                return extra;
            }
            b.On("death", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                if ((G(c, "reason") as string) != "killed" || !(G(c, "unit") is Unit u) || u.side != "enemy") return;
                var killer = G(c, "killer") as Unit;
                var who = killer != null && killer.kind == "token" ? killer.ownerUnit : killer;
                if (who == null || !set.Contains(who)) return;
                double n = six ? Num(G(bb, "temp_bond_stack_cnt[power]"), 4) : Num(G(bb, "temp_bond_stack_cnt"), 2);
                double extra = ExtraStack(six) + Num(G(bb, "extra_bond_stack_cnt"));
                AddTemp(b, pid, "ursusShip", n + (extra > 0 ? extra : 0));
            }, 0);
            b.On("hit", (ctx, _) =>
            {
                var c = (HitCtx)ctx;
                var u = c.target;
                var dmg = c.dmg;
                if (u == null || !set.Contains(u) || dmg == null || dmg.type == "true" || Tagged(dmg, "bond:ursus")) return;
                double L = ContentSupport.BondLayers(b, pid, "ursusShip");
                double r = Scaled(bb, "damage_one_minus_base", "damage_one_minus_per_stack", L, "damage_one_minus_max");
                double cut = Math.Max(0, Math.Min(Num(G(bb, "damage_one_minus_max"), 1), r));
                if (!(cut > 0)) return;
                double beforeMul = dmg.mul;
                dmg.mul = beforeMul * (1 - cut);
                double bleed = Math.Abs(dmg.amount * beforeMul * cut) / 10;
                var src = c.source;
                if (!(bleed > 0) || src == null) return;
                if (u.mem.TryGetValue("ursusBleed", out var old) && old is Sched prev) prev.Cancel();
                int ticks = 0;
                Sched timer = null;
                timer = b.Every(1, (bb2, __) =>
                {
                    ticks++;
                    if (ticks > 10 || !u.alive || !src.alive) { timer.Cancel(); return; }
                    bb2.DealDamage(src, u, bb2.MakeDamage(KitShared.M("amount", bleed, "type", "true",
                        "tags", KitShared.Tags("bond:ursus", "periodic"))));
                }, u, null, true);
                u.mem["ursusBleed"] = timer;
            }, 0);
            if (!six) return;
            b.Every(1, (bb2, __) =>
            {
                double L = ContentSupport.BondLayers(b, pid, "ursusShip");
                double scale = Num(G(bb, "atk_scale_base")) + Num(G(bb, "atk_scale_per_stack")) * L;
                if (!(scale > 0)) return;
                foreach (var m in members)
                {
                    if (!ContentSupport.OnField(m) || m.blocking == null || m.blocking.Count == 0) continue;
                    double amount = scale * m.s.atk;
                    foreach (var e in m.blocking)
                        if (e != null && e.alive)
                            bb2.DealDamage(m, e, bb2.MakeDamage(KitShared.M("amount", amount, "type", "arts",
                                "tags", KitShared.Tags("bond:ursus", "periodic"))));
                }
            });
        }

        // ---- 谢拉格 ----

        static (int r, int c)? NearestOpen(Battle b, int fromR, int fromC, int? radius)
        {
            (int r, int c)? best = null;
            double bestD = double.PositiveInfinity;
            for (int r = b.grid.r0; r <= b.grid.r1; r++)
                for (int c = b.grid.c0; c <= b.grid.c1; c++)
                {
                    if (radius != null && Math.Max(Math.Abs(r - fromR), Math.Abs(c - fromC)) > radius.Value) continue;
                    if (!b.grid.CanStand(r, c)) continue;
                    if (b.UnitAt(r, c) != null || b.DownOn(r, c) != null) continue;
                    double d = Math.Abs(r - fromR) + Math.Abs(c - fromC);
                    if (d < bestD) { bestD = d; best = (r, c); }
                }
            return best;
        }

        static void InstallKjerag2(Battle b, object pid, string effectId, List<Unit> members)
        {
            var bb = BbOf(b, pid, "kjeragShip", effectId, K_KJERAG);
            // 战斗黑板也带 power_bond_char_cnt；传给旧安装器会提前开启盟约寒风，因此置 0。
            var legacyBb = new Dictionary<string, object>(bb, StringComparer.Ordinal) { ["power_bond_char_cnt"] = 0.0 };
            BondsCore.InstallKjeragLegacy(b, pid, legacyBb, members);
            var power = BbOf(b, pid, "kjeragShip", effectId, K_KJERAG_POWER);
            double need = Num(G(power, "power_bond_char_cnt"));
            if (!(need > 0)) need = Num(G(bb, "power_bond_char_cnt"));
            if (!BondsCore.Reached(b, pid, "kjeragShip", need)) return;
            b.On("battleStart", (_, __) =>
            {
                var anchor = members.FirstOrDefault(u => ContentSupport.OnField(u)) ?? members.FirstOrDefault();
                if (anchor == null) return;
                var tile = NearestOpen(b, anchor.tileR, anchor.tileC, 5);
                if (tile == null) return;
                var rec = b.data != null ? b.data.GetEnemy(GIANT) : null;
                var raw = G(rec, "raw") as Dictionary<string, object>;
                if (raw == null) return;
                var tb = G(G(raw, "talents"), "bb") as Dictionary<string, object>;
                double step = Num(G(tb, "BondBuff.stackStep"));
                double steps = step > 0 ? Math.Floor(ContentSupport.BondLayers(b, pid, "kjeragShip") / step) : 0;
                double atkMul = 1 + Num(G(tb, "BondBuff.base_atk")) + Num(G(tb, "BondBuff.attack_per_stack")) * steps;
                double hpMul = 1 + Num(G(tb, "BondBuff.base_max_hp")) + Num(G(tb, "BondBuff.max_hp_per_stack")) * steps;
                var st = G(raw, "stats") as Dictionary<string, object>;
                double blockCnt = G(tb, "BlockEnemy.block_cnt") is double bc ? bc : Num(G(st, "blockCnt"));
                b.SpawnToken(anchor, GIANT, tile.Value.r, tile.Value.c, KitShared.M(
                    "def", raw, "anySource", true,
                    "stats", KitShared.M("atk", Num(G(st, "atk")) * atkMul,
                        "maxHp", Num(G(st, "maxHp")) * hpMul, "blockCnt", blockCnt)));
            }, 0, null, null, true);
        }

        // ---- 叙拉古 ----

        static double AbnormalCount(Unit u)
        {
            var f = u.s.flags;
            double n = 0;
            foreach (var k in new[] { "stun", "cold", "fear", "attract", "groundbind" })
                if (f.TryGetValue(k, out var v) && v) n++;
            if (u.buffs != null && u.buffs.Any(x => x.status == "palsy" || x.key == "palsy")) n++;
            return n;
        }

        static bool InRadius(Unit u, double x, double y, double r)
        {
            double dx = u.x - x, dy = u.y - y;
            return dx * dx + dy * dy <= r * r + 1e-9;
        }

        static void InstallSiracusa2(Battle b, object pid, string effectId, List<Unit> members)
        {
            var bb = BbOf(b, pid, "siracusaShip", effectId, K_SIRACUSA);
            var set = new HashSet<Unit>(members);
            bool six = BondsCore.Reached(b, pid, "siracusaShip", G(bb, "power_bond_char_cnt"));
            b.On("deploy", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                var unit = G(c, "unit") as Unit;
                if (unit == null || !set.Contains(unit)) return;
                double L = ContentSupport.BondLayers(b, pid, "siracusaShip");
                double dur = Num(G(bb, "base_duration")) + Num(G(bb, "duration_per_stack")) * L;
                if (!(dur > 0)) return;
                b.AddBuff(unit, KitShared.M("key", "bond:siracusa", "duration", dur,
                    "mods", KitShared.M("aspd", Num(G(bb, "base_attack_speed")) + Num(G(bb, "attack_speed_per_stack")) * L)));
            }, 0);
            if (!six) return;
            double prob = Num(G(bb, "prob"));
            b.On("damaged", (ctx, _) =>
            {
                var c = (DamagedCtx)ctx;
                var u = c.source;
                var t = c.target;
                var dmg = c.dmg;
                if (u == null || !set.Contains(u) || t == null || t.side != "enemy" || !t.alive || Rider(dmg) || Tagged(dmg, "bond:siracusa")) return;
                if (!(b.rng.Next() < prob)) return;
                double L = ContentSupport.BondLayers(b, pid, "siracusaShip");
                double dur = Scaled(bb, "ab_buff_duration_base", "ab_buff_duration_per_stack", L, "ab_buff_duration_max");
                int idx = (int)Math.Floor(b.rng.Next() * SIRACUSA_STATUS.Length);
                string status = SIRACUSA_STATUS[Math.Max(0, Math.Min(SIRACUSA_STATUS.Length - 1, idx))];
                if (dur > 0 && status != null) b.ApplyStatus(t, status, new StatusOpts { duration = dur, source = u });
            }, 0);
            double limit = Num(G(bb, "abnormal_buff_count_limit"), 2);
            const double radius = 1.1;
            b.Every(1, (bb2, __) =>
            {
                double L = ContentSupport.BondLayers(b, pid, "siracusaShip");
                double amount = Num(G(bb, "damage_value_base")) + Num(G(bb, "damage_value_per_stack")) * L;
                if (!(amount > 0)) return;
                foreach (var e in b.enemies)
                {
                    if (e == null || !e.alive || AbnormalCount(e) < limit) continue;
                    foreach (var o in b.enemies)
                        if (o != null && o.alive && InRadius(o, e.x, e.y, radius))
                            bb2.DealDamage(null, o, bb2.MakeDamage(KitShared.M("amount", amount, "type", "true",
                                "tags", KitShared.Tags("bond:siracusa", "periodic"))));
                }
            });
        }

        // ---- 文献 ----

        static void InstallDoc(Battle b, object pid, string effectId, List<Unit> members)
        {
            var bb = BbOf(b, pid, "docShip", effectId, K_DOC);
            bool three = BondsCore.Reached(b, pid, "docShip", G(bb, "power_bond_char_cnt"));
            b.Every(1, (bb2, __) =>
            {
                double L = ContentSupport.BondLayers(b, pid, "docShip");
                double healR = Num(G(bb, "heal_base")) + Num(G(bb, "heal_per_stack")) * L;
                double epR = Num(G(bb, "ep_heal_base")) + Num(G(bb, "ep_heal_per_stack")) * L;
                double res = three ? Num(G(bb, "damage_res_base")) + Num(G(bb, "damage_res_per_stack")) * L : 0;
                var covered = new Dictionary<Unit, double>();
                foreach (var m in members)
                {
                    if (!ContentSupport.OnField(m)) continue;
                    double atk = m.s.atk;
                    foreach (var a in bb2.allyUnits)
                    {
                        if (a == null || !a.alive || !Equals(a.ownerId, pid) || !ContentSupport.IsOp(a) || !ContentSupport.InRange(m, a)) continue;
                        if (healR > 0) bb2.Heal(m, a, healR * atk);
                        if (epR > 0) Damage.ReduceElement(a, epR * atk);
                        if (res > 0 && (!covered.TryGetValue(a, out var prev) || res > prev)) covered[a] = res;
                    }
                }
                foreach (var kv in covered)
                    ContentSupport.PassiveBuff(bb2, kv.Key, "bond:doc:res",
                        KitShared.M("dmgTakenMul", Math.Max(0, 1 - kv.Value)));
            });
        }

        // ---- 萨尔贡 ----

        static void InstallSargon2(Battle b, object pid, string effectId, List<Unit> members)
        {
            var bb = BbOf(b, pid, "sargonShip", effectId, K_SARGON);
            var tile = BbOf(b, pid, "sargonShip", effectId, K_SARGON_TILE);
            var powerBb = BbOf(b, pid, "sargonShip", effectId, K_SARGON_POWER);
            bool power = BondsCore.Reached(b, pid, "sargonShip", G(powerBb, "power_bond_char_cnt"));
            var set = new HashSet<Unit>(members);
            double maxStacks = Math.Max(1, Math.Floor(Num(G(bb, "max_buff_stack_cnt"), 25)));
            b.On("skillStart", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                var unit = G(c, "unit") as Unit;
                if (unit == null || !set.Contains(unit)) return;
                double L = ContentSupport.BondLayers(b, pid, "sargonShip");
                double dur = Num(G(bb, "base_time")) + Num(G(bb, "time_per_stack")) * L;
                if (!(dur > 0)) return;
                foreach (var m in members)
                {
                    if (!ContentSupport.OnField(m)) continue;
                    b.AddBuff(m, KitShared.M("key", "bond:sargon", "duration", dur, "refresh", "independent",
                        "maxStacks", maxStacks, "mods", KitShared.M("aspd", Num(G(bb, "base_attack_speed")))));
                }
            }, 0);
            if (!power) return;
            const string slowKey = "act3autochess_bond_eff_sargon_power[tile_buff][slow]";
            const string magKey = "act3autochess_bond_eff_sargon_power[tile_buff][mag_damage]";
            const string mag2Key = "act3autochess_bond_eff_sargon_power[tile_buff][mag_damage_2]";
            List<Unit> Covered()
            {
                var outp = new List<Unit>();
                foreach (var e in b.enemies)
                {
                    if (e == null || !e.alive) continue;
                    if (members.Any(m => ContentSupport.OnField(m) && ContentSupport.InRange(m, e))) outp.Add(e);
                }
                return outp;
            }
            bool SkillOn() => members.Any(m => ContentSupport.OnField(m) && m.skill != null && m.skill.active);
            void RefreshSlow()
            {
                double L = ContentSupport.BondLayers(b, pid, "sargonShip");
                double slow = Scaled(tile, slowKey + ".slow_base", slowKey + ".slow_per_stack", L, slowKey + ".slow_max");
                if (SkillOn()) slow = Math.Min(Num(G(tile, slowKey + ".slow_max")), slow + slow);
                var inside = new HashSet<Unit>(Covered());
                foreach (var e in b.enemies)
                {
                    if (e == null || !e.alive) continue;
                    if (!inside.Contains(e)) { if (e.FindBuff("bond:sargon:slow") != null) b.RemoveBuff(e, "bond:sargon:slow"); continue; }
                    b.AddBuff(e, KitShared.M("key", "bond:sargon:slow", "duration", 1.25, "refresh", "replace",
                        "mods", KitShared.M("moveMul", Math.Max(0, 1 - slow))));
                }
            }
            RefreshSlow();
            b.Every(1, (_, __) => RefreshSlow());
            double iv = Num(G(tile, magKey + ".interval"), 5);
            if (iv > 0)
                b.Every(iv, (bb2, __) =>
                {
                    double L = ContentSupport.BondLayers(b, pid, "sargonShip");
                    double amount = Scaled(tile, magKey + ".magic_damage_base", magKey + ".magic_damage_per_stack", L, magKey + ".magic_damage_max");
                    double bind = Num(G(tile, magKey + ".unmovable_duration"));
                    if (!(amount > 0)) return;
                    foreach (var e in Covered())
                    {
                        bb2.DealDamage(null, e, bb2.MakeDamage(KitShared.M("amount", amount, "type", "arts",
                            "tags", KitShared.Tags("bond:sargon", "periodic"))));
                        if (e.alive && bind > 0) bb2.ApplyStatus(e, "bind", new StatusOpts { duration = bind, source = null });
                    }
                });
            // mag_damage_2：1 秒一次，只在技能光环 buff 存在时。
            b.Every(1, (bb2, __) =>
            {
                if (!SkillOn()) return;
                double L = ContentSupport.BondLayers(b, pid, "sargonShip");
                double amount = Scaled(tile, mag2Key + ".magic_damage_base", mag2Key + ".magic_damage_per_stack", L, mag2Key + ".magic_damage_max");
                if (!(amount > 0)) return;
                foreach (var e in Covered())
                    bb2.DealDamage(null, e, bb2.MakeDamage(KitShared.M("amount", amount, "type", "arts",
                        "tags", KitShared.Tags("bond:sargon", "periodic"))));
            });
        }

        // ---- 伊比利亚 ----

        sealed class IberiaState
        {
            public double stacks, until, atk, slow, slowUntil;
            public bool power;
            public Sched timer;
        }

        static void InstallIberia(Battle b, object pid, string effectId, List<Unit> members)
        {
            var bb = BbOf(b, pid, "iberiaShip", effectId, K_IBERIA);
            var set = new HashSet<Unit>(members);
            bool six = BondsCore.Reached(b, pid, "iberiaShip", G(bb, "power_bond_char_cnt"));
            const string speedKey = "act3autochess_bond_eff_iberia[enemy][speed]";
            const double dotCap = 10;
            var cd = new Dictionary<Unit, Dictionary<Unit, double>>();
            Unit WhoOf(Unit u)
            {
                if (u == null) return null;
                if (set.Contains(u)) return u;
                if (u.kind == "token" && u.ownerUnit != null && set.Contains(u.ownerUnit)) return u.ownerUnit;
                return null;
            }
            b.On("damaged", (ctx, _) =>
            {
                var c = (DamagedCtx)ctx;
                var t = c.target;
                var dmg = c.dmg;
                if (t == null || t.side != "enemy" || !t.alive || dmg == null || Tagged(dmg, "bond:iberia") || Rider(dmg)) return;
                var who = WhoOf(c.source);
                if (who == null) return;
                if (!cd.TryGetValue(t, out var stamp)) cd[t] = stamp = new Dictionary<Unit, double>();
                double now = b.time;
                if (stamp.TryGetValue(who, out var at) && now < at) return;
                stamp[who] = now + 0.2;
                var st = t.mem.TryGetValue("iberia", out var sv) && sv is IberiaState s ? s : null;
                if (st == null) { st = new IberiaState(); t.mem["iberia"] = st; }
                st.stacks = Math.Min(dotCap, st.stacks + 1);
                st.until = now + Num(G(bb, "dot_duration"), 10);
                st.atk = who.s.atk;
                st.power = six;
                double slowMax = Num(G(bb, speedKey + ".max_stack_cnt"), 20);
                st.slow = Math.Min(slowMax, st.slow + 1);
                st.slowUntil = now + Num(G(bb, speedKey + ".speed_duration"), 10);
                double move = Num(G(bb, speedKey + ".move_speed"), -0.04);
                b.AddBuff(t, KitShared.M("key", "bond:iberia:slow", "duration", Num(G(bb, speedKey + ".speed_duration"), 10),
                    "refresh", "replace", "mods", KitShared.M("moveMul", Math.Max(0, 1 + move * st.slow))));
                double prob = Num(G(bb, "prob_base")) + Num(G(bb, "prob_per_stack")) * ContentSupport.BondLayers(b, pid, "iberiaShip");
                if (b.rng.Next() < prob)
                {
                    double radius = Num(G(bb, "range_radius"), 1);
                    double amount = Num(G(bb, "atk_scale")) * st.atk;
                    if (amount > 0)
                        foreach (var e in b.enemies)
                        {
                            if (e == null || !e.alive || ReferenceEquals(e, t) || !InRadius(e, t.x, t.y, radius)) continue;
                            b.DealDamage(who, e, b.MakeDamage(KitShared.M("amount", amount, "type", "arts", "isSplash", true,
                                "tags", KitShared.Tags("bond:iberia", "addition"))));
                        }
                }
                if (st.timer != null) return;
                st.timer = b.Every(1, (bb2, __) =>
                {
                    if (!t.alive) return;
                    if (!(st.stacks > 0) || bb2.time > st.until + 1e-9) { st.stacks = 0; return; }
                    double L = ContentSupport.BondLayers(b, pid, "iberiaShip");
                    double scale = (Num(G(bb, "dot_atk_scale_base")) + Num(G(bb, "dot_atk_scale_per_stack")) * L) * st.stacks;
                    if (st.power) scale += scale;
                    if (scale > 0)
                        bb2.DealDamage(who, t, bb2.MakeDamage(KitShared.M("amount", scale * st.atk, "type", "arts",
                            "tags", KitShared.Tags("bond:iberia", "dot", "periodic"))));
                }, t);
            }, 0);
        }

        // ---- 卡西米尔 ----

        static void InstallKazimierz2(Battle b, object pid, string effectId, List<Unit> members)
        {
            var bb = BbOf(b, pid, "kazimierzShip", effectId, K_KAZIMIERZ);
            BondsCore2.InstallKazimierzLegacy(b, pid, bb, members);
            if (!BondsCore.Reached(b, pid, "kazimierzShip", G(bb, "power_bond_char_cnt"))) return;
            var set = new HashSet<Unit>(members);
            double window = Num(G(bb, "ex_damage_duration"));
            b.On("damaged", (ctx, _) =>
            {
                var c = (DamagedCtx)ctx;
                var u = c.source;
                var t = c.target;
                var dmg = c.dmg;
                if (u == null || !set.Contains(u) || t == null || t.side != "enemy" || !t.alive || Rider(dmg) || Tagged(dmg, "bond:kazimierz")) return;
                bool fresh = window > 0 && b.time <= u.deployedAt + window + 1e-9;
                bool casting = u.skill != null && u.skill.active;
                if (!fresh && !casting) return;
                double scale = Scaled(bb, "ex_atk_scale_base", "ex_atk_scale_per_stack", ContentSupport.BondLayers(b, pid, "kazimierzShip"), "ex_atk_scale_max");
                if (!(scale > 0)) return;
                b.DealDamage(u, t, b.MakeDamage(KitShared.M("amount", scale * u.s.atk, "type", "true",
                    "tags", KitShared.Tags("addition", "bond:kazimierz"))));
            }, 0);
            var ops = new HashSet<Unit>(members.Where(GroundOp));
            b.On("death", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                var u = G(c, "unit") as Unit;
                if (u == null || Convert.ToString(G(c, "reason")) != "killed" || G(c, "revivedBy") != null
                    || !ops.Contains(u) || u.alive || u.removed) return;
                if (!GroundOp(u)) return;
                HandSwitch(b, u, "kazimierzShip", true);
            }, 0);
        }

        // ---- 整备区换人（规程 卡西米尔 / 阿戈尔） ----

        sealed class SwitchState
        {
            public Dictionary<string, double> n = new Dictionary<string, double>(StringComparer.Ordinal);
            public HashSet<string> taken = new HashSet<string>(StringComparer.Ordinal);
        }

        static SwitchState SwitchStore(Battle b)
            => ContentSupport.BattleStore(b, "bonds:reg:switch", () => new SwitchState()) as SwitchState;

        /// <summary>
        /// 阵亡时从整备区换上一名带该盟约的棋子（同一格、每场次数上限、可选仅近战）。
        /// 换人失败会恢复阵亡单位的 removed 标记。
        /// </summary>
        static bool HandSwitch(Battle b, Unit dead, string bondId, bool meleeOnly = false,
            double cap = double.PositiveInfinity, string counter = null)
        {
            var st = SwitchStore(b);
            object pid = dead.ownerId;
            string key = counter ?? bondId;
            string ck = Convert.ToString(pid, CultureInfo.InvariantCulture) + "|" + key;
            double used = st.n.TryGetValue(ck, out var v) ? v : 0;
            if (used >= cap) return false;
            var pieces = ContentSupport.HandPieces(b, pid)
                .Where(p => G(p, "bonds") is List<object> bonds && bonds.Contains(bondId))
                .OrderByDescending(p => Num(G(p, "slot")))
                .ThenByDescending(p => Convert.ToString(G(p, "id"), CultureInfo.InvariantCulture), StringComparer.Ordinal)
                .ToList();
            foreach (var p in pieces)
            {
                string slotKey = Convert.ToString(pid, CultureInfo.InvariantCulture) + ":"
                    + Convert.ToString(G(p, "slot"), CultureInfo.InvariantCulture);
                if (st.taken.Contains(slotKey)) continue;
                if (meleeOnly && Convert.ToString(G(p, "position"), CultureInfo.InvariantCulture) != "MELEE") continue;
                dead.removed = true;
                var u = ContentSupport.SpawnHandPiece(b, pid, p, dead.tileR, dead.tileC);
                if (u == null) { dead.removed = false; continue; }
                st.taken.Add(slotKey);
                st.n[ck] = used + 1;
                return true;
            }
            return false;
        }

        static bool GroundOp(Unit u) => u != null && u.kind == "op" && !u.isFlying;

        // ---- 奥术（规程 rider） ----

        /// <summary>规程奥术：弹幕命中叠加法术抗性削减，并让范围内干员驱散敌人隐匿。</summary>
        public static void InstallArcaneExtra(Battle b)
        {
            if (b == null || !IsVersion(b)) return;
            var sample = BondBb(b, null, "arcaneShip", K_ARCANE);
            // 没有 act3 rider 的赛季（base_damage_scale 仍在或没有 atk_base）走原有路径。
            if (sample == null || G(sample, "base_damage_scale") != null || G(sample, "atk_base") == null) return;
            b.On("damaged", (ctx, _) =>
            {
                var c = (DamagedCtx)ctx;
                var t = c.target;
                var dmg = c.dmg;
                if (t == null || t.side != "enemy" || !t.alive || dmg == null
                    || dmg.type == "element" || dmg.type == "elemental" || Damage.IsHpLoss(dmg)) return;
                var src = c.source;
                object pid = src?.ownerId;
                if (pid == null || !ContentSupport.BondActive(b, pid, "arcaneShip")) return;
                var enemy = BondBb(b, pid, "arcaneShip", K_ARCANE_ENEMY);
                if (!BondsCore.Reached(b, pid, "arcaneShip", G(enemy, "power_bond_char_cnt"))) return;
                double L = ContentSupport.BondLayers(b, pid, "arcaneShip");
                double floor = Math.Max(Num(G(enemy, "magic_res_max_min"), -100),
                    Num(G(enemy, "magic_res_max_base"), -30) + Num(G(enemy, "magic_res_max_per_stack")) * L);
                double hits = (t.mem != null && t.mem.TryGetValue("arcaneResHits", out var hv) ? Num(hv) : 0) + 1;
                t.mem["arcaneResHits"] = hits;
                double acc = Math.Max(floor, hits * Num(G(enemy, "magic_res_add"), -1));
                double baseRes = t.@base != null && t.@base.TryGetValue("res", out var rv) ? rv : 0;
                double effective = baseRes + acc;
                double shown = Math.Min(100, Math.Max(0, effective));
                double official = (100 - effective) / 100;
                double engine = (100 - shown) / 100;
                var mods = new Dictionary<string, object>(StringComparer.Ordinal) { ["resFlat"] = acc };
                if (engine > 0 && Math.Abs(official - engine) > 1e-9) mods["artsTakenMul"] = official / engine;
                ContentSupport.PassiveBuff(b, t, "bond:arcane:res", mods);
            }, 0);
            b.On("statusApplied", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                var target = G(c, "target") as Unit;
                if ((G(c, "status") as string) != "stealth" || target == null || target.side != "enemy") return;
                foreach (var p in b.players)
                {
                    if (!BondsCore.Reached(b, p.playerId, "arcaneShip", G(BondBb(b, p.playerId, "arcaneShip", K_ARCANE), "power_bond_char_cnt"))) continue;
                    var members = ContentSupport.BondMembers(b, p.playerId, "arcaneShip", true);
                    if (members.Any(m => ContentSupport.InRange(m, target)))
                    {
                        b.RemoveStatus(target, "stealth");
                        return;
                    }
                }
            }, 0);
        }

        /// <summary>规程奥术 rider：普通伤害后追加一次法术伤害（攻击类型 ADDITION）。</summary>
        public static void ArcaneRider(Battle b, DamagedCtx c, Dictionary<string, object> bb)
        {
            var dmg = c?.dmg;
            var src = c?.source;
            var t = c?.target;
            if (src == null || t == null || dmg == null || Rider(dmg) || Tagged(dmg, "bond:arcane")) return;
            double scale = Math.Abs(Num(G(bb, "atk_base")) + Num(G(bb, "atk_per_stack")) * ContentSupport.BondLayers(b, src.ownerId, "arcaneShip"));
            if (!(scale > 0)) return;
            b.DealDamage(src, t, b.MakeDamage(KitShared.M("amount", scale * src.s.atk, "type", "arts",
                "tags", KitShared.Tags("addition", "bond:arcane"))));
        }

        // ---- 阿戈尔 ----

        static void InstallEgir2(Battle b, object pid, string effectId, List<Unit> members)
        {
            var bb = BbOf(b, pid, "egirShip", effectId, K_EGIR);
            BondsCore2.InstallEgirLegacy(b, pid, bb, members, false);
            if (!BondsCore.Reached(b, pid, "egirShip", G(bb, "power_bond_char_cnt"))) return;
            double cap = Math.Max(0, Math.Floor(Num(G(bb, "switch_cnt_max"))));
            if (!(cap > 0)) return;
            var ops = new HashSet<Unit>(members.Where(ContentSupport.IsOp));
            b.On("death", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                var u = G(c, "unit") as Unit;
                if (u == null || Convert.ToString(G(c, "reason")) != "killed" || G(c, "revivedBy") != null
                    || !ops.Contains(u) || u.alive || u.removed) return;
                HandSwitch(b, u, "egirShip", false, cap, "egir2");
            }, 0);
        }

        static readonly Dictionary<string, Action<Battle, object, string, List<Unit>>> EFFECTS =
            new Dictionary<string, Action<Battle, object, string, List<Unit>>>(StringComparer.Ordinal)
            {
                ["bondeffect_yan_2"] = (b, pid, effectId, members) => InstallYan2(b, pid, effectId, members),
                ["bondeffect_kjerag_2"] = (b, pid, effectId, members) => InstallKjerag2(b, pid, effectId, members),
                ["bondeffect_sargon_2"] = (b, pid, effectId, members) => InstallSargon2(b, pid, effectId, members),
                ["bondeffect_kazimierz_2"] = (b, pid, effectId, members) => InstallKazimierz2(b, pid, effectId, members),
                ["bondeffect_siracusa_2"] = (b, pid, effectId, members) => InstallSiracusa2(b, pid, effectId, members),
                ["bondeffect_victoria"] = (b, pid, effectId, members) => InstallVictoria2(b, pid, effectId, members),
                ["bondeffect_egir_2"] = (b, pid, effectId, members) => InstallEgir2(b, pid, effectId, members),
            };

        /// <summary>按 effectId 安装规程盟约；非规程版本或未知效果 id 返回 false（回落旧安装器）。</summary>
        public static bool InstallEffect(Battle b, object pid, string bondId, string effectId, List<Unit> members)
        {
            if (b == null || effectId == null || !IsVersion(b)) return false;
            if (!EFFECTS.TryGetValue(effectId, out var fn)) return false;
            fn(b, pid, effectId, members);
            return true;
        }

        /// <summary>规程新增盟约（乌萨斯等）：不在旧 INSTALLERS 表里，按 effectId 单独安装。</summary>
        static readonly (string bondId, string effectId, Action<Battle, object, string, List<Unit>> fn)[] EXTRA =
        {
            ("ursusShip", "bondeffect_ursus", (b, pid, effectId, members) => InstallUrsus(b, pid, effectId, members)),
            ("iberiaShip", "bondeffect_iberia", (b, pid, effectId, members) => InstallIberia(b, pid, effectId, members)),
            ("lethaniaShip", "bondeffect_lethania", (b, pid, effectId, members) => InstallLethania(b, pid, effectId, members)),
            ("docShip", "bondeffect_doc", (b, pid, effectId, members) => InstallDoc(b, pid, effectId, members)),
        };

        public static void InstallExtra(Battle b)
        {
            if (b?.players == null || !IsVersion(b)) return;
            foreach (var p in b.players)
            {
                if (p.bonds == null) continue;
                foreach (var e in EXTRA)
                {
                    if (!ContentSupport.BondActive(b, p.playerId, e.bondId)) continue;
                    string cur = G(ContentSupport.BondRecord(b, e.bondId), "effectId") as string;
                    if (cur != null && cur != e.effectId) continue;
                    var members = ContentSupport.BondMembers(b, p.playerId, e.bondId);
                    if (members.Count == 0) continue;
                    e.fn(b, p.playerId, cur ?? e.effectId, members);
                }
            }
        }
    }
}
