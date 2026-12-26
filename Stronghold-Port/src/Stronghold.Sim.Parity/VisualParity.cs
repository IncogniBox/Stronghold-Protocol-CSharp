// Stronghold.Sim.Parity / VisualParity.cs
//
// shared/plugins/visual.js 的对拍：overlay / 锁 / 定位 / 集的文档 / 铺写 / 合并 / 视觉哈希 / 文档校验。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static object VisualKindProj(object kind)
    {
        if (kind is string s) return s;
        var k = (Visual.Kind)kind;
        var d = new Dictionary<string, object>(StringComparer.Ordinal);
        if (k.fields != null)
        {
            var fields = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in k.fields) fields[kv.Key] = VisualKindProj(kv.Value);
            d["fields"] = fields;
        }
        else
        {
            d["each"] = VisualKindProj(k.each);
            d["key"] = new Dictionary<string, object>(StringComparer.Ordinal);
            if (k.max.HasValue) d["max"] = k.max.Value;
            if (k.keyName != null) d["keyName"] = k.keyName;
            if (k.keyProblem) d["keyProblem"] = true;
        }
        return d;
    }

    static string VisualContainersProj()
    {
        var list = new List<object>();
        foreach (var c in Visual.ASSET_CONTAINERS)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            d["path"] = c.path.Cast<object>().ToList();
            d["record"] = VisualKindProj(c.record);
            if (c.keys != null) d["keys"] = c.keys.Cast<object>().ToList();
            list.Add(d);
        }
        return Canon(list);
    }

    static string VisualLocProj(Visual.AssetLocation loc)
    {
        if (loc == null) return "null";
        var d = new Dictionary<string, object>(StringComparer.Ordinal);
        d["container"] = loc.container.Cast<object>().ToList();
        d["key"] = loc.key;
        d["field"] = loc.field.Cast<object>().ToList();
        d["kind"] = VisualKindProj(loc.kind);
        return Canon(d);
    }

    static string VisualSetProj(Visual.PreparedSet set)
    {
        var ops = new List<object>();
        foreach (var o in set.ops)
        {
            if (o.isFrom)
            {
                ops.Add(KitShared.M("at", o.at, "from", o.from));
                continue;
            }
            bool valueU = ReferenceEquals(o.value, Visual.Undefined);
            ops.Add(KitShared.M("at", o.at, "value", valueU ? null : o.value, "valueU", valueU,
                "urls", o.urls, "after", o.after != null ? o.after.at : null));
        }
        return Canon(KitShared.M("ops", ops, "urls", set.urls.Cast<object>().ToList(),
            "dropped", set.dropped.Cast<object>().ToList(), "droppedCount", set.droppedCount));
    }

    static int CompareVisual(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var spec = doc.RootElement.GetProperty("checks")[0].GetProperty("spec");
        int n = 0;

        var c = spec.GetProperty("constants");
        Check("visual.VISUAL_HASH_VERSION", Visual.VISUAL_HASH_VERSION, c.GetProperty("VISUAL_HASH_VERSION").GetDouble());
        Check("visual.VS_URL_DIGITS", Visual.VS_URL_DIGITS, c.GetProperty("VS_URL_DIGITS").GetDouble());
        Check("visual.FILE_URL_DIGITS", Visual.FILE_URL_DIGITS, c.GetProperty("FILE_URL_DIGITS").GetDouble());
        Check("visual.LOCK_VERSION", Visual.LOCK_VERSION, c.GetProperty("LOCK_VERSION").GetDouble());
        CheckStr("visual.PLUGIN_FILES_URL", Visual.PLUGIN_FILES_URL, c.GetProperty("PLUGIN_FILES_URL").GetString());
        CheckStr("visual.VISUAL_SETS_URL", Visual.VISUAL_SETS_URL, c.GetProperty("VISUAL_SETS_URL").GetString());
        CheckStr("visual.VISUAL_DOC_FILE", Visual.VISUAL_DOC_FILE, c.GetProperty("VISUAL_DOC_FILE").GetString());
        CheckStr("visual.LOCK_FILE", Visual.LOCK_FILE, c.GetProperty("LOCK_FILE").GetString());
        CheckStr("visual.VISUAL_LIMITS", Canon(Visual.VISUAL_LIMITS), Canon(FromJson(c.GetProperty("VISUAL_LIMITS"))));
        CheckStr("visual.LOCK_LIMITS", Canon(Visual.LOCK_LIMITS), Canon(FromJson(c.GetProperty("LOCK_LIMITS"))));
        CheckStr("visual.ASSET_CONTAINERS", VisualContainersProj(), Canon(FromJson(c.GetProperty("ASSET_CONTAINERS"))));
        n += 11;

        foreach (var k in spec.GetProperty("keys").EnumerateArray())
        {
            var v = FromJson(k.GetProperty("v"));
            bool got = k.GetProperty("fn").GetString() == "skin" ? Visual.IsSkinKey(v) : Visual.IsAssetKey(v);
            CheckStr("visual.key." + k.GetProperty("fn").GetString(), Canon(got),
                k.GetProperty("out").GetBoolean() ? "true" : "false");
            n++;
        }

        var tree = FromJson(spec.GetProperty("tree"));
        foreach (var g in spec.GetProperty("getPath").EnumerateArray())
        {
            var p = (List<object>)FromJson(g.GetProperty("path"));
            var v = Visual.GetPath(tree, p);
            bool found = !ReferenceEquals(v, Visual.Undefined);
            CheckStr("visual.getPath.found", found ? "true" : "false", g.GetProperty("found").GetBoolean() ? "true" : "false");
            CheckStr("visual.getPath.value", ReferenceEquals(v, Visual.Undefined) ? "null" : Canon(v),
                g.GetProperty("out").GetString());
            n += 2;
        }

        foreach (var o in spec.GetProperty("overlays").EnumerateArray())
        {
            var ctx = new Dictionary<string, object>(StringComparer.Ordinal);
            var vanillaEl = o.GetProperty("vanilla");
            if (vanillaEl.ValueKind != JsonValueKind.Null) ctx["vanilla"] = FromJson(vanillaEl);
            var permsEl = o.GetProperty("permissions");
            if (permsEl.ValueKind != JsonValueKind.Null) ctx["permissions"] = FromJson(permsEl);
            var hasEl = o.GetProperty("has");
            if (hasEl.ValueKind != JsonValueKind.Null)
            {
                var set = new HashSet<string>(StringComparer.Ordinal);
                foreach (var h in hasEl.EnumerateArray()) set.Add(h.GetString());
                ctx["has"] = (Func<string, bool>)(rel => set.Contains(rel));
            }
            var got = Visual.ReadAssetOverlay(FromJson(o.GetProperty("assets")), ctx);
            CheckStr("visual.overlay[" + o.GetProperty("name").GetString() + "]", Canon(got), o.GetProperty("out").GetString());
            n++;
        }

        foreach (var l in spec.GetProperty("locks").EnumerateArray())
        {
            var got = Visual.ReadPluginLock(FromJson(l.GetProperty("raw")));
            CheckStr("visual.lock[" + l.GetProperty("name").GetString() + "]", Canon(got), l.GetProperty("out").GetString());
            n++;
        }

        foreach (var a in spec.GetProperty("attach").EnumerateArray())
        {
            var ops = (List<object>)FromJson(a.GetProperty("ops"));
            var raw = FromJson(a.GetProperty("raw"));
            var lockObj = Visual.ReadPluginLock(raw)["lock"] as Dictionary<string, object>;
            var shaMap = (Dictionary<string, object>)FromJson(a.GetProperty("sha"));
            var got = Visual.AttachSpineMeta(ops, lockObj,
                rel => shaMap != null && shaMap.TryGetValue(rel, out var h) ? (string)h : null);
            CheckStr("visual.attach[" + a.GetProperty("name").GetString() + "]", Canon(got), a.GetProperty("out").GetString());
            n++;
        }

        foreach (var l in spec.GetProperty("locate").EnumerateArray())
        {
            var loc = Visual.LocateAssetPath(FromJson(l.GetProperty("at")));
            CheckStr("visual.locate", VisualLocProj(loc), l.GetProperty("out").GetString());
            n++;
        }

        foreach (var p in spec.GetProperty("prepare").EnumerateArray())
        {
            var got = Visual.PrepareVisualDoc(FromJson(p.GetProperty("doc")));
            CheckStr("visual.prepare[" + p.GetProperty("name").GetString() + "]", VisualSetProj(got),
                p.GetProperty("out").GetString());
            n++;
        }

        foreach (var l in spec.GetProperty("lay").EnumerateArray())
        {
            var baseM = FromJson(l.GetProperty("base"));
            var sets = new List<Visual.PreparedSet>();
            foreach (var d in l.GetProperty("docs").EnumerateArray())
                sets.Add(Visual.PrepareVisualDoc(FromJson(d)));
            HashSet<string> failed = null;
            var failedEl = l.GetProperty("failed");
            if (failedEl.ValueKind != JsonValueKind.Null)
            {
                failed = new HashSet<string>(StringComparer.Ordinal);
                foreach (var f in failedEl.EnumerateArray()) failed.Add(f.GetString());
            }
            var got = Visual.LayVisualOps(baseM, sets, failed);
            var proj = KitShared.M("manifest", got["manifest"], "dropped", got["dropped"], "baseAfter", baseM);
            CheckStr("visual.lay[" + l.GetProperty("name").GetString() + "]", Canon(proj),
                l.GetProperty("out").GetString());
            n++;
        }

        foreach (var a in spec.GetProperty("apply").EnumerateArray())
        {
            var ops = new List<object>();
            var opsEl = a.GetProperty("ops");
            if (opsEl.ValueKind == JsonValueKind.Array)
                foreach (var e in opsEl.EnumerateArray())
                {
                    if (e.ValueKind == JsonValueKind.Null) { ops.Add(null); continue; }
                    var o = (Dictionary<string, object>)FromJson(e);
                    if (e.TryGetProperty("del", out _)) o["value"] = Visual.Undefined;
                    ops.Add(o);
                }
            var got = Visual.ApplyOps(FromJson(a.GetProperty("manifest")), ops);
            CheckStr("visual.apply[" + a.GetProperty("name").GetString() + "]", Canon(got),
                a.GetProperty("out").GetString());
            n++;
        }

        foreach (var m in spec.GetProperty("merge").EnumerateArray())
        {
            var got = Visual.MergePluginOps((List<object>)FromJson(m.GetProperty("plugins")));
            CheckStr("visual.merge[" + m.GetProperty("name").GetString() + "]", Canon(got),
                m.GetProperty("out").GetString());
            n++;
        }

        foreach (var w in spec.GetProperty("writes").EnumerateArray())
        {
            CheckStr("visual.writes[" + w.GetProperty("name").GetString() + "]",
                Visual.WritesHashOf(FromJson(w.GetProperty("ops"))), w.GetProperty("out").GetString());
            n++;
        }

        foreach (var v in spec.GetProperty("visual").EnumerateArray())
        {
            CheckStr("visual.visual[" + v.GetProperty("name").GetString() + "]",
                Visual.VisualHashOf((Dictionary<string, object>)FromJson(v.GetProperty("parts"))),
                v.GetProperty("out").GetString());
            n++;
        }

        foreach (var ck in spec.GetProperty("check").EnumerateArray())
        {
            var got = Visual.CheckVisualDoc(FromJson(ck.GetProperty("doc")), FromJson(ck.GetProperty("vs")));
            var want = ck.GetProperty("out");
            if (want.ValueKind == JsonValueKind.Null)
            {
                if (got != null) Fail("visual.check[" + ck.GetProperty("name").GetString() + "] got=" + got + " want=null");
            }
            else
            {
                CheckStr("visual.check[" + ck.GetProperty("name").GetString() + "]", got, want.GetString());
            }
            n++;
        }

        Console.WriteLine("visual 对拍 " + n + " 项");
        return n;
    }
}
