// Stronghold.Sim.Parity / UiMiscParity.cs
//
// public/js/ui/screenFit.js + trophies.js + notices.js 的纯逻辑对拍：
// 异形屏适配偏移 / 滑杆换算、奖杯等级、公告与鸣谢的展示视图。脚本顺序与 tools/dump-ui-misc.mjs 一致。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiMisc(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var sanitize = spec.GetProperty("fits").EnumerateArray()
                .Select(v => (object)ScreenFit.SanitizeFit(FromJson(v))).ToList();
            var slider = spec.GetProperty("pxs").EnumerateArray()
                .Select(v => (object)ScreenFit.SliderOf(FromJson(v))).ToList();
            var px = spec.GetProperty("sliders").EnumerateArray()
                .Select(v => (object)ScreenFit.PxOf(FromJson(v))).ToList();

            var exitText = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in MatchChrome.EXIT_TEXT) exitText[kv.Key] = kv.Value;

            var away = spec.GetProperty("awayCases").EnumerateArray().Select(pair =>
                (object)MatchChrome.AwayEnds(
                    pair[0].ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)FromJson(pair[0]),
                    pair[1].ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)FromJson(pair[1]))).ToList();

            var boot = spec.GetProperty("bootN").EnumerateArray()
                .Select(n => (object)ProtocolBoot.BootLayout(FromJson(n))).ToList();

            var downed = spec.GetProperty("downedCases").EnumerateArray()
                .Select(o => (object)DownedPlate.DownedDue((Dictionary<string, object>)FromJson(o))).ToList();

            var seat = spec.GetProperty("seatCases").EnumerateArray().Select(pair =>
                (object)OfferOverlay.OfferSeat(
                    pair[0].ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)FromJson(pair[0]),
                    FromJson(pair[1]))).ToList();
            var pick = spec.GetProperty("pickCases").EnumerateArray().Select(p =>
                (object)OfferOverlay.OfferPickable((Dictionary<string, object>)FromJson(p[0]), FromJson(p[1]),
                    FromJson(p[2]), FromJson(p[3]))).ToList();
            var blocks = spec.GetProperty("blockCases").EnumerateArray()
                .Select(l => (object)OfferOverlay.OfferBlocksPrep(l.ValueKind == JsonValueKind.Null
                    ? null : (List<object>)FromJson(l))).ToList();
            var visible = spec.GetProperty("visibleCases").EnumerateArray().Select(v =>
                (object)OfferOverlay.OfferVisible(
                    v[0].ValueKind == JsonValueKind.Null ? null : (List<object>)FromJson(v[0]),
                    FromJson(v[1]),
                    v[2].ValueKind == JsonValueKind.Null ? null : (List<object>)FromJson(v[2]),
                    v[3].ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)FromJson(v[3]))).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["fitSides"] = ScreenFit.FIT_SIDES.Cast<object>().ToList(),
                ["fitConst"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["FIT_MIN"] = ScreenFit.FIT_MIN, ["FIT_MAX"] = ScreenFit.FIT_MAX,
                    ["MID"] = ScreenFit.MID, ["PX_PER_STEP"] = ScreenFit.PX_PER_STEP,
                },
                ["sanitize"] = sanitize, ["slider"] = slider, ["px"] = px,
                ["exitText"] = exitText, ["away"] = away,
                ["bootLeave"] = ProtocolBoot.BOOT_LEAVE_MS, ["boot"] = boot, ["downed"] = downed,
                ["offerSeat"] = seat, ["offerPickable"] = pick, ["offerBlocks"] = blocks, ["offerVisible"] = visible,
            };
            CheckStr("uimisc", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui misc pure: " + n + " 项");
        return n;
    }
}
