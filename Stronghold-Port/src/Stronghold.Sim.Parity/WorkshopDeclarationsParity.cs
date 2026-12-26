// Stronghold.Sim.Parity / WorkshopDeclarationsParity.cs
//
// server/workshop.js 的声明装配面：loadWorkshopPanels / workshopThemeFor / modDeclarationsFor /
// dropUnavailablePreDispatchPacks。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static readonly HashSet<string> WorkshopDeclFiles = new HashSet<string>(StringComparer.Ordinal)
    {
        "/w/a/mods/a.js", "/w/a/mods/a.css", "/w/b/mods/b.js", "/w/c/custom.js",
    };

    static int CompareWorkshopDeclarations(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            var outs = new List<object>();
            foreach (var cs in spec.GetProperty("cases").EnumerateArray())
            {
                var loaded = FromJson(cs.GetProperty("loaded")) as Dictionary<string, object>
                             ?? new Dictionary<string, object>(StringComparer.Ordinal);
                switch (name)
                {
                    case "workshoppaneldecls":
                    {
                        string baseUrl = cs.TryGetProperty("baseUrl", out var bu) ? bu.GetString() : WorkshopDeclarations.WORKSHOP_PANEL_PREFIX;
                        var res = WorkshopDeclarations.LoadWorkshopPanels(loaded, "/w", new DeclFs(), baseUrl);
                        outs.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["panels"] = res.Panels, ["errors"] = res.Errors,
                        });
                        break;
                    }
                    case "workshopthemedecls":
                    {
                        var res = WorkshopDeclarations.WorkshopThemeFor(loaded);
                        outs.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["theme"] = res.Theme, ["errors"] = res.Errors,
                        });
                        break;
                    }
                    case "workshopmoddecls":
                    {
                        outs.Add(WorkshopDeclarations.ModDeclarationsFor(loaded, "/w", new DeclFs()));
                        break;
                    }
                    case "workshopdropdispatch":
                    {
                        var hooks = cs.TryGetProperty("hooks", out var hv) ? FromJson(hv) as List<object> : null;
                        outs.Add(WorkshopDeclarations.DropUnavailablePreDispatchPacks(loaded, hooks));
                        break;
                    }
                    default:
                        Fail("workshopdeclarations: unknown check " + name);
                        break;
                }
            }
            CheckStr(name, Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("workshopdeclarations 对拍 " + n + " 项");
        return n;
    }

    sealed class DeclFs : IWorkshopAssetsFs
    {
        public bool IsFile(string abs) => WorkshopDeclFiles.Contains(abs);
        public string ReadText(string abs) => null;
        public string HashFile(string abs) => throw new Exception("ENOENT");
        public List<string> ListDirectory(string abs) => new List<string>();
        public bool IsDirectory(string abs) => false;
    }
}
