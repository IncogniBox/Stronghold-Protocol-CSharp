// Stronghold.Sim.Parity / SettingsWriteParity.cs
//
// ui/settings.js 的写入口对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareSettingsWrite(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var texts = new List<object>();
            foreach (var t in spec.GetProperty("texts").EnumerateArray()) texts.Add(UiSettings.ApplyTextSizeValue(FromJson(t)));

            var currents = new List<Dictionary<string, object>>();
            foreach (var cur in spec.GetProperty("currents").EnumerateArray()) currents.Add(FromJson(cur) as Dictionary<string, object>);
            var patches = new List<Dictionary<string, object>>();
            foreach (var p in spec.GetProperty("patches").EnumerateArray()) patches.Add(FromJson(p) as Dictionary<string, object>);

            var updates = new List<object>();
            foreach (var cur in currents)
            {
                var row = new List<object>();
                foreach (var patch in patches) row.Add(UiSettings.UpdateSettings(cur, patch));
                updates.Add(row);
            }

            var voiceCurrents = new List<Dictionary<string, object>>();
            foreach (var cur in spec.GetProperty("voiceCurrents").EnumerateArray())
                voiceCurrents.Add(FromJson(cur) as Dictionary<string, object>);
            var chars = new List<object>();
            foreach (var ch in spec.GetProperty("chars").EnumerateArray()) chars.Add(FromJson(ch));
            var langs = new List<object>();
            foreach (var l in spec.GetProperty("langs").EnumerateArray()) langs.Add(FromJson(l));

            var voices = new List<object>();
            foreach (var cur in voiceCurrents)
            {
                var row = new List<object>();
                foreach (var ch in chars)
                {
                    var cell = new List<object>();
                    foreach (var lang in langs) cell.Add(UiSettings.SetVoiceLangByChar(cur, ch, lang));
                    row.Add(cell);
                }
                voices.Add(row);
            }

            var keymaps = new List<Dictionary<string, object>>();
            foreach (var s in spec.GetProperty("keymaps").EnumerateArray()) keymaps.Add(FromJson(s) as Dictionary<string, object>);
            var actions = new List<string>();
            foreach (var a in spec.GetProperty("actions").EnumerateArray()) actions.Add(a.GetString());
            var hotkeys = new List<object>();
            foreach (var s in keymaps)
            {
                var row = new List<object>();
                foreach (var a in actions) row.Add(UiSettings.HotkeyLabelOf(s, a));
                hotkeys.Add(row);
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["textSizes"] = texts, ["updates"] = updates, ["voices"] = voices, ["hotkeys"] = hotkeys,
            };
            CheckStr("settingswrite", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("settingswrite 对拍 " + n + " 项");
        return n;
    }
}
