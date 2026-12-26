// Stronghold.Sim.Parity / UiPluginsParity.cs
//
// public/js/ui/uiPlugins.js（界面插件目录 / 开关 / 推荐）的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiPlugins(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var plugins = spec.GetProperty("plugins").EnumerateArray().Select(FromJson).ToList();

            var entries = plugins.Select(p => (object)UiPlugins.UiPluginEntries(p)
                .Select(x => KitShared.Get(x as Dictionary<string, object>, "id")).ToList()).ToList();

            var set = new List<object>();
            foreach (var sc in spec.GetProperty("setCases").EnumerateArray())
            {
                var res = UiPlugins.SetUiPlugin(FromJson(sc[0]), sc[1].GetString(), sc[2].GetBoolean());
                set.Add(KitShared.M("r", res["result"], "ids", res["ids"]));
            }
            var recommend = new List<object>();
            foreach (var sc in spec.GetProperty("recCases").EnumerateArray())
            {
                var res = UiPlugins.ToggleRecommend(FromJson(sc[0]), sc[1].GetString(), sc[2].GetBoolean());
                recommend.Add(KitShared.M("r", res["result"], "ids", res["ids"]));
            }
            var server = spec.GetProperty("rooms").EnumerateArray()
                .Select(r => (object)UiPlugins.ServerRecommend(FromJson(r))).ToList();
            var visible = new List<object>();
            foreach (var v in spec.GetProperty("visible").EnumerateArray())
                visible.Add(UiPlugins.VisibleRecommend(FromJson(v[0]), v[1].GetBoolean(), FromJson(v[2])));

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["pref"] = UiPlugins.UI_PREF, ["recommendPref"] = UiPlugins.UI_RECOMMEND_PREF,
                ["errors"] = UiPlugins.UI_ERRORS, ["maxPlugins"] = UiPlugins.MAX_PLUGINS,
                ["entries"] = entries, ["set"] = set, ["recommend"] = recommend,
                ["server"] = server, ["visible"] = visible,
            };
            CheckStr("uiuiplugins", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui uiplugins pure: " + n + " 项");
        return n;
    }
}
