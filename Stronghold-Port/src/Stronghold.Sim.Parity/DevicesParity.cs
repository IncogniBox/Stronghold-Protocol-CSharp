// Stronghold.Sim.Parity / DevicesParity.cs
//
// content/devices.js 的对拍：覆盖函数 / 气流关系 / 真实舞台（地形 + 箱子 + 炮台 + 地图卡覆盖）。
// 舞台场景由 tools/dump-devices.mjs 在 JS 里构造真实 Battle 后快照，这里用 C# 的同名入口复算。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static Dictionary<string, object> DevOverridesSnap(Dictionary<string, bool> m)
        => m.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal);

    static PlayerState DevPlayer(Dictionary<string, object> spec)
    {
        var input = KG(spec, "input") as Dictionary<string, object>;
        var effects = KG(spec, "playerEffects") as List<object> ?? new List<object>();
        return new PlayerState
        {
            playerId = KG(spec, "playerId") ?? "p",
            input = input,
            playerEffects = effects,
        };
    }

    static Dictionary<string, object> DevicesSnap(Battle b)
    {
        var R = b.rect;
        var terrain = new List<object>();
        for (int r = R.r0; r <= R.r1; r++)
            for (int c = R.c0; c <= R.c1; c++)
            {
                var t = Devices.TerrainAt(b, r, c);
                if (t != null) terrain.Add(KitShared.L((double)r, (double)c, t));
            }
        var devices = b.allyUnits.Where(u => u.kind == "device")
            .Select(u => new { r = u.tileR, c = u.tileC, defId = u.defId, o = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["defId"] = u.defId, ["r"] = (double)u.tileR, ["c"] = (double)u.tileC, ["alive"] = u.alive,
                ["hp"] = u.hp, ["dir"] = u.dir, ["ownerId"] = u.ownerId, ["obstacle"] = u.obstacle,
            } })
            .OrderBy(x => x.r).ThenBy(x => x.c).ThenBy(x => x.defId ?? "", StringComparer.Ordinal)
            .Select(x => (object)x.o).ToList();
        var turrets = new List<Unit>();
        foreach (var u in b.allyUnits)
            if (u.mem.ContainsKey("turret")) turrets.Add(u);
        var turretSnap = turrets.OrderBy(u => u.tileR).ThenBy(u => u.tileC)
            .Select(u =>
            {
                var t = u.mem["turret"] as Dictionary<string, object>;
                return (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["defId"] = u.defId, ["r"] = (double)u.tileR, ["c"] = (double)u.tileC,
                    ["baseAspd"] = u.@base.TryGetValue("aspd", out var asp) ? asp : 0,
                    ["keys"] = t != null && t.TryGetValue("keys", out var kv) ? kv : new List<object>(),
                };
            }).ToList();
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["rect"] = KitShared.L((double)R.r0, (double)R.r1, (double)R.c0, (double)R.c1),
            ["terrain"] = terrain,
            ["devices"] = devices,
            ["turrets"] = turretSnap,
        };
    }

    static Dictionary<string, object> DevicesUnitSnap(Unit u)
    {
        var buffs = new List<object>();
        foreach (var b in u.buffs)
        {
            if (b.key == null || !b.key.StartsWith("terrain:", StringComparison.Ordinal)) continue;
            buffs.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["key"] = b.key,
                ["mods"] = b.mods == null ? null
                    : b.mods.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
                ["flags"] = b.flags == null ? null
                    : b.flags.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
                ["timeLeft"] = b.timeLeft,
            });
        }
        var sorted = buffs.Cast<Dictionary<string, object>>()
            .OrderBy(d => (string)d["key"], StringComparer.Ordinal).Cast<object>().ToList();
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["terrain"] = u.mem.TryGetValue("terrain", out var tv) ? tv : null,
            ["mireStacks"] = u.mem.TryGetValue("mireStacks", out var mv) ? mv : null,
            ["hp"] = u.hp,
            ["buffs"] = sorted,
        };
    }

    static void CompareDevices(string root, string path)
    {
        var ds = new SimData.DataSource(PlayersDataTables(root), null);
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.TryGetProperty("spec", out var se) ? se : default;
            object got;
            if (name == "overrides.player")
            {
                var list = new List<object>();
                foreach (var p in spec.GetProperty("ps").EnumerateArray())
                    list.Add(DevOverridesSnap(Devices.PlayerDeviceOverrides(DevPlayer(J(p) as Dictionary<string, object>))));
                list.Add(DevOverridesSnap(Devices.PlayerDeviceOverrides(null)));
                got = list;
            }
            else if (name == "overrides.battle")
            {
                var b = MakeLifecycleBattle();
                b.opts = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var p in spec.GetProperty("ps").EnumerateArray())
                    b.players.Add(DevPlayer(J(p) as Dictionary<string, object>));
                if (spec.TryGetProperty("opts", out var oe) && oe.TryGetProperty("deviceOverrides", out var dov))
                    b.opts["deviceOverrides"] = J(dov);
                got = DevOverridesSnap(Devices.DeviceOverridesOf(b));
            }
            else if (name == "airflow.relation")
            {
                var dirs = new[] { "UP", "RIGHT", "DOWN", "LEFT" };
                var list = new List<object>();
                foreach (var a in dirs)
                    foreach (var b2 in dirs)
                        list.Add(KitShared.L(a, b2, Devices.AirflowRelationOf(a, b2)));
                got = list;
            }
            else
            {
                string stageId = spec.GetProperty("stageId").GetString();
                var opts = new BattleOpts
                {
                    data = ds, stageId = stageId, kind = "normal", seed = 0, timeLimit = 0, autoFinish = false,
                };
                opts.players.Add(KitShared.M("playerId", "p1", "dp", 10.0));
                if (spec.TryGetProperty("overrides", out var ov) && ov.ValueKind == JsonValueKind.Object)
                    opts.deviceOverrides = J(ov) as Dictionary<string, object>;
                var b = new Battle(opts);
                b.Start();
                string kind = spec.TryGetProperty("kind", out var ke) ? ke.GetString() : null;
                if (kind == "terrainAlly" || kind == "airflowAlly")
                {
                    if (spec.TryGetProperty("skipped", out _)) got = KitShared.M("skipped", true);
                    else
                    {
                        var tile = J(spec.GetProperty("tile")) as List<object>;
                        string dir = spec.TryGetProperty("dir", out var de) ? de.GetString() : "RIGHT";
                        var chess = (Dictionary<string, object>)PlayersDataTables(root)["chess"];
                        var allyDef = SimData.NormalizeChess(chess["chess_char_3_01_a"] as Dictionary<string, object>);
                        var ps = b.players[0];
                        var u = b.MakeAlly(ps, allyDef, "op", KitShared.Num(tile[0]), KitShared.Num(tile[1]),
                            new AllyExtra { dir = dir });
                        b.Deploy(u, new DeployOpts { initial = false });
                        int steps = kind == "airflowAlly" ? 30 : 60;
                        for (int i = 0; i < steps; i++) b.Step();
                        got = DevicesUnitSnap(u);
                    }
                }
                else
                {
                    got = DevicesSnap(b);
                    if (b.errors.Count > 0)
                        Fail("devices " + name + " 运行报错 " + Convert.ToString(KG(b.errors[0], "label"), System.Globalization.CultureInfo.InvariantCulture)
                             + ": " + Convert.ToString(KG(b.errors[0], "message"), System.Globalization.CultureInfo.InvariantCulture));
                }
            }
            CheckStr("devices " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("devices: " + n + " 项");
    }
}
