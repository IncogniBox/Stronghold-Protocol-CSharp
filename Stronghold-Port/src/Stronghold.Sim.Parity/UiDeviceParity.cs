// Stronghold.Sim.Parity / UiDeviceParity.cs
//
// public/js/ui/device.js 的纯部分对拍：LONG_PRESS_MS / screenLandscape / detectFeatures / featureClasses /
// reducedMotion。脚本顺序与 tools/dump-ui-device.mjs 一致；窗口面从 spec 组装。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiDevice(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var wins = spec.GetProperty("wins").EnumerateArray().Select(w =>
            {
                var mq = w.TryGetProperty("mq", out var q) && q.ValueKind == JsonValueKind.Object
                    ? (Dictionary<string, object>)FromJson(q) : new Dictionary<string, object>();
                var win = new DeviceWindow
                {
                    matchMedia = query => Json.Truthy(mq.TryGetValue(query, out var v) ? v : null),
                    maxTouchPoints = w.TryGetProperty("touchPoints", out var tp) ? TestDock.JsNumber(FromJson(tp)) : double.NaN,
                    hasTouchStart = w.TryGetProperty("touchStart", out _),
                    fullscreenEnabled = !w.TryGetProperty("noDocument", out _)
                        && (!w.TryGetProperty("fsEnabled", out var fe) || fe.ValueKind != JsonValueKind.False),
                    hasRequestFullscreen = !w.TryGetProperty("noDocument", out _) && !w.TryGetProperty("noFsApi", out _),
                    supportsImportMap = w.TryGetProperty("importMaps", out _),
                    navigatorStandalone = w.TryGetProperty("standalone", out var sa) && sa.ValueKind == JsonValueKind.True,
                    hasBroadcastChannel = w.TryGetProperty("broadcast", out _),
                    hasPointerEvent = w.TryGetProperty("pointer", out _),
                    hasGestureEvent = w.TryGetProperty("gesture", out _),
                    hasVisualViewport = w.TryGetProperty("visualViewport", out _),
                };
                if (w.TryGetProperty("orientationType", out var ot) && ot.ValueKind == JsonValueKind.String)
                    win.screenOrientationType = ot.GetString();
                if (w.TryGetProperty("orientation", out var ori)) win.orientation = FromJson(ori);
                return win;
            }).ToList();

            var landscape = wins.Select(w => (object)UiDevice.ScreenLandscape(w)).ToList();
            var reduced = wins.Select(w => (object)UiDevice.ReducedMotion(w)).ToList();
            var features = wins.Select(w => (object)UiDevice.DetectFeatures(w)).ToList();
            var classes = spec.GetProperty("features").EnumerateArray().Select(f =>
                (object)UiDevice.FeatureClasses(f.ValueKind == JsonValueKind.Null ? null
                    : (Dictionary<string, object>)FromJson(f))).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["longPress"] = UiDevice.LONG_PRESS_MS, ["landscape"] = landscape, ["reduced"] = reduced,
                ["features"] = features, ["classes"] = classes,
            };
            CheckStr("uidevice", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui device pure: " + n + " 项");
        return n;
    }
}
