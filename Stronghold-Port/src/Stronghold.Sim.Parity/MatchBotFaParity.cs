// Stronghold.Sim.Parity / MatchBotFaParity.cs
//
// 上游 0.4 `server/match/bot.js` §37.67 最终攻势伤害装备 + §37.35 开局策略刷新加成对拍：
//   faItemMods / faSumMods / faAttackRate / faModDps / bandRefreshGain / faHunts / faRehearsalTicks。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FaFieldHost : IMatchBotFieldHost
    {
        public IMatchGameData Gd { get; set; }
        public MatchWaves.WaveBuild Wave => null;
        public Dictionary<string, object> Stage => null;
        public int Round { get; set; }
        public string StageId => null;
        public MatchBotModel CachedPath { get; set; }
        public string CachedPathKey { get; set; }
        public MatchBotBossWave BossGroupOf(MatchPlayerState ps) => null;
        public string NormalSideOf(MatchPlayerState ps) => null;
        public string DeployFieldOf(MatchPlayerState ps) => null;
        public List<object> StageRoutes => null;
    }

    static Dictionary<string, object> FaModDict(FaMod m)
        => KitShared.M("atk", m.atk, "aspd", m.aspd, "stack", m.stack, "cap", m.cap,
            "resPen", m.resPen, "weak", m.weak);

    static void CompareMatchBotFa(string path, string root)
    {
        Dictionary<string, object> Load(string file)
            => (Dictionary<string, object>)Json.Parse(File.ReadAllText(
                Path.Combine(root, "reference", "app", "data", file)));
        var raw = new Dictionary<string, object>(StringComparer.Ordinal)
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
        var gd = new MatchGameData(raw, "mode_multi_hard");
        var itemsData = (Dictionary<string, object>)raw["items"];
        var ids = itemsData.Keys.OrderBy(x => x, StringComparer.Ordinal).ToList();
        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // faItemMods：全部装备
        foreach (var id in ids)
        {
            var mod = MatchBot.FaItemMods(gd.Item(id));
            got["mods." + id] = mod == null ? null : FaModDict(mod);
        }
        var firstMods = ids.Where(id => MatchBot.FaItemMods(gd.Item(id)) != null).Take(8).ToList();

        // faSumMods
        for (int i = 0; i < firstMods.Count; i++)
        {
            var a = MatchBot.FaItemMods(gd.Item(firstMods[i]));
            var b = MatchBot.FaItemMods(gd.Item(firstMods[(i + 1) % firstMods.Count]));
            got["sum." + firstMods[i]] = FaModDict(MatchBot.FaSumMods(new List<FaMod> { a, b, null }));
        }

        // faAttackRate / faModDps
        var model = new MatchBotModel
        {
            armor = new List<MatchBotArmor>
            {
                new MatchBotArmor { w = 0.6, def = 300, res = 30 },
                new MatchBotArmor { w = 0.4, def = 100, res = 60 },
            },
        };
        var st = KitShared.M("bat", 1.0, "aspd", 100.0);
        foreach (var id in firstMods)
        {
            var mod = MatchBot.FaItemMods(gd.Item(id));
            got["rate." + id] = MatchBot.FaAttackRate(st, mod.aspd, mod.stack, mod.cap, 7200);
            foreach (var chessId in new[] { "chess_char_1_02_a", "chess_char_2_03_a", "chess_char_3_11_a", "chess_char_4_03_a" })
                got["dps." + chessId + "." + id] = MatchBot.FaModDps(gd.Chess(chessId), model, mod, 7200);
        }
        got["rate.stack"] = MatchBot.FaAttackRate(
            KitShared.M("bat", 1.2, "aspd", 80.0), 20, 7, 5, 60);
        got["rate.none"] = MatchBot.FaAttackRate(
            KitShared.M("bat", 1.0, "aspd", 100.0), 0, 0, 0, 7200);

        // bandRefreshGain
        MatchPlayerState BandPs(string band, double refreshes, Dictionary<string, object> counters, double level = 4)
            => new MatchPlayerState
            {
                bandId = band,
                shop = KitShared.M("level", level),
                counters = counters,
                roundStats = new Dictionary<string, object>(StringComparer.Ordinal) { ["refreshes"] = refreshes },
                hand = new List<Dictionary<string, object>>(),
                temp = new List<Dictionary<string, object>>(),
            };
        void BandCase(string name, string band, string bond, double refreshes,
            Dictionary<string, object> counters, bool sure = false, double level = 4)
            => got[name] = MatchBot.BandRefreshGain(gd, 7, BandPs(band, refreshes, counters, level), bond, sure);
        Dictionary<string, object> Cs(params (string k, double v)[] kv)
            => kv.ToDictionary(x => x.k, x => (object)x.v, StringComparer.Ordinal);

        BandCase("band.duyaoy0", "band_duyaoy", "yanShip", 0, Cs());
        BandCase("band.duyaoy1", "band_duyaoy", "yanShip", 1, Cs());
        BandCase("band.duyaoy2", "band_duyaoy", "yanShip", 2, Cs());
        BandCase("band.pepeOn", "band_pepe", "sargonShip", 0, Cs(("band:pepe:special", 1)));
        BandCase("band.pepeOff", "band_pepe", "sargonShip", 0, Cs());
        BandCase("band.chiaveOn", "band_chiave", "siracusaShip", 0, Cs(("band:chiave:r", 7), ("band:chiave", 0)));
        BandCase("band.chiaveSome", "band_chiave", "siracusaShip", 0, Cs(("band:chiave:r", 7), ("band:chiave", 1)));
        BandCase("band.chiaveMax", "band_chiave", "siracusaShip", 0, Cs(("band:chiave:r", 7), ("band:chiave", 2)));
        BandCase("band.chiaveOther", "band_chiave", "siracusaShip", 0, Cs(("band:chiave:r", 6), ("band:chiave", 2)));
        BandCase("band.chiaveSure", "band_chiave", "siracusaShip", 0, Cs(("band:chiave:r", 7), ("band:chiave", 0)), true);
        BandCase("band.wrongBond", "band_duyaoy", "siracusaShip", 0, Cs());

        // faHunts / faRehearsalTicks
        MatchPlayerState HuntPs(bool isBot, bool autoplay) => new MatchPlayerState
        {
            isBot = isBot, autoplay = autoplay,
            hand = new List<Dictionary<string, object>>(),
            temp = new List<Dictionary<string, object>>(),
        };
        got["hunts.boss"] = MatchBot.FaHunts(gd, gd.BossRound, HuntPs(true, false));
        got["hunts.notBoss"] = MatchBot.FaHunts(gd, gd.BossRound - 1, HuntPs(true, false));
        got["hunts.human"] = MatchBot.FaHunts(gd, gd.BossRound, HuntPs(false, false));
        got["hunts.autoplay"] = MatchBot.FaHunts(gd, gd.BossRound, HuntPs(true, true));
        got["ticks.boss"] = MatchBot.FaRehearsalTicks(new FaFieldHost { Gd = gd, Round = gd.BossRound });
        got["ticks.round10"] = MatchBot.FaRehearsalTicks(new FaFieldHost { Gd = gd, Round = 10 });
        got["ticks.noGd"] = MatchBot.FaRehearsalTicks(new FaFieldHost { Round = 10 });

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").ValueKind == JsonValueKind.Null
                ? null : item.GetProperty("want").GetString();
            object g = got.TryGetValue(name, out var v) ? v : "<missing>";
            string have = g is string s && s == "<missing>" ? "<missing>" : Canon(g);
            if (have != want) Fail("matchbotfa." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchbotfa 对拍 " + count + " 项");
    }
}
