// Stronghold.Sim.Parity / PackFormsParity.cs
//
// shared/packForms.js 的对拍：常量 / 包增量安装 / formsFor 合并 / roles 与 clip 循环判定。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static Dictionary<string, object> PackFormsSnap(Dictionary<string, Dictionary<string, object>> map)
    {
        var d = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in map) d[kv.Key] = kv.Value;
        return d;
    }

    static int ComparePackForms(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 128 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var spec = check.GetProperty("spec");
        var outs = check.GetProperty("outs");
        int n = 0;

        var constants = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["PACK_FORMS_KEY"] = PackForms.PACK_FORMS_KEY,
            ["FORM_TABLES"] = PackForms.FORM_TABLES.Select(x => (object)x).ToList(),
            ["FORM_KIND_RE"] = KitShared.M("__re", PackForms.FORM_KIND_RE.ToString() + "/"),
            ["FORM_ROLE_KEYS"] = PackForms.FORM_ROLE_KEYS.Select(x => (object)x).ToList(),
            ["FORM_SPEC_KEYS"] = PackForms.FORM_SPEC_KEYS.Select(x => (object)x).ToList(),
            ["FORM_LOOP_KEYS"] = PackForms.FORM_LOOP_KEYS.Select(x => (object)x).ToList(),
        };
        CheckStr("packforms.constants", Canon(constants), outs.GetProperty("constants").GetString());
        n++;

        var install = new List<object>();
        foreach (var c in spec.GetProperty("install").EnumerateArray())
        {
            var decl = FromJson(c.GetProperty("decl"));
            PackForms.ResetPackForms();
            var res = PackForms.InstallPackForms(decl);
            var installed = PackForms.InstalledPackForms();
            PackForms.ResetPackForms();
            install.Add(KitShared.M("name", c.GetProperty("name").GetString(), "decl", decl,
                "dropped", res["dropped"], "installed", PackFormsSnap(installed)));
        }
        CheckStr("packforms.install", Canon(install), outs.GetProperty("install").GetString());
        n++;

        var forms = new List<object>();
        foreach (var c in spec.GetProperty("forms").EnumerateArray())
        {
            var decl = FromJson(c.GetProperty("decl"));
            var first = FromJson(c.GetProperty("first"));
            var spine = FromJson(c.GetProperty("spine"));
            PackForms.ResetPackForms();
            if (decl != null) PackForms.InstallPackForms(decl);
            var got = PackForms.FormsFor(first, spine);
            PackForms.ResetPackForms();
            forms.Add(KitShared.M("name", c.GetProperty("name").GetString(), "decl", decl, "first", first,
                "spine", spine, "out", got, "undefinedOut", got == null));
        }
        CheckStr("packforms.forms", Canon(forms), outs.GetProperty("forms").GetString());
        n++;

        var roleCases = new List<object>();
        foreach (var c in spec.GetProperty("roleCases").EnumerateArray())
        {
            var roles = FromJson(c.GetProperty("roles"));
            roleCases.Add(KitShared.M("roles", roles, "out", PackForms.CheckFormRoles(roles)));
        }
        CheckStr("packforms.roleCases", Canon(roleCases), outs.GetProperty("roleCases").GetString());
        n++;

        var loopCases = new List<object>();
        foreach (var c in spec.GetProperty("loopCases").EnumerateArray())
        {
            var v = FromJson(c.GetProperty("v"));
            var where = c.GetProperty("where").GetString();
            loopCases.Add(KitShared.M("v", v, "where", where, "out", PackForms.CheckLoopClip(v, where)));
        }
        CheckStr("packforms.loopCases", Canon(loopCases), outs.GetProperty("loopCases").GetString());
        n++;

        Console.WriteLine("packForms 对拍 " + n + " 组");
        return n;
    }
}
