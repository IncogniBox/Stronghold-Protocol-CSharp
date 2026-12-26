// Stronghold.Sim / PackForms.cs
//
// 逐行移植自原工程 shared/packForms.js：形态（clip set）通道的统一入口 —— 第一方 `FORMS` 一件不动，包只做增量。
//
// 合并规则只有这一份实现：第一方同名形态永远赢；两个包声明同一个 spine id + 形态名时包 id 小的赢；
// 第一方的重叠**不占位**（否则同一个包的第二条声明会被误报成「另一个包抢了它」）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class PackForms
    {
        /// <summary>包的形态声明在客户端数据里的落点。</summary>
        public const string PACK_FORMS_KEY = "modForms";

        public static readonly List<string> FORM_TABLES = new List<string> { "chars", "enemies", "tokens" };

        /// <summary>形态名的形状。</summary>
        public static readonly Regex FORM_KIND_RE = new Regex("^[A-Za-z][A-Za-z0-9_]{0,31}$", RegexOptions.CultureInvariant);

        /// <summary>`roles` 里允许的角色键。</summary>
        public static readonly List<string> FORM_ROLE_KEYS = new List<string>
        {
            "idle", "deploy", "die", "stun", "move", "attack", "skill",
        };

        /// <summary>形态级（roles 之外）的字段。</summary>
        public static readonly List<string> FORM_SPEC_KEYS = new List<string> { "change", "end", "leave", "next", "roles" };

        /// <summary>clip 循环对象上允许的键。</summary>
        public static readonly List<string> FORM_LOOP_KEYS = new List<string> { "begin", "loop", "end", "via" };

        static bool IsPlainObj(object v) => DataUtils.IsPlain(v);
        static object Get(object o, string k) => o is Dictionary<string, object> d ? Json.Get(d, k) : null;
        static string JsStr(object v) => v == null ? "null" : DataUtils.JsString(v);

        /// <summary>第一方形态名的集合语义镜像（`{ spine id: { 形态名: true } }`）。</summary>
        static readonly Dictionary<string, Dictionary<string, bool>> FIRST_PARTY_KINDS = BuildFirstPartyKinds();

        static Dictionary<string, Dictionary<string, bool>> BuildFirstPartyKinds()
        {
            var outp = new Dictionary<string, Dictionary<string, bool>>(StringComparer.Ordinal);
            foreach (var kv in FormNames.FIRST_PARTY_FORM_NAMES)
            {
                var inner = new Dictionary<string, bool>(StringComparer.Ordinal);
                foreach (var k in kv.Value) inner[k] = true;
                outp[kv.Key] = inner;
            }
            return outp;
        }

        /// <summary>本模块持有的包增量：spine id → 形态名 → spec。</summary>
        static Dictionary<string, Dictionary<string, object>> packForms = NewMap();

        static Dictionary<string, Dictionary<string, object>> NewMap()
            => new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);

        /// <summary>包增量的只读视图。</summary>
        public static Dictionary<string, Dictionary<string, object>> InstalledPackForms() => packForms;

        /// <summary>装一份包增量，返回被丢掉的条目（不抛、不静默）。</summary>
        public static Dictionary<string, object> InstallPackForms(object decl)
        {
            var next = NewMap();
            var owner = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            var dropped = new List<object>();

            var sources = new List<KeyValuePair<string, object>>();
            if (decl is Dictionary<string, object> dd)
                foreach (var kv in dd) sources.Add(kv);

            foreach (var kv in sources)
            {
                var spineId = kv.Key;
                if (!(kv.Value is Dictionary<string, object> forms)) continue;
                var entries = new List<(string kind, object spec, int i, string pack)>();
                int idx = 0;
                foreach (var f in forms)
                    entries.Add((f.Key, f.Value, idx++, IsPlainObj(f.Value) && Json.Get((Dictionary<string, object>)f.Value, "pack") is string pk
                        ? pk : "\uffff"));
                entries.Sort((a, b) =>
                {
                    int c = string.CompareOrdinal(a.pack, b.pack);
                    return c != 0 ? c : a.i - b.i;
                });

                foreach (var e in entries)
                {
                    var pack = IsPlainObj(e.spec) && Json.Get((Dictionary<string, object>)e.spec, "pack") is string ps ? ps : "";
                    var body = IsPlainObj(e.spec) && Json.Get((Dictionary<string, object>)e.spec, "form") is Dictionary<string, object> form
                        ? form : e.spec;

                    string prior = null;
                    bool hasPrior = owner.TryGetValue(spineId, out var owned) && owned.TryGetValue(e.kind, out prior);
                    if (hasPrior && prior != null)
                    {
                        dropped.Add(KitShared.M("spineId", spineId, "kind", e.kind, "definedBy", prior,
                            "reason", "another pack (" + prior + ") already adds this form name on this spine id; the pack with the smaller id keeps it"));
                        continue;
                    }
                    if (FIRST_PARTY_KINDS.TryGetValue(spineId, out var kinds) && kinds.ContainsKey(e.kind))
                    {
                        dropped.Add(KitShared.M("spineId", spineId, "kind", e.kind, "definedBy", "",
                            "reason", "first-party FORMS already has this form name on this spine id (first-party wins; declare a different form name)"));
                        continue;
                    }
                    if (pack.Length > 0)
                    {
                        if (!owner.TryGetValue(spineId, out var o)) { o = new Dictionary<string, string>(StringComparer.Ordinal); owner[spineId] = o; }
                        o[e.kind] = pack;
                    }
                    if (!next.TryGetValue(spineId, out var target))
                    {
                        target = new Dictionary<string, object>(StringComparer.Ordinal);
                        next[spineId] = target;
                    }
                    target[e.kind] = body;
                }
            }
            packForms = next;
            return KitShared.M("dropped", dropped);
        }

        /// <summary>清空包增量（测试用）。</summary>
        public static void ResetPackForms() => packForms = NewMap();

        /// <summary>形态通道的唯一入口：第一方先到、第一方赢。</summary>
        public static Dictionary<string, object> FormsFor(object first, object spineId)
        {
            var id = spineId is string s && s.Length > 0 ? s : "";
            object a = id.Length > 0 && first is Dictionary<string, object> fd && fd.TryGetValue(id, out var av) ? av : null;
            object b = id.Length > 0 && packForms.TryGetValue(id, out var bv) ? bv : null;
            if (a == null) return b as Dictionary<string, object>;
            if (b == null) return a as Dictionary<string, object>;

            var ad = (Dictionary<string, object>)a;
            var bd = (Dictionary<string, object>)b;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in bd) if (!ad.ContainsKey(kv.Key)) outp[kv.Key] = kv.Value;
            if (outp.Count == 0) return ad;
            var merged = new Dictionary<string, object>(ad, StringComparer.Ordinal);
            foreach (var kv in outp) merged[kv.Key] = kv.Value;
            return merged;
        }

        /// <summary>roles 对象的形状（渲染器要吃它；判据只有一份）。</summary>
        public static Dictionary<string, object> CheckFormRoles(object roles)
        {
            if (!(roles is Dictionary<string, object> rd))
                return KitShared.M("ok", false,
                    "reason", "roles must be an object of role → clip (or a {begin, loop, end} object)");
            var value = new Dictionary<string, object>(StringComparer.Ordinal);
            int clips = 0;
            foreach (var kv in rd)
            {
                var role = kv.Key;
                if (!FORM_ROLE_KEYS.Contains(role))
                    return KitShared.M("ok", false,
                        "reason", "roles." + role + " is not a role this engine draws (one of: " + string.Join(", ", FORM_ROLE_KEYS) + ")");
                var v = kv.Value;
                if (v == null) { value[role] = null; continue; }
                if (v is string s)
                {
                    if (s.Length == 0)
                        return KitShared.M("ok", false, "reason", "roles." + role + " is an empty clip name");
                    value[role] = s;
                    clips++;
                    continue;
                }
                var loop = CheckLoopClip(v, "roles." + role);
                if (!(loop["ok"] is bool lok && lok)) return loop;
                if (loop["value"] != null) { value[role] = loop["value"]; clips++; }
                else value[role] = null;
            }
            if (clips == 0)
                return KitShared.M("ok", false,
                    "reason", "roles has no clip in it (an empty form is `roles: {}` — but then nothing is drawn, so declare the clips or drop the form)");
            return KitShared.M("ok", true, "value", value);
        }

        /// <summary>clip 循环对象的形状；null / 全空对象 = 这个角色没有 clip。</summary>
        public static Dictionary<string, object> CheckLoopClip(object v, string where)
        {
            if (!(v is Dictionary<string, object> vd))
                return KitShared.M("ok", false,
                    "reason", where + " must be a clip name string, null, or a { begin, loop, end } object");
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            bool any = false;
            foreach (var kv in vd)
            {
                var k = kv.Key;
                if (!FORM_LOOP_KEYS.Contains(k))
                    return KitShared.M("ok", false,
                        "reason", where + "." + k + " is not a field of a clip loop (one of: " + string.Join(", ", FORM_LOOP_KEYS) + ")");
                var name = kv.Value;
                if (name == null) { outp[k] = null; continue; }
                if (!(name is string ns) || ns.Length == 0)
                    return KitShared.M("ok", false,
                        "reason", where + "." + k + " must be a non-empty clip name string (or null)");
                outp[k] = ns;
                any = true;
            }
            return any ? KitShared.M("ok", true, "value", outp) : KitShared.M("ok", true, "value", null);
        }
    }
}
