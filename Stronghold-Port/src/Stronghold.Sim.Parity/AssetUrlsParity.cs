// Stronghold.Sim.Parity / AssetUrlsParity.cs
//
// public/js/ui/assetUrls.js（资产清单 → URL）的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiAssetUrls(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var m = FromJson(spec.GetProperty("m"));
            var local = FromJson(spec.GetProperty("local"));
            var chessAvatar = spec.GetProperty("chessAvatar").EnumerateArray().Select(FromJson).ToList();
            var chessPortrait = spec.GetProperty("chessPortrait").EnumerateArray().Select(FromJson).ToList();
            var skillChess = spec.GetProperty("skillChess").EnumerateArray().Select(FromJson).ToList();
            var skillRec = spec.GetProperty("skillRec").EnumerateArray().Select(FromJson).ToList();

            Dictionary<string, object> O(object v) => v as Dictionary<string, object>;

            var ui = new List<object>
            {
                AssetUrls.UiUrl(m, "skillIcon/empty"), AssetUrls.UiUrl(m, "nope"), AssetUrls.UiUrl(m, "blank"),
                AssetUrls.UiUrl(m, "num"), AssetUrls.UiUrl(null, "skillIcon/empty"), AssetUrls.UiUrl(new Dictionary<string, object>(), "skillIcon/empty"),
            };
            var avatar = chessAvatar.Select(x => (object)AssetUrls.ChessAvatarUrl(m, O(x))).ToList();
            avatar.Add(AssetUrls.ChessAvatarUrl(null, O(chessAvatar[2])));
            var portrait = chessPortrait.Select(x => (object)AssetUrls.ChessPortraitUrl(m, O(x))).ToList();
            portrait.Add(AssetUrls.ChessPortraitUrl(null, O(chessPortrait[2])));
            var skillIcon = skillChess.Select(x => (object)AssetUrls.SkillIconUrl(m, O(x))).ToList();
            skillIcon.Add(AssetUrls.SkillIconUrl(null, O(skillChess[2])));
            var skillRecordIcon = skillRec.Select(x => (object)AssetUrls.SkillRecordIconUrl(m, O(x))).ToList();
            skillRecordIcon.AddRange(skillRec.Select(x => (object)AssetUrls.SkillRecordIconUrl(m, O(x), false)));

            var prof = new List<object>();
            foreach (var p in new object[] { "PIONEER", "pioneer", "SNIPER", "SPECIAL", "nope", "", null })
                prof.Add(AssetUrls.ProfIconUrl(m, p));

            var subProf = new List<object>();
            foreach (var ch in new object[]
            {
                new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["assets"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["subProfIcon"] = "sub_vanguard_icon" },
                },
                new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["assets"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["subProfIcon"] = "sub_vanguard" },
                },
                new Dictionary<string, object>(StringComparer.Ordinal) { ["subProfessionId"] = "vanguard" },
                new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["assets"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["subProfIcon"] = "sub_blank_icon" },
                },
                new Dictionary<string, object>(StringComparer.Ordinal) { ["subProfessionId"] = "zzz" },
                new Dictionary<string, object>(StringComparer.Ordinal),
                null,
            })
                subProf.Add(AssetUrls.SubProfIconUrl(m, O(ch)));

            var bond = new List<object> { AssetUrls.BondIconUrl(m, "bond1"), AssetUrls.BondIconUrl(m, "bond2"),
                AssetUrls.BondIconUrl(m, "zzz"), AssetUrls.BondIconUrl(m, null), AssetUrls.BondIconUrl(m, "") };
            var band = new List<object> { AssetUrls.BandIconUrl(m, "band1"), AssetUrls.BandIconUrl(m, "zzz"), AssetUrls.BandIconUrl(m, null) };
            var item = new List<object>
            {
                AssetUrls.ItemIconUrl(m, "item1"), AssetUrls.ItemIconUrl(m, "trap1"), AssetUrls.ItemIconUrl(m, "zzz"),
                AssetUrls.ItemIconUrl(m, new Dictionary<string, object>(StringComparer.Ordinal) { ["iconId"] = "item1" }),
                AssetUrls.ItemIconUrl(m, new Dictionary<string, object>(StringComparer.Ordinal) { ["trapId"] = "trap1" }),
                AssetUrls.ItemIconUrl(m, new Dictionary<string, object>(StringComparer.Ordinal) { ["iconId"] = "zzz", ["trapId"] = "trap1" }),
                AssetUrls.ItemIconUrl(m, new Dictionary<string, object>(StringComparer.Ordinal) { ["iconId"] = "blank", ["trapId"] = "trap1" }),
                AssetUrls.ItemIconUrl(m, new Dictionary<string, object>(StringComparer.Ordinal)), AssetUrls.ItemIconUrl(m, null),
            };
            var enemy = new List<object>();
            foreach (var k in new string[] { "e1", "e2", "e3", "e4_2", "e1_2", "e9_2", null, "" })
                enemy.Add(AssetUrls.EnemyIconUrl(m, k));
            var token = new List<object>();
            foreach (var k in new string[] { "tok1", "tok2", "tok3", "tok4", "char_a", null })
                token.Add(AssetUrls.TokenAvatarUrl(m, k));
            var faction = new List<object> { AssetUrls.FactionIconUrl(m, "boss"), AssetUrls.FactionIconUrl(m, "nope"),
                AssetUrls.FactionIconUrl(m, null) };
            var title = new List<object> { AssetUrls.TitleIconUrl(m, "t1"), AssetUrls.TitleIconUrl(m, "nope"),
                AssetUrls.TitleIconUrl(m, null) };
            var module = new List<object>();
            foreach (var k in new string[] { "MAR-X", "mar-x", "PRI-X", "pri-x", "ISW-α", "isw-α", "bad", "blank", "NOPE", "  MAR-X  ", null })
                module.Add(AssetUrls.ModuleTypeIconUrl(local, k));
            module.Add(AssetUrls.ModuleTypeIconUrl(null, "MAR-X"));
            var effect = new List<object>();
            foreach (var e in new object[]
            {
                Kv("iconKind", "band", "iconId", "band1"), Kv("iconKind", "band", "iconId", "icon_1"),
                Kv("iconKind", "item", "iconId", "item1"), Kv("iconKind", "garrison"),
                Kv("iconKind", "garrison", "iconId", "g1"), Kv("iconKind", "team"),
                Kv("iconKind", "team", "iconId", "icon_x"), Kv("iconKind", "team", "iconId", "zzz"),
                Kv("iconKind", "choice"), Kv("iconKind", "choice", "iconId", "b1"),
                new Dictionary<string, object>(StringComparer.Ordinal), Kv("iconKind", "x", "iconId", "b1"), null,
            })
                effect.Add(AssetUrls.EffectIconUrl(m, O(e)));

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ui"] = ui, ["chessAvatar"] = avatar, ["chessPortrait"] = portrait, ["skillIcon"] = skillIcon,
                ["skillRecordIcon"] = skillRecordIcon, ["prof"] = prof, ["subProf"] = subProf, ["bond"] = bond,
                ["band"] = band, ["item"] = item, ["enemy"] = enemy, ["token"] = token, ["faction"] = faction,
                ["title"] = title, ["module"] = module, ["effect"] = effect,
            };
            CheckStr("uiasseturls", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui asseturls pure: " + n + " 项");
        return n;
    }

    static Dictionary<string, object> Kv(params object[] kv) => KitShared.M(kv);
}

