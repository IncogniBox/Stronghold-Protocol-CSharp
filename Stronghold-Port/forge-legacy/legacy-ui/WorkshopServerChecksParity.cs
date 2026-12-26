// Stronghold.Sim.Parity / WorkshopServerChecksParity.cs
//
// server/workshop.js 的其余装载期判据：meta / battle / room / server.modules / i18n / fx.manifest。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareWorkshopServerChecks(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            var files = spec.GetProperty("files");
            string defaultDir = spec.GetProperty("dir").GetString();
            Func<string, object> parser = text =>
            {
                if (text == "{ nope") throw new Exception("parse failed");
                using var d = JsonDocument.Parse(text);
                return FromJson(d.RootElement);
            };

            var outs = new List<object>();
            foreach (var cs in spec.GetProperty("cases").EnumerateArray())
            {
                var pack = FromJson(cs.GetProperty("pack")) as Dictionary<string, object>
                           ?? new Dictionary<string, object>(StringComparer.Ordinal);
                string dir = cs.TryGetProperty("dir", out var dv) ? dv.GetString() : defaultDir;
                var fs = new FakeAssetsFs(files);
                if (name == "workshopsitemodules")
                {
                    string fn = cs.GetProperty("fn").GetString();
                    switch (fn)
                    {
                        case "meta": outs.Add(WorkshopServerChecks.MetaIssues(pack, dir, fs)); break;
                        case "battle": outs.Add(WorkshopServerChecks.BattleIssues(pack, dir, fs)); break;
                        case "room": outs.Add(WorkshopServerChecks.RoomIssues(pack, dir, fs)); break;
                        case "modules": outs.Add(WorkshopServerChecks.ServerModuleIssues(pack, dir, fs)); break;
                        default: Fail("workshopserverchecks: unknown fn " + fn); break;
                    }
                }
                else if (name == "workshopi18nissues")
                {
                    object baseObj = cs.TryGetProperty("base", out var bv) ? FromJson(bv) : null;
                    outs.Add(WorkshopServerChecks.I18nIssues(pack, dir, fs, parser, _ => baseObj));
                }
                else if (name == "workshopfxmanifest")
                {
                    outs.Add(WorkshopServerChecks.FxManifestIssues(pack, dir, fs, parser));
                }
                else { Fail("workshopserverchecks: unknown check " + name); break; }
            }

            CheckStr(name, Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("workshopserverchecks 对拍 " + n + " 项");
        return n;
    }
}
