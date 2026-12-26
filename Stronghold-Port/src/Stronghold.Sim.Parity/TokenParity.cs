// Stronghold.Sim.Parity / TokenParity.cs
//
// content/tokens.js 的对拍：Node 侧 dump（tools/dump-tokens.mjs）给出每条 token 记录 × 每个 owner 变体的 kit 结构投影，
// 这里用 C# 的 TokenKits.Registry 复算，逐字节比较（与 kits 同一种投影）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static Unit MakeTokenUnit(Battle b, Dictionary<string, object> def)
    {
        var stats = KG(def, "stats") as Dictionary<string, object>;
        var baseStats = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var k in new[] { "maxHp", "atk", "def", "res", "aspd", "bat", "blockCnt", "spRecovery",
                     "tauntLevel", "massLevel", "hpRecoveryPerSec", "cost", "respawnTime" })
            baseStats[k] = KG(stats, k) is double d ? d : 0;
        if (!(baseStats["maxHp"] > 0)) baseStats["maxHp"] = 1;
        var u = new Unit(new UnitInit
        {
            id = ++b._idSeq, side = "ally", kind = "token", def = def,
            defId = KG(def, "id") as string ?? "token_unit", name = "token_unit",
            x = 5, y = 5, tileR = 5, tileC = 5, dir = "RIGHT", baseStats = baseStats, motion = "GROUND",
        });
        u.deployed = true;
        u.rangeGrid = KG(def, "rangeGrid");
        b.units.Add(u);
        b.allyUnits.Add(u);
        return u;
    }

    /// <summary>tokens.dump.json：token 记录 × 变体 → kit 结构投影。</summary>
    static void CompareTokens(string root, string path)
    {
        string tokensPath = Path.Combine(root, "reference", "app", "data", "tokens.json");
        if (!File.Exists(tokensPath)) { Fail("tokens: 找不到 " + tokensPath); return; }
        Dictionary<string, object> tokens;
        using (var td = JsonDocument.Parse(File.ReadAllText(tokensPath)))
            tokens = J(td.RootElement) as Dictionary<string, object>;
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            if (c.TryGetProperty("missing", out _)) { Fail("tokens " + name + " JS 侧未登记"); continue; }
            string key = c.GetProperty("key").GetString();
            if (!TokenKits.Registry.TryGetValue(key, out var build))
            {
                Fail("tokens " + name + " C# 侧未登记");
                continue;
            }
            if (tokens == null || !tokens.TryGetValue(key, out var rawObj) || !(rawObj is Dictionary<string, object> raw))
            {
                Fail("tokens " + name + " 找不到记录 " + key);
                continue;
            }
            string variant = c.TryGetProperty("variant", out var ve) && ve.ValueKind == JsonValueKind.String
                ? ve.GetString() : null;
            Dictionary<string, object> variantOverride = null;
            if (variant != null)
                variantOverride = KG(KG(raw, "variants"), variant) as Dictionary<string, object>;
            var def = SimData.NormalizeToken(key, raw, null, variantOverride);
            if (def == null) { Fail("tokens " + name + " normalizeToken 返回 null"); continue; }
            var bb = KG(KG(def, "skill"), "bb") as Dictionary<string, object>
                     ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var kit = build(bb, raw, def);
            CheckStr("tokens " + name, Canon(KitStructSnap(kit)), c.GetProperty("out").GetString());
            // install 冒烟：真实 Battle + 真实 def 上跑 kit 的 install / talents / trait.install，不允许记错误
            try
            {
                var b = MakeLifecycleBattle();
                var unit = MakeTokenUnit(b, def);
                b.SetupUnit(unit, kit);
                if (b.errors.Count > 0)
                {
                    var e0 = b.errors[0];
                    Fail("tokens " + name + " install 报错 " + Convert.ToString(KG(e0, "label"), System.Globalization.CultureInfo.InvariantCulture)
                         + ": " + Convert.ToString(KG(e0, "message"), System.Globalization.CultureInfo.InvariantCulture));
                }
            }
            catch (Exception e)
            {
                Fail("tokens " + name + " install 抛错 " + e.GetType().Name + ": " + e.Message);
            }
            n++;
        }
        Console.WriteLine("tokens: " + n + " 项");
    }
}
