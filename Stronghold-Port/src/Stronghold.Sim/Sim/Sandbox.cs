// Stronghold.Sim / Sandbox.cs
//
// 逐行移植自原工程 shared/plugins/sandbox.js 的纯逻辑面：沙箱上限与本地模块路径解析。
// 真正的 SES / Compartment 求值留在宿主；这里只有可判定的路径与图规则。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class Sandbox
    {
        /// <summary>[ASSUMED] 每个插件的沙箱文件数 / 字节上限。</summary>
        public static readonly Dictionary<string, object> SANDBOX_LIMITS = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["files"] = 64.0,
            ["bytes"] = 1024.0 * 1024.0,
        };

        public sealed class SandboxError : Exception
        {
            public readonly string Code;
            public SandboxError(string code, string detail) : base(code + ": " + detail) { Code = code; }
        }

        static readonly Regex LOCAL = new Regex("^[A-Za-z0-9_./-]+\\.m?js\\z", RegexOptions.CultureInvariant);

        /// <summary>插件目录内的本地模块路径（.js / .mjs，没有空段、`.`、`..` 或以点开头的段）。</summary>
        public static bool LocalPath(object path)
        {
            if (!(path is string p) || p.Length > 200 || !LOCAL.IsMatch(p)) return false;
            if (p.StartsWith("/", StringComparison.Ordinal)) return false;
            return p.Split('/').All(seg =>
                seg.Length > 0 && seg != "." && seg != ".." && !seg.StartsWith(".", StringComparison.Ordinal));
        }

        /// <summary>把一条 import 说明符解析成插件目录内的路径；越界一律拒绝。</summary>
        public static string ResolveSandboxImport(object specifier, object referrer)
        {
            if (!(specifier is string spec))
                throw new SandboxError("PLUGIN_SANDBOX_IMPORT", DataUtils.JsString(specifier));
            if (spec == "sp:sdk@1") return spec;
            if (!spec.StartsWith("./", StringComparison.Ordinal) && !spec.StartsWith("../", StringComparison.Ordinal))
                throw new SandboxError("PLUGIN_SANDBOX_IMPORT", spec);
            var parts = DataUtils.JsString(referrer).Split('/').ToList();
            if (parts.Count > 0) parts.RemoveAt(parts.Count - 1);
            foreach (var part in spec.Split('/'))
            {
                if (part == ".") continue;
                if (part == "..")
                {
                    if (parts.Count == 0) throw new SandboxError("PLUGIN_SANDBOX_IMPORT", spec);
                    parts.RemoveAt(parts.Count - 1);
                }
                else parts.Add(part);
            }
            var path = string.Join("/", parts);
            if (!LocalPath(path)) throw new SandboxError("PLUGIN_SANDBOX_IMPORT", spec);
            return path;
        }
    }
}
