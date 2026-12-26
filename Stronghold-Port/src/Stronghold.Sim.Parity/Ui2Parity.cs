// Stronghold.Sim.Parity / Ui2Parity.cs
//
// shared/plugins/ui.js 第二面的对拍：子集 / 事件净化 / 战斗推送 / frame 地址 / 宿主消息。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUi2(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var spec = doc.RootElement.GetProperty("checks")[0].GetProperty("spec");
        int n = 0;

        foreach (var c in spec.GetProperty("pub").EnumerateArray())
        {
            CheckStr("ui2.subsetPublic", Canon(Ui.SubsetPublic(FromJson(c.GetProperty("v")))),
                c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in spec.GetProperty("priv").EnumerateArray())
        {
            CheckStr("ui2.subsetPrivate", Canon(Ui.SubsetPrivate(FromJson(c.GetProperty("v")))),
                c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in spec.GetProperty("sanitized").EnumerateArray())
        {
            CheckStr("ui2.sanitizeEvent", Canon(Ui.SanitizeEvent(FromJson(c.GetProperty("ev")))),
                c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in spec.GetProperty("battles").EnumerateArray())
        {
            var part = (Dictionary<string, object>)FromJson(c.GetProperty("part"));
            CheckStr("ui2.battlePayload", Canon(Ui.BattlePayload(part)), c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in spec.GetProperty("frameUrls").EnumerateArray())
        {
            CheckStr("ui2.framePageUrl", Canon(Ui.FramePageUrl(FromJson(c.GetProperty("id")),
                FromJson(c.GetProperty("entry")), FromJson(c.GetProperty("hash")))),
                c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in spec.GetProperty("loadCounts").EnumerateArray())
        {
            CheckStr("ui2.frameLoadDecision", Canon(Ui.FrameLoadDecision(FromJson(c.GetProperty("n")))),
                c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in spec.GetProperty("frameEntries").EnumerateArray())
        {
            CheckStr("ui2.frameEntryAllowed", Canon(Ui.FrameEntryAllowed(FromJson(c.GetProperty("id")),
                FromJson(c.GetProperty("entry")))), c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in spec.GetProperty("rooms").EnumerateArray())
        {
            CheckStr("ui2.subsetRoom", Canon(Ui.SubsetRoom(FromJson(c.GetProperty("room")))),
                c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in spec.GetProperty("results").EnumerateArray())
        {
            CheckStr("ui2.subsetResult", Canon(Ui.SubsetResult(FromJson(c.GetProperty("result")))),
                c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in spec.GetProperty("netSlots").EnumerateArray())
        {
            CheckStr("ui2.netSlot", Canon(Ui.NetSlot(FromJson(c.GetProperty("lastAt")),
                FromJson(c.GetProperty("now")), FromJson(c.GetProperty("intervalMs")))),
                c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in spec.GetProperty("welcomes").EnumerateArray())
        {
            var slots = (List<object>)FromJson(c.GetProperty("slots"));
            CheckStr("ui2.hostWelcome", Canon(Ui.HostWelcome(FromJson(c.GetProperty("id")), slots,
                FromJson(c.GetProperty("info")))), c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in spec.GetProperty("states").EnumerateArray())
        {
            var pub = FromJson(c.GetProperty("pub"));
            var priv = FromJson(c.GetProperty("priv"));
            var got = c.GetProperty("hasRoom").GetBoolean()
                ? Ui.HostState(pub, priv, c.TryGetProperty("room", out var rv) ? FromJson(rv) : null)
                : Ui.HostState(pub, priv);
            CheckStr("ui2.hostState", Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in spec.GetProperty("hostResults").EnumerateArray())
        {
            CheckStr("ui2.hostResult", Canon(Ui.HostResult(FromJson(c.GetProperty("r")))),
                c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in spec.GetProperty("hostNets").EnumerateArray())
        {
            CheckStr("ui2.hostNet", Canon(Ui.HostNet(FromJson(c.GetProperty("conn")))),
                c.GetProperty("out").GetString());
            n++;
        }
        CheckStr("ui2.hostRejected", Canon(Ui.HostRejected("intent")),
            spec.GetProperty("rejected")[0].GetString());
        n++;
        foreach (var c in spec.GetProperty("limits").EnumerateArray())
        {
            CheckStr("ui2.hostLimit", Canon(Ui.HostLimit(FromJson(c.GetProperty("reason")),
                c.TryGetProperty("text", out var tv) ? FromJson(tv) : null)), c.GetProperty("out").GetString());
            n++;
        }

        Console.WriteLine("ui 2 pure: " + n + " 项");
        return n;
    }
}
