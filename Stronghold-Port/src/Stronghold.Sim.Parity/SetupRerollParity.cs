// Stronghold.Sim.Parity / SetupRerollParity.cs
//
// ui/setupReroll.js 的纯判定对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static object SpecId(JsonElement row)
        => row.GetProperty("has").GetBoolean() ? FromJson(row.GetProperty("v")) : JsJson.Undefined;

    static int CompareSetupReroll(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var myIds = new List<object>();
            foreach (var m in spec.GetProperty("myIds").EnumerateArray()) myIds.Add(SpecId(m));
            var hostIds = new List<object>();
            foreach (var h in spec.GetProperty("hostIds").EnumerateArray()) hostIds.Add(SpecId(h));
            var online = new List<bool>();
            foreach (var o in spec.GetProperty("online").EnumerateArray()) online.Add(o.GetBoolean());

            var facts = new List<object>();
            var voters = new List<object>();
            foreach (var pubEl in spec.GetProperty("pubs").EnumerateArray())
            {
                var pub = FromJson(pubEl) as Dictionary<string, object>;
                foreach (var myId in myIds)
                {
                    foreach (var hostId in hostIds)
                    {
                        foreach (bool on in online)
                        {
                            var f = SetupReroll.Facts(pub, myId, hostId, on);
                            facts.Add(new List<object>
                            {
                                f["host"], f["me"], f["allConnected"], f["voter"], f["agreed"], f["visible"],
                                f["canReroll"], f["canAgree"], f["canReject"], f["canCancel"],
                                f["setupRevision"], f["agreedCount"], f["voterCount"],
                            });
                        }
                    }
                }
                var vote = KitShared.Get(pub, "rerollVote") as Dictionary<string, object>;
                voters.Add(vote == null ? null : (object)SetupReroll.VoterRows(pub, vote));
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["facts"] = facts, ["voters"] = voters,
            };
            CheckStr("setupreroll", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("setupreroll 对拍 " + n + " 项");
        return n;
    }
}
