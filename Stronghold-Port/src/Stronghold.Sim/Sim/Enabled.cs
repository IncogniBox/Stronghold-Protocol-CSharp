// Stronghold.Sim / Enabled.cs
//
// 逐行移植自 shared/enabled.js：pack.json 的启用声明。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class Enabled
    {
        /// <summary>拒绝码：enabled 这一格的具名失败。</summary>
        public const string ENABLED_BAD_SHAPE = "ENABLED_BAD_SHAPE";
        /// <summary>装载期跳过一个被显式关掉的包时用的码。</summary>
        public const string ENABLED_SKIP_CODE = "ENABLED_FALSE";
        /// <summary>这一格在 pack.json 里的键名。</summary>
        public const string ENABLED_FIELD = "enabled";

        static Dictionary<string, object> Fail(string error, string detail)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ok"] = false, ["error"] = error, ["detail"] = detail,
            };

        /// <summary>读 pack.json.enabled（declared=false 表示作者没写这一格）。</summary>
        public static Dictionary<string, object> ParseEnabledDecl(object raw, bool declared = true)
        {
            if (!declared) return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ok"] = true, ["value"] = true, ["declared"] = false,
            };
            if (!(raw is bool b))
            {
                string shown = raw == null ? "null" : raw is List<object> ? "an array"
                    : raw is string ? "string" : raw is double ? "number" : raw is Dictionary<string, object> ? "object" : "unknown";
                return Fail(ENABLED_BAD_SHAPE,
                    "\"enabled\" must be a boolean (true = this pack participates, false = skipped at load time) — got " + shown + ". "
                    + "Only a real boolean is read: a truthy non-boolean would be a silent disagreement between what the author wrote and what the loader does");
            }
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ok"] = true, ["value"] = b, ["declared"] = true,
            };
        }

        /// <summary>这个包是否参与装载。</summary>
        public static Dictionary<string, object> PackEnabled(Dictionary<string, object> manifest)
        {
            // JS: manifest && manifest.enabled —— manifest 为 null 时得到 null（不是 undefined）
            Dictionary<string, object> parsed;
            if (manifest == null) parsed = ParseEnabledDecl(null);
            else if (manifest.TryGetValue(ENABLED_FIELD, out var raw)) parsed = ParseEnabledDecl(raw);
            else parsed = ParseEnabledDecl(null, false);
            if (!(bool)parsed["ok"])
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["enabled"] = false,
                    ["reason"] = (string)parsed["error"] + ": " + (string)parsed["detail"],
                };
            if (!(bool)parsed["value"])
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["enabled"] = false,
                    ["reason"] = ENABLED_SKIP_CODE + ": pack.json sets \"enabled\": false — this pack is installed but not participating (delete the directory to uninstall; set true to bring it back)",
                };
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["enabled"] = true, ["reason"] = null,
            };
        }
    }
}
