// Stronghold.Sim.Parity / ChoiceOverlayParity.cs
//
// public/js/ui/choiceOverlay.js 的纯逻辑对拍：cardText / resolveSpCard / pickBusy / cardPickable / spTap /
// armedCard / spMarks。脚本顺序与 tools/dump-choiceoverlay.mjs 一致；sp 从 spec 组装成 SpState。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareChoiceOverlay(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var tables = (Dictionary<string, object>)FromJson(spec.GetProperty("tables"));
            var raw = (Dictionary<string, object>)FromJson(spec.GetProperty("raw"));

            object Lookup(Dictionary<string, object> src, string table, object id)
            {
                if (!(src.TryGetValue(table, out var t) && t is Dictionary<string, object> d)) return null;
                return d.TryGetValue(DataUtils.JsString(id), out var v) ? v : null;
            }

            var data = new ChoiceOverlay.SpData
            {
                choices = tables.TryGetValue("choices", out var ch) ? ch as Dictionary<string, object> : null,
                assets = tables.TryGetValue("assets", out var asr) ? asr : null,
                lookup = (table, id) => Lookup(tables, table, id),
                lookupRaw = (table, id) => Lookup(raw, table, id),
            };

            var sps = new List<SpState>();
            foreach (var sp in spec.GetProperty("sps").EnumerateArray())
            {
                var state = new SpState
                {
                    family = sp.GetProperty("family").ValueKind == JsonValueKind.String
                        ? sp.GetProperty("family").GetString() : null,
                };
                int i = 0;
                foreach (var cardJ in sp.GetProperty("cards").EnumerateArray())
                {
                    var rec = (Dictionary<string, object>)FromJson(cardJ);
                    state.cards.Add(new SpCard
                    {
                        rec = rec,
                        idx = rec.TryGetValue("idx", out var ix) ? TestDock.JsNumber(ix) : i,
                        takenBy = rec.TryGetValue("takenBy", out var tb) ? tb as string : null,
                    });
                    i++;
                }
                foreach (var pid in sp.GetProperty("order").EnumerateArray())
                    if (pid.ValueKind == JsonValueKind.String) state.order.Add(pid.GetString());
                state.turnPid = sp.GetProperty("turnPid").ValueKind == JsonValueKind.String
                    ? sp.GetProperty("turnPid").GetString() : null;
                foreach (var kv in sp.GetProperty("pickOf").EnumerateArray())
                    state.pickOf.Add(new KeyValuePair<string, double>(kv[0].GetString(), kv[1].GetDouble()));
                sps.Add(state);
            }

            SpCard CardAt(int spIdx, int cardIdx)
            {
                var sp = sps[spIdx];
                foreach (var cd in sp.cards) if (cd.idx == cardIdx) return cd;
                return null;
            }

            var text = spec.GetProperty("texts").EnumerateArray().Select(p =>
            {
                var card = p[0].ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)FromJson(p[0]);
                string rich = p[1].ValueKind == JsonValueKind.String ? p[1].GetString() : null;
                string rawRich = p[2].ValueKind == JsonValueKind.String ? p[2].GetString() : null;
                return ChoiceOverlay.CardText(card, rich, rawRich);
            }).ToList();

            var resolve = spec.GetProperty("resolves").EnumerateArray().Select(p =>
            {
                var card = p[0].ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)FromJson(p[0]);
                string fam = p[1].ValueKind == JsonValueKind.String ? p[1].GetString() : null;
                return (object)ChoiceOverlay.ResolveSpCard(card, fam, data);
            }).ToList();

            var busy = spec.GetProperty("busy").EnumerateArray().Select(p =>
            {
                object b = p[0].ValueKind == JsonValueKind.Null ? null : FromJson(p[0]);
                var card = CardAt(p[1].GetInt32(), p[2].GetInt32());
                object mine = p[3].ValueKind == JsonValueKind.Null ? null : FromJson(p[3]);
                return (object)ChoiceOverlay.PickBusy(b, card?.rec, mine);
            }).ToList();

            var pickable = spec.GetProperty("pickable").EnumerateArray().Select(p =>
            {
                int spIdx = p[0].GetInt32(), cardIdx = p[1].GetInt32();
                string myId = p[2].GetString();
                bool solo = p[3].GetBoolean();
                object b = p[4].ValueKind == JsonValueKind.Null ? null : FromJson(p[4]);
                return (object)ChoiceOverlay.CardPickable(sps[spIdx], CardAt(spIdx, cardIdx), myId, solo, b);
            }).ToList();

            var tap = spec.GetProperty("taps").EnumerateArray().Select(p =>
            {
                object armed = p[0].ValueKind == JsonValueKind.Null ? null : FromJson(p[0]);
                return (object)ChoiceOverlay.SpTap(armed, FromJson(p[1]), p[2].GetBoolean());
            }).ToList();

            var armed = spec.GetProperty("armed").EnumerateArray().Select(p =>
            {
                object a = p[0].ValueKind == JsonValueKind.Null ? null : FromJson(p[0]);
                int spIdx = p[1].GetInt32();
                object b = p[4].ValueKind == JsonValueKind.Null ? null : FromJson(p[4]);
                return ChoiceOverlay.ArmedCard(a, sps[spIdx], p[2].GetString(), p[3].GetBoolean(), b);
            }).ToList();

            var marks = spec.GetProperty("marks").EnumerateArray().Select(p =>
            {
                var list = ChoiceOverlay.SpMarks(sps[p[0].GetInt32()], p[1].GetBoolean());
                return (object)list.Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList();
            }).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["text"] = text, ["resolve"] = resolve, ["busy"] = busy, ["pickable"] = pickable,
                ["tap"] = tap, ["armed"] = armed, ["marks"] = marks,
            };
            CheckStr("choiceoverlay", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("choice overlay pure: " + n + " 项");
        return n;
    }
}
