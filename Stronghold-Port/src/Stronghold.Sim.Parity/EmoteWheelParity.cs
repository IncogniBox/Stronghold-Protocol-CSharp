// Stronghold.Sim.Parity / EmoteWheelParity.cs
//
// public/js/ui/emotes.js 的纯助手对拍：clampPage / swipeStep / wheelDelta / wheelStep / cooldownLeft / bubbleAge /
// themeIndex / lastThemeIndex 与常量。脚本顺序与 tools/dump-emotewheel.mjs 一致。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareEmoteWheel(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var themeIds = spec.GetProperty("themeIds").EnumerateArray().Select(x => (object)x.GetString()).ToList();
            int themeCount = themeIds.Count;

            var clamp = spec.GetProperty("clamp").EnumerateArray()
                .Select(v => (object)EmoteWheel.ClampPage(FromJson(v), themeCount)).ToList();
            var swipe = spec.GetProperty("swipes").EnumerateArray().Select(p =>
                (object)EmoteWheel.SwipeStep(FromJson(p[0]), p[1].ValueKind == JsonValueKind.Null
                    ? EmoteWheel.SWIPE_PX : p[1].GetDouble())).ToList();
            var delta = spec.GetProperty("deltas").EnumerateArray()
                .Select(e => (object)EmoteWheel.WheelDelta(e.ValueKind == JsonValueKind.Null ? null
                    : (Dictionary<string, object>)FromJson(e))).ToList();

            var gestures = new List<object>();
            foreach (var run in spec.GetProperty("gesturesRaw").EnumerateArray())
            {
                var acc = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["x"] = 0d, ["t"] = 0d, ["spent"] = false,
                };
                var steps = new List<object>();
                foreach (var ev in run.EnumerateArray())
                {
                    double step = EmoteWheel.WheelStep(acc, FromJson(ev[0]), FromJson(ev[1]));
                    steps.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["step"] = step, ["x"] = acc["x"], ["t"] = acc["t"], ["spent"] = acc["spent"],
                    });
                }
                gestures.Add(steps);
            }

            double coolDefault = spec.GetProperty("cooldownMs").GetDouble();
            var cool = spec.GetProperty("cools").EnumerateArray()
                .Select(p => (object)EmoteWheel.CooldownLeft(FromJson(p[0]), FromJson(p[1]), p[2].GetDouble())).ToList();
            var bubble = spec.GetProperty("bubbles").EnumerateArray()
                .Select(p => (object)EmoteWheel.BubbleAge(FromJson(p[0]), FromJson(p[1]), p[2].GetDouble())).ToList();
            var theme = spec.GetProperty("themes").EnumerateArray()
                .Select(v => (object)EmoteWheel.ThemeIndex(FromJson(v), themeIds)).ToList();
            var last = spec.GetProperty("lasts").EnumerateArray()
                .Select(v => (object)EmoteWheel.LastThemeIndex(FromJson(v), themeIds)).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["css"] = EmoteWheel.EMOTE_CSS_HREF,
                ["wheel"] = new List<object> { EmoteWheel.WHEEL_STEP_PX, EmoteWheel.WHEEL_GAP_MS },
                ["clamp"] = clamp, ["swipe"] = swipe, ["delta"] = delta, ["gestures"] = gestures,
                ["cool"] = cool, ["bubble"] = bubble, ["theme"] = theme, ["last"] = last,
            };
            CheckStr("emotewheel", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("emote wheel pure: " + n + " 项");
        return n;
    }
}
