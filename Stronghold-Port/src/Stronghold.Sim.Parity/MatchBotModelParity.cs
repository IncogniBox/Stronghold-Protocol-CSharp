// Stronghold.Sim.Parity / MatchBotModelParity.cs
//
// server/match/bot.js 的暴露模型对拍（第 604 批）：
// rangeTiles / rangeRec / airflowAtkMul / effDps（含 dpsOf / dpsVs）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static void CompareMatchBotModel(string path, string root)
    {
        Dictionary<string, object> Load(string file)
            => (Dictionary<string, object>)Json.Parse(File.ReadAllText(
                Path.Combine(root, "reference", "app", "data", file)));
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
        };
        var gd = new MatchGameData(data, "mode_multi_hard");
        var chessId = gd.VisibleChess.First(id => gd.Chess(id) != null);

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- rangeTiles -------------------------------------------------------------------------------------------
        {
            var rec = KitShared.M("chessId", "x", "rangeGrid", new List<object>
            {
                new List<object> { 0.0, 0.0 }, new List<object> { 0.0, 1.0 },
                new List<object> { 1.0, 0.0 }, new List<object> { -1.0, 1.0 },
            });
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var dir in new[] { "RIGHT", "UP", "DOWN", "LEFT" })
                outp[dir] = MatchBot.RangeTiles(rec, 3, 4, dir).Select(x => (object)x).ToList();
            outp["def"] = MatchBot.RangeTiles(new Dictionary<string, object>(StringComparer.Ordinal), 3, 4, "RIGHT")
                .Select(x => (object)x).ToList();
            outp["defUp"] = MatchBot.RangeTiles(new Dictionary<string, object>(StringComparer.Ordinal), 3, 4, "UP")
                .Select(x => (object)x).ToList();
            got["rangeTiles"] = outp;
        }
        // ---- airflowAtkMul ----------------------------------------------------------------------------------------
        {
            var bb1 = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["blower_s_character[equal].atk"] = 0.3,
                ["blower_s_character[opposite].atk"] = -0.5,
                ["blower_s_character[vertical].atk"] = 0.1,
            };
            var bb2 = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["blower_s_character[equal].atk"] = "0.25",
            };
            var model = new MatchBotModel();
            model.airflow["3,4"] = ("RIGHT", bb1);
            model.airflow["5,5"] = ("DOWN", bb2);
            model.airflow["6,6"] = ("UP", new Dictionary<string, object>(StringComparer.Ordinal));
            got["airflow"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["right"] = MatchBot.AirflowAtkMul(model, "3,4", "RIGHT"),
                ["left"] = MatchBot.AirflowAtkMul(model, "3,4", "LEFT"),
                ["up"] = MatchBot.AirflowAtkMul(model, "3,4", "UP"),
                ["down"] = MatchBot.AirflowAtkMul(model, "3,4", "DOWN"),
                ["missing"] = MatchBot.AirflowAtkMul(model, "9,9", "RIGHT"),
                ["sparse"] = MatchBot.AirflowAtkMul(model, "5,5", "DOWN"),
                ["empty"] = MatchBot.AirflowAtkMul(model, "6,6", "UP"),
                ["noModel"] = MatchBot.AirflowAtkMul(null, "3,4", "RIGHT"),
            };
        }
        // ---- effDps -----------------------------------------------------------------------------------------------
        {
            var rec = KitShared.M("chessId", "c1", "stats", KitShared.M("atk", 1000.0, "bat", 1.0, "aspd", 100.0),
                "dmgType", "phys", "attackKind", "attack");
            var model = new MatchBotModel();
            model.armor.Add(new MatchBotArmor { def = 100, res = 0, w = 0.5 });
            model.armor.Add(new MatchBotArmor { def = 0, res = 50, w = 0.5 });
            double first = MatchBot.EffDps(model, rec);
            double second = MatchBot.EffDps(model, rec);
            got["effDps"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["first"] = first, ["second"] = second,
                ["cache"] = model.dps.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
            };
        }
        // ---- dps 变体 ---------------------------------------------------------------------------------------------
        {
            var model = new MatchBotModel();
            model.armor.Add(new MatchBotArmor { def = 200, res = 30, w = 1 });
            Dictionary<string, object> Base(string id) => KitShared.M("chessId", id,
                "stats", KitShared.M("atk", 1000.0, "bat", 1.0, "aspd", 100.0),
                "dmgType", "phys", "attackKind", "attack");
            var baseRec = Base("c1");
            var arts = KitShared.M("chessId", "c2", "stats", KitShared.M("atk", 1000.0, "bat", 1.0, "aspd", 100.0),
                "dmgType", "arts", "attackKind", "attack");
            var healer = KitShared.M("chessId", "c3", "stats", KitShared.M("atk", 1000.0, "bat", 1.0, "aspd", 100.0),
                "dmgType", "phys", "attackKind", "heal");
            var idle = KitShared.M("chessId", "c4", "stats", KitShared.M("atk", 1000.0, "bat", 1.0, "aspd", 100.0),
                "dmgType", "phys", "attackKind", "none");
            var crowd = KitShared.M("chessId", "c5", "stats", KitShared.M("atk", 1000.0, "bat", 1.0, "aspd", 100.0),
                "dmgType", "phys", "attackKind", "attack", "subProfessionId", "phalanx");
            var slow = KitShared.M("chessId", "c6", "stats", KitShared.M("atk", 500.0, "bat", 2.0, "aspd", 50.0),
                "dmgType", "phys", "attackKind", "attack");
            got["dps"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["noModel"] = MatchBot.EffDps(null, baseRec),
                ["phys"] = MatchBot.EffDps(model, baseRec),
                ["arts"] = MatchBot.EffDps(model, arts),
                ["healer"] = MatchBot.EffDps(model, healer),
                ["idle"] = MatchBot.EffDps(model, idle),
                ["crowd"] = MatchBot.EffDps(model, crowd),
                ["slow"] = MatchBot.EffDps(model, slow),
            };
        }
        // ---- rangeRec ---------------------------------------------------------------------------------------------
        {
            var rec = gd.Chess(chessId);
            var ps = new MatchPlayerState { m = new BossHostPlayer(), playerId = "p0" };
            ps.LoadoutForHook = _ => null;
            var out1 = MatchBot.RangeRec(ps, rec);
            MatchBot.RangeRec(ps, rec);
            var noChess = new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = "token" };
            got["rangeRec"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["grid"] = KitShared.Get(out1, "rangeGrid"),
                ["cacheSize"] = (double)(ps.BotRangeRecs?.Count ?? 0),
                ["noChessSame"] = MatchBot.RangeRec(ps, noChess),
            };
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbotmodel." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbotmodel." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchbotmodel 对拍 " + count + " 项");
    }
}
