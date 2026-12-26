// Stronghold.Sim / ScriptLoad.cs
//
// 逐行移植自原工程 shared/plugins/scriptLoad.js 的纯逻辑面：执行模式、浏览器脚本源、脚本 URL 与描述符校验。
// 真正的原生 ESM 加载（import / fetch）留在宿主；这里只有与安全相关的比较。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class ScriptLoad
    {
        public sealed class ScriptLoadError : Exception
        {
            public ScriptLoadError(string message) : base(message) { }
        }

        static object Get(object o, string k) => KitShared.Get(o, k);

        static string Str(object v)
        {
            if (v is string s) return s;
            if (v is double d) return GameLogicShared.JsNum(d);
            if (v is bool b) return b ? "true" : "false";
            if (v is List<object> l) return string.Join(",", l.Select(x => x == null ? "" : Str(x)));
            if (v is Dictionary<string, object>) return "[object Object]";
            return v == null ? "null" : v.ToString();
        }

        /// <summary>执行模式是哈希描述符的一部分；原生 / 沙箱混用一律失败。</summary>
        public static string ScriptExecution(object scripts)
        {
            var list = scripts as List<object> ?? new List<object>();
            if (list.Count == 0) return null;
            var first = list[0] as Dictionary<string, object>;
            var rawMode = Get(first, "execution");
            object mode = Json.Truthy(rawMode) ? rawMode : "trusted";
            if (!(mode is string ms) || (ms != "sandbox" && ms != "trusted"))
                throw new ScriptLoadError("script execution mode mismatch");
            foreach (var p in list)
            {
                var pd = p as Dictionary<string, object>;
                var ex = Get(pd, "execution");
                var m2 = Json.Truthy(ex) ? ex : "trusted";
                if (!Equals(m2, mode)) throw new ScriptLoadError("script execution mode mismatch");
                if (ms == "sandbox" && !Equals(Get(pd, "class"), "script"))
                    throw new ScriptLoadError("script execution mode mismatch");
            }
            return ms;
        }

        /// <summary>浏览器快照只改写 SDK 别名；页面 / 服务端代码保留原始字节。</summary>
        public static Dictionary<string, object> BrowserScriptSources(Dictionary<string, object> p)
        {
            var m = (Dictionary<string, object>)Json.Parse((string)Get(p, "manifestSource"));
            var entry = Get(m, "entry") as Dictionary<string, object>;
            var sim = Get(entry, "sim");
            var meta = Get(entry, "meta");
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in (Dictionary<string, object>)Get(p, "sources"))
                outp[kv.Key] = Equals(kv.Key, sim) || Equals(kv.Key, meta)
                    ? ScriptCheck.LinkScript((string)kv.Value, "/shared/plugins/sdk.js")
                    : kv.Value;
            return outp;
        }

        public static string ScriptUrl(object cs, object id, object rel)
            => "/cs/" + Identity.CsUrlPart(cs) + "/scripts/" + Str(id) + "/" + Str(rel);

        /// <summary>按组合结果校验真实的 manifest 与每个入口，而不是不可信的索引元数据。</summary>
        public static void VerifyScripts(object scripts, Dictionary<string, object> hashInput)
        {
            ScriptExecution(scripts);
            var list = scripts as List<object> ?? new List<object>();
            var plugins = Get(hashInput, "plugins") as List<object> ?? new List<object>();
            var expected = plugins.Where(p => Json.Truthy(Get(Get(p, "files"), "@script")))
                .Select(p => Get(p, "id")).ToList();
            var gotIds = list.Select(p => Get(p, "id")).ToList();
            if (Notices.Stringify(gotIds) != Notices.Stringify(expected))
                throw new ScriptLoadError("script order or membership mismatch");
            foreach (var pObj in list)
            {
                var p = (Dictionary<string, object>)pObj;
                var pinned = plugins.Select(x => x as Dictionary<string, object>)
                    .FirstOrDefault(x => x != null && Equals(Get(x, "id"), Get(p, "id")));
                if (pinned == null || Sha256.Sha256Hex(Notices.Stringify(p)) != (Get(Get(pinned, "files"), "@script") as string))
                    throw new ScriptLoadError("script descriptor hash mismatch");
                if (pinned == null || Sha256.Sha256Hex(Get(p, "manifestSource")) != (Get(Get(pinned, "files"), "plugin.json") as string))
                    throw new ScriptLoadError("plugin manifest hash mismatch");
                var m = (Dictionary<string, object>)Json.Parse((string)Get(p, "manifestSource"));
                var cls = Get(m, "class");
                if (!((Equals(cls, "script") || Equals(cls, "trusted"))
                      && Equals(cls, Get(p, "class")) && Equals(Get(m, "id"), Get(p, "id"))))
                    throw new ScriptLoadError("not a matching script manifest");
                var entry = Get(m, "entry") as Dictionary<string, object>;
                var rels = new List<object>();
                if (entry != null)
                    foreach (var kv in entry)
                        if (!rels.Contains(kv.Value)) rels.Add(kv.Value);
                var sources = Get(p, "sources") as Dictionary<string, object>;
                foreach (var relObj in rels)
                {
                    var rel = Str(relObj);
                    object src = sources != null && sources.TryGetValue(rel, out var sv) ? sv : null;
                    if (!(src is string) || Sha256.Sha256Hex(src) != (Get(Get(pinned, "files"), rel) as string))
                        throw new ScriptLoadError("plugin entry hash mismatch: " + rel);
                }
                if (Json.Truthy(Get(p, "browserSources"))
                    && Notices.Stringify(Get(p, "browserSources")) != Notices.Stringify(BrowserScriptSources(p)))
                    throw new ScriptLoadError("browser script snapshot mismatch");
            }
        }
    }
}
