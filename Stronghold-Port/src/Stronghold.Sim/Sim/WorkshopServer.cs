// Stronghold.Sim / WorkshopServer.cs
//
// 逐行移植自原工程 shared/workshop.js 的服务端声明解析：`server` 的六个成员（preDispatch / meta / modules /
// battle / room / transport）与它们各自的闭字段、路径与枚举判据。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class WorkshopServer
    {
        static readonly List<string> PRE_DISPATCH_FIELDS = new List<string> { "module", "policy", "intercepts" };
        static readonly List<string> META_FIELDS = new List<string> { "module", "registers" };
        static readonly List<string> BATTLE_FIELDS = new List<string> { "module" };
        static readonly List<string> SERVER_MODULE_FIELDS = new List<string>
            { "id", "entry", "uses", "write", "channels", "lane" };
        static readonly List<string> MODULE_LANE_FIELDS = new List<string> { "path", "summary" };
        static readonly Regex META_KEY_TAIL_RE = new Regex("^[A-Za-z0-9_\\-.:#]+$", RegexOptions.CultureInvariant);

        const string MJS = ".mjs";

        static object Get(object o, string k) => o is Dictionary<string, object> d ? Json.Get(d, k) : null;
        static bool IsPlainObj(object v) => v is Dictionary<string, object>;

        static Dictionary<string, object> Fail(string error, string detail)
            => KitShared.M("ok", false, "error", error, "detail", detail);

        static string Str(object v) => v == null ? "undefined" : DataUtils.JsString(v);

        static string JsonOf(Dictionary<string, object> d, string key)
            => d == null || !d.ContainsKey(key) ? "undefined" : RecordDiff.Stringify(d[key]);

        static List<object> Iter(object v) => v as List<object> ?? new List<object>();

        /// <summary>`pack.json.server` 的六个成员。</summary>
        public static Dictionary<string, object> ParseServerDecl(object raw)
        {
            if (!IsPlainObj(raw))
                return Fail("SERVER_DECL_BAD_SHAPE", "server must be an object with at least one of: "
                    + string.Join(", ", WorkshopDecls.SERVER_MEMBERS));
            var d = (Dictionary<string, object>)raw;
            foreach (var key in d.Keys)
            {
                if (!WorkshopDecls.SERVER_MEMBERS.Contains(key))
                    return Fail("SERVER_UNKNOWN_FIELD", "server: \"" + key + "\" is not a declared field ("
                        + string.Join(", ", WorkshopDecls.SERVER_MEMBERS) + ")");
            }
            if (WorkshopDecls.SERVER_MEMBERS.All(m => !d.ContainsKey((string)m)))
                return Fail("SERVER_EMPTY_MEMBER", "server must declare at least one member ("
                    + string.Join(", ", WorkshopDecls.SERVER_MEMBERS) + ") — an empty object says nothing and is refused rather than ignored");

            var decl = new Dictionary<string, object>(StringComparer.Ordinal);
            if (d.ContainsKey("battle"))
            {
                var battle = ParseBattleDecl(d["battle"]);
                if (!(battle["ok"] is bool b && b)) return battle;
                decl["battle"] = Get(battle["decl"], "battle");
            }
            if (d.ContainsKey("room"))
            {
                var room = ParseRoomDecl(d["room"]);
                if (!(room["ok"] is bool r && r)) return room;
                decl["room"] = Get(room["decl"], "room");
            }
            if (d.ContainsKey("modules"))
            {
                var modules = ParseServerModulesDecl(d["modules"]);
                if (!(modules["ok"] is bool m && m)) return modules;
                decl["modules"] = Get(modules["decl"], "modules");
            }
            if (d.ContainsKey("meta"))
            {
                var meta = ParseMetaDecl(d["meta"]);
                if (!(meta["ok"] is bool mm && mm)) return meta;
                decl["meta"] = Get(meta["decl"], "meta");
            }
            if (d.ContainsKey("transport"))
            {
                var transport = ParseTransportDecl(d["transport"]);
                if (!(transport["ok"] is bool t && t)) return transport;
                decl["transport"] = Get(transport["decl"], "transport");
            }
            if (!d.ContainsKey("preDispatch")) return KitShared.M("ok", true, "decl", decl);
            var pre = d["preDispatch"];
            if (!IsPlainObj(pre))
                return Fail("PREDISPATCH_BAD_SHAPE", "server.preDispatch must be an object: { module, policy, intercepts }");
            var pd = (Dictionary<string, object>)pre;
            foreach (var key in pd.Keys)
            {
                if (!PRE_DISPATCH_FIELDS.Contains(key))
                    return Fail("PREDISPATCH_UNKNOWN_FIELD", "server.preDispatch: \"" + key + "\" is not a declared field (module, policy, intercepts)");
            }
            foreach (var key in new[] { "module", "policy" })
            {
                if (!WorkshopPaths.IsSafeRelativePath(Get(pd, key)))
                    return Fail("PREDISPATCH_BAD_PATH", "server.preDispatch." + key + " must be a relative path inside the pack (no absolute paths, no \"..\")");
            }
            if (!((string)Get(pd, "module")).EndsWith(MJS, StringComparison.Ordinal))
                return Fail("PREDISPATCH_BAD_MODULE", "server.preDispatch.module must be a \"" + MJS + "\" module — the server loads it, the browser does not");
            if (!((string)Get(pd, "policy")).EndsWith(".json", StringComparison.Ordinal))
                return Fail("PREDISPATCH_BAD_POLICY", "server.preDispatch.policy must name a .json policy file (the list of files a client must prove it holds)");
            var interceptList = Get(pd, "intercepts") as List<object>;
            if (interceptList == null || interceptList.Count == 0)
                return Fail("PREDISPATCH_BAD_INTERCEPTS", "server.preDispatch.intercepts must be a non-empty array of C2S message types (a hook that intercepts nothing gates nothing)");
            var known = new HashSet<string>(ProtocolC2S.C2S.Keys, StringComparer.Ordinal);
            foreach (var t in interceptList)
            {
                if (!(t is string ts) || !known.Contains(ts))
                    return Fail("PREDISPATCH_UNKNOWN_TYPE", "server.preDispatch.intercepts: \"" + Str(t)
                        + "\" is not a message type of shared/protocol.js C2S (the bus never delivers a name no client sends)");
            }
            decl["preDispatch"] = KitShared.M("module", Get(pd, "module"), "policy", Get(pd, "policy"),
                "intercepts", WorkshopPaths.StableStringList(interceptList));
            return KitShared.M("ok", true, "decl", decl);
        }

        /// <summary>一条注册键的形状（`&lt;类别&gt;:&lt;id&gt;` 或结尾一个 `*` 的前缀通配）。</summary>
        public static string MetaKeyIssue(object keyObj)
        {
            if (!(keyObj is string key) || key.Length == 0)
                return "server.meta.registers: " + RecordDiff.Stringify(keyObj) + " is not a registry key";
            var starred = key.EndsWith("*", StringComparison.Ordinal);
            var body = starred ? key.Substring(0, key.Length - 1) : key;
            if (body.Contains("*"))
                return "server.meta.registers: \"" + key + "\" may carry at most ONE trailing \"*\" (a prefix match such as \"garrison:custom_*\")";
            if (starred && body.Length == 0)
                return "server.meta.registers: \"" + key + "\" is only a \"*\": name a class and a prefix";
            var at = body.IndexOf(':');
            if (at <= 0 || at == body.Length - 1)
                return "server.meta.registers: \"" + key + "\" must look like \"<class>:<id>\" — one of "
                    + string.Join(", ", WorkshopDecls.META_KEY_CLASSES);
            var cls = body.Substring(0, at);
            if (!WorkshopDecls.META_KEY_CLASSES.Contains(cls))
                return "server.meta.registers: \"" + key + "\" names the registry class \"" + cls + "\", which is not one of "
                    + string.Join(", ", WorkshopDecls.META_KEY_CLASSES);
            if (!META_KEY_TAIL_RE.IsMatch(body.Substring(at + 1)))
                return "server.meta.registers: \"" + key + "\" has characters the registry does not accept after the class (allowed: letters, digits, _ - . : #)";
            return null;
        }

        public static Dictionary<string, object> ParseMetaDecl(object raw)
        {
            if (!IsPlainObj(raw))
                return Fail("META_BAD_SHAPE", "server.meta must be an object: { module, registers }");
            var d = (Dictionary<string, object>)raw;
            foreach (var key in d.Keys)
            {
                if (!META_FIELDS.Contains(key))
                    return Fail("META_UNKNOWN_FIELD", "server.meta: \"" + key + "\" is not a declared field (module, registers)");
            }
            if (!WorkshopPaths.IsSafeRelativePath(Get(d, "module")))
                return Fail("META_BAD_PATH", "server.meta.module must be a relative path inside the pack (no absolute paths, no \"..\")");
            if (!((string)Get(d, "module")).EndsWith(MJS, StringComparison.Ordinal))
                return Fail("META_BAD_MODULE", "server.meta.module must be a \"" + MJS + "\" module — the server loads it, the browser does not");
            var registersRaw = Get(d, "registers") as List<object>;
            if (registersRaw == null || registersRaw.Count == 0)
                return Fail("META_BAD_REGISTERS", "server.meta.registers must be a non-empty array of the registry keys this pack may register (a module allowed to register nothing is a module that does nothing)");
            foreach (var key in registersRaw)
            {
                var issue = MetaKeyIssue(key);
                if (issue != null) return Fail("META_BAD_KEY", issue);
            }
            var registers = WorkshopPaths.StableStringList(registersRaw);
            if (registers.Count != registersRaw.Count)
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                object dup = null;
                foreach (var k in registersRaw)
                    if (!seen.Add(Str(k))) { dup = k; break; }
                return Fail("META_DUPLICATE_KEY", "server.meta.registers: \"" + Str(dup) + "\" is listed twice (one key, one owner)");
            }
            return KitShared.M("ok", true, "decl", KitShared.M("meta",
                KitShared.M("module", Get(d, "module"), "registers", registers)));
        }

        public static Dictionary<string, object> ParseBattleDecl(object raw)
        {
            if (!IsPlainObj(raw)) return Fail("BATTLE_BAD_SHAPE", "server.battle must be an object: { module }");
            var d = (Dictionary<string, object>)raw;
            foreach (var key in d.Keys)
                if (!BATTLE_FIELDS.Contains(key)) return Fail("BATTLE_UNKNOWN_FIELD", "server.battle: \"" + key + "\" is not a declared field (module)");
            if (!WorkshopPaths.IsSafeRelativePath(Get(d, "module")))
                return Fail("BATTLE_BAD_PATH", "server.battle.module must be a relative path inside the pack (no absolute paths, no \"..\")");
            if (!((string)Get(d, "module")).EndsWith(MJS, StringComparison.Ordinal))
                return Fail("BATTLE_BAD_MODULE", "server.battle.module must be a \"" + MJS + "\" module — it runs on both ends (the server recomputes the battle the browser simulated)");
            return KitShared.M("ok", true, "decl", KitShared.M("battle", KitShared.M("module", Get(d, "module"))));
        }

        public static Dictionary<string, object> ParseRoomDecl(object raw)
        {
            if (!IsPlainObj(raw)) return Fail("ROOM_BAD_SHAPE", "server.room must be an object: { module }");
            var d = (Dictionary<string, object>)raw;
            foreach (var key in d.Keys)
                if (!WorkshopDecls.ROOM_FIELDS.Contains(key)) return Fail("ROOM_UNKNOWN_FIELD", "server.room: \"" + key + "\" is not a declared field (module, hold)");
            if (!WorkshopPaths.IsSafeRelativePath(Get(d, "module")))
                return Fail("ROOM_BAD_PATH", "server.room.module must be a relative path inside the pack (no absolute paths, no \"..\")");
            var mod = (string)Get(d, "module");
            if (!mod.EndsWith(MJS, StringComparison.Ordinal) || mod.Length <= MJS.Length)
                return Fail("ROOM_BAD_MODULE", "server.room.module must be a \"" + MJS + "\" module — the server loads it, the browser never does (unlike server.battle, which both ends run)");
            if (d.ContainsKey("hold") && !(d["hold"] is bool))
                return Fail("ROOM_BAD_HOLD", "server.room.hold must be true or false (may this pack ask the host to keep an emptied room alive), got "
                    + JsTypeof(d["hold"]));
            var room = KitShared.M("module", mod);
            if (d.ContainsKey("hold")) room["hold"] = d["hold"] is bool hb && hb;
            return KitShared.M("ok", true, "decl", KitShared.M("room", room));
        }

        static string JsTypeof(object v)
        {
            if (v == null) return "object";
            if (v is bool) return "boolean";
            if (v is double) return "number";
            if (v is string) return "string";
            if (v is List<object>) return "object";
            return "object";
        }

        public static Dictionary<string, object> ParseTransportDecl(object raw)
        {
            if (!IsPlainObj(raw))
                return Fail("TRANSPORT_BAD_SHAPE", "server.transport must be an object: { deflate, threshold?, level?, memLevel?, concurrencyLimit?, serverNoContextTakeover?, clientNoContextTakeover?, serverMaxWindowBits?, clientMaxWindowBits? }");
            var d = (Dictionary<string, object>)raw;
            foreach (var key in d.Keys)
                if (!WorkshopDecls.TRANSPORT_FIELDS.Contains(key))
                    return Fail("TRANSPORT_UNKNOWN_FIELD", "server.transport: \"" + key + "\" is not a declared field ("
                        + string.Join(", ", WorkshopDecls.TRANSPORT_FIELDS) + ")");
            if (!(Get(d, "deflate") is bool)) 
                return Fail("TRANSPORT_BAD_DEFLATE", "server.transport.deflate must be true or false — it is the switch itself, and a block without it says nothing");
            var outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["deflate"] = d["deflate"] };
            foreach (var kv in WorkshopDecls.TRANSPORT_BOUNDS)
            {
                if (!d.ContainsKey(kv.Key)) continue;
                var bounds = (List<object>)kv.Value;
                double lo = (double)bounds[0], hi = (double)bounds[1];
                var v = d[kv.Key];
                if (!(v is double dv) || double.IsNaN(dv) || double.IsInfinity(dv) || Math.Floor(dv) != dv || dv < lo || dv > hi)
                    return Fail("TRANSPORT_BAD_VALUE", "server.transport." + kv.Key + " must be an integer between " + JsNum(lo) + " and " + JsNum(hi)
                        + ", got " + JsonOf(d, kv.Key));
                outp[kv.Key] = v;
            }
            foreach (var key in new[] { "serverNoContextTakeover", "clientNoContextTakeover" })
            {
                if (!d.ContainsKey(key)) continue;
                if (!(d[key] is bool))
                    return Fail("TRANSPORT_BAD_VALUE", "server.transport." + key + " must be true or false, got " + JsonOf(d, key));
                outp[key] = d[key];
            }
            var ordered = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var keyObj in WorkshopDecls.TRANSPORT_FIELDS)
            {
                var key = (string)keyObj;
                if (outp.ContainsKey(key)) ordered[key] = outp[key];
            }
            return KitShared.M("ok", true, "decl", KitShared.M("transport", ordered));
        }

        static string JsNum(double d)
            => d == Math.Floor(d) && Math.Abs(d) < 1e15 ? ((long)d).ToString(System.Globalization.CultureInfo.InvariantCulture)
                : d.ToString("R", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>`server.modules[]`（服务端模块载荷）。</summary>
        public static Dictionary<string, object> ParseServerModulesDecl(object raw)
        {
            if (!(raw is List<object> list))
                return Fail("MODULES_BAD_SHAPE", "server.modules must be an array of { id, entry, uses, write? }");
            if (list.Count == 0)
                return Fail("MODULES_BAD_SHAPE", "server.modules must declare at least one module (drop the key instead of sending [])");
            if (list.Count > WorkshopDecls.MAX_SERVER_MODULES)
                return Fail("MODULES_TOO_MANY", "server.modules: at most " + WorkshopDecls.MAX_SERVER_MODULES
                    + " modules per pack (got " + list.Count + ")");
            var outp = new List<object>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < list.Count; i++)
            {
                if (!IsPlainObj(list[i]))
                    return Fail("MODULES_BAD_SHAPE", "server.modules[" + i + "] must be an object: { id, entry, uses, write? }");
                var mod = (Dictionary<string, object>)list[i];
                foreach (var key in mod.Keys)
                    if (!SERVER_MODULE_FIELDS.Contains(key))
                        return Fail("MODULES_UNKNOWN_FIELD", "server.modules[" + i + "]: \"" + key + "\" is not a module field ("
                            + string.Join(", ", SERVER_MODULE_FIELDS) + ")");
                var idObj = Get(mod, "id");
                if (!(idObj is string id) || !WorkshopExtras.RECORD_ID_RE.IsMatch(id))
                    return Fail("MODULES_BAD_ID", "server.modules[" + i + "].id: \"" + Str(idObj) + "\" is not a valid module id");
                if (seen.Contains(id))
                    return Fail("MODULES_DUPLICATE_ID", "server.modules: \"" + id + "\" is declared twice (one id, one module)");
                seen.Add(id);
                if (!WorkshopPaths.IsSafeServerModulePath(Get(mod, "entry")))
                    return Fail("MODULES_BAD_ENTRY", "server.modules[\"" + id + "\"].entry must be a pack-relative \"" + MJS
                        + "\" path (e.g. \"server/ops" + MJS + "\") — the server loads it, the browser and the battle sim never do");
                var usesRaw = Get(mod, "uses") as List<object>;
                if (usesRaw == null || usesRaw.Count == 0)
                    return Fail("MODULES_BAD_USES", "server.modules[\"" + id + "\"].uses must be a non-empty array of mount points (one of: "
                        + string.Join(", ", WorkshopDecls.SERVER_MODULE_USES) + ")");
                foreach (var use in usesRaw)
                    if (!WorkshopDecls.SERVER_MODULE_USES.Contains(use))
                        return Fail("MODULES_BAD_USES", "server.modules[\"" + id + "\"].uses: \"" + Str(use)
                            + "\" is not a mount point this layer knows (one of: " + string.Join(", ", WorkshopDecls.SERVER_MODULE_USES) + ")");
                if (usesRaw.Distinct().Count() != usesRaw.Count)
                    return Fail("MODULES_DUPLICATE_USE", "server.modules[\"" + id + "\"].uses lists the same mount point twice");
                if (mod.ContainsKey("write") && !(mod["write"] is bool))
                    return Fail("MODULES_BAD_WRITE", "server.modules[\"" + id + "\"].write must be true or false (may this module write into its own state directory?)");
                if (mod.ContainsKey("channels"))
                {
                    var chRaw = mod["channels"] as List<object>;
                    if (chRaw == null || chRaw.Count == 0)
                        return Fail("MODULES_BAD_CHANNELS", "server.modules[\"" + id + "\"].channels must be a non-empty array of channel names (drop the key instead of sending []) — the names are the ones a panel of this pack declares in \"messages\"");
                    if (chRaw.Count > WorkshopDecls.MAX_SERVER_MODULE_CHANNELS)
                        return Fail("MODULES_TOO_MANY_CHANNELS", "server.modules[\"" + id + "\"].channels: at most "
                            + WorkshopDecls.MAX_SERVER_MODULE_CHANNELS + " channels per module (got " + chRaw.Count + ")");
                    foreach (var channel in chRaw)
                        if (!(channel is string cs) || !WorkshopExtras.PACK_CHANNEL_RE.IsMatch(cs))
                            return Fail("MODULES_BAD_CHANNEL", "server.modules[\"" + id + "\"].channels: \"" + Str(channel)
                                + "\" is not a channel name (^[a-z][a-z0-9_-]{0,63}$ — the same shape client.panels[].messages uses)");
                    if (chRaw.Distinct().Count() != chRaw.Count)
                        return Fail("MODULES_DUPLICATE_CHANNEL", "server.modules[\"" + id + "\"].channels lists the same channel twice");
                    if (!usesRaw.Contains("matchClass"))
                        return Fail("MODULES_CHANNELS_NEED_MATCH", "server.modules[\"" + id + "\"].channels is delivered to the running match (Match.handlePackMsg, DESIGN §28.23), so this module must also declare the \"matchClass\" mount point — channels without matchClass have no receiver");
                }
                if (mod.ContainsKey("lane"))
                {
                    var laneObj = mod["lane"];
                    if (!IsPlainObj(laneObj))
                        return Fail("MODULES_BAD_LANE", "server.modules[\"" + id + "\"].lane must be an object: { path, summary? } — one lane per module (the table is process-wide, exact-match and bounded, DESIGN §28.44)");
                    foreach (var key in ((Dictionary<string, object>)laneObj).Keys)
                        if (!MODULE_LANE_FIELDS.Contains(key))
                            return Fail("MODULES_BAD_LANE", "server.modules[\"" + id + "\"].lane: \"" + key
                                + "\" is not a lane field (path, summary) — limits such as peer caps are the host table's business, not a declaration");
                    if (!usesRaw.Contains("lane"))
                        return Fail("MODULES_LANE_UNDECLARED", "server.modules[\"" + id + "\"].lane is declared but \"lane\" is not in this module's uses — a mount point that is not declared is never mounted");
                    var path = Get(laneObj, "path");
                    if (!(path is string ps) || ps.Length == 0)
                        return Fail("MODULES_LANE_BAD_PATH", "server.modules[\"" + id + "\"].lane.path must be a non-empty string rooted at \"/\" (e.g. \"/mod-ws/<pack-id>/duel\") — its syntax is judged once, by server/http/wsLanes.js, at load time");
                    if (((Dictionary<string, object>)laneObj).ContainsKey("summary")
                        && (!(Get(laneObj, "summary") is string ss) || ss.Trim().Length == 0))
                        return Fail("MODULES_LANE_BAD_SUMMARY", "server.modules[\"" + id + "\"].lane.summary must be a non-empty string (it is the boot-log line that says what runs behind this path)");
                }
                if (usesRaw.Contains("lane") && !mod.ContainsKey("lane"))
                    return Fail("MODULES_LANE_NEEDS_PATH", "server.modules[\"" + id + "\"] declares the \"lane\" mount point but no lane.path — a lane without a path can never be routed to (declare { path, summary? }, or drop \"lane\" from uses)");

                var clean = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = id,
                    ["entry"] = Get(mod, "entry"),
                    ["uses"] = WorkshopDecls.SERVER_MODULE_USES.Where(u => usesRaw.Contains(u)).ToList(),
                    ["write"] = mod.ContainsKey("write") && mod["write"] is bool wb && wb,
                };
                if (mod.ContainsKey("channels")) clean["channels"] = ((List<object>)mod["channels"]).Select(x => x).OrderBy(x => (string)x, StringComparer.Ordinal).ToList();
                if (mod.ContainsKey("lane"))
                {
                    var lane = (Dictionary<string, object>)mod["lane"];
                    clean["lane"] = lane.ContainsKey("summary") && lane["summary"] != null
                        ? KitShared.M("path", Get(lane, "path"), "summary", Get(lane, "summary"))
                        : KitShared.M("path", Get(lane, "path"));
                }
                outp.Add(clean);
            }
            outp = outp.OrderBy(m => (string)Get(m, "id"), StringComparer.Ordinal).ToList();
            return KitShared.M("ok", true, "decl", KitShared.M("modules", outp));
        }
    }
}
