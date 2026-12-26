// Stronghold.Sim.Parity / EmoteCatalogParity.cs
//
// shared/constants.js 的表情目录与 ui/emotes.js 的取美术助手对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareEmoteCatalog(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            Func<string, string, List<string>> artUrls = (group, pic) => pic == "pic_sorry_battle"
                ? new List<string>()
                : new List<string>
                {
                    pic == "pic_distrust_battle" ? null : "local/" + group + "/" + pic,
                    "mirror/" + group + "/" + pic,
                };

            List<object> ids = spec.GetProperty("ids").EnumerateArray().Select(FromJson).ToList();

            var info = ids.Select(id =>
            {
                var e = EmoteCatalog.EmoteInfo(id);
                return (object)(e == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = e.id, ["sortId"] = e.sortId, ["picId"] = e.picId,
                    ["label"] = e.label, ["themeId"] = e.themeId, ["dir"] = e.dir,
                });
            }).ToList();

            var pending = spec.GetProperty("statuses").EnumerateArray().Select(s =>
            {
                string local = s[0].GetString(), assets = s[1].GetString();
                return (object)EmoteCatalog.ArtManifestsPending(name => name == "local" ? local : assets);
            }).ToList();

            var saves = new List<object>();
            foreach (var s in spec.GetProperty("saves").EnumerateArray())
            {
                string saved = null;
                EmoteCatalog.RememberTheme(FromJson(s), (k, v) => saved = v);
                saves.Add(saved);
            }

            var sprites = spec.GetProperty("sprites").EnumerateArray()
                .Select(s => (object)EmoteCatalog.EmoteUiSprite(s.GetString(),
                    (g, name) => name == "nope" ? null : "/ui/battle/" + name + ".png"))
                .ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["themes"] = ThemesOut(),
                ["catalog"] = CatalogOut(),
                ["ids"] = EmoteCatalog.EMOTES.Cast<object>().ToList(),
                ["info"] = info,
                ["themeOf"] = ids.Select(EmoteCatalog.EmoteThemeOf).Cast<object>().ToList(),
                ["labelOf"] = ids.Select(EmoteCatalog.EmoteLabel).Cast<object>().ToList(),
                ["groups"] = ids.Select(EmoteCatalog.EmoteArtGroup).Cast<object>().ToList(),
                ["paths"] = ids.Select(EmoteCatalog.EmoteArtPath).Cast<object>().ToList(),
                ["urls"] = ids.Select(id => (object)EmoteCatalog.EmoteArtUrls(id, artUrls).Cast<object>().ToList()).ToList(),
                ["urlFirst"] = ids.Select(id => (object)EmoteCatalog.EmoteArtUrl(id, artUrls)).ToList(),
                ["pending"] = pending,
                ["saves"] = saves,
                ["sprites"] = sprites,
            };
            CheckStr("emotecatalog", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("emotecatalog 对拍 " + n + " 项");
        return n;
    }

    static List<object> ThemesOut()
        => EmoteCatalog.THEMES.Select(t => (object)new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["themeId"] = t.themeId, ["dir"] = t.dir, ["sortId"] = t.sortId,
            ["isBasic"] = t.isBasic, ["name"] = t.name,
            ["emotes"] = t.emotes.Select(e => (object)new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = e.id, ["sortId"] = e.sortId, ["picId"] = e.picId, ["label"] = e.label,
            }).ToList(),
        }).ToList();

    static List<object> CatalogOut()
        => EmoteCatalog.CATALOG.Select(e => (object)new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["id"] = e.id, ["sortId"] = e.sortId, ["picId"] = e.picId,
            ["label"] = e.label, ["themeId"] = e.themeId, ["dir"] = e.dir,
        }).ToList();
}
