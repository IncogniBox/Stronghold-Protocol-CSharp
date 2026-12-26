// Stronghold.Sim / WorkshopHooks.cs
//
// 逐行移植自原工程 server/workshop.js `loadWorkshopHooks(...)`（1503–1561）：预派发钩子的装配链。
//   * 逐包（`byPackId`）取 `server.preDispatch`；`preDispatchIssues` 复判（路径 / 可读 / 策略是 JSON 对象 / 拦截类型），
//     失败的那条文案追加「装载期已拒绝」的说明；
//   * 策略文件再解析一次（失败 ⇒ `PREDISPATCH_BAD_POLICY`）；
//   * import 模块（宿主）、取 `createPreDispatch` 或 default（都没有 ⇒ `PREDISPATCH_BAD_MODULE`）、
//     跑一次模块自检 `validateHookPolicy`（拒绝 ⇒ `PREDISPATCH_BAD_POLICY`）。
// import 与工厂对象由宿主提供（IWorkshopHookHost），本层只做判据与记账。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public interface IWorkshopHookHost
    {
        /// <summary>`await import(fileUrl)`；失败时抛异常。</summary>
        object ImportModule(string absPath);

        /// <summary>`typeof module.createPreDispatch === 'function'`。</summary>
        bool HasCreatePreDispatch(object module);

        /// <summary>`typeof module.default === 'function'`。</summary>
        bool HasDefaultFunction(object module);

        /// <summary>`createPreDispatch`（或 default）本身；调用方拿到的不透明对象。</summary>
        object CreateFactory(object module);

        /// <summary>模块的 `validatePolicy` 导出；没有时 null。</summary>
        Func<object, object> ValidatePolicyOf(object module);
    }

    public static class WorkshopHooks
    {
        public const string LOADER_BACKSTOP =
            " (the loader already refuses the whole pack for this; reaching here means the pack changed on disk after it was listed, or the loader object was hand-built)";

        public const string UNAVAILABLE =
            " (the declared hook cannot be installed, so the startup assembly path drops this pack from the loaded set — " +
            "a pack that declares a gate it does not have must not look loaded)";

        public sealed class HooksResult
        {
            public List<object> Hooks = new List<object>();
            public List<object> Errors = new List<object>();
        }

        public static HooksResult PlanHooks(Dictionary<string, object> loaded, string defaultWorkshopDir,
            IWorkshopAssetsFs fs, Func<string, bool> isProtocolType, Func<string, object> parseJson,
            IWorkshopHookHost host)
        {
            var res = new HooksResult();
            var packs = loaded != null && loaded.TryGetValue("packs", out var pv) ? pv as List<object> : null;
            var ordered = new List<Dictionary<string, object>>();
            if (packs != null)
                foreach (var raw in packs)
                    if (raw is Dictionary<string, object> d) ordered.Add(d);
            ordered.Sort((a, b) => string.CompareOrdinal(JsString(Get(a, "id")), JsString(Get(b, "id"))));

            foreach (var pack in ordered)
            {
                var server = Get(pack, "server") as Dictionary<string, object>;
                var decl = Get(server, "preDispatch") as Dictionary<string, object>;
                if (decl == null) continue;
                string dir = ResolveDir(pack, defaultWorkshopDir);

                var issues = WorkshopLoadChecks.PreDispatchIssues(pack, dir, fs, isProtocolType, parseJson);
                if (issues.Count > 0)
                {
                    var first = issues[0] as Dictionary<string, object>;
                    res.Errors.Add(Error(JsString(Get(pack, "id")), Get(first, "code"),
                        JsString(Get(first, "reason")) + LOADER_BACKSTOP));
                    continue;
                }

                string moduleRel = JsString(Get(decl, "module"));
                string policyRel = JsString(Get(decl, "policy"));
                string moduleAbs = dir + "/" + moduleRel;
                string policyAbs = dir + "/" + policyRel;

                string text = fs != null ? fs.ReadText(policyAbs) : null;
                object policy;
                try
                {
                    if (text == null) throw new Exception("ENOENT");
                    if (parseJson == null) throw new Exception("no JSON parser injected");
                    policy = parseJson(text);
                }
                catch (Exception err)
                {
                    res.Errors.Add(Error(JsString(Get(pack, "id")), "PREDISPATCH_BAD_POLICY",
                        "server.preDispatch.policy \"" + policyRel + "\" is not readable JSON: " + err.Message));
                    continue;
                }

                object module;
                try
                {
                    if (host == null) throw new Exception("no module host");
                    module = host.ImportModule(moduleAbs);
                }
                catch (Exception err)
                {
                    res.Errors.Add(Error(JsString(Get(pack, "id")), "PREDISPATCH_BAD_MODULE",
                        "server.preDispatch.module \"" + moduleRel + "\" failed to import: " + err.Message + UNAVAILABLE));
                    continue;
                }

                if (!(host.HasCreatePreDispatch(module) || host.HasDefaultFunction(module)))
                {
                    res.Errors.Add(Error(JsString(Get(pack, "id")), "PREDISPATCH_BAD_MODULE",
                        "server.preDispatch.module \"" + moduleRel +
                        "\" must export createPreDispatch(deps) (or default-export that function)" + UNAVAILABLE));
                    continue;
                }

                string refusal = WorkshopLoadChecks.ValidateHookPolicy(host.ValidatePolicyOf(module), policy);
                if (refusal != null)
                {
                    res.Errors.Add(Error(JsString(Get(pack, "id")), "PREDISPATCH_BAD_POLICY",
                        "server.preDispatch.module \"" + moduleRel + "\" refused its own policy \"" + policyRel + "\": " +
                        refusal + UNAVAILABLE));
                    continue;
                }

                var intercepts = new List<object>();
                if (Get(decl, "intercepts") is List<object> list) intercepts.AddRange(list);
                res.Hooks.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["pack"] = Get(pack, "id"),
                    ["module"] = Get(decl, "module"),
                    ["policyFile"] = Get(decl, "policy"),
                    ["policy"] = policy,
                    ["intercepts"] = intercepts,
                    ["create"] = host.CreateFactory(module),
                });
            }
            return res;
        }

        static Dictionary<string, object> Error(string pack, object code, string reason)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["pack"] = pack, ["code"] = code, ["reason"] = reason,
            };

        static object Get(object o, string k) => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;

        static string JsString(object v)
        {
            if (v == null) return "null";
            if (ReferenceEquals(v, JsJson.Undefined)) return "undefined";
            return DataUtils.JsString(v);
        }

        static string ResolveDir(Dictionary<string, object> pack, string defaultWorkshopDir)
        {
            object dir = Get(pack, "dir");
            if (dir is string ds && ds.Length > 0) return Normalize(ds);
            return Normalize(Normalize(defaultWorkshopDir) + "/" + JsString(Get(pack, "id")));
        }

        static string Normalize(string p)
        {
            bool abs = p.StartsWith("/", StringComparison.Ordinal);
            var parts = new List<string>();
            foreach (var seg in p.Split('/'))
            {
                if (seg.Length == 0 || seg == ".") continue;
                if (seg == "..")
                {
                    if (parts.Count > 0) parts.RemoveAt(parts.Count - 1);
                    continue;
                }
                parts.Add(seg);
            }
            return (abs ? "/" : "") + string.Join("/", parts);
        }
    }
}
