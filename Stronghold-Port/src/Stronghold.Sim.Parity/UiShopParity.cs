// Stronghold.Sim.Parity / UiShopParity.cs
//
// public/js/ui/gameLogic/shop.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiShop(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var chess = (Dictionary<string, object>)FromJson(spec.GetProperty("chess"));
            var item = (Dictionary<string, object>)FromJson(spec.GetProperty("item"));
            var privs = (Dictionary<string, object>)FromJson(spec.GetProperty("privs"));
            Func<object, object> getChess = id => id is string s && chess.TryGetValue(s, out var v) ? v : null;
            Func<object, object> getItem = id => id is string s && item.TryGetValue(s, out var v) ? v : null;
            Dictionary<string, object> PrivOf(object v) => v is string s && privs.TryGetValue(s, out var p)
                ? p as Dictionary<string, object> : null;

            var price = spec.GetProperty("price").EnumerateArray()
                .Select(x => (object)Shop.PriceTone(FromJson(x) as Dictionary<string, object>)).ToList();

            var progress = new List<object>();
            foreach (var pc in spec.GetProperty("prog").EnumerateArray())
            {
                var r = Shop.MergeProgress(PrivOf(FromJson(pc[0])), pc[1].GetString(), getChess);
                progress.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["copies"] = r.copies, ["need"] = r.need,
                });
            }

            var target = spec.GetProperty("target").EnumerateArray()
                .Select(tc => (object)Shop.MergeTarget(PrivOf(FromJson(tc[0])), tc[1].GetString(), getChess)).ToList();
            var full = spec.GetProperty("full").EnumerateArray()
                .Select(f => (object)Shop.HandFull(PrivOf(FromJson(f)))).ToList();

            var merges = new List<object>();
            foreach (var m in spec.GetProperty("merge").EnumerateArray())
            {
                merges.Add(Shop.CompletesMerge(PrivOf(FromJson(m.GetProperty("priv"))),
                    FromJson(m.GetProperty("slot")) as Dictionary<string, object>, getChess, getItem));
            }

            var offers = spec.GetProperty("offers").EnumerateArray()
                .Select(o => (object)Shop.OfferHeader(FromJson(o) as Dictionary<string, object>)).ToList();

            var blocks = new List<object>();
            foreach (var b in spec.GetProperty("block").EnumerateArray())
            {
                blocks.Add(Shop.ShopBlockReason(b.GetProperty("kind").GetString(),
                    PrivOf(FromJson(b.GetProperty("priv"))),
                    b.TryGetProperty("editable", out var ed) ? ed.GetBoolean() : true,
                    b.TryGetProperty("slot", out var sl) ? FromJson(sl) as Dictionary<string, object> : null));
            }

            var prompts = new List<object>();
            foreach (var p in spec.GetProperty("prompt").EnumerateArray())
            {
                var priv = PrivOf(FromJson(p.GetProperty("priv")));
                bool ready = !p.TryGetProperty("ready", out var rv) || rv.GetBoolean();
                bool autoplay = p.TryGetProperty("autoplay", out var av) && av.GetBoolean();
                var kept = p.TryGetProperty("keptBands", out var kv) ? FromJson(kv) as List<object> : null;
                prompts.Add(Shop.ReadyFundsPrompt(priv, ready, kept, autoplay));
            }

            var folds = spec.GetProperty("fold").EnumerateArray()
                .Select(f => (object)Shop.ReadyShopFold(
                    FromJson(f[0]) as Dictionary<string, object>, FromJson(f[1]) as Dictionary<string, object>)).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["price"] = price, ["progress"] = progress, ["target"] = target, ["full"] = full,
                ["merges"] = merges, ["offers"] = offers, ["blocks"] = blocks, ["prompts"] = prompts, ["folds"] = folds,
            };
            CheckStr("uishop", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui shop pure: " + n + " 项");
        return n;
    }
}
