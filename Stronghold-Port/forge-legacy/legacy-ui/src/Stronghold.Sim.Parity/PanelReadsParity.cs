// Stronghold.Sim.Parity / PanelReadsParity.cs
//
// ui/extensions.js 的只读读数对拍：ctx.me / ctx.me.voice / net.status / net.transport / battle.damage。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePanelReads(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var me = new List<object>();
            foreach (var s in spec.GetProperty("states").EnumerateArray()) me.Add(PanelReads.ReadMe(FromJson(s)));

            var voice = new List<object>();
            foreach (var v in spec.GetProperty("voices").EnumerateArray()) voice.Add(PanelReads.ReadVoice(FromJson(v)));

            var status = new List<object>();
            foreach (var s in spec.GetProperty("statuses").EnumerateArray()) status.Add(PanelReads.NetStatus(FromJson(s)));

            var transport = new List<object>();
            foreach (var w in spec.GetProperty("welcomes").EnumerateArray())
            {
                var rec = PanelReads.NetTransport(FromJson(w), out var gap);
                transport.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["rec"] = rec, ["gap"] = gap });
            }

            var damage = new List<object>();
            foreach (var d in spec.GetProperty("damages").EnumerateArray())
            {
                var rec = PanelReads.BattleDamage(FromJson(d), out var gap);
                damage.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["rec"] = rec, ["gap"] = gap });
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["me"] = me, ["voice"] = voice, ["status"] = status, ["transport"] = transport, ["damage"] = damage,
            };
            CheckStr("panelreads", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("panelreads 对拍 " + n + " 项");
        return n;
    }
}
