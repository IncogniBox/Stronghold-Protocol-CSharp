// Stronghold.Server / PackSourceScans.cs
//
// 逐行移植自原工程的四处**装载期源码静态扫描**（都在 `import()` 之前，理由都一样：一个模块的顶层副作用在
// import 那一刻就已经发生了，扫描只能挡在前面）：
//   * `server/modModules.js serverModuleSourceIssues` → `MODULES_BAD_SOURCE`（只取 `SERVER_CODE_FORBIDDEN_GLOBALS`）
//   * `server/battlePack.js battleSourceIssues`       → `BATTLE_BAD_SOURCE` / `BATTLE_BAD_IMPORT`
//   * `server/roomPack.js roomSourceIssues`           → `ROOM_BAD_SOURCE` / `ROOM_BAD_IMPORT`
//   * `server/match/metaPack.js metaSourceIssues`     → `META_BAD_SOURCE` / `META_BAD_IMPORT`
//
// 名单与扫描器是**同一份共享表**（`shared/kitAuthoring.js` → `KitAuthoring.SERVER_CODE_FORBIDDEN_GLOBALS` /
// `KIT_FORBIDDEN_GLOBALS` / `StripComments` / `MentionsIdentifier`），import 白名单是同一份 `KitImports`。
// 文案逐字取自原版（英文），因为它是给包作者看的——与 `MODULES_BAD_ENTRY` 那几条一样。
//
// 每处只回第一条（原版的装载器也是 `errors.push(issues[0])`）。
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Stronghold.Sim;

namespace Stronghold.Server
{
    internal static class PackSourceScans
    {
        /// <summary>`metaPack.js importSpecifiers` 的第一条：`import … from 'x'` / `import 'x'`。</summary>
        static readonly Regex MetaStaticImport =
            new Regex("\\bimport\\s+(?:[\\s\\S]*?\\s+from\\s+)?['\"]([^'\"]+)['\"]", RegexOptions.CultureInvariant);
        /// <summary>同一条的第二条：`import('x')`（specifier 是字面量时才看得见）。</summary>
        static readonly Regex MetaDynamicImport =
            new Regex("\\bimport\\s*\\(\\s*['\"]([^'\"]+)['\"]\\s*\\)", RegexOptions.CultureInvariant);

        /// <summary>一条 `{code, reason}`；`null` = 这条判据放行。</summary>
        public sealed class Issue
        {
            public string Code;
            public string Reason;
        }

        /// <summary>
        /// 按表扫一遍源码，回第一条命中（needle + 为什么）。顺序 = 表顺序（kit 段在前，服务端段在后），
        /// 与 JS 的 `for (const [needle, why] of [...KIT, ...SERVER])` 逐条一致。
        /// </summary>
        static (string needle, string why)? FirstForbidden(string code, bool kitTable, bool serverTable)
        {
            foreach (var table in new[] { kitTable ? KitAuthoring.KIT_FORBIDDEN_GLOBALS : null,
                                          serverTable ? KitAuthoring.SERVER_CODE_FORBIDDEN_GLOBALS : null })
            {
                if (table == null) continue;
                foreach (var entry in table)
                {
                    var pair = entry as List<object>;
                    if (pair == null || pair.Count < 2) continue;
                    var needle = pair[0] as string;
                    if (needle == null) continue;
                    if (KitAuthoring.MentionsIdentifier(code, needle)) return (needle, pair[1] as string ?? "");
                }
            }
            return null;
        }

        /// <summary>`server.modules[*].entry`：只取 `SERVER_CODE_FORBIDDEN_GLOBALS`（时钟 / 随机 / DOM 在 boot /
        /// shutdown / healthz 里是正当的，那一层没有确定性契约）。</summary>
        public static Issue Modules(string source, string packId, string moduleId)
        {
            var code = KitAuthoring.StripComments(source ?? "");
            var hit = FirstForbidden(code, kitTable: false, serverTable: true);
            if (hit == null) return null;
            string suffix = string.IsNullOrEmpty(packId) ? "" : " (\"" + packId + "/" + moduleId + "\")";
            return new Issue
            {
                Code = "MODULES_BAD_SOURCE",
                Reason = "\"" + hit.Value.needle + "\" is not allowed in a server.modules module" + suffix + ": " + hit.Value.why
                    + ". This module is loaded into the server's own process, so the scan runs before the import — read process"
                    + " values through host.metrics (uses: [\"metrics\"]) instead of the global, and keep anything else on the"
                    + " host object the engine hands you (log / io / route / healthz / matchClass)",
            };
        }

