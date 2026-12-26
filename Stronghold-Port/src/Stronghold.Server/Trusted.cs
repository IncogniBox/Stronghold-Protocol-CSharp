// Stronghold.Server / Trusted.cs
//
// 逐行移植自原工程 server/plugins/trusted.js：P3a 的**服主闸门**。这里从不 import 任何插件模块 —— 只读入口字节、
// 用 `shared/plugins/scriptCheck.js`（`ScriptCheck`）做可移植性检查、核对 `plugin.lock.json`，并给出这个安装到底
// 允不允许它执行（`SP_PLUGIN_SCRIPTS` + 监听地址 + `plugins/config.json` 的受信任哈希）。
//
// 与 JS 同一条纪律：**沙箱 / 信任运行时仍未移植**，所以 `applyTrust` 只决定目录里的 `status` / `disabled` 与
// `[plugins] scripts: …` 一行；房间那一层对这个端口仍然拒绝（见 Lobby 的 `ResolveRoomContent`）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Stronghold.Sim;

namespace Stronghold.Server
{
    internal static class Trusted
    {
        public const string LockFile = "plugin.lock.json";

        static object Get(object o, string k) => KitShared.Get(o, k);

        public static bool IsScriptClass(string cls) => cls == "script" || cls == "trusted";

        /// <summary>
        /// `readScripts(dir, manifest, listed)`：把 `entry` 点名的每个入口读成源码与 SHA-256（执行关闭时也照样快照，
        /// 给检查与目录用）；`sim` / `meta` 入口过一遍词法检查。`plugin.lock.json` 存在时记下它的哈希与逐文件表，
        /// 并判断锁是否覆盖**全部**列出的文件（含字节数）且清单 id / 版本一致。
        /// </summary>
        public static Dictionary<string, object> ReadScripts(string dir, Dictionary<string, object> manifest, List<object> listed)
        {
            var sources = new Dictionary<string, object>(StringComparer.Ordinal);
            var files = new Dictionary<string, object>(StringComparer.Ordinal);
            var problems = new List<object>();
            var entry = Get(manifest, "entry") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            string sim = Get(entry, "sim") as string;
            string meta = Get(entry, "meta") as string;
            // `new Set(Object.values(entry))`：去重但保持首次出现的顺序（它决定快照哈希里的键序）。
            var rels = new List<string>();
            foreach (var v in entry.Values)
                if (v is string s && !rels.Contains(s)) rels.Add(s);
            foreach (var rel in rels)
            {
                try
                {
                    var bytes = File.ReadAllBytes(Path.Combine(new[] { dir }.Concat(rel.Split('/')).ToArray()));
                    string text = Encoding.UTF8.GetString(bytes);
                    sources[rel] = text;
                    files[rel] = Sha256.Sha256Hex(bytes);
                    if (rel == sim || rel == meta)
                        foreach (var pRaw in Get(ScriptCheck.CheckScript(text), "problems") as List<object> ?? new List<object>())
                        {
                            var p = pRaw as Dictionary<string, object>;
                            if (p == null) continue;
                            problems.Add(KitShared.M("code", Get(p, "code"), "path", rel + ":" + Wire.Str(Get(p, "path")),
                                "message", Get(p, "message")));
                        }
                }
                catch (Exception e)
                {
                    problems.Add(KitShared.M("code", "PLUGIN_SCRIPT_CHECK", "path", rel, "message", e.Message));
                }
            }

            string lockHash = null;
            bool lockValid = false;
            var lockedFiles = new Dictionary<string, object>(StringComparer.Ordinal);
            try
            {
                var raw = File.ReadAllBytes(Path.Combine(dir, LockFile));
                lockHash = Sha256.Sha256Hex(raw);
                var lockObj = Json.Parse(Encoding.UTF8.GetString(raw)) as Dictionary<string, object>;
                lockedFiles = Get(lockObj, "files") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var actual = listed.OfType<Dictionary<string, object>>()
                    .Where(f => Wire.Str(Get(f, "rel")) != LockFile).ToList();
                bool everyFile = true;
                foreach (var kv in files)
                {
                    if (!(lockedFiles.TryGetValue(kv.Key, out var lv) && lv is Dictionary<string, object> lf)
                        || !Equals(Get(lf, "sha256"), kv.Value)) { everyFile = false; break; }
                }
                bool everyListed = actual.Count == lockedFiles.Count && actual.All(f =>
                {
                    string rel = Wire.Str(Get(f, "rel"));
                    if (Equals(Get(f, "link"), true)) return false;
                    if (!(lockedFiles.TryGetValue(rel, out var lv) && lv is Dictionary<string, object> lf)) return false;
                    if (!Equals(Get(lf, "bytes"), Get(f, "bytes"))) return false;
                    try { return Equals(Get(lf, "sha256"), Sha256.Sha256Hex(File.ReadAllBytes(Path.Combine(new[] { dir }.Concat(rel.Split('/')).ToArray())))); }
                    catch { return false; }
                });
                lockValid = everyFile && everyListed
                    && Equals(Get(lockObj, "lock"), 1.0)
                    && Equals(Get(lockObj, "id"), Get(manifest, "id"))
                    && Equals(Get(lockObj, "version"), Get(manifest, "version"));
            }
            catch { /* 锁缺失 / 坏了：仍然列出，但拒绝执行 */ }

            return KitShared.M(
                "sources", sources, "files", files, "lockHash", lockHash, "lockValid", lockValid,
                "lockedFiles", lockedFiles,
                "sandboxable", Equals(Get(manifest, "class"), "script") && problems.Count == 0,
                "problems", problems);
        }

