// Stronghold.Sim.Parity / ShowTagsParity.cs
//
// 上游 0.4 `server/match/showTags.js` 对拍（第 724t 批）：itemShowTags / garrisonShowTags（act3 规程数据）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static void CompareShowTags(string path, string root)
    {
        string dir = Path.GetFullPath(Path.Combine(root, "..", "..", "上游", "v0.4.2", "data", "versions", "act3autochess-v3_1"));
        if (!Directory.Exists(dir))
        {
            Console.WriteLine("showtags 跳过（没有 act3 版本数据）");
            return;
        }
        Dictionary<string, object> Load(string file)
            => (Dictionary<string, object>)Json.Parse(File.ReadAllText(Path.Combine(dir, file)));
        var data = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["enemies"] = Load("enemies.json"),
            ["stages"] = Load("stages.json"),
            ["waves"] = Load("waves.json"),
            ["factions"] = Load("factions.json"),
            ["config"] = Load("config.json"),
            ["bosses"] = Load("bosses.json"),
            ["bands"] = Load("bands.json"),
            ["bonds"] = Load("bonds.json"),
            ["chess"] = Load("chess.json"),
            ["items"] = Load("items.json"),
            ["tokens"] = Load("tokens.json"),
            ["garrisons"] = Load("garrisons.json"),
            ["backups"] = Load("backups.json"),
        };
        var gd = new MatchGameData(data, "mode_multi_hard");

        MatchPlayerState Ps(Dictionary<string, object> counters = null, Dictionary<string, object> round = null)
            => new MatchPlayerState
            {
                gd = gd,
                counters = counters ?? new Dictionary<string, object>(StringComparer.Ordinal),
                roundStats = round ?? new Dictionary<string, object>(StringComparer.Ordinal),
                hand = new List<Dictionary<string, object>>(),
                temp = new List<Dictionary<string, object>>(),
            };
        Dictionary<string, object> Piece(string id) => KitShared.M("id", id);
        object ItemTags(MatchPlayerState ps, Dictionary<string, object> item)
        {
            var tags = MatchShowTags.ItemShowTags(ps, item);
            return tags == null ? null : tags.Cast<object>().ToList();
        }

        var got = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["item.grown"] = ItemTags(
                Ps(KitShared.M("passbook:7", 2.0)), KitShared.M("id", "chess_item_3_15_e_a", "uid", 7.0)),
            ["item.zero"] = ItemTags(
                Ps(), KitShared.M("id", "chess_item_3_15_e_a", "uid", 8.0)),
            ["item.plain"] = ItemTags(
                Ps(), KitShared.M("id", "chess_item_1_01_e_a", "uid", 9.0)),
            ["tag.gain"] = MatchShowTags.GarrisonShowTags(
                Ps(round: KitShared.M("gainedChess", 4.0)), Piece("chess_char_3_06_a")),
            ["tag.upgrade1"] = MatchShowTags.GarrisonShowTags(
                Ps(KitShared.M("garrison:upgrade:chess_char_3_07:SERVER_ADD_BOND_UPGRADE_LAYER", 2.0)),
                Piece("chess_char_3_07_a")),
            ["tag.upgrade2"] = MatchShowTags.GarrisonShowTags(
                Ps(KitShared.M("garrison:upgrade:chess_char_3_13:SERVER_GAIN_FREE_REFRESH_UPGRADE_COUNT", 3.0)),
                Piece("chess_char_3_13_a")),
            ["tag.refresh"] = MatchShowTags.GarrisonShowTags(
                Ps(round: KitShared.M("refreshes", 2.0)), Piece("chess_char_4_25_a")),
            ["tag.spent"] = MatchShowTags.GarrisonShowTags(
                Ps(round: KitShared.M("spent", 9.0)), Piece("chess_char_5_18_a")),
            ["tag.none"] = MatchShowTags.GarrisonShowTags(Ps(), Piece("chess_char_1_01_a")),
        };

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("showtags." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("showtags." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("showtags 对拍 " + count + " 项");
    }
}
