// Stronghold.Sim.Parity / ServerDataLoadParity.cs
//
// server/data.js `loadData` 的装载判据对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareServerDataLoad(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var files = spec.GetProperty("files");
            var expected = new List<string>();
            foreach (var e in spec.GetProperty("expected").EnumerateArray()) expected.Add(e.GetString());
            var cases = new List<object>();

            foreach (var cs in spec.GetProperty("cases").EnumerateArray())
            {
                string dirName = cs.GetProperty("dir").GetString();
                string dir = dirName == "missing" ? "/fixture/nope" : "/fixture/" + dirName;
                var logs = new List<object>();
                Func<string, object> parser = text =>
                {
                    if (text == "{ nope") throw new Exception("parse failed");
                    using var d = JsonDocument.Parse(text);
                    return FromJson(d.RootElement);
                };
                var data = ServerDataLoad.LoadData(dir, new LoadFs(files), parser, expected,
                    m => logs.Add("warn:" + m), m => logs.Add("error:" + m));

                var keys = new List<string>(data.Keys);
                keys.Sort(StringComparer.Ordinal);
                var keyObjs = new List<object>();
                foreach (var k in keys) keyObjs.Add(k);
                cases.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["keys"] = keyObjs, ["data"] = data, ["logs"] = logs,
                });
            }

            // 覆盖层写回：用 spec 里的 merged 表
            var overlayLogs = new List<object>();
            Func<string, object> parser2 = text =>
            {
                if (text == "{ nope") throw new Exception("parse failed");
                using var d = JsonDocument.Parse(text);
                return FromJson(d.RootElement);
            };
            var baseData = ServerDataLoad.LoadData("/fixture/d0", new LoadFs(files), parser2,
                new List<string> { "config" }, m => overlayLogs.Add("warn:" + m), m => overlayLogs.Add("error:" + m));
            var merged = FromJson(spec.GetProperty("overlay")) as Dictionary<string, object>;
            var overlaid = ServerDataLoad.LoadData("/fixture/d0", new LoadFs(files), parser2,
                new List<string> { "config" }, _ => { }, _ => { }, _ => merged);
            var overKeys = new List<string>(overlaid.Keys);
            overKeys.Sort(StringComparer.Ordinal);
            var overKeyObjs = new List<object>();
            foreach (var k in overKeys) overKeyObjs.Add(k);

            var got = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["cases"] = cases,
                ["overlay"] = overKeyObjs,
            };
            CheckStr("serverdataload", Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("serverdataload 对拍 " + n + " 项");
        return n;
    }

    sealed class LoadFs : IWorkshopAssetsFs
    {
        readonly JsonElement _files;
        public LoadFs(JsonElement files) { _files = files; }

        public List<string> ListDirectory(string dir)
        {
            if (dir == "/fixture/nope") return null;
            string prefix = dir + "/";
            var names = new List<string>();
            foreach (var prop in _files.EnumerateObject())
            {
                if (!prop.Name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                string rest = prop.Name.Substring(prefix.Length);
                if (rest.Contains('/')) continue;
                if (!names.Contains(rest)) names.Add(rest);
            }
            return names;
        }

        public bool IsFile(string abs) => _files.TryGetProperty(abs, out _);
        public string ReadText(string abs) => _files.TryGetProperty(abs, out var v) ? v.GetString() : null;
        public string HashFile(string abs) => throw new Exception("ENOENT");
        public bool IsDirectory(string abs) => false;
    }
}
