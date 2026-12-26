// Stronghold.Sim.Parity / SeatArtParity.cs
//
// public/js/ui/seatArt.js 的纯逻辑对拍：CARD_PREF / cardOperators / hash32 / seatOperator / seatArtSrc。
// 脚本顺序与 tools/dump-seatart.mjs 一致。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareSeatArt(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var chess = (List<object>)FromJson(spec.GetProperty("chess"));
            var cards = SeatArt.CardOperators(chess);

            var hashes = spec.GetProperty("hashes").EnumerateArray()
                .Select(h => (object)SeatArt.Hash32(FromJson(h))).ToList();

            var chess2 = (List<object>)FromJson(spec.GetProperty("chess2"));
            var list = SeatArt.CardOperators(chess2);
            var byChar = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var rec in list)
                if (rec is Dictionary<string, object> d && d.TryGetValue("charId", out var cid))
                    byChar[DataUtils.JsString(cid)] = rec;
            // cardContext 的默认池：5★ 以上，按 charId 排序
            var pool = list.Where(r => r is Dictionary<string, object> d
                    && (GetStatic(d, "rarity") is double rr ? rr : 0) >= 5)
                .OrderBy(r => DataUtils.JsString(GetStatic((Dictionary<string, object>)r, "charId")), StringComparer.Ordinal)
                .ToList();

            var seats = spec.GetProperty("seats").EnumerateArray().Select(pair =>
            {
                var seat = pair[0].ValueKind == JsonValueKind.Null ? null
                    : (Dictionary<string, object>)FromJson(pair[0]);
                var ctx = (Dictionary<string, object>)FromJson(pair[1]);
                object myId = ctx != null && ctx.TryGetValue("myId", out var mi) ? mi : null;
                string myCard = ctx != null && ctx.TryGetValue("myCard", out var mc) ? mc as string : null;
                return (object)SeatArt.SeatOperator(seat, byChar, pool, false, myId, myCard);
            }).ToList();

            var srcs = spec.GetProperty("srcCases").EnumerateArray().Select(c =>
            {
                var sl = c[0].ValueKind == JsonValueKind.Null ? null : (List<object>)FromJson(c[0]);
                var fl = c[1].ValueKind == JsonValueKind.Null ? null : (List<object>)FromJson(c[1]);
                return (object)SeatArt.SeatArtSrc(sl, fl);
            }).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["pref"] = SeatArt.CARD_PREF, ["cards"] = cards, ["hash"] = hashes, ["seats"] = seats,
                ["srcs"] = srcs,
            };
            CheckStr("seatart", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("seat art pure: " + n + " 项");
        return n;
    }
}
