// Stronghold.Sim.Parity / FieldWatchParity.cs
//
// ui/fieldHost.js 的 useFieldView 纯逻辑对拍：兜底重试条件、setMe / setSkins 判定、挂载后的身份注入。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareFieldWatch(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var tags = new Dictionary<string, object>(StringComparer.Ordinal);
            object Tag(string tag)
            {
                if (tag == null) return null;
                if (!tags.TryGetValue(tag, out var o)) tags[tag] = o = KitShared.M("id", tag);
                return o;
            }

            var retries = spec.GetProperty("retries").EnumerateArray().Select(r =>
            {
                bool? onLine = r.GetProperty("onLine").ValueKind == JsonValueKind.True ? true
                    : r.GetProperty("onLine").ValueKind == JsonValueKind.False ? false : (bool?)null;
                return (object)FieldHost.ShouldRetryFallback(
                    r.GetProperty("dead").GetBoolean(), r.GetProperty("retrying").GetBoolean(),
                    r.GetProperty("kind").GetString(), r.GetProperty("pref").GetString(),
                    r.GetProperty("visibility").GetString(), onLine, r.GetProperty("retries").GetInt32());
            }).ToList();

            var skins = spec.GetProperty("skins").EnumerateArray().Select(x =>
            {
                object State(JsonElement e)
                {
                    string tag = e.TryGetProperty("players", out var p) && p.ValueKind == JsonValueKind.String
                        ? p.GetString() : null;
                    object pid = e.TryGetProperty("playerId", out var pv) ? FromJson(pv) : JsJson.Undefined;
                    return KitShared.M("me", KitShared.M("playerId", pid),
                        "match", KitShared.M("public", KitShared.M("players", Tag(tag))));
                }
                return (object)FieldHost.SkinsPatch(State(x.GetProperty("next")), State(x.GetProperty("prev")));
            }).ToList();

            var identities = spec.GetProperty("identities").EnumerateArray().Select(x =>
            {
                var calls = new List<object>();
                var view = new Dictionary<string, Func<object[], object>>(StringComparer.Ordinal);
                if (x.GetProperty("hasMe").GetBoolean())
                    view["setMe"] = a => { calls.Add(new List<object> { "me", a[0] }); return null; };
                if (x.GetProperty("hasSkins").GetBoolean())
                    view["setSkins"] = a => { calls.Add(new List<object> { "skins", a[0] }); return null; };
                string tag = x.TryGetProperty("players", out var p) && p.ValueKind == JsonValueKind.String
                    ? p.GetString() : null;
                FieldHost.ApplyIdentity(view, FromJson(x.GetProperty("me")), Tag(tag));
                return (object)calls;
            }).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["retries"] = retries, ["skins"] = skins, ["identities"] = identities,
            };
            CheckStr("fieldwatch", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("fieldwatch 对拍 " + n + " 项");
        return n;
    }
}
