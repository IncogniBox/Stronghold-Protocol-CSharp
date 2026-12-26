// Stronghold.Sim.Parity / EnemyAuthoringParity.cs
//
// shared/enemyAuthoring.js 的对拍：词表 / attrPower / be / key 推导 / 派生整条记录 / 反推 spec / 校验 / 一行读数。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static List<object> EnemyObjList(IEnumerable<string> xs)
    {
        var l = new List<object>();
        foreach (var x in xs) l.Add(x);
        return l;
    }

    static Dictionary<string, object> EnPowerFactors()
    {
        var d = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in EnemyAuthoring.POWER_FACTORS) d[kv.Key] = kv.Value;
        return d;
    }

    static int CompareEnemyAuthoring(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 128 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var spec = check.GetProperty("spec");
        var outs = check.GetProperty("outs");
        int n = 0;

        var defaults = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in EnemyAuthoring.ENEMY_STAT_DEFAULTS) defaults[kv.Key] = kv.Value;
        var constants = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["ENEMY_RANKS"] = EnemyObjList(EnemyAuthoring.ENEMY_RANKS),
            ["ENEMY_MOTIONS"] = EnemyObjList(EnemyAuthoring.ENEMY_MOTIONS),
            ["ENEMY_DMG_TYPES"] = EnemyObjList(EnemyAuthoring.ENEMY_DMG_TYPES),
            ["ENEMY_APPLY_WAYS"] = EnemyObjList(EnemyAuthoring.ENEMY_APPLY_WAYS),
            ["ENEMY_AC_TYPES"] = EnemyObjList(EnemyAuthoring.ENEMY_AC_TYPES),
            ["ENEMY_IMMUNITIES"] = EnemyObjList(EnemyAuthoring.ENEMY_IMMUNITIES),
            ["ENEMY_STAT_DEFAULTS"] = defaults,
            ["POWER_FACTORS"] = EnPowerFactors(),
        };
        CheckStr("enemyauthoring.constants", Canon(constants), outs.GetProperty("constants").GetString());
        n++;

        var attrPower = new List<object>();
        foreach (var c in spec.GetProperty("attrPower").EnumerateArray())
        {
            var stats = FromJson(c.GetProperty("stats"));
            attrPower.Add(KitShared.M("stats", stats, "out", EnemyAuthoring.AttrPowerOf(stats)));
        }
        CheckStr("enemyauthoring.attrPower", Canon(attrPower), outs.GetProperty("attrPower").GetString());
        n++;

        var be = new List<object>();
        foreach (var c in spec.GetProperty("be").EnumerateArray())
        {
            var stats = FromJson(c.GetProperty("stats"));
            object f = c.TryGetProperty("f", out var fv) ? FromJson(fv) : null;
            be.Add(KitShared.M("stats", stats, "f", f, "out", EnemyAuthoring.BattleEffectivenessOf(stats, f)));
        }
        CheckStr("enemyauthoring.be", Canon(be), outs.GetProperty("be").GetString());
        n++;

        var keys = new List<object>();
        foreach (var c in spec.GetProperty("keys").EnumerateArray())
        {
            var v = FromJson(c.GetProperty("v"));
            keys.Add(KitShared.M("v", v, "out", EnemyAuthoring.EnemyKey(v)));
        }
        CheckStr("enemyauthoring.keys", Canon(keys), outs.GetProperty("keys").GetString());
        n++;

        var overrides = new List<object>();
        foreach (var c in spec.GetProperty("overrides").EnumerateArray())
        {
            var v = FromJson(c.GetProperty("v"));
            overrides.Add(KitShared.M("v", v, "out", EnemyAuthoring.OverrideEnemyKey(v)));
        }
        CheckStr("enemyauthoring.overrides", Canon(overrides), outs.GetProperty("overrides").GetString());
        n++;

        var derive = new List<object>();
        foreach (var c in spec.GetProperty("derive").EnumerateArray())
        {
            var sp = FromJson(c.GetProperty("spec"));
            var oid = c.TryGetProperty("overrideIds", out var oe) ? FromJson(oe) : null;
            derive.Add(KitShared.M("name", c.GetProperty("name").GetString(), "spec", sp,
                "overrideIds", oid, "out", EnemyAuthoring.DeriveEnemy(sp, oid)));
        }
        CheckStr("enemyauthoring.derive", Canon(derive), outs.GetProperty("derive").GetString());
        n++;

        var specFrom = new List<object>();
        foreach (var c in spec.GetProperty("specFrom").EnumerateArray())
        {
            var rec = FromJson(c.GetProperty("rec"));
            specFrom.Add(KitShared.M("rec", rec, "out", EnemyAuthoring.SpecFromEnemyRecord(rec)));
        }
        CheckStr("enemyauthoring.specFrom", Canon(specFrom), outs.GetProperty("specFrom").GetString());
        n++;

        var validate = new List<object>();
        foreach (var c in spec.GetProperty("validate").EnumerateArray())
        {
            var rec = FromJson(c.GetProperty("rec"));
            var opts = FromJson(c.GetProperty("opts")) as Dictionary<string, object> ?? new Dictionary<string, object>();
            validate.Add(KitShared.M("name", c.GetProperty("name").GetString(), "rec", rec, "opts", opts,
                "out", EnemyAuthoring.ValidateEnemy(rec, opts)));
        }
        CheckStr("enemyauthoring.validate", Canon(validate), outs.GetProperty("validate").GetString());
        n++;

        var errorsCases = new List<object>();
        foreach (var c in spec.GetProperty("errorsCases").EnumerateArray())
        {
            var issues = FromJson(c.GetProperty("issues"));
            errorsCases.Add(KitShared.M("issues", issues, "out", EnemyAuthoring.EnemyErrors(issues)));
        }
        CheckStr("enemyauthoring.errorsCases", Canon(errorsCases), outs.GetProperty("errorsCases").GetString());
        n++;

        var powerLines = new List<object>();
        foreach (var c in spec.GetProperty("powerLines").EnumerateArray())
        {
            var rec = FromJson(c.GetProperty("rec"));
            powerLines.Add(KitShared.M("rec", rec, "out", EnemyAuthoring.EnemyPowerLine(rec)));
        }
        CheckStr("enemyauthoring.powerLines", Canon(powerLines), outs.GetProperty("powerLines").GetString());
        n++;

        Console.WriteLine("enemyAuthoring 对拍 " + n + " 组");
        return n;
    }
}
