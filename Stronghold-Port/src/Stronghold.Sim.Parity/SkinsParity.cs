// Stronghold.Sim.Parity / SkinsParity.cs
//
// public/js/ui/skins.js（外观目录与选择）的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiSkins(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var m = FromJson(spec.GetProperty("m"));
            var mNoSkin = FromJson(spec.GetProperty("mNoSkin"));
            var models = spec.GetProperty("models").EnumerateArray().Select(FromJson).ToList();
            var stored = spec.GetProperty("stored").EnumerateArray().Select(FromJson).ToList();
            var chars = spec.GetProperty("chars").EnumerateArray()
                .Select(x => x.ValueKind == JsonValueKind.Null ? null : x.GetString()).ToList();

            var available = chars.Select(x => (object)Skins.AvailableSkins(m, x)).ToList();
            var availableNoSkin = chars.Take(2).Select(x => (object)Skins.AvailableSkins(mNoSkin, x)).ToList();
            var any = new List<object>
            {
                Skins.HasAnySkinChoices(m), Skins.HasAnySkinChoices(mNoSkin),
                Skins.HasAnySkinChoices(new Dictionary<string, object>(StringComparer.Ordinal)), Skins.HasAnySkinChoices(null),
            };
            var has = new List<object>();
            foreach (var x in new[] { "c1", "c2", "c3", "c4", null })
                has.Add(Skins.HasSkinChoices(m, x));
            var chosen = new List<object>
            {
                Skins.ChosenSkin(m, "c1", new Dictionary<string, object>(StringComparer.Ordinal) { ["c1"] = "sk_full" }),
                Skins.ChosenSkin(m, "c1", new Dictionary<string, object>(StringComparer.Ordinal) { ["c1"] = "sk_art" }),
                Skins.ChosenSkin(m, "c1", new Dictionary<string, object>(StringComparer.Ordinal) { ["c1"] = "nope" }),
                Skins.ChosenSkin(m, "c1", null),
                Skins.ChosenSkin(m, "c2", new Dictionary<string, object>(StringComparer.Ordinal) { ["c2"] = "x" }),
                Skins.ChosenSkin(m, null, new Dictionary<string, object>(StringComparer.Ordinal) { ["c1"] = "sk_full" }),
                Skins.ChosenSkin(m, "c1", new Dictionary<string, object>(StringComparer.Ordinal) { ["c1"] = 5.0 }),
                Skins.ChosenSkin(m, "c1", new Dictionary<string, object>(StringComparer.Ordinal) { ["c1"] = "sk_model" }),
            };

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["pref"] = Skins.SKINS_PREF, ["key"] = Skins.SKINS_KEY, ["syncKey"] = Skins.SKINS_SYNC_KEY,
                ["limits"] = Skins.SKIN_LIMITS,
                ["skinHasModel"] = models.Select(x => (object)Skins.SkinHasModel(x)).ToList(),
                ["parseStored"] = stored.Select(x => (object)Skins.ParseStoredSkins(x)).ToList(),
                ["available"] = available,
                ["availableNoSkin"] = availableNoSkin,
                ["availableNull"] = Skins.AvailableSkins(null, "c1"),
                ["availableNoChars"] = Skins.AvailableSkins(new Dictionary<string, object>(StringComparer.Ordinal), "c1"),
                ["any"] = any, ["has"] = has, ["chosen"] = chosen,
            };
            CheckStr("uiskins", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui skins pure: " + n + " 项");
        return n;
    }
}
