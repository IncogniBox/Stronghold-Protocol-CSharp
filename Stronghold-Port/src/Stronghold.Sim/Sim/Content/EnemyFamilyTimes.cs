// Stronghold.Sim / Content/EnemyFamilyTimes.cs
//
// 逐行移植自原工程 server/sim/content/enemies/times.js（TIMES 频次家族）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class EnemyFamilyTimes
    {
        const double ACPUPP_AURA_RADIUS = 1.8;
        const double TEA_BOOM_RADIUS = 1.25;

        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);

        /// <summary>沉沙 / 新硎 断刃。</summary>
        static List<EnemyAbility> KitBlades(EnemyAbilities ab)
        {
            double cnt = EnemyContent.T(ab, "DeadSpawn.cnt") ?? 0;
            double add = EnemyContent.T(ab, "DeadSpawn.cnt_add") ?? 0;
            double atk = EnemyContent.T(ab, "Atkup.atk", "AtkUp.atk") ?? 0;
            string key = Convert.ToString(KitShared.Get(ab.tS, "DeadSpawn.enemy_key"),
                System.Globalization.CultureInfo.InvariantCulture);
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b, e, a, ab2) =>
                    {
                        a.n = 0;
                        if (cnt > 0 && atk != 0)
                            b.AddBuff(e, M("key", "ab:blade", "mods", M("atkPct", atk), "persist", true, "visible", true));
                        return null;
                    },
                    attack = (ctx, b, e, a, ab2) =>
                    {
                        if (a.n >= cnt) return null;
                        if (++a.n < cnt) return null;
                        b.RemoveBuff(e, "ab:blade"); // 无断刃模式
                        a.clearCd = true;
                        return null;
                    },
                    tick = (b, e, a, dt) =>
                    {
                        if (a.clearCd) { a.clearCd = false; e.atkCd = 0; }
                        return null;
                    },
                    death = (ctx, b, e, a, ab2) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if ((KitShared.Get(c, "reason") as string) == "killed" && key != null)
                            EnemyContent.SpawnChildren(b, e, key, Math.Max(1, cnt + add * a.n));
                        return null;
                    },
                },
            };
        }

        /// <summary>清明 / 堂皇：辉光照耀让周围敌人获得隐匿；死亡生成灯盘。</summary>
        static List<EnemyAbility> KitInvisShield(EnemyAbilities ab, Unit e0)
        {
            ab.sk.TryGetValue("InvisibleShield", out var s);
            double r = Num(KitShared.Get(KitShared.Get(O(e0?.def, "raw"), "stats"), "rawRangeRadius"), 2);
            if (r == 0) r = 2;
            var list = EnemyArchetypes.KitDeathSpawn()(ab, e0, null);
            var skill = EnemyArchetypes.Skill(s, (b, e, a) =>
            {
                double dur = EnemyContent.T(ab, "InvisibleShield.duration") ?? Num(KitShared.Get(s?.bb, "duration"));
                b.Fx("telegraph", M("x", e.x, "y", e.y, "r", r, "kind", "invisShield", "id", (double)e.id));
                foreach (var o in b.EnemiesInRadius(e.x, e.y, r))
                    if (!ReferenceEquals(o, e) && dur > 0)
                        b.AddBuff(o, M("key", "ab:veiled", "duration", dur, "flags", M("stealth", true),
                            "visible", true, "data", M("stealthRestore", 0.0)));
            });
            if (skill != null) list.Add(skill);
            return list;
        }

        /// <summary>假想敌：再生。</summary>
        static List<EnemyAbility> KitRegen(EnemyAbilities ab)
        {
            double hits = EnemyContent.T(ab, "Revive[Trigger].prop_max_hp") ?? 0;
            double delay = EnemyContent.T(ab, "Revive[Trigger].interval") ?? 0;
            double block = EnemyContent.T(ab, "Aura.max_damage_block_cnt") ?? 0;
            return new List<EnemyAbility>
            {
                EnemyArchetypes.Husk(new EnemyArchetypes.HuskOpts
                {
                    hits = hits, delay = delay, stealthy = false, unblock = true, key = "ab:regen",
                    onHusk = (b, e) =>
                    {
                        b.Fx("telegraph", M("x", e.x, "y", e.y, "r", ACPUPP_AURA_RADIUS, "kind", "regenShield", "id", (double)e.id));
                        foreach (var o in b.EnemiesInRadius(e.x, e.y, ACPUPP_AURA_RADIUS))
                            if (!ReferenceEquals(o, e) && block > 0)
                                EnemyContent.GrantHitShield(b, o, block);
                    },
                }),
            };
        }

        /// <summary>烹泉 / 沏虹：攻击溅射 + 死亡爆炸（攻击速度减益）。</summary>
        static List<EnemyAbility> KitTeapot(EnemyAbilities ab)
        {
            var extra = new EnemyAbility
            {
                sil = true,
                death = (ctx, b, e, a, ab2) =>
                {
                    var c = (Dictionary<string, object>)ctx;
                    if ((KitShared.Get(c, "reason") as string) != "killed") return null;
                    double aspd = EnemyContent.T(ab, "DeadBoom.attack_speed") ?? 0;
                    double dur = EnemyContent.T(ab, "DeadBoom.duration") ?? 0;
                    double r = TEA_BOOM_RADIUS, atk = e.s.atk, x = e.x, y = e.y;
                    b.Fx("explode", M("x", x, "y", y, "r", r, "kind", "teaBoom", "id", (double)e.id));
                    foreach (var u in EnemyContent.AreaAllies(b, e, x, y, r))
                    {
                        if (u.isFlying) continue;
                        EnemyContent.Hurt(b, null, u, atk, "arts", tags: new[] { "teaBoom" });
                        if (u.alive && dur > 0 && aspd != 0)
                            b.AddBuff(u, M("key", "ab:teaBoom:" + e.id, "duration", dur, "refresh", "replace",
                                "mods", M("aspd", aspd), "visible", true));
                    }
                    return null;
                },
            };
            var splash = EnemyArchetypes.SplashAttack(new EnemyArchetypes.SplashOpts
            {
                unblocked = false, radius = EnemyContent.TEA_SPLASH_RADIUS, noAir = true, dodge = true, fxKind = "artsSplash",
            });
            return EnemyArchetypes.KitDeathSpawn(splash, extra)(ab, null, null);
        }

        public static void Register(Dictionary<string, EnemyContent.EnemyKitBuilder> reg)
        {
            void Add(string key, EnemyContent.EnemyKitBuilder f) => reg[key] = f;
            foreach (var k in new[]
            {
                "enemy_1196_msfyin", "enemy_1196_msfyin_2", "enemy_1198_msfshu", "enemy_1198_msfshu_2",
                "enemy_1200_msfjin", "enemy_1200_msfjin_2", "enemy_1202_msfzhi", "enemy_1202_msfzhi_2",
                "enemy_1208_msfji", "enemy_1208_msfji_2", "enemy_1210_msfden", "enemy_1210_msfden_2",
            }) Add(k, EnemyArchetypes.KitTimes());
            Add("enemy_1204_msfhu", EnemyArchetypes.KitTimes(true));
            Add("enemy_1204_msfhu_2", EnemyArchetypes.KitTimes(true));
            foreach (var k in new[]
            {
                "enemy_1195_sfyin", "enemy_1195_sfyin_2", "enemy_1197_sfshu", "enemy_1197_sfshu_2", "enemy_1199_sfjin",
            }) Add(k, EnemyArchetypes.KitDeathSpawn());
            Add("enemy_1207_sfji", (ab, e, b) => KitBlades(ab));
            Add("enemy_1207_sfji_2", (ab, e, b) => KitBlades(ab));
            Add("enemy_1209_sfden", (ab, e, b) => KitInvisShield(ab, e));
            Add("enemy_1209_sfden_2", (ab, e, b) => KitInvisShield(ab, e));
            Add("enemy_1203_sfhu", (ab, e, b) => KitTeapot(ab));
            Add("enemy_1203_sfhu_2", (ab, e, b) => KitTeapot(ab));
            Add("enemy_1288_duskls", (ab, e, b) => EnemyArchetypes.KitEmber(ab));
            Add("enemy_1288_duskls_2", (ab, e, b) => EnemyArchetypes.KitEmber(ab));
            Add("enemy_1292_duskld", (ab, e, b) => EnemyArchetypes.KitEmber(ab));
            Add("enemy_9010_acpupp", (ab, e, b) => KitRegen(ab));
        }
    }
}
