// Stronghold.Sim.Parity / KitParity.cs
//
// content/kits/ops/chess_char_1_*.js 的对拍：Node 侧 dump（tools/dump-kits.mjs）给出每个注册键 × 普通 / 精英记录的
// kit 结构投影，这里用 C# 的同名构建器复算，逐字节比较（spec 的纯数据字段 + 回调存在性 + trait 的纯数据值）。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static object KG(object o, string k) => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;

    static object KitNumOrNull(object v)
    {
        if (v is double d) return double.IsNaN(d) || double.IsInfinity(d) ? (object)null : d;
        if (v is int i) return (double)i;
        return null;
    }

    static object KitBoolOrNull(object v) => v is bool b ? (object)b : null;

    static Dictionary<string, object> KitStructSpecSnap(SkillSpec sp)
    {
        if (sp == null) return null;
        var o = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["kind"] = sp.kind,
            ["duration"] = KitNumOrNull(sp.duration),
            ["ammo"] = KitNumOrNull(sp.ammo),
            ["spCost"] = KitNumOrNull(sp.spCost),
            ["spType"] = sp.spType,
            ["activateOnDeploy"] = sp.activateOnDeploy,
        };
        object trig = null;
        if (sp.trigger is string ts) trig = ts;
        else if (sp.trigger is TriggerSpec tr)
            trig = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["rule"] = tr.rule, ["grid"] = tr.grid, ["allies"] = tr.allies,
            };
        o["trigger"] = trig;
        o["mods"] = sp.mods;
        o["flags"] = sp.flags;
        o["heal"] = sp.heal.HasValue ? (object)sp.heal.Value : null;
        o["allyTargets"] = sp.allyTargets.HasValue ? (object)sp.allyTargets.Value : null;
        o["targeting"] = sp.targeting == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["rangeGrid"] = sp.targeting.rangeGrid,
            ["maxTargets"] = KitNumOrNull(sp.targeting.maxTargets),
            ["priority"] = sp.targeting.priority,
            ["allInRange"] = KitBoolOrNull(sp.targeting.allInRange),
            ["canHitFly"] = KitBoolOrNull(sp.targeting.canHitFly),
        };
        if (sp.attack == null) o["attack"] = null;
        else
        {
            var a = sp.attack;
            o["attack"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["atkScale"] = KitNumOrNull(KG(a, "atkScale")),
                ["healScale"] = KitNumOrNull(KG(a, "healScale")),
                ["hits"] = KitNumOrNull(KG(a, "hits")),
                ["noAttack"] = KitBoolOrNull(KG(a, "noAttack")),
                ["dmgType"] = KG(a, "dmgType"),
                ["projectile"] = KG(a, "projectile"),
                ["heal"] = KG(a, "heal") is Dictionary<string, object> hd
                    ? new Dictionary<string, object>(StringComparer.Ordinal) { ["mode"] = KG(hd, "mode") }
                    : null,
                ["onHitStatus"] = KG(a, "onHitStatus") is HitStatusSpec hs
                    ? new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["key"] = hs.key, ["duration"] = hs.duration,
                    }
                    : null,
                ["chain"] = KG(a, "chain") is ChainSpec ch
                    ? new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["count"] = ch.count.HasValue ? (object)ch.count.Value : null,
                        ["radius"] = ch.radius.HasValue ? (object)ch.radius.Value : null,
                        ["falloff"] = ch.falloff.HasValue ? (object)ch.falloff.Value : null,
                        ["sluggish"] = ch.sluggish.HasValue ? (object)ch.sluggish.Value : null,
                    }
                    : null,
                ["cb"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["onHit"] = KG(a, "onHit") is Delegate,
                    ["onEachHit"] = KG(a, "onEachHit") is Delegate,
                    ["afterHit"] = KG(a, "afterHit") is Delegate,
                },
            };
        }
        o["cb"] = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["onStart"] = sp.onStart != null,
            ["onEnd"] = sp.onEnd != null,
            ["onTick"] = sp.onTick != null,
            ["onHit"] = sp.onHit != null,
            ["onAttack"] = sp.onAttack != null,
        };
        return o;
    }

    static Dictionary<string, object> KitStructSnap(Dictionary<string, object> kit)
    {
        var o = new Dictionary<string, object>(StringComparer.Ordinal);
        var keys = kit.Keys.ToList();
        keys.Sort(StringComparer.Ordinal);
        o["keys"] = keys.Select(k => (object)k).ToList();
        o["skill"] = KitStructSpecSnap(KG(kit, "skill") as SkillSpec);
        if (KG(kit, "skills") is Dictionary<string, object> map)
        {
            var sk = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in map) sk[kv.Key] = KitStructSpecSnap(kv.Value as SkillSpec);
            o["skills"] = sk;
        }
        else o["skills"] = null;
        var talents = new List<object>();
        if (KG(kit, "talents") is List<object> tl)
            foreach (var t in tl)
                talents.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["install"] = KG(t, "install") is Delegate,
                });
        o["talents"] = talents;
        if (KG(kit, "trait") is Dictionary<string, object> trait)
        {
            var tr = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in trait) tr[kv.Key] = kv.Value is Delegate ? "__fn" : kv.Value;
            o["trait"] = tr;
        }
        else o["trait"] = null;
        o["install"] = KG(kit, "install") is Delegate;
        return o;
    }

    /// <summary>按真实 def 造一个已部署的己方单位（install 冒烟用）。</summary>
    static Unit MakeKitUnit(Battle b, Dictionary<string, object> def)
    {
        var stats = KG(def, "stats") as Dictionary<string, object>;
        var baseStats = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var k in new[] { "maxHp", "atk", "def", "res", "aspd", "bat", "blockCnt", "spRecovery",
                     "tauntLevel", "massLevel", "hpRecoveryPerSec", "cost", "respawnTime" })
            baseStats[k] = KG(stats, k) is double d ? d : 0;
        if (!(baseStats["maxHp"] > 0)) baseStats["maxHp"] = 1;
        var u = new Unit(new UnitInit
        {
            id = ++b._idSeq, side = "ally", kind = "op", def = def,
            defId = KG(def, "id") as string ?? "kit_unit", name = "kit_unit",
            x = 5, y = 5, tileR = 5, tileC = 5, dir = "RIGHT", baseStats = baseStats, motion = "GROUND",
        });
        u.deployed = true;
        u.rangeGrid = KG(def, "rangeGrid");
        b.units.Add(u);
        b.allyUnits.Add(u);
        return u;
    }

    /// <summary>kits.dump.json：注册键 × 棋子记录 → kit 结构投影。</summary>
    static void CompareKits(string root, string path)
    {
        string chessPath = Path.Combine(root, "reference", "app", "data", "chess.json");
        if (!File.Exists(chessPath)) { Fail("kits: 找不到 " + chessPath); return; }
        using var chessDoc = JsonDocument.Parse(File.ReadAllText(chessPath));
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        string backupsPath = Path.Combine(root, "reference", "app", "data", "backups.json");
        Dictionary<string, object> backups = File.Exists(backupsPath)
            ? J(JsonDocument.Parse(File.ReadAllText(backupsPath)).RootElement) as Dictionary<string, object>
            : null;
        DiyData diyData = null;
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            if (c.TryGetProperty("missing", out _)) { Fail("kits " + name + " JS 侧未登记"); continue; }
            string key = c.GetProperty("key").GetString();
            string record = c.GetProperty("record").GetString();
            if (!Content.KITS.TryGetValue(key, out var bo) || !(bo is Content.KitBuilder build))
            {
                Fail("kits " + name + " C# 侧未登记");
                continue;
            }
            if (!chessDoc.RootElement.TryGetProperty(record, out var rawEl))
            {
                Fail("kits " + name + " 找不到记录 " + record);
                continue;
            }
            var raw = J(rawEl) as Dictionary<string, object>;
            string kind = c.TryGetProperty("kind", out var ke) ? ke.GetString() : null;
            Dictionary<string, object> def;
            Dictionary<string, object> srcRec = raw;
            if (kind == "standin")
            {
                if (backups == null) { Fail("kits " + name + " 找不到 backups.json"); continue; }
                srcRec = StandIn.StandInRecord(raw, backups);
                def = SimData.NormalizeChess(srcRec);
            }
            else if (kind == "op")
            {
                if (backups == null) { Fail("kits " + name + " 找不到 backups.json"); continue; }
                if (diyData == null)
                    diyData = new DiyData
                    {
                        chess = J(chessDoc.RootElement) as Dictionary<string, object>,
                        backups = backups,
                    };
                bool elite = c.TryGetProperty("elite", out var ee) && ee.ValueKind == JsonValueKind.True;
                var pick = KitShared.M("charId", key);
                if (c.TryGetProperty("pick", out var pickEl))
                {
                    if (pickEl.TryGetProperty("charId", out var pc)) pick["charId"] = pc.GetString();
                    if (pickEl.TryGetProperty("skillIndex", out var psi) && psi.ValueKind == JsonValueKind.Number)
                        pick["skillIndex"] = psi.GetDouble();
                    if (pickEl.TryGetProperty("uniEquipId", out var pue) && pue.ValueKind == JsonValueKind.String)
                        pick["uniEquipId"] = pue.GetString();
                }
                var rec0 = Diy.DiyRecord(record, pick, diyData, elite);
                if (rec0 == null) { Fail("kits " + name + " diyRecord 返回 null"); continue; }
                srcRec = new Dictionary<string, object>(rec0, StringComparer.Ordinal) { ["chessId"] = record };
                def = SimData.NormalizeChess(srcRec);
            }
            else def = SimData.NormalizeChess(raw);
            if (def == null) { Fail("kits " + name + " normalizeChess 返回 null"); continue; }
            var bb = KG(KG(def, "skill"), "bb") as Dictionary<string, object>
                     ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var chessRec = KG(def, "raw") as Dictionary<string, object> ?? srcRec;
            var kit = build(bb, chessRec, def);
            CheckStr("kits " + name, Canon(KitStructSnap(kit)), c.GetProperty("out").GetString());
            // install 冒烟：真实 Battle + 真实 def 上跑 kit 的 install / talents / trait.install，不允许记错误
            var b = MakeLifecycleBattle();
            var unit = MakeKitUnit(b, def);
            b.SetupUnit(unit, kit);
            if (b.errors.Count > 0)
            {
                var e0 = b.errors[0];
                Fail("kits " + name + " install 报错 " + Convert.ToString(KG(e0, "label"), CultureInfo.InvariantCulture)
                     + ": " + Convert.ToString(KG(e0, "message"), CultureInfo.InvariantCulture));
            }
            n++;
        }
        Console.WriteLine("kits: " + n + " 项（tier 1–6 + 补位）");
    }
}
