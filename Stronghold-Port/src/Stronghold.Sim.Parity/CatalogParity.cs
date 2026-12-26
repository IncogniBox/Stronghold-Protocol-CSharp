// Stronghold.Sim.Parity / CatalogParity.cs
//
// shared/plugins/catalog.js 的对拍：常量 / compareSemver / isCatalogUrl / readCatalog / entryStatus / annotateCatalog。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareCatalog(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var spec = doc.RootElement.GetProperty("checks")[0].GetProperty("spec");
        int n = 0;

        var constants = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["limits"] = Catalog.CATALOG_LIMITS,
            ["fetchMaxBytes"] = Catalog.CATALOG_FETCH_MAX_BYTES,
            ["fields"] = Catalog.CATALOG_FIELDS,
            ["entryFields"] = Catalog.CATALOG_ENTRY_FIELDS,
            ["entryRequired"] = Catalog.CATALOG_ENTRY_REQUIRED,
            ["httpsUrlSource"] = Catalog.HTTPS_URL_SOURCE,
            ["appRangePattern"] = Catalog.APP_RANGE_PATTERN,
        };
        CheckStr("catalog.constants", Canon(constants), spec.GetProperty("constants").GetString());
        n++;

        foreach (var c in spec.GetProperty("semver").EnumerateArray())
        {
            var got = Catalog.CompareSemver(FromJson(c.GetProperty("a")), FromJson(c.GetProperty("b")));
            CheckStr("catalog.semver", Canon(got), c.GetProperty("out").GetString());
            n++;
        }

        foreach (var c in spec.GetProperty("urls").EnumerateArray())
        {
            var got = Catalog.IsCatalogUrl(FromJson(c.GetProperty("value")));
            CheckStr("catalog.urls", Canon(got), c.GetProperty("out").GetString());
            n++;
        }

        foreach (var c in spec.GetProperty("reads").EnumerateArray())
        {
            var got = Catalog.ReadCatalog(FromJson(c.GetProperty("raw")));
            CheckStr("catalog.reads[" + c.GetProperty("name").GetString() + "]", Canon(got), c.GetProperty("out").GetString());
            n++;
        }

        foreach (var c in spec.GetProperty("status").EnumerateArray())
        {
            var entry = (Dictionary<string, object>)FromJson(c.GetProperty("entry"));
            var installed = c.GetProperty("hasInstalled").GetBoolean()
                ? FromJson(c.GetProperty("installed"))
                : Catalog.NotInstalled;
            object appVersion = c.TryGetProperty("hasVersion", out var hv) && hv.GetBoolean()
                ? FromJson(c.GetProperty("version"))
                : null;
            var got = Catalog.EntryStatus(entry, installed, appVersion);
            CheckStr("catalog.status", Canon(got), c.GetProperty("out").GetString());
            n++;
        }

        foreach (var c in spec.GetProperty("annotate").EnumerateArray())
        {
            var catalog = (Dictionary<string, object>)FromJson(c.GetProperty("catalog"));
            var map = (Dictionary<string, object>)FromJson(c.GetProperty("installed"));
            object Installed(string id) => map.TryGetValue(id, out var v) ? v : Catalog.NotInstalled;
            var got = Catalog.AnnotateCatalog(catalog, Installed);
            CheckStr("catalog.annotate", Canon(got), c.GetProperty("out").GetString());
            n++;
        }

        Console.WriteLine("catalog pure: " + n + " 项");
        return n;
    }
}
