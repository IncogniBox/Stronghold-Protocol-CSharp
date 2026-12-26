// Stronghold.Sim.Parity / ServerNoticesParity.cs
//
// server/notices.js 的对拍：引擎公告（CHANGELOG 文本）、包声明判据、合并体。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareServerNotices(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            var outs = new List<object>();
            Func<string, object> parser = text =>
            {
                if (text == "{ nope") throw new Exception("parse failed");
                using var d = JsonDocument.Parse(text);
                return FromJson(d.RootElement);
            };

            if (name == "servernoticesengine")
            {
                foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                {
                    string text = cs.GetProperty("text").GetString();
                    double limit = cs.GetProperty("name").GetString() == "overflow-limit" ? 2 : ServerNotices.ANNOUNCEMENTS;
                    outs.Add(ServerNotices.EngineAnnouncements(text, limit));
                }
            }
            else if (name == "servernoticesissues")
            {
                var files = spec.GetProperty("files");
                foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                {
                    var pack = FromJson(cs.GetProperty("pack")) as Dictionary<string, object>
                               ?? new Dictionary<string, object>(StringComparer.Ordinal);
                    string dir = cs.GetProperty("dir").GetString();
                    outs.Add(ServerNotices.NoticesIssues(pack, dir, new NoticeFixtureFs(files), parser));
                }
            }
            else if (name == "servernoticesworkshop")
            {
                var files = spec.GetProperty("files");
                foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                {
                    var packs = new List<object>();
                    if (cs.TryGetProperty("packs", out var arr) && arr.ValueKind == JsonValueKind.Array)
                        foreach (var p in arr.EnumerateArray()) packs.Add(FromJson(p));
                    var loaded = new Dictionary<string, object>(StringComparer.Ordinal) { ["packs"] = packs };
                    string changelog = cs.TryGetProperty("changelog", out var cl) ? cl.GetString() : "changelog-simple.md";
                    string text = NoticeFixtureText(files, "/fixture/" + changelog);
                    outs.Add(ServerNotices.WorkshopNotices(loaded, text, new NoticeFixtureFs(files), parser));
                }
            }
            else { Fail("servernotices: unknown check " + name); }

            CheckStr(name, Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("servernotices 对拍 " + n + " 项");
        return n;
    }

    static string NoticeFixtureText(JsonElement files, string abs)
        => files.ValueKind == JsonValueKind.Object && files.TryGetProperty(abs, out var v)
            ? v.GetString() : null;

    sealed class NoticeFixtureFs : IWorkshopAssetsFs
    {
        readonly JsonElement _files;
        public NoticeFixtureFs(JsonElement files) { _files = files; }
        public bool IsFile(string abs) => _files.TryGetProperty(abs, out _);
        public string ReadText(string abs) => NoticeFixtureText(_files, abs);
        public string HashFile(string abs) => throw new Exception("ENOENT");
        public List<string> ListDirectory(string abs) => new List<string>();
        public bool IsDirectory(string abs) => false;
    }
}
