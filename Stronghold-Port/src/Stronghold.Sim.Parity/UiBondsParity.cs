// Stronghold.Sim.Parity / UiBondsParity.cs
//
// public/js/ui/gameLogic/bonds.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiBonds(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var bonds = (List<object>)FromJson(spec.GetProperty("bonds"));
            var chess = (Dictionary<string, object>)FromJson(spec.GetProperty("chess"));
            var items = (Dictionary<string, object>)FromJson(spec.GetProperty("items"));
            var priv = (Dictionary<string, object>)FromJson(spec.GetProperty("priv"));

            Dictionary<string, object> GetChess(string id) => id != null && chess.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;
            Dictionary<string, object> GetItem(string id) => id != null && items.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;
            var bondById = bonds.Cast<Dictionary<string, object>>()
                .Where(b => b["bondId"] is string).ToDictionary(b => (string)b["bondId"], b => b, StringComparer.Ordinal);

            var sortIds = UiBonds.SortBonds(FromJson(spec.GetProperty("sort")) as List<object>,
                id => id != null && bondById.TryGetValue(id, out var v) ? v : null)
                .Select(b => ((Dictionary<string, object>)b)["bondId"]).ToList();

            var tiers = spec.GetProperty("tiers").EnumerateArray()
                .Select(t => (object)UiBonds.BondTier(FromJson(t[0]),
                    t[1].ValueKind == JsonValueKind.Null ? null : FromJson(t[1]) as List<object>, FromJson(t[2])))
                .ToList();
            var next = spec.GetProperty("next").EnumerateArray()
                .Select(t => UiBonds.NextThreshold(FromJson(t[0]),
                    t[1].ValueKind == JsonValueKind.Null ? null : FromJson(t[1]) as List<object>))
                .ToList();

            var grantedDefault = UiBonds.GrantedBonds(new List<object> { "morph", "giver", "other" }, GetItem).Cast<object>().ToList();
            var grantedPlus = UiBonds.GrantedBonds(new List<object> { "morph", "giver", "giver2" }, GetItem, "plus").Cast<object>().ToList();
            var grantedNull = UiBonds.GrantedBonds(null, GetItem).Cast<object>().ToList();

            var piece = new List<object>
            {
                UiBonds.PieceBondIds(chess["a1"] as Dictionary<string, object>, new List<object>(), GetItem).Cast<object>().ToList(),
                UiBonds.PieceBondIds(chess["g1"] as Dictionary<string, object>, new List<object> { "morph", "giver" }, GetItem).Cast<object>().ToList(),
                UiBonds.PieceBondIds(chess["g1"] as Dictionary<string, object>, new List<object> { "morph", "giver" }, GetItem, "plus").Cast<object>().ToList(),
                UiBonds.PieceBondIds(chess["a1"] as Dictionary<string, object>, new List<object>(), GetItem, "plus").Cast<object>().ToList(),
            };

            var removedCases = new List<object> { new List<object>(), new List<object>() };

            var offSet = new BondStrSet();
            offSet.Add("b3");
            var pairings = UiBonds.MorphPairings(items.Values.Cast<object>().ToList(), bonds,
                offSet, new List<object> { "morph", "giver" });
            var pairingsBare = UiBonds.MorphPairings(null, null);

            var harmony = new List<object>
            {
                UiBonds.HarmonyMembers(priv, GetChess),
                UiBonds.HarmonyMembers(null, GetChess),
            };

            var banned = new BondStrSet();
            banned.Add("h1");
            var members = UiBonds.BondMembers(bonds[0] as Dictionary<string, object>, priv, banned, GetChess, GetItem);
            var membersEmpty = UiBonds.BondMembers(bonds[1] as Dictionary<string, object>, priv, new List<object>(), GetChess, GetItem);
            var head = new List<object>
            {
                UiBonds.MemberHeadCount(UiBonds.BondMembers(bonds[0] as Dictionary<string, object>, priv, null, GetChess, GetItem)),
                UiBonds.MemberHeadCount(UiBonds.BondMembers(bonds[0] as Dictionary<string, object>, priv, null, GetChess, GetItem), true),
                UiBonds.MemberHeadCount(null, true),
            };
            var bannedPer = UiBonds.BannedPerBond(bonds, new List<object> { "a1", "h1" })
                .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList();

            var disabled = new List<object>();
            var d1 = UiBonds.DisabledBondSets(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["removedBonds"] = new List<object> { "b2" },
                ["drawnDisabledBonds"] = new List<object> { "b1", "b2", "b9" },
            }, new List<object> { "b3" });
            disabled.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["drawn"] = d1.Drawn.Items.Cast<object>().ToList(), ["off"] = d1.Off.Items.Cast<object>().ToList(),
            });
            var d2 = UiBonds.DisabledBondSets(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["disabledBonds"] = new List<object> { "b1" },
            });
            disabled.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["drawn"] = d2.Drawn.Items.Cast<object>().ToList(), ["off"] = d2.Off.Items.Cast<object>().ToList(),
            });
            var d3 = UiBonds.DisabledBondSets(null);
            disabled.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["drawn"] = d3.Drawn.Items.Cast<object>().ToList(), ["off"] = d3.Off.Items.Cast<object>().ToList(),
            });

            var tips = new List<object>
            {
                UiBonds.BriefingBondTip("甲", "off", 0), UiBonds.BriefingBondTip("甲", "drawn", 0),
                UiBonds.BriefingBondTip("甲", "drawn", 2), UiBonds.BriefingBondTip("甲", null, 1),
                UiBonds.BriefingBondTip("甲", null, 0),
                UiBonds.BriefingBondTip("甲", "off", 0, true), UiBonds.BriefingBondTip("甲", "drawn", 2, true),
            };
            var modeOff = UiBonds.ModeOffBonds(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["inactiveBondIds"] = new List<object> { "b1", "b2", 5.0, "" },
            }).Items.Cast<object>().ToList();
            var bandSet = new BondStrSet();
            bandSet.Add("b1");
            bandSet.Add("b3");
            var bandOff = new List<object>
            {
                UiBonds.BandOffBonds(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["bondIds"] = new List<object> { "b1", "b2", "b3" },
                }, bandSet),
                UiBonds.BandOffBonds(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["bondIds"] = new List<object> { "b1" },
                }, new BondStrSet()),
            };
            var bandLine = new List<object>
            {
                UiBonds.BandOffLine(new List<object> { "一", "二" }), UiBonds.BandOffLine(new List<object> { "" }),
                UiBonds.BandOffLine(null),
            };

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["sort"] = sortIds, ["tiers"] = tiers, ["next"] = next,
                ["grantedDefault"] = grantedDefault, ["grantedPlus"] = grantedPlus, ["grantedNull"] = grantedNull,
                ["piece"] = piece, ["removed"] = removedCases, ["pairings"] = pairings, ["pairingsBare"] = pairingsBare,
                ["harmony"] = harmony, ["members"] = members, ["membersEmpty"] = membersEmpty, ["head"] = head,
                ["bannedPer"] = bannedPer, ["disabled"] = disabled, ["tips"] = tips,
                ["modeOff"] = modeOff, ["bandOff"] = bandOff, ["bandLine"] = bandLine,
            };
            CheckStr("uibonds", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui bonds pure: " + n + " 项");
        return n;
    }
}
