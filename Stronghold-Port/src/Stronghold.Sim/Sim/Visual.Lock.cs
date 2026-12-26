// Stronghold.Sim / Visual.Lock.cs
//
// 逐行移植自原工程 shared/plugins/visual.js 的第二面：plugin.lock.json —— readPluginLock（每个骨架的 clip 数据
// 在 LOCK_LIMITS 内逐字段重建）与 attachSpineMeta（把锁里的 clip 数据挂到模型的 op 上；锁只按 SHA-256 与骨架绑定）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static partial class Visual
    {
        static readonly Regex HEX64 = new Regex("^[0-9a-f]{64}\\z", RegexOptions.CultureInvariant);
        static readonly Regex SKEL_EXT = new Regex("\\.skel\\z", RegexOptions.CultureInvariant);
        static readonly Regex ONE_DIGIT = new Regex("^[0-9]\\z", RegexOptions.CultureInvariant);

        static bool IsHex64(object v) => v is string s && HEX64.IsMatch(s);

        /// <summary>锁里的路径键：普通路径，路径段里没有 Object.prototype 的名字。</summary>
        static bool LockPath(object rel)
            => Manifests.IsPackPath(rel) && !JsString(rel).Split('/').Any(x => FORBIDDEN.Contains(x));

        static bool ClipName(object v, Dictionary<string, object> names)
            => v is string s && s.Length <= LOCK_NAME && names.ContainsKey(s);

        static readonly string[] VIA = { "combat", "attackAny", "skill", "idle", "attack" };
        static readonly string[] NAME_ROLES = { "idle", "deploy", "die" };
        static readonly string[] CLIP_ROLES = { "attack", "attackDown", "move", "run", "stun", "skill" };

        /// <summary>锁里的一个 clip，按它恰有的字段重建；不是就返回 null。它播的每个名字都必须是骨架的动画。</summary>
        static Dictionary<string, object> ReadClip(object v, Dictionary<string, object> names, bool skill)
        {
            if (!(v is Dictionary<string, object> c)) return null;
            bool Opt(object x) => x == null || ClipName(x, names);
            if (!ClipName(Get(c, "loop"), names) || !Opt(Get(c, "begin")) || !Opt(Get(c, "end"))
                || (c.ContainsKey("via") && !(Get(c, "via") is string via && VIA.Contains(via)))) return null;
            var outp = KitShared.M("begin", Get(c, "begin"), "loop", Get(c, "loop"), "end", Get(c, "end"));
            if (c.ContainsKey("via")) outp["via"] = c["via"];
            if (skill)
            {
                var index = Get(c, "index");
                if (!(index is double idx) || double.IsNaN(idx) || double.IsInfinity(idx) || Math.Floor(idx) != idx
                    || idx < 0 || idx >= LOCK_SKILLS || !Opt(Get(c, "idle"))) return null;
                outp["index"] = idx;
                outp["idle"] = Get(c, "idle");
            }
            return outp;
        }

        /// <summary>锁里的角色表（anims），按 anim-roles.mjs 写的形状重建；不是就 null。</summary>
        static Dictionary<string, object> ReadRoles(object v, Dictionary<string, object> names)
        {
            if (!(v is Dictionary<string, object> a)) return null;
            foreach (var k in a.Keys)
                if (!NAME_ROLES.Contains(k) && !CLIP_ROLES.Contains(k) && k != "skills") return null;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var k in NAME_ROLES)
            {
                if (!a.ContainsKey(k)) continue;
                if (a[k] != null && !ClipName(a[k], names)) return null;
                outp[k] = a[k];
            }
            if (!(Get(outp, "idle") is string)) return null; // 每个模型都会待机（resolveRoles）
            foreach (var k in CLIP_ROLES)
            {
                if (!a.ContainsKey(k)) continue;
                if (a[k] == null) { outp[k] = null; continue; }
                var c = ReadClip(a[k], names, k == "skill");
                if (c == null) return null;
                outp[k] = c;
            }
            if (a.ContainsKey("skills"))
            {
                if (!(a["skills"] is Dictionary<string, object> skills)) return null;
                var keys = skills.Keys.ToList();
                if (keys.Count > LOCK_SKILLS) return null;
                var outSkills = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var i in keys)
                {
                    var c = ONE_DIGIT.IsMatch(i) ? ReadClip(skills[i], names, true) : null;
                    if (c == null) return null;
                    outSkills[i] = c;
                }
                outp["skills"] = outSkills;
            }
            return outp;
        }

        /// <summary>锁里一个骨架的 clip 数据：逐字段在 LOCK_LIMITS 内重建；不是就 null。</summary>
        static Dictionary<string, object> ReadLockSpine(object v)
        {
            if (!(v is Dictionary<string, object> s)) return null;
            if (!IsHex64(Get(s, "sha256")) || !(Get(s, "animations") is Dictionary<string, object> animIn)
                || !(Get(s, "events") is List<object> eventsIn) || !(Get(s, "hits") is Dictionary<string, object> hitsIn))
                return null;
            if (animIn.Count == 0 || animIn.Count > LOCK_ANIMATIONS) return null;
            var animations = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in animIn)
            {
                var d = kv.Value;
                if (kv.Key.Length == 0 || kv.Key.Length > LOCK_NAME || !(d is double dv)
                    || double.IsNaN(dv) || double.IsInfinity(dv) || dv < 0 || dv > LOCK_DURATION) return null;
                animations[kv.Key] = dv;
            }
            if (eventsIn.Count > LOCK_EVENTS
                || !eventsIn.All(e => e is string es && es.Length <= LOCK_NAME)) return null;
            var hits = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in hitsIn)
            {
                if (!ClipName(kv.Key, animations) || !(kv.Value is List<object> list) || list.Count > LOCK_HITS
                    || !list.All(t => t is double td && !double.IsNaN(td) && !double.IsInfinity(td)
                                      && td >= 0 && td <= LOCK_DURATION)) return null;
                hits[kv.Key] = new List<object>(list);
            }
            var anims = ReadRoles(Get(s, "anims"), animations);
            if (anims == null) return null;
            object bounds = null;
            // JS：s.bounds 缺键是 undefined，undefined !== null ⇒ 验证失败；显式 null 才是「没有」
            if (!s.ContainsKey("bounds")) return null;
            if (s["bounds"] != null)
            {
                if (!(s["bounds"] is Dictionary<string, object> b)) return null;
                bool Num(object x) => x is double xd && !double.IsNaN(xd) && !double.IsInfinity(xd)
                                      && Math.Abs(xd) <= LOCK_BOUNDS;
                if (!Num(Get(b, "x")) || !Num(Get(b, "y")) || !Num(Get(b, "width")) || !Num(Get(b, "height")))
                    return null;
                bounds = KitShared.M("x", Get(b, "x"), "y", Get(b, "y"),
                    "width", Get(b, "width"), "height", Get(b, "height"));
            }
            return KitShared.M("sha256", Get(s, "sha256"), "anims", anims, "animations", animations,
                "events", new List<object>(eventsIn), "hits", hits, "bounds", bounds);
        }

        /// <summary>
        /// 读 plugin.lock.json（tools/plugin.mjs pack）：`{ lock: 1, id, version, generator, files, spine }`。
        /// 坏锁是一个问题；它只在 Spine 模型上用到（AttachSpineMeta）。
        /// </summary>
        public static Dictionary<string, object> ReadPluginLock(object raw)
        {
            var list = PluginErrors.NewIssueList();
            Dictionary<string, object> Result(object lockObj)
                => KitShared.M("lock", lockObj, "problems", list.problems, "issues", list.issues);
            Dictionary<string, object> Bad(string why)
            {
                list.Problem("PLUGIN_LOCK",
                    LOCK_FILE + ": " + why + " — write it again with node tools/plugin.mjs pack",
                    KitShared.M("file", LOCK_FILE));
                return Result(null);
            }
            if (!(raw is Dictionary<string, object> r)) return Bad("not a JSON object");
            if (!(Get(r, "lock") is double lv && lv == LOCK_VERSION))
                return Bad("\"lock\": " + Short(Get(r, "lock")) + " is not " + GameLogicShared.JsNum(LOCK_VERSION));
            var lockFiles = new Dictionary<string, object>(StringComparer.Ordinal);
            var lockSpine = new Dictionary<string, object>(StringComparer.Ordinal);
            var filesIn = Get(r, "files") is Dictionary<string, object> fd
                ? fd : new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in filesIn)
            {
                var f = kv.Value as Dictionary<string, object>;
                if (!LockPath(kv.Key) || f == null || !IsHex64(Get(f, "sha256")))
                    return Bad("files." + Short(kv.Key) + " is not { sha256, bytes }");
                var bytes = Get(f, "bytes");
                if (!(bytes is double bd) || double.IsNaN(bd) || double.IsInfinity(bd)
                    || Math.Floor(bd) != bd || bd < 0)
                    return Bad("files." + Short(kv.Key) + " is not { sha256, bytes }");
                lockFiles[kv.Key] = KitShared.M("sha256", Get(f, "sha256"), "bytes", bd);
            }
            var spineIn = Get(r, "spine") is Dictionary<string, object> sd
                ? sd : new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in spineIn)
            {
                var meta = LockPath(kv.Key) && SKEL_EXT.IsMatch(kv.Key) ? ReadLockSpine(kv.Value) : null;
                if (meta == null)
                    return Bad("spine." + Short(kv.Key)
                        + " is not the clip data of a skeleton (roles, animations, events, hits, bounds) within its limits");
                lockSpine[kv.Key] = meta;
            }
            return Result(KitShared.M("files", lockFiles, "spine", lockSpine));
        }

        static List<object> OpAt(Dictionary<string, object> op)
            => Get(op, "at") as List<object> ?? new List<object>();

        static List<object> WhereOf(Dictionary<string, object> op)
        {
            var l = new List<object> { "assets" };
            l.AddRange(OpAt(op));
            return l;
        }

        /// <summary>
        /// 给 ops 里的每个 Spine 模型挂上锁里的 clip 数据 —— 前提是锁的条目就是插件目录现在持有的那个骨架
        /// （它的 SHA-256）；否则是一个问题（锁缺失或过期）。
        /// </summary>
        public static Dictionary<string, object> AttachSpineMeta(List<object> ops,
            Dictionary<string, object> lockObj, Func<string, string> sha)
        {
            var list = PluginErrors.NewIssueList();
            var outp = new List<object>();
            var spine = lockObj != null ? Get(lockObj, "spine") as Dictionary<string, object> : null;
            foreach (var opRaw in ops)
            {
                var op = (Dictionary<string, object>)opRaw;
                if (!(Get(op, "spine") is Dictionary<string, object> spineOp))
                {
                    outp.Add(op);
                    continue;
                }
                var skel = Get(spineOp, "skel");
                var e = spine != null && skel is string sk && spine.TryGetValue(sk, out var ev)
                    ? ev as Dictionary<string, object> : null;
                if (e == null)
                {
                    list.Problem("PLUGIN_LOCK_MISSING",
                        PathText(OpAt(op)) + ": " + LOCK_FILE + " has no clip data for " + JsString(skel)
                        + " — run node tools/plugin.mjs pack",
                        KitShared.M("at", WhereOf(op), "file", skel));
                    outp.Add(op);
                    continue;
                }
                if (!Equals(Get(e, "sha256"), sha((string)skel)))
                {
                    list.Problem("PLUGIN_LOCK_STALE",
                        PathText(OpAt(op)) + ": " + LOCK_FILE + " was made from another " + (string)skel
                        + " — run node tools/plugin.mjs pack again",
                        KitShared.M("at", WhereOf(op), "file", skel));
                    outp.Add(op);
                    continue;
                }
                var copy = new Dictionary<string, object>(op, StringComparer.Ordinal);
                var newSpine = new Dictionary<string, object>(spineOp, StringComparer.Ordinal);
                newSpine["meta"] = KitShared.M("anims", Get(e, "anims"), "animations", Get(e, "animations"),
                    "events", Get(e, "events"), "hits", Get(e, "hits"), "bounds", Get(e, "bounds"));
                copy["spine"] = newSpine;
                outp.Add(copy);
            }
            return KitShared.M("ops", outp, "problems", list.problems, "issues", list.issues);
        }
    }
}
