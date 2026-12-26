// Stronghold.Sim.Parity / MatchGameDataParity.cs
//
// server/match/gamedata.js 的对拍（真实 data/*.json + 三个 modeId；默认值、价格、抽取、回合配置、
// 首领血池、助战、补位、召唤物……）。探针 id 由 dump 侧给出（probes），这里只按同一份清单复算。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static readonly string[] GAMEDATA_FILES =
    {
        "config", "tuning", "chess", "bonds", "bands", "garrisons", "items", "effects", "choices",
        "enemies", "factions", "waves", "stages", "bosses", "tokens", "backups",
    };

    static void CompareMatchGameData(string path, string root)
    {
        var data = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var f in GAMEDATA_FILES)
            data[f] = Json.Parse(File.ReadAllText(Path.Combine(root, "reference", "app", "data", f + ".json")));

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var probesEl = r.GetProperty("probes");

        List<string> StrList(string name)
            => probesEl.GetProperty(name).EnumerateArray().Select(x => x.GetString()).ToList();

        var probeChess = StrList("chess");
        var probeItems = StrList("items");
        var probeBands = StrList("bands");
        var probeBosses = StrList("bosses");
        var tokenChess = StrList("tokenChess");
        var timers = StrList("timers");
        var bans = StrList("bans");

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        void Put(string name, object value) => got[name] = value;

        static List<object> L(IEnumerable<object> xs) => xs.ToList();
        static object D(double v) => v;
        static object ND(double? v) => v.HasValue ? (object)v.Value : null;
        static object NI(int? v) => v.HasValue ? (object)(double)v.Value : null;
        static List<object> LL(IEnumerable<IEnumerable<object>> xs) => xs.Select(x => (object)L(x)).ToList();

        var modes = new[] { "mode_multi_hard", "mode_single_funny", "mode_multi_funny" };
        foreach (var modeId in modes)
        {
            var gd = new MatchGameData(data, modeId);
            string p(string k) => modeId + "." + k;

            Put(p("modeId"), gd.ModeId);
            Put(p("isSolo"), gd.IsSolo);
            Put(p("difficulty"), gd.DifficultyName);
            Put(p("lastRound"), D(gd.LastRound));
            Put(p("bossRound"), D(gd.BossRound));
            Put(p("hiddenRound"), NI(gd.HiddenRound));
            Put(p("maxShopLevel"), D(gd.MaxShopLevel));

            Put(p("income"), L(Enumerable.Range(0, 18).Select(i => (object)gd.Income(i))));
            Put(p("incomeNeg"), D(gd.Income(-1)));
            Put(p("refreshPrice"), D(gd.RefreshPrice));
            Put(p("benchSize"), D(gd.BenchSize));
            Put(p("tempSize"), D(gd.TempSize));
            Put(p("deployCap"), D(gd.DeployCap));
            Put(p("equipPerChess"), D(gd.EquipPerChess));
            Put(p("maxArtsPerRound"), D(gd.MaxArtsPerRound));
            Put(p("goldenCopies"), D(gd.GoldenCopies));
            Put(p("itemMergeCount"), D(gd.ItemMergeCount));
            Put(p("leftoverKeptBands"), L(gd.LeftoverKeptBands.Cast<object>()));
            Put(p("defaultBandId"), gd.DefaultBandId);
            Put(p("defaultStartLp"), D(gd.DefaultStartLp));
            Put(p("rewardOffer"), gd.RewardOffer());
            Put(p("upgradePrices"), L(gd.UpgradePrices().Cast<object>()));
            Put(p("upgradeBase"), L(Enumerable.Range(0, 8).Select(i => ND(gd.UpgradeBase(i)))));
            Put(p("shopSlots"), L(Enumerable.Range(0, 9).Select(i => (object)gd.ShopSlots(i))));
            Put(p("prepTime"), L(Enumerable.Range(0, 17).Select(i => ND(gd.PrepTime(i)))));
            Put(p("combatTimeLimitReal"), L(Enumerable.Range(0, 17).Select(i => (object)gd.CombatTimeLimitReal(i))));
            Put(p("combatTimeLimit"), L(Enumerable.Range(0, 17).Select(i => (object)gd.CombatTimeLimit(i))));
            Put(p("combatTimeScale"), D(gd.CombatTimeScale));
            Put(p("bossLevelTime"), L(Enumerable.Range(0, 17).Select(i => ND(gd.BossLevelTime(i)))));
            Put(p("enemyScale"), L(Enumerable.Range(0, 17).Select(i => (object)gd.EnemyScale(i))));
            Put(p("lpCapPerRound"), D(gd.LpCapPerRound));
            Put(p("timers"), L(timers.Select(k => (object)gd.Timer(k)).Concat(new object[] { gd.Timer("nope") })));
            Put(p("bossOvertime"), L(new object[]
            {
                gd.BossOvertimeAfterReal, gd.BossOvertimeDrainReal, gd.BossOvertimeAfter, gd.BossOvertimeDrain,
            }));
            Put(p("bossOvertimeDue"), L(new[] { 0.0, 150.0, 299.0, 300.0, 301.0, 302.0, 600.0 }.Select(g => (object)gd.BossOvertimeDue(g))));
            Put(p("dp"), gd.Dp);
            Put(p("unite"), gd.Unite);
            Put(p("hiddenCore"), gd.HiddenCore);
            Put(p("bandDraft"), gd.BandDraft);
            Put(p("bans"), L(bans.Select(d =>
            {
                gd.BansOf(d, out int core, out int addon);
                return (object)new Dictionary<string, object>(StringComparer.Ordinal) { ["core"] = (double)core, ["addon"] = (double)addon };
            })));
            Put(p("spRounds"), L(gd.SpRounds().Cast<object>()));
            Put(p("roundCfg"), L(new[] { 0, 1, 2, 3, 9, 14, 15 }.Select(x => (object)gd.RoundCfg(x))));
            Put(p("visibleChess"), L(gd.VisibleChess.Cast<object>()));
            Put(p("bondIds"), L(gd.BondIds.Cast<object>()));
            Put(p("shopItemsByTier"), LL(Enumerable.Range(1, 7).Select(t => gd.ShopItemsByTier(t).Cast<object>())));
            Put(p("bandIds"), L(gd.BandIds().Cast<object>()));
            Put(p("bandAllowed"), L(probeBands.Select(b => (object)gd.BandAllowed(b))));
            Put(p("startLp"), L(probeBands.Select(b => (object)(double)gd.StartLp(b))));
            Put(p("bandBondIds"), LL(probeBands.Select(b => gd.BandBondIds(b).Cast<object>())));
            Put(p("bossWeights"), L(new object[]
            {
                Pairs(gd.BossWeights(false)), Pairs(gd.BossWeights(true)),
            }));
            Put(p("bossPoolShare"), L(new double[] { 1, 2, 3, 4, 8 }.Select(n => (object)gd.BossPoolShare(n))));
            Put(p("bossPoolHp"), L(new double[] { 1, 2, 4, 8 }.Select(n => (object)gd.BossPoolHp(probeBosses[0], n))));

            Put(p("chess"), L(probeChess.Select(id => (object)new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = id,
                ["tier"] = (double)gd.TierOf(id),
                ["golden"] = gd.IsGolden(id),
                ["baseId"] = gd.BaseIdOf(id),
                ["goldenId"] = gd.GoldenIdOf(id),
                ["price"] = gd.ChessPrice(id),
                ["sell"] = gd.SellPrice(id),
                ["merge"] = (double)gd.MergeCount(id),
                ["poolCopies"] = (double)gd.PoolCopies(id),
            })));
            Put(p("items"), L(probeItems.Select(id => (object)new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = id,
                ["tier"] = (double)gd.TierOf(id),
                ["golden"] = gd.IsGolden(id),
                ["price"] = gd.ItemPrice(id),
                ["poolCopies"] = NI(gd.ItemPoolCopies(id)),
                ["unlimited"] = gd.IsUnlimitedGiftItem(id),
                ["key"] = gd.ItemKey(id),
            })));
            var placeable = new List<object>();
            foreach (var id in tokenChess) placeable.Add(TokenList(gd.PlaceableTokens(id)));
            if (tokenChess.Count > 0)
                placeable.Add(TokenList(gd.PlaceableTokens(tokenChess[0],
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["skillIndex"] = 2.0 })));
            placeable.Add(TokenList(gd.PlaceableTokens("chess_does_not_exist")));
            Put(p("placeableTokens"), placeable);
            Put(p("standIn"), L(probeChess.Select(id => (object)gd.StandIn(id))));
            Put(p("titles"), gd.Titles);
            Put(p("factions"), gd.Factions);
        }

        // 纯函数
        Put("bossPoolShareOf", L(new object[]
        {
            MatchFinalAssault.BossPoolShareOf(null, null, true, 4),
            MatchFinalAssault.BossPoolShareOf(KitShared.M("perPlayer", false, "coop", 2.0), null, false, 2),
            MatchFinalAssault.BossPoolShareOf(KitShared.M("perPlayer", false, "aliveScaling", true, "aliveFull", 4.0), null, false, 2),
            MatchFinalAssault.BossPoolShareOf(KitShared.M("coop", 1.5), KitShared.M("coop", 3.0, "solo", 0.5), false, 3),
            MatchFinalAssault.BossPoolShareOf(KitShared.M("solo", 0.25), null, true, 4),
            MatchFinalAssault.BossPoolShareOf(null, KitShared.M("perPlayer", true, "coop", 2.0, "aliveFull", 4.0), false, double.NaN),
        }));
        var gdItem = new MatchGameData(data, "mode_multi_hard");
        Put("itemKey", L(new[] { "x_a", "x_b", "x_c", "_a", "", null, null }.Select(x => (object)gdItem.ItemKey(x))));
        Put("defaults", MatchGameData.DEFAULTS);
        Put("combatTimeScale", D(MatchGameData.COMBAT_TIME_SCALE));

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchgamedata." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchgamedata." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchgamedata 对拍 " + n + " 项");
    }

    static object Pairs(List<KeyValuePair<string, object>> pairs)
        => pairs.Select(kv => (object)new List<object> { kv.Key, Json.Num(kv.Value) }).ToList();

    static object TokenList(List<Dictionary<string, object>> tokens)
        => tokens.Select(t => (object)new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["tokenId"] = KitShared.Get(t, "tokenId"),
            ["count"] = KitShared.Num(KitShared.Get(t, "count")),
        }).ToList();

    static string Cut(string s) => s.Length > 600 ? s.Substring(0, 600) + "…" : s;
}
