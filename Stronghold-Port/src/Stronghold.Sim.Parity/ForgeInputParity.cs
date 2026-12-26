// Stronghold.Sim.Parity / ForgeInputParity.cs
//
// server/plugins/forgeImport.js 的输入层与纯工具层（第 667 批）：
//   stableJson / forgeIdToPluginId / readUntrustedZip（名字规则、大小上限、大小写折叠、前缀冲突、穿越、
//   链接、加密、数据描述符、压缩方法、CRC、ZIP64、包装目录）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateHardLink(string lpFileName, string lpExistingFileName, IntPtr lpSecurityAttributes);

    static int CompareForgeInput(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        try { File.Delete("artifacts/forgeunit-diff.txt"); } catch { }
        // `unit` 用例共用同一份本地官方表（原版 localOfficialUnits 的闭包只加载一次）。
        var unitLoaders = new Dictionary<string, Func<string, List<object>, Dictionary<string, object>>>(StringComparer.Ordinal);
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            string kind = spec.GetProperty("kind").GetString();
            object outs;
            if (kind == "stableJson")
            {
                var values = spec.GetProperty("values").EnumerateArray().Select(FromJson).ToList();
                outs = values.Select(v => (object)JsJson.Stringify(ForgeImport.StableJson(v))).ToList();
            }
            else if (kind == "ids")
            {
                outs = spec.GetProperty("raws").EnumerateArray().Select(FromJson)
                    .Select(r => (object)ForgeImport.ForgeIdToPluginId(r)).ToList();
            }
            else if (kind == "rewrite")
            {
                var ids = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var pair in spec.GetProperty("ids").EnumerateArray())
                    ids[pair[0].GetString()] = pair[1].GetString();
                outs = spec.GetProperty("values").EnumerateArray().Select(FromJson)
                    .Select(v => (object)JsJson.Stringify(ForgeImport.RewriteForgeIds(v, ids))).ToList();
            }
            else if (kind == "records")
            {
                var pack = (Dictionary<string, object>)FromJson(spec.GetProperty("pack"));
                var official = (Dictionary<string, object>)FromJson(spec.GetProperty("official"));
                var skipped = new List<object>();
                var assumed = new List<object>();
                var ctx = new ForgePlanCtx
                {
                    SkipFn = (p, zh, en, code, k, extra) => skipped.Add(new List<object> { p, zh, en, code, k }),
                    AssumeFn = (w, zh, en) => assumed.Add(new List<object> { w, zh, en }),
                };
                var plan = ForgeImport.PlanForgeRecords(
                    file => pack.TryGetValue(file, out var pv) ? pv as Dictionary<string, object> : null,
                    name => official.TryGetValue(name, out var tv) ? tv as Dictionary<string, object> : null,
                    (prefix, id) => prefix + "_" + id,
                    ctx);
                outs = KitShared.M(
                    "records", plan.records.Cast<object>().ToList(),
                    "ids", plan.ids.Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList(),
                    "handled", plan.handled.Cast<object>().ToList(),
                    "additions", plan.additions.Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList(),
                    "skipped", skipped,
                    "assumed", assumed);
            }
            else if (kind == "dir")
            {
                string baseDir = Path.Combine(Path.GetTempPath(), "forge-dir-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(baseDir);
                bool symlinkFailed = false;
                try
                {
                    foreach (var e in spec.GetProperty("entries").EnumerateArray())
                    {
                        string name = e.GetProperty("name").GetString();
                        string abs = Path.Combine(baseDir, name.Replace('/', Path.DirectorySeparatorChar));
                        string sub = e.GetProperty("kind").GetString();
                        if (sub == "dir") Directory.CreateDirectory(abs);
                        else if (sub == "file")
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(abs));
                            File.WriteAllText(abs, e.GetProperty("text").GetString());
                        }
                        else if (sub == "hardlink")
                            CreateHardLink(abs, Path.Combine(baseDir, e.GetProperty("target").GetString()), IntPtr.Zero);
                        else if (sub == "symlink")
                        {
                            try { File.CreateSymbolicLink(abs, Path.Combine(baseDir, e.GetProperty("target").GetString())); }
                            catch { symlinkFailed = true; }
                        }
                    }
                    if (symlinkFailed) outs = KitShared.M("skipped", "symlink not permitted");
                    else
                    {
                        try
                        {
                            var files = ForgeImport.ReadUntrustedDir(baseDir);
                            outs = KitShared.M("ok", true, "files", files.Entries()
                                .Select(kv => (object)new List<object> { kv.Key, Sha256.Sha256Hex(kv.Value) })
                                .OrderBy(x => (string)((List<object>)x)[0], StringComparer.Ordinal).ToList());
                        }
                        catch (ForgeImportError e2)
                        {
                            outs = KitShared.M("ok", false, "code", e2.Code, "detail", e2.Detail);
                        }
                    }
                }
                finally { try { Directory.Delete(baseDir, true); } catch { } }
            }
            else if (kind == "plan")
            {
                string dir = spec.GetProperty("dir").GetString();
                string dataDir = spec.GetProperty("dataDir").GetString();
                bool scripts = spec.TryGetProperty("scripts", out var sc) && sc.ValueKind == JsonValueKind.True;
                try
                {
                    var files = ForgeImport.ReadUntrustedDir(dir);
                    var planned = ForgeImport.PlanForgeImport(files, new ForgePlanOptions
                    {
                        DataDir = dataDir,
                        Vanilla = null,
                        Scripts = scripts,
                        Parse = false,
                    });
                    var meta = new Dictionary<string, object>(planned.meta, StringComparer.Ordinal);
                    var media = (Dictionary<string, byte[]>)meta["media"];
                    meta["media"] = media.Select(kv => (object)new List<object> { kv.Key, Sha256.Sha256Hex(kv.Value) }).ToList();
                    outs = KitShared.M("ok", true, "roles", planned.roles.Cast<object>().ToList(), "meta", meta);
                }
                catch (ForgeImportError e3)
                {
                    outs = KitShared.M("ok", false, "code", e3.Code, "detail", e3.Detail);
                }
            }
            else if (kind == "unit")
            {
                string dataDir = spec.GetProperty("dataDir").GetString();
                string charId = spec.GetProperty("charId").GetString();
                var statuses = spec.GetProperty("statuses").EnumerateArray().Select(FromJson).ToList();
                if (!unitLoaders.TryGetValue(dataDir, out var loader))
                {
                    loader = OfficialUnits.LocalOfficialUnits(dataDir);
                    unitLoaders[dataDir] = loader;
                }
                try
                {
                    var got = loader(charId, statuses);
                    outs = KitShared.M("ok", true, "unit", got["unit"], "version", got["version"]);
                }
                catch (Exception e)
                {
                    outs = KitShared.M("ok", false, "message", e.Message);
                }
            }
            else
            {
                byte[] bytes = Convert.FromBase64String(spec.GetProperty("b64").GetString());
                try
                {
                    var files = ForgeImport.ReadUntrustedZip(bytes);
                    outs = KitShared.M("ok", true, "files", files.Entries()
                        .Select(kv => (object)new List<object> { kv.Key, Sha256.Sha256Hex(kv.Value) })
                        .ToList());
                }
                catch (ForgeImportError e)
                {
                    outs = KitShared.M("ok", false, "code", e.Code, "detail", e.Detail);
                }
            }
            CheckStr("forge", Canon(outs), c.GetProperty("out").GetString());
            if (kind == "unit")
            {
                // 控制台按行截断：对拍失败时补一行首个差异窗口。
                string gotCanon = Canon(outs);
                string wantCanon = c.GetProperty("out").GetString();
                if (gotCanon != wantCanon)
                {
                    int i = 0;
                    while (i < gotCanon.Length && i < wantCanon.Length && gotCanon[i] == wantCanon[i]) i++;
                    int from = Math.Max(0, i - 120);
                    try
                    {
                        File.AppendAllText("artifacts/forgeunit-diff.txt",
                            "DIFF " + spec.GetProperty("label").GetString() + " @" + i
                            + "\n  got : " + gotCanon.Substring(from, Math.Min(260, gotCanon.Length - from))
                            + "\n  want: " + wantCanon.Substring(from, Math.Min(260, wantCanon.Length - from)) + "\n");
                    }
                    catch { }
                }
            }
            n++;
        }
        Console.WriteLine("forge 输入层: " + n + " 项");
        return n;
    }
}
