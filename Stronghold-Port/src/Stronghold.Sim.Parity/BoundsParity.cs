// Stronghold.Sim.Parity / BoundsParity.cs
//
// officialBounds.js + content/dsl/bounds.js 的对拍：官方上限快照与 DSL 钳制。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static Dictionary<string, object> BoundsTables(string root)
    {
        var dir = Path.Combine(root, "reference", "app", "data");
        var tables = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var table in OfficialBounds.BOUND_TABLES)
        {
            string file = table + ".json";
            string p = Path.Combine(dir, file);
            tables[table] = File.Exists(p) ? Json.Parse(File.ReadAllText(p)) : new Dictionary<string, object>();
        }
        tables["stages"] = Json.Parse(File.ReadAllText(Path.Combine(dir, "stages.json")));
        // DataSource 构造时安装官方上限快照
        _ = new SimData.DataSource(tables, null);
        return tables;
    }

    static object Maybe(double? v) => v.HasValue ? (object)v.Value : null;

    static void CompareOfficialBounds(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            object got;
            switch (name)
            {
                case "bounds.bb":
                {
                    var outp = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var k in new[] { "atk", "attack_speed", "interval", "max_hp", "magic_resistance", "atk_scale", "max_target", "ammo", "none_key",
                                 "cnt", "times", "sp", "attack@times", "attack@cnt", "attack@s3_max_hit_num", "rush.dlancer_t[trigger].trig_cnt" })
                        outp[k] = Maybe(OfficialBounds.BbMax(k));
                    got = outp;
                    break;
                }
                case "bounds.fields":
                {
                    var outp = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var k in new[] { "skill.spCost", "skill.charges", "skill.maxCharges", "enemy.sp.maxSp", "enemy.sp.initSp" })
                        outp[k] = Maybe(OfficialBounds.FieldMax(k));
                    got = outp;
                    break;
                }
                case "bounds.text":
                {
                    var outp = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var k in new[] { "burst", "attack-times", "steal", "combo", "chain-attack", "total-times", "extra-targets",
                                 "at-most", "at-most-pack", "initial-pack", "jump-ally", "jump-enemy", "own-max", "exist-n", "none-pattern" })
                        outp[k] = Maybe(OfficialBounds.TextMax(k));
                    got = outp;
                    break;
                }
                case "bounds.caps":
                {
                    var bb = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var k in new[] { "atk", "attack_speed", "interval", "max_hp", "magic_resistance", "atk_scale", "max_target", "ammo", "none_key",
                                 "cnt", "times", "sp", "attack@times", "attack@cnt", "attack@s3_max_hit_num", "rush.dlancer_t[trigger].trig_cnt" })
                        bb[k] = Limits.BbCap(k);
                    var fields = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var k in new[] { "skill.spCost", "skill.charges", "skill.maxCharges", "enemy.sp.maxSp", "enemy.sp.initSp" })
                        fields[k] = Limits.FieldCap(k);
                    var mins = new List<object>();
                    foreach (var k in new[] { "interval", "cost", "atk", "none_key",
                                 "unbalanced_bleed.interval", "rush.dlancer_t[trigger].interval",
                                 "attack@demetr_s3[target_timer].interval", "ifrit_e_002[dice_sp].interval",
                                 "indigo_s_2[damage].interval", "attack@nasti_s2[update_shield].interval", "attack@cnt" })
                        mins.Add(KitShared.L(k, OfficialBounds.PositiveMin(k)));
                    got = KitShared.M("bb", bb, "fields", fields, "positiveMin", mins);
                    break;
                }
                case "bounds.paths":
                {
                    var list = new List<object>();
                    foreach (var p in new[] { "mods.atkPct", "mods.atkFlat", "mods.foo", "flags.stun", "attack.atkScale", "attack.splashRadius",
                                 "attack.maxTargets", "targeting.maxTargets", "skill.ammo", "skill.spCost", "skill.initSp", "skill.charges",
                                 "duration", "skill.duration", "mods.atkPct.extra" })
                    {
                        var spec = DslBounds.BoundForPath(p);
                        list.Add(KitShared.L(p, spec == null ? null : (object)KitShared.M("kind", spec.Value.Key, "key", spec.Value.Value)));
                    }
                    got = list;
                    break;
                }
                case "bounds.clamp":
                {
                    var list = new List<object>();
                    foreach (var (p, v) in new (string, double)[]
                             {
                                 ("mods.atkPct", 1000), ("mods.atkPct", -1000), ("mods.atkPct", 30), ("skill.spCost", 99999),
                                 ("duration", 1e9), ("mods.foo", 1e9), ("attack.maxTargets", 500), ("skill.charges", 3),
                             })
                        list.Add(KitShared.L(p, v, DslBounds.Clamp(p, v)));
                    got = list;
                    break;
                }
                case "bounds.literal":
                {
                    var list = new List<object>();
                    foreach (var (p, v) in new (string, double)[] { ("mods.atkPct", 1000), ("mods.atkPct", 30), ("duration", 1e9) })
                        list.Add(KitShared.L(p, v, DslBounds.LiteralProblem(p, v)));
                    got = list;
                    break;
                }
                default:
                    Fail("bounds: 未知场景 " + name);
                    continue;
            }
            CheckStr("bounds " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("official bounds: " + n + " 项");
    }
}
