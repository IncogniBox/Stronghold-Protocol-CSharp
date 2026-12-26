// Stronghold.Sim.Parity / HudLogicParity.cs
//
// public/js/ui/hud.js 的纯助手对拍：capsuleFxKind / missTip / pendingLoss / ownLeaks / uniteRemaining / liveLp /
// pendingTip / tempInfo / tempReadyReason / TEMP_RULE。脚本顺序与 tools/dump-hudlogic.mjs 一致。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareHudLogic(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var phases = spec.GetProperty("phases").EnumerateArray()
                .Select(p => p.ValueKind == JsonValueKind.Null ? null : p.GetString()).ToList();
            var prevs = spec.GetProperty("prevs").EnumerateArray()
                .Select(p => p.ValueKind == JsonValueKind.Null ? null : p.GetString()).ToList();
            var capsule = new List<object>();
            foreach (var p in phases) foreach (var prev in prevs) capsule.Add(HudLogic.CapsuleFxKind(p, prev));

            var miss = spec.GetProperty("misses").EnumerateArray().Select(m =>
                (object)HudLogic.MissTip(FromJson(m[0]),
                    m.GetArrayLength() > 1 && m[1].ValueKind != JsonValueKind.Null ? m[1].GetString() : null)).ToList();
            var loss = spec.GetProperty("loss").EnumerateArray().Select(l =>
                (object)HudLogic.PendingLoss(FromJson(l[0]),
                    l.GetArrayLength() > 1 ? FromJson(l[1]) : null)).ToList();
            var own = spec.GetProperty("leaks").EnumerateArray()
                .Select(p => (object)HudLogic.OwnLeaks(FromJson(p[0]), FromJson(p[1]))).ToList();
            var unite = spec.GetProperty("unite").EnumerateArray()
                .Select(p => (object)HudLogic.UniteRemaining(FromJson(p[0]), FromJson(p[1]))).ToList();

            var bases = spec.GetProperty("bases").EnumerateArray()
                .Select(b => b.ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)FromJson(b)).ToList();
            var states = spec.GetProperty("states").EnumerateArray()
                .Select(s => (Dictionary<string, object>)FromJson(s)).ToList();
            var live = new List<object>();
            foreach (var b in bases) foreach (var s in states) live.Add(HudLogic.LiveLp(b, s));

            var tips = spec.GetProperty("tips").EnumerateArray().Select(tp =>
                (object)HudLogic.PendingTip(FromJson(tp[0]), FromJson(tp[1]),
                    tp.GetArrayLength() > 2 ? (Dictionary<string, object>)FromJson(tp[2]) : null)).ToList();
            var privs = spec.GetProperty("privs").EnumerateArray()
                .Select(p => p.ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)FromJson(p)).ToList();
            Dictionary<string, object> config = spec.TryGetProperty("config", out var cfgEl) && cfgEl.ValueKind != JsonValueKind.Null
                ? FromJson(cfgEl) as Dictionary<string, object> : null;
            Dictionary<string, object> equipConfig = spec.TryGetProperty("equipConfig", out var equipEl) && equipEl.ValueKind != JsonValueKind.Null
                ? FromJson(equipEl) as Dictionary<string, object> : null;
            var temp = privs.Select(p => (object)HudLogic.TempInfo(p, config)).ToList();
            var tempEquip = privs.Select(p => (object)HudLogic.TempInfo(p, equipConfig)).ToList();
            var ready = privs.Select(p => (object)HudLogic.TempReadyReason(p, config)).ToList();
            var readyEquip = privs.Select(p => (object)HudLogic.TempReadyReason(p, equipConfig)).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["tempRule"] = HudLogic.TEMP_RULE, ["capsule"] = capsule, ["miss"] = miss, ["loss"] = loss,
                ["own"] = own, ["unite"] = unite, ["live"] = live, ["tips"] = tips,
                ["temp"] = temp, ["tempEquip"] = tempEquip, ["ready"] = ready, ["readyEquip"] = readyEquip,
            };
            CheckStr("hudlogic", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("hud logic pure: " + n + " 项");
        return n;
    }
}
