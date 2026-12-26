// Stronghold.Sim.Parity / LoadoutSyncParity.cs
//
// public/js/ui/loadoutSync.js（0.4）读入口的对拍：canSendSettings / importedEntries / importedNotOwned。
// 场景与 tools/dump-loadoutsync.mjs 的 spec 一一对应（0.3.1 的档位面在 0.4 已删，不再对拍）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareLoadoutSync(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            object outs;
            if (name == "loadoutsync.cansend")
            {
                var res = new List<object>();
                foreach (var sc in spec.GetProperty("scenarios").EnumerateArray())
                {
                    object app = FromJson(sc.GetProperty("app"));
                    object content = FromJson(sc.GetProperty("content"));
                    var cidEl = sc.GetProperty("contentId");
                    string cid = cidEl.ValueKind == JsonValueKind.String ? cidEl.GetString() : null;
                    res.Add(LoadoutSync.CanSendSettings(app, content, () => cid, VersionRegistry.DEFAULT_VERSION));
                }
                outs = res;
            }
            else if (name == "loadoutsync.imports")
            {
                var res = new List<object>();
                foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                {
                    object parsed = FromJson(cs.GetProperty("parsed"));
                    var shown = MapOf(cs.GetProperty("shown"));
                    var def = MapOf(cs.GetProperty("def"));
                    string version = cs.GetProperty("version").GetString();
                    res.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["entries"] = LoadoutSync.ImportedEntries(parsed, shown, def, version, VersionRegistry.DEFAULT_VERSION),
                        ["notOwned"] = LoadoutSync.ImportedNotOwned(parsed, shown, def, version, VersionRegistry.DEFAULT_VERSION),
                    });
                }
                outs = res;
            }
            else
            {
                Console.WriteLine("loadoutsync: unknown check " + name);
                n++;
                continue;
            }
            CheckStr("loadoutsync", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("loadout sync pure: " + n + " 项");
        return n;
    }

    /// <summary>spec 里的 `{ toChar: [[chess, char]], toChess: [[char, chess]] }`，null 表示地图未就绪。</summary>
    static (Dictionary<string, string> toChar, Dictionary<string, string> toChess)? MapOf(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object) return null;
        var toChar = new Dictionary<string, string>(StringComparer.Ordinal);
        var toChess = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var p in e.GetProperty("toChar").EnumerateArray()) toChar[p[0].GetString()] = p[1].GetString();
        foreach (var p in e.GetProperty("toChess").EnumerateArray()) toChess[p[0].GetString()] = p[1].GetString();
        return (toChar, toChess);
    }
}
