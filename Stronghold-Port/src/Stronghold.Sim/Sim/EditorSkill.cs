using System;
using System.Collections.Generic;
using System.Linq;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace Stronghold.Sim
{
    // Instant effects use the same target filters, RNG and combat resolution as built-in skills.
    internal static class EditorSkill
    {
        static IEnumerable<Map> Blocks(Map skill) =>
            (KitShared.Get(skill, "blocks") as List<object> ?? new List<object>()).OfType<Map>().Take(8);

        static double Read(Map block, string key, double limit)
        {
            var n = KitShared.Num(KitShared.Get(block, key), 0);
            return double.IsNaN(n) ? 0 : Math.Max(0, Math.Min(limit, n));
        }

        static IEnumerable<Unit> Targets(Battle b, Unit u, Map block, bool sample)
        {
            var mode = KitShared.Get(block, "target") as string;
            if (mode == "self") return new[] { u };
            if (mode == "wounded")
                return b.InjuredAlliesInKeys(u.rangeKeys, u).Where(a => b.AllySelectable(a, u))
                    .OrderBy(a => a.hpRatio).ThenBy(a => a.id);
            var candidates = b.EnemiesInKeys(u.rangeKeys, u, u.profile);
            if (mode == "random" && sample)
            {
                for (int i = candidates.Count - 1; i > 0; i--)
                {
                    int j = (int)(b.Rng() * (i + 1));
                    var tmp = candidates[i]; candidates[i] = candidates[j]; candidates[j] = tmp;
                }
                return candidates;
            }
            if (mode == "lowest") return candidates.OrderBy(e => e.hpRatio).ThenBy(e => e.id);
            return candidates.OrderBy(e => (e.x-u.x)*(e.x-u.x)+(e.y-u.y)*(e.y-u.y)).ThenBy(e => e.id);
        }

        static bool Eligible(Battle b, Unit u, Map block)
        {
            switch (KitShared.Get(block, "condition") as string)
            {
                case "low": return u.hpRatio < 0.5;
                case "hurt": return u.hpRatio < 1;
                case "crowd": return b.EnemiesInKeys(u.rangeKeys, u, u.profile).Count >= 2;
                case null: case "always": return true;
                default: return false;
            }
        }

        public static bool HasTarget(Battle b, Unit u, Map skill)
        {
            var first = Blocks(skill).FirstOrDefault();
            if (first == null || !Eligible(b, u, first)) return false;
            if ((KitShared.Get(first, "type") as string) == "summon")
                return KitShared6.FindSummonTile(b, u, (string)first["target"]) != null;
            return Targets(b, u, first, false).Any();
        }

        public static SkillSpec Build(Map skill) => new SkillSpec
        {
            kind = "instant", trigger = "SP_FULL", spType = "time", duration = 0.0, charges = 1.0,
            onStart = ctx =>
            {
                var b = (Battle)ctx.battle;
                var u = ctx.unit;
                foreach (var block in Blocks(skill))
                {
                    if (!Eligible(b, u, block)) continue;
                    var chance = Read(block, "chance", 100);
                    if (chance <= 0 || (chance < 100 && b.Rng() * 100 >= chance)) continue;
                    string type = KitShared.Get(block, "type") as string;
                    double value = Read(block, "amount", 10000);
                    if (type == "summon")
                    {
                        KitShared6.SummonToken(b, u, "token_10015_dusk_drgn", (string)block["target"],
                            KitShared.M("spawn", KitShared.M("duration", Math.Min(60, value), "dir", u.dir)));
                        continue;
                    }
                    int count = (int)Read(block, "count", 12);
                    foreach (var target in Targets(b, u, block, true).Take(count).ToList())
                    {
                        if (!target.alive || !target.deployed) continue;
                        if (type == "stun" || type == "freeze")
                            b.ApplyStatus(target, type, new StatusOpts { duration = Math.Min(60, value), source = u });
                        else if (type == "heal")
                            b.Heal(u, target, u.atk * value / 100);
                        else if (type == "phys" || type == "arts")
                            b.DealDamage(u, target, b.MakeDamage(KitShared.M("amount", u.atk * u.s.atkScaleMul * value / 100,
                                "type", type, "isSkill", true, "tags", KitShared.Tags("skill", "editor"))));
                    }
                }
                return null;
            }
        };
    }
}
