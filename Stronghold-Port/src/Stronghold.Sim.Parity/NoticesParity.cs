// Stronghold.Sim.Parity / NoticesParity.cs
//
// shared/plugins/notices.js（插件公告）的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareNotices(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var notices = spec.GetProperty("notices").EnumerateArray().Select(FromJson).ToList();
            var docs = spec.GetProperty("docs").EnumerateArray().Select(FromJson).ToList();
            var pairs = spec.GetProperty("pairs").EnumerateArray()
                .Select(x => (a: FromJson(x[0]) as Dictionary<string, object>, b: FromJson(x[1]) as Dictionary<string, object>)).ToList();
            var l10n = spec.GetProperty("l10n").EnumerateArray().ToList();
            var cap = spec.GetProperty("cap");
            var plugins = spec.GetProperty("plugins").EnumerateArray().Select(FromJson).ToList();

            object CapView(List<object> entries) => entries.Select(e =>
            {
                var d = e as Dictionary<string, object>;
                return (object)KitShared.M("id", KitShared.Get(d, "id"), "hasNotices", d != null && d.ContainsKey("notices"),
                    "ids", KitShared.Get(d, "notices") is List<object> ns
                        ? ns.Select(x => KitShared.Get(x as Dictionary<string, object>, "id")).ToList() : null);
            }).ToList();

            var view = Notices.NoticeView(plugins[2], "en", new List<object> { "pb/b1" },
                p => KitShared.Get(p, "name") is string nm && nm.Length > 0 ? nm : Convert.ToString(KitShared.Get(p, "id")));

            var stores = new List<Func<string, string>>
            {
                null,
                _ => "[\"a\",\"b\"]",
                _ => "not json",
                _ => "{\"x\":1}",
                _ => "[\"a\",1,\"\",\"" + new string('x', 81) + "\"]",
                _ => throw new Exception("boom"),
            };
            var w1 = new List<object>();
            var wSeen = Notices.WriteSeen(new[] { "a", "b" }, (k, v) => w1.Add(new List<object> { k, v }));
            var w2 = new List<object>();
            var mark = Notices.MarkSeen(new object[] { "c" }, _ => "[\"a\"]", (k, v) => w2.Add(new List<object> { k, v }));
            var w3 = new List<object>();
            var wFail = Notices.WriteSeen(new[] { "a" }, (k, v) => throw new Exception("no"));

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["limits"] = Notices.NOTICE_LIMITS,
                ["seenKey"] = Notices.NOTICES_SEEN_KEY,
                ["isDate"] = new List<object> { "2024-02-29", "2023-02-29", "2024-2-9", "2024-13-01", "0000-01-01",
                    "2024-00-10", 5.0, null }.Select(x => (object)Notices.IsNoticeDate(x)).ToList(),
                ["read"] = notices.Select(x => (object)Notices.ReadNotices(x)).ToList(),
                ["doc"] = docs.Select(x => (object)Notices.ManifestTextWithoutNotices(x)).ToList(),
                ["compare"] = pairs.Select(p => (object)(double)Notices.CompareNotices(p.a, p.b)).ToList(),
                ["cap"] = new List<object>
                {
                    CapView(Notices.CapCatalogueNotices(FromJson(cap.GetProperty("entries")) as List<object>)),
                    CapView(Notices.CapCatalogueNotices(FromJson(cap.GetProperty("big")) as List<object>)),
                },
                ["collect"] = plugins.Select(p => (object)Notices.CollectNotices(p).Select(x =>
                {
                    var d = (Dictionary<string, object>)x;
                    return (object)KitShared.M("pluginId", KitShared.Get(d, "pluginId"), "id", KitShared.Get(d, "id"),
                        "date", KitShared.Get(d, "date") is string ds ? ds : null);
                }).ToList()).ToList(),
                ["l10n"] = l10n.Select(x => (object)Notices.LocalizeNotice(
                    FromJson(x[0]) as Dictionary<string, object>, FromJson(x[1]), null)).ToList(),
                ["view"] = new List<object> { view },
                ["seen"] = stores.Select(s => (object)Notices.ReadSeen(s).Cast<object>().ToList()).ToList(),
                ["write"] = new List<object>
                {
                    wSeen, w1, new Dictionary<string, object>(StringComparer.Ordinal), mark.Cast<object>().ToList(), w2, wFail, w3,
                },
            };
            CheckStr("notices", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("notices pure: " + n + " 项");
        return n;
    }
}

