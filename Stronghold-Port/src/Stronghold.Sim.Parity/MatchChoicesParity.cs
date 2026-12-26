// Stronghold.Sim.Parity / MatchChoicesParity.cs
//
// server/match/choices.js 的抽卡生成对拍（真实 data/*.json + 三个 mode + 固定种子）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static void CompareMatchChoices(string path, string root)
    {
        var data = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var f in GAMEDATA_FILES)
            data[f] = Json.Parse(File.ReadAllText(Path.Combine(root, "reference", "app", "data", f + ".json")));

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var probesEl = r.GetProperty("probes");

        List<string> StrList(string name)
            => probesEl.GetProperty(name).EnumerateArray().Select(x => x.GetString()).ToList();
        List<int> IntList(string name)
            => probesEl.GetProperty(name).EnumerateArray().Select(x => x.GetInt32()).ToList();

        var modes = StrList("modes");
        var rounds = IntList("rounds");
        var seeds = IntList("seeds");
        string stageId = probesEl.GetProperty("stageId").GetString();
        string itemPrefix = probesEl.GetProperty("itemFilterPrefix").GetString();
        string bondPrefix = probesEl.GetProperty("bondFilterPrefix").GetString();

        bool ItemFilter(string id) => !id.StartsWith(itemPrefix, StringComparison.Ordinal);
        bool BondFilter(string id) => !id.StartsWith(bondPrefix, StringComparison.Ordinal);

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        void Put(string name, object value) => got[name] = value;

        static List<object> L(IEnumerable<object> xs) => xs.ToList();
        static object StrArr(IEnumerable<string> xs) => xs == null ? null : xs.Cast<object>().ToList();
        static object D(double v) => v;

        var gds = new Dictionary<string, MatchGameData>(StringComparer.Ordinal);
        foreach (var m in modes) gds[m] = new MatchGameData(data, m);
        var gd0 = gds[modes[0]];

        // ---- 文本 / 常量 ------------------------------------------------------------------------------------------
        Put("FAMILY_NAMES", MatchChoices.FAMILY_NAMES.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal));
        Put("MULTI_ROUND_BOUNTY_BATTLES", D(MatchChoices.MULTI_ROUND_BOUNTY_BATTLES));
        var allBounty = ((List<object>)KitShared.Get(KitShared.Get(KitShared.Get(data, "choices"), "cards"), "bounty"))
            .OfType<Dictionary<string, object>>().ToList();
        Put("isMultiRoundBounty", L(allBounty.Select(c => (object)MatchChoices.IsMultiRoundBounty(c))));
        Put("bountyBattles", L(allBounty.Select(c => (object)MatchChoices.BountyBattles(c))));
        var texts = new List<object>();
        foreach (var c in allBounty.Where(c => MatchChoices.IsMultiRoundBounty(c)).Take(4))
            texts.Add(MatchChoices.BountyText(KitShared.Get(c, "desc") as string ?? "", c));
        texts.Add(MatchChoices.BountyText("之后的<@ba.vdown>每场</>作战添加1只", KitShared.M("rounds", 99.0)));
        texts.Add(MatchChoices.BountyText("后续每场作战添加1只", KitShared.M("multiRound", true)));
        texts.Add(MatchChoices.BountyText("普通文本", KitShared.M("rounds", 1.0)));
        texts.Add(MatchChoices.BountyText(null, KitShared.M("rounds", 99.0)));
        texts.Add(MatchChoices.BountyText("", KitShared.M("rounds", 99.0)));
        Put("bountyText", texts);
        Put("bountyDraftKind", L(new[] { 1, 2, 3, 7, 8, 9, 10, 11, 14, 20 }
            .Select(x => (object)MatchChoices.BountyDraftKind(x))));
        Put("draftBounty", L(allBounty.Select(c => (object)L(new[] { "", "initial", "boss", "hunter" }
            .Select(k => (object)MatchChoices.DraftBounty(c, k.Length == 0 ? null : k))))));

        // ---- 战术卡的目标盟约 --------------------------------------------------------------------------------------
        var tactics = ((List<object>)KitShared.Get(KitShared.Get(KitShared.Get(data, "choices"), "cards"), "tactic"))
            .OfType<Dictionary<string, object>>().ToList();
        Put("cardTargetBonds", L(tactics.Select(c =>
        {
            var id = KitShared.Get(c, "effectId") as string;
            return (object)new List<object> { id, StrArr(MatchChoices.CardTargetBonds(gd0, id)) };
        })));
        Put("reinforcementBond", L(tactics.Select(c =>
        {
            var id = KitShared.Get(c, "effectId") as string;
            return (object)new List<object> { id, MatchChoices.ReinforcementBond(gd0, id) };
        })));

        // ---- 主抽签 ------------------------------------------------------------------------------------------------
        foreach (var modeId in modes)
        {
            var gd = gds[modeId];
            foreach (var round in rounds)
                foreach (var seed in seeds)
                {
                    string name = "draft." + modeId + "." + round + "." + seed;
                    var draft = MatchChoices.GenerateDraft(gd, Rng.Create(seed), round);
                    Put(name, draft);
                    if (draft != null)
                        Put("view." + name, L(((List<object>)KitShared.Get(draft, "cards"))
                            .Select(c => (object)MatchChoices.CardView((Dictionary<string, object>)c))));
                }
            Put("draft." + modeId + ".seed5",
                MatchChoices.GenerateDraft(gd, Rng.Create(5), 11));
            Put("draft." + modeId + ".filtered",
                MatchChoices.GenerateDraft(gd, Rng.Create(9), 1,
                    new ChoiceDraftOpts { itemAvailable = ItemFilter, stageId = stageId, bondAvailable = BondFilter }));
            Put("draft." + modeId + ".shopFiltered",
                MatchChoices.GenerateDraft(gd, Rng.Create(9), 11,
                    new ChoiceDraftOpts { itemAvailable = ItemFilter, stageId = stageId, bondAvailable = BondFilter }));
        }

        // ---- 三个家族的独立入口 ------------------------------------------------------------------------------------
        foreach (var round in new[] { 3, 9, 11, 1, 15 })
            foreach (var n in new[] { 3, 6, 8 })
                foreach (var seed in seeds)
                {
                    Put("shop." + round + "." + n + "." + seed,
                        MatchChoices.ShopDraftCards(gd0, Rng.Create(seed), n, round));
                    Put("shopFiltered." + round + "." + n + "." + seed,
                        MatchChoices.ShopDraftCards(gd0, Rng.Create(seed), n, round, ItemFilter));
                    Put("tactic." + round + "." + n + "." + seed,
                        MatchChoices.TacticDraftCards(gd0, Rng.Create(seed), n,
                            new ChoiceTacticOpts { round = round, stageId = stageId }));
                    Put("tacticBond." + round + "." + n + "." + seed,
                        MatchChoices.TacticDraftCards(gd0, Rng.Create(seed), n,
                            new ChoiceTacticOpts { round = round, stageId = stageId, bondAvailable = BondFilter }));
                }

        // ---- 重构决策：0.4 已随侦察模式整块删除 --------------------------------------------------------------

        int count = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchchoices." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchchoices." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchchoices 对拍 " + count + " 项");
    }
}
