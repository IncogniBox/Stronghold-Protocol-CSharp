// Stronghold.Sim.Parity / PanelSessionParity.cs
//
// ui/extensions.js 的 session 写口对拍：setName / setAvatar / setPref / getPref / setVoiceLang。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePanelSession(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var names = new List<object>();
            foreach (var item in spec.GetProperty("names").EnumerateArray())
            {
                var rejected = new List<object>();
                string committed = null;
                bool ok = PanelSessionWrites.SetName("p/a", FromJson(item[0]), item[1].GetBoolean(), v => committed = v, rejected);
                names.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["ok"] = ok, ["refused"] = rejected, ["committed"] = committed,
                });
            }

            var avatars = new List<object>();
            foreach (var item in spec.GetProperty("avatars").EnumerateArray())
            {
                var rejected = new List<object>();
                object avatar = null;
                List<object> saved = null;
                List<object> sent = null;
                bool bad = item[2].GetBoolean();
                bool ok = PanelSessionWrites.SetAvatar("p/a", FromJson(item[0]), item[1].GetBoolean(),
                    v => avatar = v,
                    v => saved = new List<object> { "meAvatar", v },
                    _ => bad,
                    true,
                    payload => sent = new List<object> { "room.appearance", payload },
                    rejected);
                avatars.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["ok"] = ok,
                    ["refused"] = rejected,
                    ["effects"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["avatar"] = avatar, ["saved"] = saved, ["sent"] = sent,
                    },
                });
            }

            var prefs = new List<object>();
            foreach (var item in spec.GetProperty("prefs").EnumerateArray())
            {
                var rejected = new List<object>();
                List<object> written = null;
                bool ok = PanelSessionWrites.SetPref("p/a", "p", FromJson(item[0]), FromJson(item[1]),
                    (k, v) => written = new List<object> { k, v }, rejected);
                prefs.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["ok"] = ok, ["refused"] = rejected, ["written"] = written,
                });
            }

            var stored = new Dictionary<string, object>(StringComparer.Ordinal) { ["p/k"] = "v", ["p/0"] = 1.0 };
            var gets = new List<object>();
            foreach (var item in spec.GetProperty("gets").EnumerateArray())
            {
                gets.Add(PanelSessionWrites.GetPref("p", FromJson(item[0]), FromJson(item[1]),
                    k => stored.TryGetValue(k, out var v) ? v : JsJson.Undefined));
            }

            var voices = new List<object>();
            foreach (var item in spec.GetProperty("voices").EnumerateArray())
            {
                var rejected = new List<object>();
                List<object> called = null;
                bool hasSettings = item[2].GetBoolean();
                bool result = item[3].GetBoolean();
                bool ok = PanelSessionWrites.SetVoiceLang("p/a", FromJson(item[0]), FromJson(item[1]), hasSettings,
                    (c, l) => { called = new List<object> { c, l }; return result; }, rejected);
                voices.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["ok"] = ok, ["refused"] = rejected, ["called"] = called,
                });
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["names"] = names, ["avatars"] = avatars, ["prefs"] = prefs, ["gets"] = gets, ["voices"] = voices,
            };
            CheckStr("panelsession", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("panelsession 对拍 " + n + " 项");
        return n;
    }
}