        /// <summary>
        /// `registry.js` 脚本那一半：入口文件也进内容快照（`files` / `gameplayFiles` / `hash` 与内容集 `cs` 一起变），
        /// `manifestSource` 是原始 `plugin.json` 文本；锁必须覆盖**快照里的每一个字节**（作者扫到一半保存也算）。
        /// </summary>
        public static void MergeScriptContent(ContentData.Snapshot content, Dictionary<string, object> script, string dir)
        {
            var scriptFiles = Get(script, "files") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var gameplay = new Dictionary<string, object>(content.GameplayFiles, StringComparer.Ordinal);
            foreach (var kv in scriptFiles)
            {
                gameplay[kv.Key] = kv.Value;
                if (!content.Files.ContainsKey(kv.Key)) content.FileOrder.Add(new KeyValuePair<string, string>(kv.Key, kv.Value as string));
                content.Files[kv.Key] = kv.Value;
            }
            content.GameplayFiles.Clear();
            foreach (var kv in gameplay) content.GameplayFiles[kv.Key] = kv.Value;
            content.Hash = Sha256.Sha256Hex(Encoding.UTF8.GetBytes(JsJson.Stringify(gameplay)));

            string manifestSource;
            try { manifestSource = File.ReadAllText(Path.Combine(dir, "plugin.json")); }
            catch { manifestSource = null; }
            script["manifestSource"] = manifestSource;
            if (Get(script, "lockValid") is bool valid && valid && manifestSource != null)
            {
                var locked = Get(script, "lockedFiles") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
                bool every = content.Files.All(kv =>
                    locked.TryGetValue(kv.Key, out var lv) && lv is Dictionary<string, object> lf
                    && Equals(Get(lf, "sha256"), kv.Value));
                script["lockValid"] = every
                    && Equals(Sha256.Sha256Hex(Encoding.UTF8.GetBytes(manifestSource)),
                        Get(content.Files, "plugin.json"));
            }
        }

        /// <summary>`trusted.js listeningIp`：字面量 IP 才归一化，主机名一律当空看。</summary>
        static string ListeningIp(string host)
        {
            if (string.IsNullOrWhiteSpace(host)) return "";
            return IPAddress.TryParse(host.Trim(), out _) ? Lobby.NormalizeIpText(host) : "";
        }

        /// <summary>[ASSUMED] IPv4 0/8 与所有写法（含映射）的 IPv6 零地址都算 unspecified。</summary>
        public static bool IsUnspecifiedAddress(string host)
        {
            string ip = ListeningIp(host);
            if (ip.Length == 0 || !IPAddress.TryParse(ip, out var address)) return false;
            if (address.AddressFamily == AddressFamily.InterNetwork) return address.GetAddressBytes()[0] == 0;
            if (address.AddressFamily != AddressFamily.InterNetworkV6) return false;
            return address.GetAddressBytes().All(b => b == 0);
        }

        /// <summary>`trustedHostAllowed(host, mode)`：trusted-force 明示放行公网；其余只认本机 / 私网的非通配地址。</summary>
        public static bool TrustedHostAllowed(string host, string mode)
            => mode == "trusted-force" || (Lobby.IsLocalIp(ListeningIp(host)) && !IsUnspecifiedAddress(host));

        /// <summary>`trustDecision(plugin, { mode, host, pins })`：null = 允许执行，否则 `{ code }`。</summary>
        public static Dictionary<string, object> TrustDecision(string cls, Dictionary<string, object> script,
            string id, string mode, string host, Dictionary<string, object> pins)
        {
            bool lockValid = script != null && Equals(Get(script, "lockValid"), true);
            // [ASSUMED] 沙箱只要求锁有效（字节身份），不受服主 pin 与公网闸门约束。
            if (mode == "sandbox" && cls == "script")
                return lockValid ? null : KitShared.M("code", "PLUGIN_TRUST_PIN");
            if (mode != "trusted" && mode != "trusted-force")
                return KitShared.M("code", "PLUGIN_SCRIPTS_DISABLED");
            if (!TrustedHostAllowed(host, mode))
                return KitShared.M("code", "PLUGIN_TRUST_PUBLIC");
            string lockHash = script != null ? Get(script, "lockHash") as string : null;
            if (!lockValid || lockHash == null
                || !(pins != null && pins.TryGetValue(id, out var pin) && Equals(pin, lockHash)))
                return KitShared.M("code", "PLUGIN_TRUST_PIN");
            return null;
        }

        /// <summary>`applyTrust` 读的那张表：`plugins/config.json` 的 `trusted`（插件 id → 锁文件 SHA-256）。失败即空（闭合）。</summary>
        public static Dictionary<string, object> ReadPins(string pluginsDir)
        {
            try
            {
                var cfg = Json.Parse(File.ReadAllText(Path.Combine(pluginsDir, "config.json"))) as Dictionary<string, object>;
                return Get(cfg, "trusted") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            }
            catch { return new Dictionary<string, object>(StringComparer.Ordinal); }
        }

        /// <summary>
        /// `trusted.js describeIssue(code,'zh').message` 的三条（`shared/plugins/errors.js`；这几条没有占位符）。
        /// `ErrText` 是房间拒绝码那一张表，`PLUGIN_TRUST_PIN` 的措辞与这里不同，所以用 errors.js 的原文。
        /// </summary>
        public static string RefusalMessage(string code) => code switch
        {
            "PLUGIN_SCRIPTS_DISABLED" => "服主没有启用脚本插件",
            "PLUGIN_TRUST_PUBLIC" => "公网监听默认禁止受信任插件",
            "PLUGIN_TRUST_PIN" => "插件锁文件无效、文件已改变或受信任哈希不符",
            _ => ErrText.Text(code) ?? code,
        };
    }
}
