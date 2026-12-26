// Stronghold.Sim.Parity / ObserveParity.cs
//
// public/js/battle/observe.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareObserve(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var pub = (Dictionary<string, object>)FromJson(spec.GetProperty("pub"));
            var pubPrep = (Dictionary<string, object>)FromJson(spec.GetProperty("pubPrep"));

            var isClient = new List<object>
            {
                Observe.IsClientCombat(pub),
                Observe.IsClientCombat(new Dictionary<string, object>(StringComparer.Ordinal) { ["combatMode"] = "server" }),
                Observe.IsClientCombat(null), Observe.IsClientCombat(new Dictionary<string, object>()),
            };
            var fieldOf = new List<object>();
            foreach (var id in new[] { "p1", "p2", "p9" })
                fieldOf.Add(Observe.FieldOf(pub, id)?["fieldId"]);
            var nameOf = new List<object>();
            foreach (var id in new[] { "p1", "p2", "p9" })
                nameOf.Add(Observe.NameOf(pub, id));

            var target = new List<object>();
            foreach (var tc in spec.GetProperty("targets").EnumerateArray())
            {
                var t = tc[0].ValueKind == JsonValueKind.Null ? null : FromJson(tc[0]) as Dictionary<string, object>;
                var p = (Dictionary<string, object>)FromJson(tc[1]);
                target.Add(Observe.ObserveTarget(t, p, FromJson(tc[2]), tc[3].GetBoolean(), tc[4].GetBoolean()));
            }

            var resumed = new List<object>();
            foreach (var rc in spec.GetProperty("resumed").EnumerateArray())
            {
                var b = FromJson(rc[0]) as Dictionary<string, object>;
                var o = FromJson(rc[1]) as Dictionary<string, object>;
                resumed.Add(Observe.ResumedWatch(b,
                    o != null && o.TryGetValue("pub", out var pv) ? pv as Dictionary<string, object> : null,
                    o != null && o.TryGetValue("myId", out var mv) ? mv : "",
                    !(o != null && o.ContainsKey("alive")) || (bool)o["alive"],
                    o != null && o.TryGetValue("watching", out var wv) ? wv as string : null,
                    o != null && o.TryGetValue("seen", out var sv) ? sv as string : null));
            }

            var scout = new List<object>();
            foreach (var sc in spec.GetProperty("scouts").EnumerateArray())
            {
                var o = (Dictionary<string, object>)FromJson(sc[0]);
                scout.Add(Observe.FollowedScout(
                    o.TryGetValue("field", out var fv) ? fv as Dictionary<string, object> : null,
                    o.TryGetValue("watching", out var wv) ? wv as string : null,
                    !o.ContainsKey("alive") || (bool)o["alive"],
                    o.ContainsKey("spectator") && (bool)o["spectator"],
                    o.TryGetValue("myId", out var mv) ? mv : ""));
            }

            var progress = Observe.TeammateProgress(pub, "p1");
            var sides = spec.GetProperty("sides").EnumerateArray()
                .Select(s =>
                {
                    var m = Observe.SidesOf(s.ValueKind == JsonValueKind.Null ? null : FromJson(s) as Dictionary<string, object>);
                    return (object)m.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal);
                }).ToList();
            var layers = new List<object>();
            foreach (var lc in spec.GetProperty("layerFields").EnumerateArray())
            {
                var field = lc.GetProperty("field").ValueKind == JsonValueKind.Null
                    ? null : FromJson(lc.GetProperty("field")) as Dictionary<string, object>;
                // 0.4 的 cameraLayers 不再读布局（fixture 的 layout 标志已无意义）
                layers.Add(Observe.CameraLayers(field, pub, "p1"));
            }
            var rect = new Dictionary<string, object>(StringComparer.Ordinal) { ["a"] = 1.0 };
            var layerCam = new List<object>
            {
                Observe.LayerCamera(new Dictionary<string, object>(StringComparer.Ordinal) { ["rect"] = rect }, "L"),
                Observe.LayerCamera(new Dictionary<string, object>(StringComparer.Ordinal) { ["rect"] = rect }, "ALL"),
                Observe.LayerCamera(new Dictionary<string, object>(StringComparer.Ordinal) { ["rect"] = null }, "R", "R"),
                Observe.LayerCamera(null, "L"),
            };
            var lone = spec.GetProperty("lone").EnumerateArray()
                .Select(l => (object)Observe.LoneHalf(FromJson(l) as Dictionary<string, object>)).ToList();
            var spectate = new List<object>();
            foreach (var sp in spec.GetProperty("specs").EnumerateArray())
            {
                var s = sp[0].ValueKind == JsonValueKind.Null ? null : FromJson(sp[0]) as Dictionary<string, object>;
                var m = FromJson(sp[1]) as List<object>;
                spectate.Add(Observe.SpectateEffects(s, m,
                    () => new List<object>(), id => null));
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["isClient"] = isClient, ["fieldOf"] = fieldOf, ["nameOf"] = nameOf, ["target"] = target,
                ["resumed"] = resumed, ["scout"] = scout, ["progress"] = progress, ["sides"] = sides,
                ["layers"] = layers, ["layerCam"] = layerCam, ["lone"] = lone, ["spectate"] = spectate,
            };
            CheckStr("observe", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("observe pure: " + n + " 项");
        return n;
    }
}

