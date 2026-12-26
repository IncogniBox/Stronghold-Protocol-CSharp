// Stronghold.Sim.Parity / PanelDeclsParity.cs
//
// ui/extensions.js 的声明与门禁纯层对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePanelDecls(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var constants = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["MOD_PANEL_SLOTS"] = UiPanelDecls.MOD_PANEL_SLOTS,
                ["MOD_PANEL_REPEATABLE"] = UiPanelDecls.MOD_PANEL_REPEATABLE,
                ["MOD_SCREEN_ROUTES"] = UiPanelDecls.MOD_SCREEN_ROUTES,
                ["MOD_PANEL_PREFIX"] = UiPanelDecls.MOD_PANEL_PREFIX,
                ["MOD_PANEL_REQUIRES"] = UiPanelDecls.MOD_PANEL_REQUIRES,
                ["MOD_PANEL_CREATED"] = UiPanelDecls.MOD_PANEL_CREATED,
                ["PREFS_MAX_KEY"] = (double)UiPanelDecls.PREFS_MAX_KEY,
                ["PREFS_MAX_VALUE"] = (double)UiPanelDecls.PREFS_MAX_VALUE,
                ["PANEL_SEND_TYPES"] = UiPanelDecls.PANEL_SEND_TYPES,
                ["SLOT_KEY_ATTR"] = UiPanelDecls.SLOT_KEY_ATTR,
                ["CLIENT_CODES"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["CLIENT_SESSION_BAD_NAME"] = UiPanelDecls.CLIENT_SESSION_BAD_NAME,
                    ["CLIENT_SESSION_NAME_UNAVAILABLE"] = UiPanelDecls.CLIENT_SESSION_NAME_UNAVAILABLE,
                    ["CLIENT_CLOUD_UNAVAILABLE"] = UiPanelDecls.CLIENT_CLOUD_UNAVAILABLE,
                    ["CLIENT_SESSION_BAD_AVATAR"] = UiPanelDecls.CLIENT_SESSION_BAD_AVATAR,
                    ["CLIENT_SESSION_AVATAR_UNAVAILABLE"] = UiPanelDecls.CLIENT_SESSION_AVATAR_UNAVAILABLE,
                },
            };

            var selectors = new List<object>();
            foreach (var s in spec.GetProperty("selectors").EnumerateArray()) selectors.Add(UiPanelDecls.SlotSelector(s.GetString()));

            var hostKeys = new List<object>();
            foreach (var h in spec.GetProperty("hostKeys").EnumerateArray())
                hostKeys.Add(h.ValueKind == JsonValueKind.Null
                    ? null
                    : UiPanelDecls.HostKeyOf(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        [UiPanelDecls.SLOT_KEY_ATTR] = FromJson(h),
                    }));

            var reqs = new List<object>();
            foreach (var r in spec.GetProperty("capRequires").EnumerateArray()) reqs.Add(FromJson(r));
            var envs = new List<object>();
            foreach (var e in spec.GetProperty("capEnvs").EnumerateArray()) envs.Add(FromJson(e));

            var capabilities = new List<object>();
            foreach (var r in reqs)
            {
                var row = new List<object>();
                foreach (var e in envs) row.Add(UiPanelDecls.CapabilityIssues(r, e as Dictionary<string, object>));
                capabilities.Add(row);
            }

            var gateStates = new List<object>();
            foreach (var s in spec.GetProperty("gateStates").EnumerateArray()) gateStates.Add(FromJson(s));
            var gatePaths = new List<object>();
            foreach (var p in spec.GetProperty("gatePaths").EnumerateArray()) gatePaths.Add(FromJson(p));

            var gates = new List<object>();
            foreach (var s in gateStates)
            {
                var row = new List<object>();
                foreach (var p in gatePaths) row.Add(UiPanelDecls.ReadGate(s, p));
                gates.Add(row);
            }

            var snaps = new List<object>();
            var snapInputs = new List<object>();
            foreach (var s in spec.GetProperty("snapshots").EnumerateArray())
            {
                var v = FromJson(s);
                snapInputs.Add(v);
                snaps.Add(UiPanelDecls.ScreenSnapshot(v));
            }

            var readonlyOut = new List<object>();
            readonlyOut.Add(UiPanelDecls.ReadonlySnapshot(snapInputs[0]));
            readonlyOut.Add(UiPanelDecls.ReadonlySnapshot(snapInputs[1]));

            var avatars = new List<object>();
            foreach (var a in spec.GetProperty("avatars").EnumerateArray()) avatars.Add(UiPanelDecls.SanitizeModAvatar(FromJson(a)));

            var names = new List<object>();
            foreach (var v in spec.GetProperty("names").EnumerateArray()) names.Add(UiPanelDecls.SanitizeModName(FromJson(v)));

            var panels = new List<Dictionary<string, object>>();
            foreach (var p in spec.GetProperty("panels").EnumerateArray()) panels.Add(FromJson(p) as Dictionary<string, object>);
            var sorted = new List<Dictionary<string, object>>(panels);
            Comparison<Dictionary<string, object>> cmp = (a, b) => UiPanelDecls.ComparePanels(a, b);
            sorted.Sort(cmp);
            var order = new List<object>();
            foreach (var p in sorted) order.Add(p["id"]);
            var orderPairs = new List<object>
            {
                (double)UiPanelDecls.ComparePanels(panels[0], panels[1]),
                (double)UiPanelDecls.ComparePanels(panels[0], panels[2]),
                (double)UiPanelDecls.ComparePanels(panels[1], panels[4]),
            };

            var panelIds = new List<object>();
            foreach (var v in spec.GetProperty("panelIds").EnumerateArray()) panelIds.Add(UiPanelDecls.IsPanelId(FromJson(v)));

            var themeVars = new List<object>();
            foreach (var v in spec.GetProperty("themeVars").EnumerateArray()) themeVars.Add(UiPanelDecls.THEME_VAR_RE.IsMatch(v.GetString()));
            var voiceIds = new List<object>();
            foreach (var v in spec.GetProperty("voiceIds").EnumerateArray()) voiceIds.Add(UiPanelDecls.VOICE_CHAR_ID_RE.IsMatch(v.GetString()));

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["constants"] = constants, ["selectors"] = selectors, ["hostKeys"] = hostKeys,
                ["capabilities"] = capabilities, ["gates"] = gates, ["snapshots"] = snaps, ["readonly"] = readonlyOut,
                ["avatars"] = avatars, ["names"] = names, ["order"] = order, ["orderPairs"] = orderPairs,
                ["panelIds"] = panelIds, ["themeVars"] = themeVars, ["voiceIds"] = voiceIds,
            };
            CheckStr("paneldecls", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("paneldecls 对拍 " + n + " 项");
        return n;
    }
}
