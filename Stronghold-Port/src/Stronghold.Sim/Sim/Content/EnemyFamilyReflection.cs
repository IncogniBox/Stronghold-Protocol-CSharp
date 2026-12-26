// Stronghold.Sim / Content/EnemyFamilyReflection.cs
//
// 逐行移植自原工程 server/sim/content/enemies/reflection.js（REFLECTION 折射家族）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class EnemyFamilyReflection
    {
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);

        /// <summary>深池方阵步兵：折射 + 附近同名单位每只 DEF +def。</summary>
        static List<EnemyAbility> KitPhalanx(EnemyAbilities ab, Unit e0)
        {
            double def = EnemyContent.T(ab, "auraDefup.def") ?? 0;
            double r = Num(KitShared.Get(KitShared.Get(O(e0?.def, "raw"), "stats"), "rawRangeRadius"), 1.5);
            if (r == 0) r = 1.5;
            var list = EnemyArchetypes.KitRefraction(ab);
            list.Add(new EnemyAbility
            {
                iv = 0.5,
                tick = (b, e, a, dt) =>
                {
                    int n = b.EnemiesInRadius(e.x, e.y, r)
                        .Count(o => !ReferenceEquals(o, e) && o.defId == e.defId);
                    if (n > 0)
                        EnemyContent.AuraBuff(b, e, "ab:phalanx", 0.5,
                            new Dictionary<string, double>(StringComparer.Ordinal) { ["defFlat"] = def * n });
                    return null;
                },
            });
            return list;
        }

        /// <summary>深池伙友卫队：折射；影刃在场时给范围内己方攻速减益。</summary>
        static List<EnemyAbility> KitHolyGuard(EnemyAbilities ab)
        {
            double r = EnemyContent.T(ab, "traitAbility.range_radius") ?? 1.1;
            double aspd = EnemyContent.T(ab, "traitAbility.attack_speed") ?? 0;
            var list = EnemyArchetypes.KitRefraction(ab);
            list.Add(new EnemyAbility
            {
                iv = 0.5,
                tick = (b, e, a, dt) =>
                {
                    bool on = b.EnemiesInRadius(e.x, e.y, r)
                        .Any(o => o.defId != null && System.Text.RegularExpressions.Regex.IsMatch(o.defId, "enemy_1175_dushdo"));
                    if (!on) return null;
                    foreach (var u in EnemyContent.AuraAllies(b, e, e.x, e.y, r))
                        EnemyContent.AuraBuff(b, u, "ab:forceField", 0.5,
                            new Dictionary<string, double>(StringComparer.Ordinal) { ["aspd"] = aspd }, null, true);
                    return null;
                },
            });
            return list;
        }

        public static void Register(Dictionary<string, EnemyContent.EnemyKitBuilder> reg)
        {
            void Add(string key, EnemyContent.EnemyKitBuilder f) => reg[key] = f;
            foreach (var k in new[]
            {
                "enemy_1165_duhond", "enemy_1165_duhond_2", "enemy_1166_dusbr", "enemy_1166_dusbr_2",
                "enemy_1168_dumage", "enemy_1168_dumage_2", "enemy_1170_dushld", "enemy_1170_dushld_2",
            }) Add(k, (ab, e, b) => EnemyArchetypes.KitRefraction(ab));
            Add("enemy_1169_duphlx", (ab, e, b) => KitPhalanx(ab, e));
            Add("enemy_1169_duphlx_2", (ab, e, b) => KitPhalanx(ab, e));
            Add("enemy_1172_dugago", (ab, e, b) =>
            {
                var list = EnemyArchetypes.KitRefraction(ab);
                list.Add(EnemyArchetypes.Statue(ab));
                return list;
            });
            Add("enemy_1172_dugago_2", (ab, e, b) =>
            {
                var list = EnemyArchetypes.KitRefraction(ab);
                list.Add(EnemyArchetypes.Statue(ab));
                return list;
            });
            Add("enemy_1174_duholy", (ab, e, b) => KitHolyGuard(ab));
            Add("enemy_1174_duholy_2", (ab, e, b) => KitHolyGuard(ab));
            Add("enemy_9011_acrefr", (ab, e, b) => new List<EnemyAbility>
            {
                EnemyArchetypes.Refraction(EnemyContent.T(ab, "Refracting.magic_resistance") ?? 0,
                    EnemyContent.T(ab, "Refracting.max_hp") ?? 0),
            });
        }
    }
}
