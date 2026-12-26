// Stronghold.Sim.Parity / VersionParity.cs
//
// 上游 0.4 `shared/versions.js` 的纯函数对拍：注册表 / versionById / versionSlug / versionOfData / officialModeId。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static void CompareVersions(string path, string root)
    {
        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        got["constants"] = KitShared.M("DEFAULT", VersionRegistry.DEFAULT_VERSION,
            "LOBBY_DEFAULT", VersionRegistry.LOBBY_DEFAULT_VERSION);
        got["table"] = VersionRegistry.VERSIONS.Select(v => (object)KitShared.M(
            "id", v.id, "season", v.season, "family", v.family, "label", v.label,
            "roomModes", v.roomModes.Cast<object>().ToList(), "dir", v.dir)).ToList();
        foreach (var v in VersionRegistry.VERSIONS)
        {
            got["byId." + v.id] = VersionRegistry.VersionById(v.id)?.id;
            got["slug." + v.id] = VersionRegistry.VersionSlug(v);
        }
        got["byId.unknown"] = VersionRegistry.VersionById("nope");
        got["byId.null"] = VersionRegistry.VersionById(null);
        got["byId.number"] = VersionRegistry.VersionById(5);

        var dataCases = new (string name, Dictionary<string, object> data)[]
        {
            ("null", null),
            ("empty", new Dictionary<string, object>(StringComparer.Ordinal)),
            ("noconfig", KitShared.M("config", KitShared.M())),
            ("noversion", KitShared.M("config", KitShared.M("version", KitShared.M()))),
            ("act1", KitShared.M("config", KitShared.M("version", KitShared.M("id", "act1autochess")))),
            ("sub", KitShared.M("config", KitShared.M("version", KitShared.M("id", "act1autochess@V1_1")))),
            ("nonstring", KitShared.M("config", KitShared.M("version", KitShared.M("id", 5.0)))),
        };
        foreach (var (name, data) in dataCases)
            got["ofData." + name] = VersionRegistry.VersionOfData(data);

        var cfg = (Dictionary<string, object>)Json.Parse(File.ReadAllText(
            Path.Combine(root, "reference", "app", "data", "config.json")));
        var modeCases = new (string name, string room, object d)[]
        {
            ("solo.FUNNY", "solo", "FUNNY"),
            ("solo.NORMAL", "solo", "NORMAL"),
            ("solo.HARD", "solo", "HARD"),
            ("solo.ABYSS", "solo", "ABYSS"),
            ("coop.HARD", "coop", "HARD"),
            ("solo.modeId", "solo", "mode_single_normal"),
            ("coop.modeId", "coop", "mode_multi_abyss"),
            ("solo.nonsense", "solo", "nonsense"),
            ("solo.number", "solo", 123.0),
        };
        foreach (var (name, room, d) in modeCases)
            got["mode." + name] = VersionRegistry.OfficialModeId(cfg, room, d);

        var ladder = KitShared.M("modes", KitShared.M(
            "mode_single_funny", KitShared.M("type", "SINGLE", "difficulty", "FUNNY", "sortId", 0.0),
            "mode_single_n1", KitShared.M("type", "SINGLE", "difficulty", "NORMAL", "sortId", 2.0),
            "mode_single_n2", KitShared.M("type", "SINGLE", "difficulty", "NORMAL", "sortId", 1.0),
            "mode_multi_hard", KitShared.M("type", "MULTI", "difficulty", "HARD", "sortId", 0.0),
            "mode_multi_easy", KitShared.M("type", "MULTI", "difficulty", "EASY")));
        foreach (var (name, room, d) in new (string, string, object)[]
        {
            ("NORMAL", "solo", "NORMAL"), ("HARD", "solo", "HARD"), ("FUNNY", "solo", "FUNNY"),
            ("coopHARD", "coop", "HARD"), ("coopEASY", "coop", "EASY"), ("coopABYSS", "coop", "ABYSS"),
        })
            got["ladder." + name] = VersionRegistry.OfficialModeId(ladder, room, d);

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("versions." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("versions." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("versions 对拍 " + count + " 项");
    }
}
