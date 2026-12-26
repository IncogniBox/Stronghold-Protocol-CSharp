// Stronghold.Sim.Parity / ScreenAssistParity.cs
//
// 四个屏级小助手的纯逻辑对拍：奖励胶囊 / 折起商店立绘几何 / 剪贴板 / 回合美术门。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static double JsNumOrNaN(JsonElement e)
        => e.ValueKind == JsonValueKind.Number ? e.GetDouble() : double.NaN;

    static int CompareScreenAssist(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var minimized = new List<bool>();
            foreach (var m in spec.GetProperty("minimized").EnumerateArray()) minimized.Add(m.GetBoolean());
            var pills = new List<object>();
            foreach (var p in spec.GetProperty("privs").EnumerateArray())
            {
                object priv = FromJson(p);
                var row = new List<object>();
                foreach (bool mini in minimized) row.Add(RewardPill.Pill(priv, mini));
                pills.Add(row);
            }

            var widths = new List<double>();
            foreach (var w in spec.GetProperty("widths").EnumerateArray()) widths.Add(JsNumOrNaN(w));
            var heights = new List<double>();
            foreach (var h in spec.GetProperty("heights").EnumerateArray()) heights.Add(JsNumOrNaN(h));
            var dprs = new List<double>();
            foreach (var d in spec.GetProperty("dprs").EnumerateArray()) dprs.Add(JsNumOrNaN(d));
            var fits = new List<object>();
            foreach (double w in widths)
            {
                var row = new List<object>();
                foreach (double h in heights)
                {
                    var cell = new List<object>();
                    foreach (double d in dprs) cell.Add(ShopUpFigure.Fit(w, h, d));
                    row.Add(cell);
                }
                fits.Add(row);
            }

            var hosts = new List<object>();
            foreach (var h in spec.GetProperty("hosts").EnumerateArray())
                hosts.Add(ClipboardPlan.HostIsPrev(h[0].GetBoolean(), h[1].GetBoolean()));

            var selections = new List<object>();
            foreach (var s in spec.GetProperty("selections").EnumerateArray())
                selections.Add(ClipboardPlan.SelectionOk(s[0].GetBoolean(), s[1].GetDouble(), s[2].GetDouble(), s[3].GetDouble()));

            var gates = new List<object>();
            foreach (var ops in spec.GetProperty("gates").EnumerateArray())
            {
                var gate = new TurnArt.Gate();
                var steps = new List<object>();
                foreach (var op in ops.EnumerateArray())
                {
                    string name = op[0].GetString();
                    object ret = null;
                    if (name == "begin") ret = gate.Begin(op[1].GetBoolean(), op[2].GetInt32());
                    else if (name == "load") gate.OnLoad();
                    else gate.OnError();
                    steps.Add(KitShared.M("ret", ret, "state", gate.State, "left", gate.Left));
                }
                gates.Add(steps);
            }

            var consts = KitShared.M(
                "bannerMs", TurnArt.TURN_BANNER_MS,
                "popupMs", TurnArt.TURN_POPUP_MS,
                "bannerKeys", TurnArt.BANNER_KEYS.Cast<object>().ToList(),
                "popupKeys", TurnArt.POPUP_KEYS.Cast<object>().ToList());

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["pills"] = pills, ["fits"] = fits, ["style"] = ClipboardPlan.TEMP_STYLE,
                ["hosts"] = hosts, ["selections"] = selections, ["consts"] = consts, ["gates"] = gates,
            };
            CheckStr("screenassist", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("screenassist 对拍 " + n + " 项");
        return n;
    }
}
