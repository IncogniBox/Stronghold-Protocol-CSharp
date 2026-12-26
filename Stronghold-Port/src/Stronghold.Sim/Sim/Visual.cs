// Stronghold.Sim / Visual.cs
//
// 逐行移植自原工程 shared/plugins/visual.js 的第一面：常量、记录容器（ASSET_CONTAINERS / TREE）、
// isAssetKey / isSkinKey / getPath，以及 readAssetOverlay —— 装饰插件的 assets overlay：它的形状、
// 点到的文件、引用与它们需要的权限。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static partial class Visual
    {
        /// <summary>vs 组合的版本（改它 = 每个 vs 都变）。</summary>
        public const double VISUAL_HASH_VERSION = 2;
        /// <summary>URL 里 vs 的十六进制位数（/vs/<16 hex>/assets.json）。</summary>
        public const double VS_URL_DIGITS = 16;
        /// <summary>URL 里一个文件（或一个 Spine 模型）的哈希位数（/p/<id>/<8 hex>/<path>）。</summary>
        public const double FILE_URL_DIGITS = 8;
        /// <summary>装饰插件的文件服务地址（server/http/static.js）。</summary>
        public const string PLUGIN_FILES_URL = "/p/";
        /// <summary>视觉集的服务地址：/vs/<vs16>/overlay.json。</summary>
        public const string VISUAL_SETS_URL = "/vs/";
        /// <summary>一个集的文档在 VISUAL_SETS_URL/<vs16>/ 下的名字。</summary>
        public const string VISUAL_DOC_FILE = "overlay.json";
        /// <summary>tools/plugin.mjs pack 写在 plugin.json 旁的锁文件。</summary>
        public const string LOCK_FILE = "plugin.lock.json";
        /// <summary>plugin.lock.json 的版本。</summary>
        public const double LOCK_VERSION = 1;

        public const double OPS_LIMIT = 20000;
        public const double LIST_FILES_LIMIT = 16;
        public const double SET_BYTES_LIMIT = 300.0 * 1024 * 1024;
        public const double WARNINGS_LIMIT = 32;
        public const double COPY_BYTES_LIMIT = 2.0 * 1024 * 1024;
        public const double SET_COPY_BYTES_LIMIT = 4.0 * 1024 * 1024;

        /// <summary>[ASSUMED] 一个集的各项上限。</summary>
        public static readonly Dictionary<string, object> VISUAL_LIMITS = KitShared.M(
            "ops", OPS_LIMIT, "listFiles", LIST_FILES_LIMIT, "setBytes", SET_BYTES_LIMIT,
            "warnings", WARNINGS_LIMIT, "copyBytes", COPY_BYTES_LIMIT, "setCopyBytes", SET_COPY_BYTES_LIMIT);

        public const double LOCK_ANIMATIONS = 256;
        public const double LOCK_NAME = 64;
        public const double LOCK_DURATION = 600;
        public const double LOCK_EVENTS = 64;
        public const double LOCK_HITS = 64;
        public const double LOCK_SKILLS = 10;
        public const double LOCK_BOUNDS = 1e6;

        /// <summary>[ASSUMED] 一个 Spine 模型的 clip 数据（plugin.lock.json）的上限。</summary>
        public static readonly Dictionary<string, object> LOCK_LIMITS = KitShared.M(
            "animations", LOCK_ANIMATIONS, "name", LOCK_NAME, "duration", LOCK_DURATION,
            "events", LOCK_EVENTS, "hits", LOCK_HITS, "skills", LOCK_SKILLS, "bounds", LOCK_BOUNDS);

        /// <summary>JS 的 undefined：getPath 缺项、applyOps 的“删掉”都用它。</summary>
        public static readonly object Undefined = new object();

        public static bool IsVisualHash(object v) => Identity.IsContentHash(v);

        /// <summary>vs 的 URL 形式：前 VS_URL_DIGITS 位。</summary>
        public static string VsUrlPart(object vs)
        {
            var s = JsString(vs);
            return s.Length > VS_URL_DIGITS ? s.Substring(0, (int)VS_URL_DIGITS) : s;
        }

        public static readonly List<object> IMAGE = Manifests.PLUGIN_IMAGE_EXTS;
        public static readonly List<object> AUDIO = Manifests.PLUGIN_AUDIO_EXTS;

        static readonly HashSet<string> FORBIDDEN = new HashSet<string>(StringComparer.Ordinal)
        {
            "__proto__", "constructor", "prototype",
        };

        static List<object> Exts(params string[] xs) => xs.Cast<object>().ToList();

        static readonly Regex SLOT = new Regex("^[A-Za-z][A-Za-z0-9]{0,31}\\z", RegexOptions.CultureInvariant);
        static readonly Regex INDEX = new Regex("^[0-9]{1,2}\\z", RegexOptions.CultureInvariant);
        static readonly Regex SKIN_KEY = new Regex("^[A-Za-z0-9_][A-Za-z0-9_@#+.-]{0,63}\\z", RegexOptions.CultureInvariant);
        static readonly Regex ASSET_KEY = new Regex("^[A-Za-z0-9_][A-Za-z0-9_./-]*\\z", RegexOptions.CultureInvariant);

        const int TEXT_MAX = 64;
        const int SKINS_MAX = 64;

        /// <summary>字段的种类：字符串（image / audio / audioList / track / spine / text），或具名字段表，或自由键表。</summary>
        public sealed class Kind
        {
            public Dictionary<string, object> fields;
            public object each;
            public Regex key;
            public double? max;
            public string keyName;
            public bool keyProblem;
        }

        public sealed class AssetContainer
        {
            public string[] path;
            public object record;
            public string[] keys;
        }

        public sealed class AssetLocation
        {
            public string[] container;
            public string key;
            public string[] field;
            public object kind;
        }

        static Kind Fields(params object[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return new Kind { fields = d };
        }

        static Kind Each(object each, Regex key, double? max = null, string keyName = null, bool keyProblem = false)
            => new Kind { each = each, key = key, max = max, keyName = keyName, keyProblem = keyProblem };

        /// <summary>一个角色自己的皮肤：同名字段 + name / group。</summary>
        static readonly Kind SKIN_RECORD = Fields(
            "name", "text", "group", "text", "avatar", "image", "avatarE2", "image", "portrait", "image",
            "portraitE2", "image", "illust", "image",
            "spine", Fields("front", "spine", "back", "spine"));

        /// <summary>
        /// 0.4.1（#733 / DESIGN §37.330）：干员的皮肤还可以带这套时装的语音，按 manifest 的
        /// `audio.voice` … 同形的五棵配音树；召唤物的皮肤不带语音。
        /// </summary>
        static readonly Kind OPERATOR_SKIN_RECORD = Fields(
            "name", "text", "group", "text", "avatar", "image", "avatarE2", "image", "portrait", "image",
            "portraitE2", "image", "illust", "image",
            "spine", Fields("front", "spine", "back", "spine"),
            "voice", Each("audioList", SLOT), "voiceJp", Each("audioList", SLOT),
            "voiceEn", Each("audioList", SLOT), "voiceKr", Each("audioList", SLOT),
            "voiceNative", Each("audioList", SLOT));

        static readonly Kind SFX_UNIT = Fields(
            "attack", "audio", "hit", "audio", "skill", "audio", "die", "audio", "born", "audio",
            "skills", Each("audio", INDEX), "attacks", Each("audio", INDEX), "hits", Each("audio", INDEX));

        static readonly string[] SPINE_META_FIELDS = { "animations", "events", "hits", "bounds", "anims" };
        static readonly string[] SPINE_FIELDS = { "skel", "atlas", "textures", "pma" };

        static List<AssetContainer> BuildContainers()
        {
            var list = new List<AssetContainer>
            {
                new AssetContainer
                {
                    path = new[] { "chars" },
                    record = Fields(
                        "avatar", "image", "avatarE2", "image", "portrait", "image", "portraitE2", "image",
                        "illust", "image", "spine", Fields("front", "spine", "back", "spine"),
                        "skins", Each(OPERATOR_SKIN_RECORD, SKIN_KEY, SKINS_MAX,
                            "key (letters, digits, _ @ # + . -, at most 64 characters)", true)),
                },
                new AssetContainer { path = new[] { "enemies" }, record = Fields("icon", "image", "spine", "spine") },
                new AssetContainer
                {
                    path = new[] { "tokens" },
                    record = Fields(
                        "avatar", "image", "spine", "spine",
                        "skins", Each(SKIN_RECORD, SKIN_KEY, SKINS_MAX,
                            "key (letters, digits, _ @ # + . -, at most 64 characters)", true)),
                },
            };
            foreach (var k in new[] { "bonds", "items", "bands", "skills", "modules", "ui" })
                list.Add(new AssetContainer { path = new[] { k }, record = "image" });
            foreach (var k in new[] { "icon", "large", "battlecard", "sub" })
                list.Add(new AssetContainer { path = new[] { "prof", k }, record = "image" });
            list.Add(new AssetContainer
            {
                path = new[] { "audio", "bgm" }, record = "track",
                keys = new[] { "lobby", "prep", "combat", "unite", "boss" },
            });
            list.Add(new AssetContainer { path = new[] { "audio", "bossBgm" }, record = "track" });
            list.Add(new AssetContainer { path = new[] { "audio", "voice" }, record = Each("audioList", SLOT) });
            list.Add(new AssetContainer { path = new[] { "audio", "voiceJp" }, record = Each("audioList", SLOT) });
            list.Add(new AssetContainer { path = new[] { "audio", "voiceEn" }, record = Each("audioList", SLOT) });
            list.Add(new AssetContainer { path = new[] { "audio", "voiceKr" }, record = Each("audioList", SLOT) });
            list.Add(new AssetContainer { path = new[] { "audio", "voiceNative" }, record = Each("audioList", SLOT) });
            list.Add(new AssetContainer { path = new[] { "audio", "sfx", "ui" }, record = "audio" });
            list.Add(new AssetContainer { path = new[] { "audio", "sfx", "battle" }, record = "audio" });
            list.Add(new AssetContainer { path = new[] { "audio", "sfx", "units" }, record = SFX_UNIT });
            return list;
        }

        /// <summary>装饰插件可以写的记录容器（顺序即 find 的顺序）。</summary>
        public static readonly List<AssetContainer> ASSET_CONTAINERS = BuildContainers();

        /// <summary>带本地客户端模型（spineLocal）的容器：写 spine 会把它一并清掉。</summary>
        static readonly HashSet<string> LOCAL_MODELS = new HashSet<string>(StringComparer.Ordinal) { "enemies", "tokens" };

        static Dictionary<string, object> BuildTree()
        {
            var root = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var c in ASSET_CONTAINERS)
            {
                var node = root;
                for (int i = 0; i < c.path.Length; i++)
                {
                    if (!node.TryGetValue(c.path[i], out var next) || !(next is Dictionary<string, object>))
                    {
                        next = new Dictionary<string, object>(StringComparer.Ordinal);
                        node[c.path[i]] = next;
                    }
                    node = (Dictionary<string, object>)next;
                }
                node["$container"] = c;
            }
            return root;
        }

        /// <summary>容器组成的树：section →（子 section →）… → 容器。</summary>
        static readonly Dictionary<string, object> TREE = BuildTree();

        /// <summary>manifest 的记录键：普通字符，绝不是 Object.prototype 的名字。</summary>
        public static bool IsAssetKey(object k)
            => k is string s && s.Length > 0 && s.Length <= 128 && ASSET_KEY.IsMatch(s) && !FORBIDDEN.Contains(s);

        /// <summary>角色的皮肤键：比记录键宽 '@' '#' '+' '.'，至多 64 个字符。</summary>
        public static bool IsSkinKey(object k)
            => k is string s && s.Length > 0 && s.Length <= 64 && SKIN_KEY.IsMatch(s) && !FORBIDDEN.Contains(s);

        public static bool Has(Dictionary<string, object> o, string k) => o != null && o.ContainsKey(k);

        static object Get(object o, string k) => KitShared.Get(o, k);

        /// <summary>纯数据树里 path 处的值（只看自有属性），缺项返回 Undefined。</summary>
        public static object GetPath(object obj, IEnumerable<string> path)
        {
            object node = obj;
            foreach (var k in path)
            {
                if (!(node is Dictionary<string, object> d) || !d.ContainsKey(k)) return Undefined;
                node = d[k];
            }
            return node;
        }

        public static object GetPath(object obj, List<object> path) => GetPath(obj, path.Select(PathKey));

        static string PathKey(object k)
        {
            if (k is string s) return s;
            if (k is double d) return GameLogicShared.JsNum(d);
            if (k is bool b) return b ? "true" : "false";
            return k == null ? "null" : JsString(k);
        }

        /// <summary>JS 的 String(v)（对象给 [object Object]，数组用逗号连接）。</summary>
        public static string JsString(object v)
        {
            if (v == null) return "null";
            if (ReferenceEquals(v, Undefined)) return "undefined";
            if (v is string s) return s;
            if (v is double d) return GameLogicShared.JsNum(d);
            if (v is bool b) return b ? "true" : "false";
            if (v is List<object> l) return string.Join(",", l.Select(x => x == null ? "" : JsString(x)));
            return "[object Object]";
        }

        static string JsTypeName(object v)
        {
            if (ReferenceEquals(v, Undefined)) return "undefined";
            if (v == null) return "object";
            if (v is bool) return "boolean";
            if (v is double) return "number";
            if (v is string) return "string";
            return "object";
        }

        /// <summary>JS 的 short：JSON.stringify 后取前 40 个字符。</summary>
        static string Short(object v)
        {
            try
            {
                var json = ReferenceEquals(v, Undefined) ? "undefined" : Notices.Stringify(v);
                return json.Length > 40 ? json.Substring(0, 40) : json;
            }
            catch
            {
                return JsTypeName(v);
            }
        }

        static int CodePoints(string s)
        {
            int n = 0;
            for (int i = 0; i < s.Length; i++)
            {
                if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1])) i++;
                n++;
            }
            return n;
        }

        static string[] Ap(string[] a, params string[] extra)
        {
            var r = new string[a.Length + extra.Length];
            Array.Copy(a, r, a.Length);
            Array.Copy(extra, 0, r, a.Length, extra.Length);
            return r;
        }

        static string[] Ap(string[] a, string k, string k2) => Ap(a, new[] { k, k2 });

        /// <summary>manifest 里的路径文本：assets.a.b。</summary>
        static string PathText(string[] at) => "assets." + string.Join(".", at);
        static string PathText(List<object> at) => "assets." + string.Join(".", at.Select(PathKey));

        static List<object> ToList(string[] xs) => xs.Cast<object>().ToList();

        static string KindName(object kind)
            => kind is string s ? (s == "audioList" ? "audio" : s == "spine" ? "Spine model" : s) : "record";

        /// <summary>写 spine 时一并清掉敌人 / token 的本地客户端模型。</summary>
        static Dictionary<string, object> LocalModelClear(string[] container, string key, string[] field)
        {
            if (container.Length > 0 && LOCAL_MODELS.Contains(container[0]) && field.Length == 1 && field[0] == "spine")
                return KitShared.M("at", ToList(Ap(Ap(container, key), "spineLocal")), "clear", true, "implied", true);
            return null;
        }

        /// <summary>
        /// 读装饰插件的 assets 部分：形状、点到的文件、引用与它们需要的权限。
        /// ctx：vanilla（原版 data/assets.json）、permissions（manifest 的权限）、has（插件目录里有没有这个文件）。
        /// </summary>
        public static Dictionary<string, object> ReadAssetOverlay(object assets, Dictionary<string, object> ctx = null)
        {
            var list = PluginErrors.NewIssueList();
            var ops = new List<object>();
            var files = new List<object>();
            var models = new List<object>();
            double copyBytes = 0;
            object vanilla = ctx != null && ctx.ContainsKey("vanilla") ? ctx["vanilla"] : null;
            var permissions = ctx != null && ctx.ContainsKey("permissions") ? ctx["permissions"] as List<object> : null;
            var hasFile = ctx != null && ctx.ContainsKey("has") ? ctx["has"] as Func<string, bool> : null;

            Dictionary<string, object> Result()
            {
                var outp = KitShared.M("ops", ops, "files", files, "models", models, "copyBytes", copyBytes);
                outp["problems"] = list.problems;
                outp["warnings"] = list.warnings;
                outp["issues"] = list.issues;
                return outp;
            }

            void AddFile(object rel)
            {
                if (!files.Contains(rel)) files.Add(rel);
            }

            List<object> Where(string[] at)
            {
                var l = new List<object> { "assets" };
                l.AddRange(at);
                return l;
            }

            if (!(assets is Dictionary<string, object>))
            {
                list.Problem("PLUGIN_ASSETS_SHAPE", "\"assets\" is not an object in the shape of data/assets.json",
                    KitShared.M("at", Where(new string[0])));
                return Result();
            }

            bool FileOk(object rel, List<object> exts, string[] at)
            {
                if (!(rel is string rels) || !Manifests.IsPackPath(rel))
                {
                    list.Problem("PLUGIN_ASSET_FILE",
                        PathText(at) + ": " + Short(rel) + " is not a path inside the plugin folder",
                        KitShared.M("at", Where(at)));
                    return false;
                }
                if (!exts.Contains(Manifests.ExtOf(rel)))
                {
                    list.Problem("PLUGIN_ASSET_FILE",
                        PathText(at) + ": " + rels + " is not " + string.Join(" / ", exts),
                        KitShared.M("at", Where(at), "file", rels, "exts", exts));
                    return false;
                }
                if (hasFile != null && !hasFile(rels))
                {
                    list.Problem("PLUGIN_FILE_MISSING", PathText(at) + ": " + rels + " is missing",
                        KitShared.M("at", Where(at), "file", rels));
                    return false;
                }
                return true;
            }

            Dictionary<string, object> ReadSpine(Dictionary<string, object> v, string[] at)
            {
                foreach (var k in v.Keys)
                {
                    if (k == "anims" && Equals(v[k], "auto")) continue;
                    if (SPINE_META_FIELDS.Contains(k))
                    {
                        list.Problem("PLUGIN_SPINE",
                            PathText(at) + "." + k + ": a plugin's Spine clips come from " + LOCK_FILE
                            + " (node tools/plugin.mjs pack), never by hand — write \"anims\": \"auto\" or leave it out",
                            KitShared.M("at", Where(Ap(at, k))));
                        return null;
                    }
                    if (!SPINE_FIELDS.Contains(k))
                        list.Warning("PLUGIN_ASSET_IGNORED",
                            PathText(at) + "." + k + " is not a field of a Spine model (ignored)",
                            KitShared.M("at", Where(Ap(at, k))));
                }
                var skelV = Get(v, "skel");
                if (!FileOk(skelV, Exts(".skel"), Ap(at, "skel"))) return null;
                var skel = (string)skelV;
                int slash = skel.LastIndexOf('/');
                var dir = slash < 0 ? "" : skel.Substring(0, slash + 1);
                var name = skel.Substring(dir.Length, skel.Length - dir.Length - ".skel".Length);
                object atlasV = v.ContainsKey("atlas") ? v["atlas"] : dir + name + ".atlas";
                if (!FileOk(atlasV, Exts(".atlas"), Ap(at, "atlas"))) return null;
                var atlas = (string)atlasV;
                if (atlas != dir + name + ".atlas")
                {
                    list.Problem("PLUGIN_SPINE",
                        PathText(at) + ".atlas: " + atlas
                        + " — the atlas sits next to its skeleton with the same name (" + dir + name
                        + ".atlas): pixi-spine looks for it there",
                        KitShared.M("at", Where(Ap(at, "atlas")), "file", atlas));
                    return null;
                }
                object texturesV = v.ContainsKey("textures") ? v["textures"] : new List<object> { dir + name + ".png" };
                if (!(texturesV is List<object> texturesRaw) || texturesRaw.Count == 0 || texturesRaw.Count > 64)
                {
                    list.Problem("PLUGIN_SPINE", PathText(at) + ".textures: not a list of 1–64 page images",
                        KitShared.M("at", Where(Ap(at, "textures"))));
                    return null;
                }
                for (int i = 0; i < texturesRaw.Count; i++)
                {
                    var t = texturesRaw[i];
                    var pageAt = Ap(at, new[] { "textures", i.ToString(CultureInfo.InvariantCulture) });
                    if (!FileOk(t, IMAGE, pageAt)) return null;
                    var ts = (string)t;
                    if (!ts.StartsWith(dir, StringComparison.Ordinal))
                    {
                        list.Problem("PLUGIN_SPINE",
                            PathText(at) + ".textures: " + ts + " is outside the atlas's folder ("
                            + (dir.Length > 0 ? dir : "the plugin folder") + ") — its pages are found next to it",
                            KitShared.M("at", Where(pageAt), "file", ts));
                        return null;
                    }
                }
                if (v.ContainsKey("pma") && !(v["pma"] is bool))
                {
                    list.Problem("PLUGIN_SPINE", PathText(at) + ".pma: not true or false",
                        KitShared.M("at", Where(Ap(at, "pma"))));
                    return null;
                }
                var textures = new List<object>();
                foreach (var t in texturesRaw) if (!textures.Contains(t)) textures.Add(t);
                var model = new List<object> { skel, atlas };
                model.AddRange(textures);
                foreach (var rel in model) AddFile(rel);
                models.Add(model);
                return KitShared.M("skel", skel, "atlas", atlas, "textures", textures,
                    "pma", Equals(Get(v, "pma"), true));
            }

            void ReadValue(object kind, object v, string[] container, string key, string[] field)
            {
                var at = Ap(Ap(container, key), field);
                if (ops.Count >= OPS_LIMIT)
                {
                    if (ops.Count == OPS_LIMIT)
                    {
                        var text = "more than " + GameLogicShared.JsNum(OPS_LIMIT) + " writes";
                        list.Problem("PLUGIN_LIMIT", text, KitShared.M("detail", text));
                    }
                    return;
                }
                if (Equals(kind, "text"))
                {
                    // manifest 的一行（皮肤名或系列）：不是引用，只能是短文本。系列可以为空，名字不可以。
                    int min = field.Length > 0 && field[field.Length - 1] == "group" ? 0 : 1;
                    int n = v is string vs ? CodePoints(vs) : -1;
                    if (n < min || n > TEXT_MAX)
                    {
                        list.Problem("PLUGIN_ASSETS_SHAPE",
                            PathText(at) + ": not a text of " + min + "–" + TEXT_MAX + " characters",
                            KitShared.M("at", Where(at)));
                        return;
                    }
                    ops.Add(KitShared.M("at", ToList(at), "text", v));
                    return;
                }
                if (v is Dictionary<string, object> vd && vd.ContainsKey("ref"))
                {
                    var rk = vd["ref"];
                    if (!IsAssetKey(rk))
                    {
                        list.Problem("PLUGIN_REF", PathText(at) + ": { \"ref\": " + Short(rk) + " } does not name an entry",
                            KitShared.M("at", Where(at)));
                        return;
                    }
                    var from = Ap(Ap(container, (string)rk), field);
                    var target = vanilla != null ? GetPath(vanilla, from) : Undefined;
                    if (vanilla != null && ReferenceEquals(target, Undefined))
                    {
                        list.Problem("PLUGIN_REF",
                            PathText(at) + ": { \"ref\": \"" + (string)rk
                            + "\" } — this installation's art manifest (data/assets.json) has no " + string.Join(".", from),
                            KitShared.M("at", Where(at), "ref", rk));
                        return;
                    }
                    // 量到插件超预算为止（那时它反正会被拒：不必再量）
                    if (vanilla != null && copyBytes <= COPY_BYTES_LIMIT)
                        copyBytes += Notices.Stringify(target).Length;
                    ops.Add(KitShared.M("at", ToList(at), "ref", rk, "from", ToList(from)));
                    var clear = LocalModelClear(container, key, field);
                    if (clear != null) ops.Add(clear);
                    var rest = vd.Keys.Where(k => k != "ref").ToList();
                    if (rest.Count == 0) return;
                    if (kind is string)
                    {
                        list.Problem("PLUGIN_REF",
                            PathText(at) + ": a reference to " + (Equals(kind, "audioList") ? "an" : "a") + " "
                            + KindName(kind) + " takes no other key (" + string.Join(", ", rest) + ")",
                            KitShared.M("at", Where(at)));
                        return;
                    }
                    var restObj = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var k in rest) restObj[k] = vd[k];
                    ReadFields(kind, restObj, container, key, field);
                    return;
                }
                if (Equals(kind, "image") || Equals(kind, "audio"))
                {
                    if (FileOk(v, Equals(kind, "image") ? IMAGE : AUDIO, at))
                    {
                        ops.Add(KitShared.M("at", ToList(at), "file", v));
                        AddFile(v);
                    }
                    return;
                }
                if (Equals(kind, "audioList"))
                {
                    if (v is string)
                    {
                        if (FileOk(v, AUDIO, at))
                        {
                            ops.Add(KitShared.M("at", ToList(at), "file", v));
                            AddFile(v);
                        }
                        return;
                    }
                    if (!(v is List<object> vl) || vl.Count == 0 || vl.Count > LIST_FILES_LIMIT)
                    {
                        list.Problem("PLUGIN_ASSETS_SHAPE",
                            PathText(at) + ": not an audio file or a list of 1–" + GameLogicShared.JsNum(LIST_FILES_LIMIT),
                            KitShared.M("at", Where(at)));
                        return;
                    }
                    bool all = true;
                    for (int i = 0; i < vl.Count; i++)
                        if (!FileOk(vl[i], AUDIO, Ap(at, i.ToString(CultureInfo.InvariantCulture)))) { all = false; break; }
                    if (all)
                    {
                        ops.Add(KitShared.M("at", ToList(at), "files", new List<object>(vl)));
                        foreach (var rel in vl) AddFile(rel);
                    }
                    return;
                }
                if (Equals(kind, "track"))
                {
                    if (!(v is Dictionary<string, object> tr) || !tr.ContainsKey("loop"))
                    {
                        list.Problem("PLUGIN_ASSETS_SHAPE",
                            PathText(at) + ": not a track { \"loop\", \"intro\"? } or a reference",
                            KitShared.M("at", Where(at)));
                        return;
                    }
                    foreach (var k in tr.Keys)
                        if (k != "loop" && k != "intro")
                            list.Warning("PLUGIN_ASSET_IGNORED",
                                PathText(at) + "." + k + " is not a field of a track (ignored)",
                                KitShared.M("at", Where(Ap(at, k))));
                    if (!FileOk(tr["loop"], AUDIO, Ap(at, "loop"))
                        || (tr.ContainsKey("intro") && !FileOk(tr["intro"], AUDIO, Ap(at, "intro")))) return;
                    var track = KitShared.M("loop", tr["loop"]);
                    if (tr.ContainsKey("intro")) track["intro"] = tr["intro"];
                    ops.Add(KitShared.M("at", ToList(at), "track", track));
                    AddFile(tr["loop"]);
                    if (tr.ContainsKey("intro")) AddFile(tr["intro"]);
                    return;
                }
                if (Equals(kind, "spine"))
                {
                    if (!(v is Dictionary<string, object> sv) || !(Get(sv, "skel") is string))
                    {
                        list.Problem("PLUGIN_SPINE",
                            PathText(at) + ": not a Spine model { \"skel\", \"atlas\", \"textures\" } or a reference",
                            KitShared.M("at", Where(at)));
                        return;
                    }
                    var spine = ReadSpine(sv, at);
                    if (spine != null)
                    {
                        ops.Add(KitShared.M("at", ToList(at), "spine", spine));
                        var clear = LocalModelClear(container, key, field);
                        if (clear != null) ops.Add(clear);
                    }
                    return;
                }
                if (!(v is Dictionary<string, object> vo))
                {
                    var kd = (Kind)kind;
                    var names = kd.fields != null ? string.Join(", ", kd.fields.Keys) : "keyed entries";
                    list.Problem("PLUGIN_ASSETS_SHAPE",
                        PathText(at) + ": " + Short(v) + " is not an object of fields (" + names + ")",
                        KitShared.M("at", Where(at)));
                    return;
                }
                ReadFields(kind, vo, container, key, field);
            }

            void ReadFields(object kindObj, Dictionary<string, object> obj, string[] container, string key, string[] field)
            {
                var kind = (Kind)kindObj;
                if (kind.max.HasValue && obj.Count > kind.max.Value)
                {
                    var at = Ap(Ap(container, key), field);
                    var text = "more than " + GameLogicShared.JsNum(kind.max.Value) + " entries under " + PathText(at);
                    list.Problem("PLUGIN_LIMIT", text, KitShared.M("at", Where(at), "detail", text));
                    return;
                }
                foreach (var kv in obj)
                {
                    var at = Ap(Ap(container, key), Ap(field, kv.Key));
                    object sub;
                    if (kind.fields != null) sub = kind.fields.TryGetValue(kv.Key, out var f) ? f : null;
                    else if (!kind.key.IsMatch(kv.Key) || FORBIDDEN.Contains(kv.Key))
                    {
                        var at2 = Where(at);
                        var text = PathText(at) + " is not a " + (kind.keyName ?? "key");
                        if (kind.keyProblem) list.Problem("PLUGIN_ASSET_KEY", text, KitShared.M("at", at2, "where", kv.Key));
                        else list.Warning("PLUGIN_ASSET_IGNORED",
                            PathText(at) + " is not a field a cosmetic plugin changes (ignored)",
                            KitShared.M("at", at2));
                        continue;
                    }
                    else sub = kind.each;
                    if (sub == null)
                    {
                        list.Warning("PLUGIN_ASSET_IGNORED",
                            PathText(at) + " is not a field a cosmetic plugin changes (ignored)",
                            KitShared.M("at", Where(at)));
                        continue;
                    }
                    ReadValue(sub, kv.Value, container, key, Ap(field, kv.Key));
                }
            }

            void Walk(Dictionary<string, object> node, Dictionary<string, object> obj, string[] path)
            {
                foreach (var kv in obj)
                {
                    var at = Ap(path, kv.Key);
                    var next = node.TryGetValue(kv.Key, out var nx) ? nx as Dictionary<string, object> : null;
                    if (next == null)
                    {
                        list.Warning("PLUGIN_ASSET_IGNORED",
                            PathText(at) + " is not something a cosmetic plugin changes (ignored)",
                            KitShared.M("at", Where(at)));
                        continue;
                    }
                    if (!(kv.Value is Dictionary<string, object> x))
                    {
                        list.Problem("PLUGIN_ASSETS_SHAPE", PathText(at) + ": not an object",
                            KitShared.M("at", Where(at)));
                        continue;
                    }
                    var c = next.TryGetValue("$container", out var cv) ? cv as AssetContainer : null;
                    if (c == null)
                    {
                        Walk(next, x, at);
                        continue;
                    }
                    foreach (var kv2 in x)
                    {
                        if (!IsAssetKey(kv2.Key))
                        {
                            list.Problem("PLUGIN_ASSET_KEY",
                                PathText(at) + ": " + Short(kv2.Key) + " is not an entry key (letters, digits, _ . / -)",
                                KitShared.M("at", Where(Ap(at, kv2.Key)), "where", kv2.Key));
                            continue;
                        }
                        if (c.keys != null && !c.keys.Contains(kv2.Key))
                        {
                            list.Warning("PLUGIN_ASSET_IGNORED",
                                PathText(Ap(at, kv2.Key)) + " is not one of " + string.Join(", ", c.keys) + " (ignored)",
                                KitShared.M("at", Where(Ap(at, kv2.Key))));
                            continue;
                        }
                        ReadValue(c.record, kv2.Value, c.path, kv2.Key, new string[0]);
                    }
                }
            }

            Walk(TREE, (Dictionary<string, object>)assets, new string[0]);
            if (copyBytes > COPY_BYTES_LIMIT)
            {
                var text = "its references copy more than "
                    + GameLogicShared.JsNum(COPY_BYTES_LIMIT / 1048576) + " MB of this installation's manifest";
                list.Problem("PLUGIN_LIMIT", text, KitShared.M("at", Where(new string[0]), "detail", text));
            }

            // 这些写需要什么：原版 manifest 的条目 → assets.override，新条目 → assets.add
            if (vanilla != null && permissions != null)
            {
                var told = new HashSet<string>(StringComparer.Ordinal);
                foreach (var opRaw in ops)
                {
                    var op = (Dictionary<string, object>)opRaw;
                    if (Equals(Get(op, "implied"), true)) continue;
                    var at = (List<object>)Get(op, "at");
                    int depth = 1;
                    foreach (var c in ASSET_CONTAINERS)
                    {
                        bool match = true;
                        for (int i = 0; i < c.path.Length; i++)
                            if (i >= at.Count || !Equals(at[i], c.path[i])) { match = false; break; }
                        if (match) { depth = c.path.Length; break; }
                    }
                    var head = new List<object>();
                    for (int i = 0; i < at.Count && i <= depth; i++) head.Add(at[i]);
                    bool exists = !ReferenceEquals(GetPath(vanilla, head.Select(PathKey)), Undefined);
                    var need = exists ? "assets.override" : "assets.add";
                    if (!permissions.Contains(need) && !told.Contains(need))
                    {
                        told.Add(need);
                        list.Problem("PLUGIN_PERMISSION_MISSING",
                            PathText(at) + ": "
                            + (exists ? "changes an entry of this installation's manifest" : "adds an entry")
                            + " — needs the permission \"" + need + "\"",
                            KitShared.M("at", Where(at.Select(PathKey).ToArray()), "need", need,
                                "needs", new List<object> { need }));
                    }
                }
            }
            return Result();
        }
    }
}
