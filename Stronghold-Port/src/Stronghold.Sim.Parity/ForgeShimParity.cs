// Stronghold.Sim.Parity / ForgeShimParity.cs
//
// shared/plugins/forgePanel.js 的对拍：ctx 数据清洗 / 偏好 / 译文 / apply 状态机 / replay。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareForgeShim(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var tables = FGBuildObj(spec.GetProperty("tableSpec")) as Dictionary<string, object>;
            var prefs = FromJson(JsonDocument.Parse(spec.GetProperty("prefsJson").GetString()).RootElement) as Dictionary<string, object>;
            var declared = FromJson(spec.GetProperty("declared")) as List<object>;

            var outp = new Dictionary<string, object>(StringComparer.Ordinal);

            var u1 = ForgeShim.Unavailable();
            var u2 = ForgeShim.Unavailable();
            outp["unavailable"] = FGMap(("separate", !ReferenceEquals(u1, u2)), ("value", u1));

            var sent = new List<object>();
            Action<object> post = m => sent.Add(m);
            var strings = FGMap(
                ("en", FGMap(("a", "A {n}"), ("b", "B"))),
                ("zh", FGMap(("a", "甲 {n}"), ("c", "丙"))));
            var opts = FGMap(
                ("id", "p1"), ("pack", "pk"), ("slot", "s1"), ("order", 2.0), ("gate", "g"), ("hostKey", "h"),
                ("lang", "en"), ("declared", declared), ("data", tables), ("prefs", prefs), ("post", post));
            opts["strings"] = strings;
            var feed = ForgeShim.Create(opts);
            var ctx = feed.ctx;

            outp["shape"] = FGMap(
                ("id", ctx.id), ("pack", ctx.pack), ("slot", ctx.slot), ("order", ctx.order),
                ("gate", ctx.gate), ("hostKey", ctx.hostKey), ("prefs", FGSortedKeys(feed.prefs)));

            outp["data"] = FGMap(
                ("chess", ctx.DataGet("chess")),
                ("assets", ctx.DataGet("assets")),
                ("other", ctx.DataGet("other")),
                ("undeclared", ctx.DataGet("nope")),
                ("number", ctx.DataGet(5.0)));

            outp["translate"] = FGMap(
                ("vars", ctx.T("a", FGMap(("n", "X")))),
                ("plain", ctx.T("b")),
                ("zhFallback", ctx.T("c")),
                ("missing", ctx.T("zz")),
                ("nullMsgid", ctx.T(null)),
                ("noVars", ctx.T("a")),
                ("zero", ctx.T("a", FGMap(("n", 0.0)))),
                ("otherVar", ctx.T("a", FGMap(("m", 1.0)))),
                ("nullVar", ctx.T("a", FGMap(("n", null)))));

            outp["prefsOps"] = FGMap(
                ("known", ctx.GetPref("ok", "fb")),
                ("unknown", ctx.GetPref("nope", "fb")),
                ("badKey", ctx.GetPref("a b", "fb")),
                ("setOk", ctx.SetPref("new", true)),
                ("setNull", ctx.SetPref("ok", null)),
                ("setLong", ctx.SetPref("long", new string('z', 4097))),
                ("setObject", ctx.SetPref("obj", FGMap(("a", 1.0)))),
                ("setBadKey", ctx.SetPref("a b", 1.0)),
                ("afterSet", FGSortedKeys(feed.prefs)),
                ("sent", sent));

            var net = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["beforeStatus"] = ctx.NetStatus(), ["beforeWelcome"] = ctx.NetWelcome(),
            };
            ForgeShim.Apply(feed, FGMap(("v", 1.0), ("t", "net"), ("status", "open"), ("attempt", 2.0),
                ("retryAt", 5.0), ("rtt", 33.0), ("lastError", FGMap(("code", "x")))));
            net["status"] = ctx.NetStatus();
            ForgeShim.Apply(feed, FGMap(("v", 1.0), ("t", "welcome"), ("version", 7.0),
                ("plugins", new List<object> { "a", 2.0, "b" }), ("cs", new string('a', 64))));
            net["welcome"] = ctx.NetWelcome();
            net["me"] = ctx.Me();
            ForgeShim.Apply(feed, FGMap(("v", 1.0), ("t", "welcome"), ("version", ""),
                ("plugins", "x"), ("cs", "no")));
            net["welcome2"] = ctx.NetWelcome();
            net["me2"] = ctx.Me();
            outp["net"] = net;

            var seen = new List<object>();
            var un1 = ctx.NetOn("room.state", r => seen.Add(new List<object> { "room", r }));
            ctx.NetOn("m.result", r => seen.Add(new List<object> { "result", r }));
            ctx.NetOn("other", _ => seen.Add(new List<object> { "bad" }))();
            ForgeShim.Apply(feed, FGMap(
                ("v", 1.0), ("t", "state"),
                ("private", FGMap(("playerId", "me"))),
                ("public", FGMap(("players", new List<object>
                {
                    FGMap(("playerId", "me"), ("name", "ME")),
                    FGMap(("playerId", "x"), ("name", "X")),
                }))),
                ("room", FGMap(
                    ("seats", new List<object> { FGMap(("i", 0.0)) }),
                    ("cs", new string('b', 64)),
                    ("plugins", new List<object> { "p1", 3.0, "p2" })))));
            ForgeShim.Apply(feed, FGMap(("v", 1.0), ("t", "result"), ("result", FGMap(("score", 1.0)))));
            un1();
            int beforeReplay = seen.Count;
            ForgeShim.Replay(feed);
            outp["events"] = FGMap(
                ("seen", seen), ("beforeReplay", (double)beforeReplay), ("afterReplay", (double)seen.Count),
                ("me", ctx.Me()), ("welcome", ctx.NetWelcome()));

            ForgeShim.Apply(feed, FGMap(("v", 1.0), ("t", "storage"), ("ok", true), ("op", "set"), ("key", "ext"), ("value", "v")));
            ForgeShim.Apply(feed, FGMap(("v", 1.0), ("t", "storage"), ("ok", true), ("op", "delete"), ("key", "ext")));
            ForgeShim.Apply(feed, FGMap(("v", 1.0), ("t", "storage"), ("ok", true), ("op", "set"), ("key", "a b"), ("value", 1.0)));
            ForgeShim.Apply(feed, FGMap(("v", 1.0), ("t", "storage"), ("ok", false), ("op", "set"), ("key", "nope2"), ("value", 1.0)));
            outp["storage"] = FGMap(("prefs", FGSortedKeys(feed.prefs)));

            var d = ForgeShim.Create(new Dictionary<string, object>(StringComparer.Ordinal));
            outp["defaults"] = FGMap(
                ("shape", FGMap(
                    ("id", d.ctx.id), ("pack", d.ctx.pack), ("slot", d.ctx.slot), ("order", d.ctx.order),
                    ("gate", d.ctx.gate), ("hostKey", d.ctx.hostKey))),
                ("prefs", FGSortedKeys(d.prefs)),
                ("welcome", d.ctx.NetWelcome()),
                ("me", d.ctx.Me()),
                ("status", d.ctx.NetStatus()));

            CheckStr("forgeshim", Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("forgeshim 对拍 " + n + " 项");
        return n;
    }

    static Dictionary<string, object> FGMap(params (string, object)[] pairs)
    {
        var outp = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var (k, v) in pairs) outp[k] = v;
        return outp;
    }

    static List<object> FGSortedKeys(Dictionary<string, object> d)
    {
        var keys = new List<string>(d.Keys);
        keys.Sort(StringComparer.Ordinal);
        var outp = new List<object>();
        foreach (var k in keys) outp.Add(k);
        return outp;
    }

    /// <summary>按 dump 的标签描述重建表（NaN / Infinity / 环 / 深链 / 宽表 / JSON 原文）。</summary>
    static object FGBuildObj(JsonElement e)
    {
        switch (e.ValueKind)
        {
            case JsonValueKind.Array:
                {
                    var list = new List<object>();
                    foreach (var item in e.EnumerateArray()) list.Add(FGBuildObj(item));
                    return list;
                }
            case JsonValueKind.Object:
                {
                    if (e.TryGetProperty("$num", out var num))
                        return num.GetString() == "NaN" ? double.NaN : double.PositiveInfinity;
                    if (e.TryGetProperty("$cycle", out _))
                    {
                        var cyc = new Dictionary<string, object>(StringComparer.Ordinal) { ["name"] = "cyc" };
                        cyc["self"] = cyc;
                        return cyc;
                    }
                    if (e.TryGetProperty("$deep", out var deep))
                    {
                        object cur = new Dictionary<string, object>(StringComparer.Ordinal) { ["leaf"] = true };
                        for (int i = 0; i < deep.GetInt32(); i++)
                            cur = new Dictionary<string, object>(StringComparer.Ordinal) { ["next"] = cur };
                        return cur;
                    }
                    if (e.TryGetProperty("$wideArr", out var wideArr))
                    {
                        var arr = new List<object>();
                        for (int i = 0; i < wideArr.GetInt32(); i++) arr.Add((double)i);
                        return arr;
                    }
                    if (e.TryGetProperty("$wideObj", out var wideObj))
                    {
                        var o = new Dictionary<string, object>(StringComparer.Ordinal);
                        for (int i = 0; i < wideObj.GetInt32(); i++) o["k" + i] = (double)i;
                        o["__proto__"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["polluted"] = true };
                        return o;
                    }
                    if (e.TryGetProperty("$json", out var json))
                    {
                        using var inner = JsonDocument.Parse(json.GetString());
                        return FromJson(inner.RootElement);
                    }
                    var dict = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var prop in e.EnumerateObject()) dict[prop.Name] = FGBuildObj(prop.Value);
                    return dict;
                }
            default:
                return FromJson(e);
        }
    }
}
