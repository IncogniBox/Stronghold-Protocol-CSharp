// Stronghold.Sim.Parity / PluginSettingsParity.cs
//
// public/js/ui/pluginSettings.js 的纯助手对拍：settingsSelection / settingValue / validSetting。
// 脚本顺序与 tools/dump-pluginsettings.mjs 一致。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePluginSettings(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var ids = (List<object>)FromJson(spec.GetProperty("ids"));
            var plugins = (List<object>)FromJson(spec.GetProperty("plugins"));
            var changes = spec.GetProperty("changes").EnumerateArray()
                .Select(x => x.ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)FromJson(x)).ToList();
            var defs = spec.GetProperty("defs").EnumerateArray()
                .Select(x => (Dictionary<string, object>)FromJson(x)).ToList();
            var inputs = spec.GetProperty("inputs").EnumerateArray().Select(FromJson).ToList();
            var values = spec.GetProperty("values").EnumerateArray().Select(FromJson).ToList();

            var selection = new List<object>();
            foreach (var ch in changes) selection.AddRange(PluginSettings.SettingsSelection(ids, plugins, ch));

            var value = new List<object>();
            foreach (var def in defs) foreach (var i in inputs) value.Add(PluginSettings.SettingValue(def, i));

            var valid = new List<object>();
            foreach (var def in defs) foreach (var v in values) valid.Add((object)PluginSettings.ValidSetting(def, v));

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["selection"] = selection, ["value"] = value, ["valid"] = valid,
            };
            CheckStr("pluginsettings", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("plugin settings pure: " + n + " 项");
        return n;
    }
}
