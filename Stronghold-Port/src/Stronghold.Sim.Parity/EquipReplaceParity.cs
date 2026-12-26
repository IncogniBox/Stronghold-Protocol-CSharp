// Stronghold.Sim.Parity / EquipReplaceParity.cs
//
// public/js/ui/equipReplace.js 的纯函数对拍：replaceRequest（每例一个 ctx 形态 + intent）与 replaceIntent。
// 脚本顺序与 tools/dump-equipreplace.mjs 一致（pieces 先建一次，ctx 每例按 spec 的 morphMode / noPieces 组装）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareEquipReplace(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var items = (Dictionary<string, object>)FromJson(spec.GetProperty("items"));
            var chess = (Dictionary<string, object>)FromJson(spec.GetProperty("chess"));

            object GetItem(object id) => id != null && items.TryGetValue(DataUtils.JsString(id), out var v) ? v : null;
            object GetChess(object id) => id != null && chess.TryGetValue(DataUtils.JsString(id), out var v) ? v : null;

            var pieces = new List<(object uid, Dictionary<string, object> entry)>();
            foreach (var pair in spec.GetProperty("pieces").EnumerateArray())
            {
                var kv = (List<object>)FromJson(pair);
                pieces.Add((kv[0], (Dictionary<string, object>)kv[1]));
            }

            var reqs = spec.GetProperty("reqs").EnumerateArray().Select(r =>
            {
                PlacementCtx ctx = null;
                var cx = r.GetProperty("ctx");
                if (cx.ValueKind != JsonValueKind.Null)
                {
                    ctx = new PlacementCtx();
                    if (cx.GetProperty("noPieces").ValueKind != JsonValueKind.True)
                        foreach (var (uid, entry) in pieces)
                            ctx.pieces[uid] = new PlacementEntry
                            {
                                piece = (Dictionary<string, object>)((Dictionary<string, object>)entry)["piece"],
                            };
                    else ctx.pieces = null;
                    var mm = cx.GetProperty("morphMode");
                    ctx.morphMode = mm.ValueKind == JsonValueKind.String ? mm.GetString() : null;
                }
                var intent = r.GetProperty("intent").ValueKind == JsonValueKind.Null ? null
                    : (Dictionary<string, object>)FromJson(r.GetProperty("intent"));
                return (object)EquipReplace.ReplaceRequest(ctx, intent, GetChess, GetItem);
            }).ToList();

            var intents = spec.GetProperty("intents").EnumerateArray().Select(pair =>
            {
                var intent = pair[0].ValueKind == JsonValueKind.Null ? null
                    : (Dictionary<string, object>)FromJson(pair[0]);
                return (object)EquipReplace.ReplaceIntent(intent, FromJson(pair[1]));
            }).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["req"] = reqs, ["intent"] = intents,
            };
            CheckStr("equipreplace", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("equip replace pure: " + n + " 项");
        return n;
    }
}