        /// <summary>`server.battle.module`：两张表都取，import 只许 `@battle/` 与 `@sim/`（不许包相对 —— 服务端按
        /// `data:` URL 装载，`data:` 没有目录）。</summary>
        public static Issue Battle(string source, string packId)
        {
            var text = source ?? "";
            var code = KitAuthoring.StripComments(text);
            var hit = FirstForbidden(code, kitTable: true, serverTable: true);
            if (hit != null)
                return new Issue
                {
                    Code = "BATTLE_BAD_SOURCE",
                    Reason = "\"" + hit.Value.needle + "\" is not allowed in a server.battle module"
                        + (string.IsNullOrEmpty(packId) ? "" : " (\"" + packId + "\")") + ": " + hit.Value.why,
                };
            foreach (var issue in KitImports.KitImportIssues(text, null, KitImports.BATTLE_IMPORT_TARGETS,
                KitImports.BattleImportAllowedText, allowRelative: false))
                return new Issue
                {
                    Code = "BATTLE_BAD_IMPORT",
                    Reason = issue.reason + "（server.battle 模块的白名单与 kit 不同：只有 @battle/ 与 @sim/）",
                };
            return null;
        }

        /// <summary>`server.room.module`：两张表都取，import 只许 `@sim/` 那三个纯函数模块（包相对照旧放行）。</summary>
        public static Issue Room(string source, string packId)
        {
            var text = source ?? "";
            var code = KitAuthoring.StripComments(text);
            var hit = FirstForbidden(code, kitTable: true, serverTable: true);
            if (hit != null)
                return new Issue
                {
                    Code = "ROOM_BAD_SOURCE",
                    Reason = "\"" + hit.Value.needle + "\" is not allowed in a server.room module"
                        + (string.IsNullOrEmpty(packId) ? "" : " (\"" + packId + "\")") + ": " + hit.Value.why,
                };
            foreach (var issue in KitImports.KitImportIssues(text, null, KitImports.ROOM_IMPORT_TARGETS,
                KitImports.RoomImportAllowedText))
                return new Issue
                {
                    Code = "ROOM_BAD_IMPORT",
                    Reason = issue.reason
                        + "（server.room 模块的白名单比 kit 与 server.battle 都窄：只有 @sim/ 那三个纯函数模块 —— 房间钩子是观察面，拿不到战场辅助函数）",
                };
            return null;
        }

        /// <summary>
        /// `server.meta.module`：两张表都取；`import` 只许指向本包，且**不许爬出包** ——
        /// 深度 = 声明路径的目录层数（`meta/m.mjs` → 1，`m.mjs` → 0）。
        /// </summary>
        public static Issue Meta(string source, string packId, string modulePath)
        {
            var text = source ?? "";
            var code = KitAuthoring.StripComments(text);
            var hit = FirstForbidden(code, kitTable: true, serverTable: true);
            if (hit != null)
                return new Issue
                {
                    Code = "META_BAD_SOURCE",
                    Reason = "\"" + hit.Value.needle + "\" is not allowed in a server.meta module"
                        + (string.IsNullOrEmpty(packId) ? "" : " (\"" + packId + "\")") + ": " + hit.Value.why,
                };
            int depth = (modulePath ?? "").Split('/').Length - 1;
            var specs = new List<string>();
            foreach (Match m in MetaStaticImport.Matches(code)) specs.Add(m.Groups[1].Value);
            foreach (Match m in MetaDynamicImport.Matches(code)) specs.Add(m.Groups[1].Value);
            foreach (var spec in specs)
            {
                if (spec.StartsWith("./", StringComparison.Ordinal) && !spec.StartsWith("../", StringComparison.Ordinal)) continue;
                if (spec.StartsWith("../", StringComparison.Ordinal) && ClimbOf(spec) <= depth) continue;
                return new Issue
                {
                    Code = "META_BAD_IMPORT",
                    Reason = "\"" + spec + "\" is not a file inside this pack: a server.meta module may import only its own"
                        + " pack's files (helpers come from registry.api — see docs/WORKSHOP.md §1.11)",
                };
            }
            return null;
        }

        /// <summary>一条相对说明符爬了几层 `../`（`./x` → 0）。</summary>
        static int ClimbOf(string spec)
        {
            int n = 0;
            var rest = spec ?? "";
            while (rest.StartsWith("../", StringComparison.Ordinal)) { n++; rest = rest.Substring(3); }
            return n;
        }
    }
}
