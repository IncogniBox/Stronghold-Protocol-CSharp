// Stronghold.Sim.Parity / ThemeParity.cs
//
// shared/plugins/theme.js（外观主题变量）的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareTheme(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var colours = spec.GetProperty("colours").EnumerateArray().Select(FromJson).ToList();
            var times = spec.GetProperty("times").EnumerateArray().Select(FromJson).ToList();
            var easings = spec.GetProperty("easings").EnumerateArray().Select(FromJson).ToList();
            var values = spec.GetProperty("values").EnumerateArray().ToList();
            var decls = spec.GetProperty("decls").EnumerateArray().Select(FromJson).ToList();
            var plugins = spec.GetProperty("plugins").EnumerateArray().Select(FromJson).ToList();
            var entries = spec.GetProperty("entries").EnumerateArray().Select(FromJson).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["limit"] = Theme.THEME_VAR_LIMIT,
                ["tokens"] = Theme.THEME_TOKENS,
                ["colour"] = colours.Select(x => (object)Theme.AcceptColour(x)).ToList(),
                ["time"] = times.Select(x => (object)Theme.AcceptTime(x)).ToList(),
                ["easing"] = easings.Select(x => (object)Theme.AcceptEasing(x)).ToList(),
                ["value"] = values.Select(v => (object)Theme.AcceptThemeValue(FromJson(v[0]), FromJson(v[1]))).ToList(),
                ["decl"] = decls.Select(d => (object)Theme.ReadThemeDeclaration(d)).ToList(),
                ["declDrop"] = decls.Select(d => (object)Theme.ReadThemeDeclaration(d, true)).ToList(),
                ["resolve"] = plugins.Select(p => (object)Theme.ResolveThemeVars(p)).ToList(),
                ["varsOf"] = entries.Select(e => (object)Theme.ThemeVarsOf(e)).ToList(),
            };
            CheckStr("theme", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("theme pure: " + n + " 项");
        return n;
    }
}
