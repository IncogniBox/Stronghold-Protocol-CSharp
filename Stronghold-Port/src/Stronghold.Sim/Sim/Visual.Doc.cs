// Stronghold.Sim / Visual.Doc.cs
//
// 逐行移植自原工程 shared/plugins/visual.js 的第三面：URL 与定位（pluginFileUrl / modelHashOf / locateAssetPath）、
// 集的文档（prepareVisualDoc / spineValue）、铺到 manifest 上（layVisualOps / applyOps）、合并（mergePluginOps）
// 以及视觉哈希与文档校验（writesHashOf / visualHashInput / visualHashOf / checkVisualDoc）。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;

namespace Stronghold.Sim
{
    public static partial class Visual
    {
        sealed class RefEq : IEqualityComparer<object>
        {
            public static readonly RefEq Instance = new RefEq();
            public new bool Equals(object a, object b) => ReferenceEquals(a, b);
            public int GetHashCode(object o) => RuntimeHelpers.GetHashCode(o);
        }

        /// <summary>集的文档里的一条写，已经为任意 manifest 准备好；引用是 from（从 base 里拷）。</summary>
        public sealed class PreparedOp
        {
            public List<object> at;
            public List<object> from;
            public object value;
            public List<object> urls;
            public PreparedOp after;
            public bool isFrom;
        }

        /// <summary>一个集准备好的一组写：urls（文档写到的每个插件 URL）、dropped（丢掉的写的原因，前 16 条）。</summary>
        public sealed class PreparedSet
        {
            public List<PreparedOp> ops = new List<PreparedOp>();
            public List<string> urls = new List<string>();
            public HashSet<string> urlSet = new HashSet<string>(StringComparer.Ordinal);
            public List<string> dropped = new List<string>();
            public double droppedCount;
        }

        const int DROPPED_KEPT = 16;
        const string HEX_UPPER = "0123456789ABCDEF";

        static object Prop(object o, string k)
            => o is Dictionary<string, object> d && d.ContainsKey(k) ? d[k] : Undefined;

        static string Slice(string s, int max) => s.Length > max ? s.Substring(0, max) : s;

        /// <summary>JS 的 encodeURIComponent（未保留字符之外的 UTF-8 字节写成 %XX）。</summary>
        public static string EncodeUriComponent(string s)
        {
            var sb = new StringBuilder();
            foreach (var b in Sha256.Utf8(s))
            {
                if ((b >= 'A' && b <= 'Z') || (b >= 'a' && b <= 'z') || (b >= '0' && b <= '9')
                    || b == '-' || b == '_' || b == '.' || b == '!' || b == '~' || b == '*' || b == '\'' || b == '(' || b == ')')
                    sb.Append((char)b);
                else
                    sb.Append('%').Append(HEX_UPPER[b >> 4]).Append(HEX_UPPER[b & 15]);
            }
            return sb.ToString();
        }

        /// <summary>插件文件的服务 URL：/p/<id>/<hash8>/<path>，每一段 URL 编码。</summary>
        public static string PluginFileUrl(string id, string hash8, object rel)
            => PLUGIN_FILES_URL + id + "/" + hash8 + "/"
               + string.Join("/", JsString(rel).Split('/').Select(EncodeUriComponent));

        /// <summary>Spine 模型的哈希：它每个文件的 SHA-256 各占一行后的 SHA-256。</summary>
        public static string ModelHashOf(IEnumerable<string> shas) => Sha256.Sha256Hex(string.Join("\n", shas));

        /// <summary>manifest 的路径落在哪个容器、哪个记录键、哪些字段、那里的种类；不在容器里就 null。</summary>
        public static AssetLocation LocateAssetPath(object atObj)
        {
            if (!(atObj is List<object> at) || at.Count < 2 || at.Count > 8) return null;
            foreach (var k in at)
                if (!(k is string s && s.Length > 0 && s.Length <= 128 && !FORBIDDEN.Contains(s))) return null;
            var node = TREE;
            for (int i = 0; i < at.Count; i++)
            {
                node = node.TryGetValue((string)at[i], out var nx) ? nx as Dictionary<string, object> : null;
                if (node == null) return null;
                var c = node.TryGetValue("$container", out var cv) ? cv as AssetContainer : null;
                if (c == null) continue;
                object keyObj = i + 1 < at.Count ? at[i + 1] : null;
                if (!IsAssetKey(keyObj) || (c.keys != null && !c.keys.Contains((string)keyObj))) return null;
                var field = at.Skip(i + 2).Select(x => (string)x).ToArray();
                object kind = c.record;
                foreach (var f in field)
                {
                    if (kind is string) return null;
                    var kd = (Kind)kind;
                    kind = kd.fields != null
                        ? (kd.fields.TryGetValue(f, out var fk) ? fk : null)
                        : (kd.key.IsMatch(f) ? kd.each : null);
                    if (kind == null) return null;
                }
                return new AssetLocation { container = c.path, key = (string)keyObj, field = field, kind = kind };
            }
            return null;
        }

        /// <summary>
        /// 一个校验过的集文档，准备铺到 manifest 上：每个插件 URL 都从组合的文件表构建（绝不取自文档），
        /// 每条写都按它写的字段检查，按组合的装载顺序。不合适就丢掉（附原因）：那个条目保留它下面的画。
        /// </summary>
        public static PreparedSet PrepareVisualDoc(object doc)
        {
            var set = new PreparedSet();
            var ops = set.ops;
            var overlays = doc is Dictionary<string, object> dd
                           && Get(dd, "visual") is Dictionary<string, object> vis
                           && Get(vis, "overlays") is List<object> ovs
                ? ovs : new List<object>();
            var writes = new Dictionary<string, List<object>>(StringComparer.Ordinal);
            if (doc is Dictionary<string, object> dd2 && Get(dd2, "writes") is List<object> wl)
                foreach (var w in wl)
                    if (w is Dictionary<string, object> wd && Get(wd, "id") is string wid
                        && Get(wd, "ops") is List<object> wops && !writes.ContainsKey(wid))
                        writes[wid] = wops;

            foreach (var o in overlays)
            {
                if (!(o is Dictionary<string, object> od) || !(Get(od, "id") is string id)
                    || !(Get(od, "files") is Dictionary<string, object> files)) continue;
                var list = writes.TryGetValue(id, out var wl2) ? wl2 : new List<object>();

                void Drop(List<object> at, string why)
                {
                    set.droppedCount++;
                    if (set.dropped.Count < DROPPED_KEPT)
                        set.dropped.Add(id + ": " + (at != null ? PathText(at) : "assets") + ": " + why);
                }

                void AddUrl(string u)
                {
                    if (set.urlSet.Add(u)) set.urls.Add(u);
                }

                string FileUrl(object rel, List<object> exts, string hash = null)
                {
                    if (!(rel is string rs) || !Manifests.IsPackPath(rs) || !exts.Contains(Manifests.ExtOf(rs))
                        || !files.ContainsKey(rs) || !IsHex64(files[rs])) return null;
                    var h = !string.IsNullOrEmpty(hash) ? hash : JsString(files[rs]);
                    return PluginFileUrl(id, Slice(h, (int)FILE_URL_DIGITS), rs);
                }

                PreparedOp prev = null;
                void PrepareOne(object op)
                {
                    if (!(op is Dictionary<string, object> opd)) { Drop(null, "not a write"); return; }
                    var at = Get(opd, "at") as List<object>;
                    // 隐式的 clear：敌人 / token 的本地客户端模型，紧跟在写它模型的 op 之后（readAssetOverlay 放在那里）
                    if (Equals(Get(opd, "clear"), true))
                    {
                        bool path = at != null && at.Count == 3 && at[0] is string a0 && LOCAL_MODELS.Contains(a0)
                                    && IsAssetKey(at[1]) && Equals(at[2], "spineLocal");
                        var parent = path && prev != null && prev.at.Count == 3
                                     && Equals(prev.at[0], at[0]) && Equals(prev.at[1], at[1])
                                     && Equals(prev.at[2], "spine") ? prev : null;
                        if (parent != null)
                            ops.Add(new PreparedOp
                            {
                                at = new List<object>(at),
                                value = Undefined,
                                urls = parent.isFrom ? new List<object>() : new List<object>(parent.urls),
                                after = parent,
                            });
                        else
                            Drop(at, path
                                ? "a clear of a local-client model whose model write is left out"
                                : "a clear of something else than a local-client model");
                        return;
                    }
                    var loc = LocateAssetPath(at);
                    if (loc == null) { Drop(at, "not something a cosmetic plugin changes"); return; }
                    var kind = loc.kind;
                    if (opd.ContainsKey("from"))
                    {
                        var from = Get(opd, "from") as List<object>;
                        int depth = loc.container.Length;
                        bool ok = from != null && at != null && from.Count == at.Count;
                        if (ok)
                            for (int i = 0; i < loc.container.Length; i++)
                                if (i >= from.Count || !(from[i] is string fs && fs == loc.container[i])) { ok = false; break; }
                        if (ok) ok = from.Count > depth && IsAssetKey(from[depth]);
                        if (ok)
                            for (int i = 0; i < loc.field.Length; i++)
                                if (depth + 1 + i >= from.Count
                                    || !(from[depth + 1 + i] is string ff && ff == loc.field[i])) { ok = false; break; }
                        if (ok) ops.Add(new PreparedOp { at = new List<object>(at), from = new List<object>(from), isFrom = true });
                        else Drop(at, "a reference to another place than the same field of an entry of its container");
                        return;
                    }
                    if (opd.ContainsKey("file"))
                    {
                        var u = kind is string ks && ks == "image" ? FileUrl(opd["file"], IMAGE)
                            : kind is string ka && (ka == "audio" || ka == "audioList") ? FileUrl(opd["file"], AUDIO)
                            : null;
                        if (u != null)
                        {
                            ops.Add(new PreparedOp { at = new List<object>(at), value = u, urls = new List<object> { u } });
                            AddUrl(u);
                        }
                        else Drop(at, Short(opd["file"]) + " is no " + KindName(kind) + " of the set");
                        return;
                    }
                    if (opd.ContainsKey("files"))
                    {
                        List<object> urls2 = null;
                        if (kind is string ks2 && ks2 == "audioList" && Get(opd, "files") is List<object> fl
                            && fl.Count > 0 && fl.Count <= LIST_FILES_LIMIT)
                        {
                            urls2 = new List<object>();
                            foreach (var rel in fl) urls2.Add(FileUrl(rel, AUDIO));
                        }
                        if (urls2 != null && urls2.All(x => x != null))
                        {
                            ops.Add(new PreparedOp { at = new List<object>(at), value = urls2, urls = urls2 });
                            foreach (var u in urls2) AddUrl((string)u);
                        }
                        else Drop(at, "not a list of audio files of the set");
                        return;
                    }
                    if (opd.ContainsKey("text"))
                    {
                        // manifest 的一行（皮肤名或系列）：原样写入，没有集的 URL。空系列也写。
                        bool emptyOk = at.Count > 0 && Equals(at[at.Count - 1], "group");
                        var t = Get(opd, "text");
                        object value = Equals(kind, "text") && t is string ts
                                       && (ts.Length > 0 || emptyOk) && CodePoints(ts) <= TEXT_MAX
                            ? (object)ts : null;
                        if (value != null)
                            ops.Add(new PreparedOp { at = new List<object>(at), value = value, urls = new List<object>() });
                        else Drop(at, "not a text of the set");
                        return;
                    }
                    if (opd.ContainsKey("track"))
                    {
                        var tr = Get(opd, "track") as Dictionary<string, object>;
                        var loop = Equals(kind, "track") && tr != null ? FileUrl(Get(tr, "loop"), AUDIO) : null;
                        var intro = loop != null && tr.ContainsKey("intro") ? FileUrl(tr["intro"], AUDIO) : null;
                        if (loop != null && (!tr.ContainsKey("intro") || intro != null))
                        {
                            var value = intro != null
                                ? KitShared.M("intro", intro, "loop", loop)
                                : KitShared.M("loop", loop);
                            var us = intro != null
                                ? new List<object> { intro, loop }
                                : new List<object> { loop };
                            ops.Add(new PreparedOp { at = new List<object>(at), value = value, urls = us });
                            AddUrl(loop);
                            if (intro != null) AddUrl(intro);
                        }
                        else Drop(at, "not a track of audio files of the set");
                        return;
                    }
                    if (opd.ContainsKey("spine"))
                    {
                        var sp = Get(opd, "spine");
                        var value = Equals(kind, "spine") && sp is Dictionary<string, object> spd
                            ? SpineValue(spd, files, FileUrl) : null;
                        if (value != null)
                        {
                            var us = new List<object> { value["skel"], value["atlas"] };
                            us.AddRange((List<object>)value["textures"]);
                            ops.Add(new PreparedOp { at = new List<object>(at), value = value, urls = us });
                            foreach (var u in us) AddUrl((string)u);
                        }
                        else Drop(at, "not a Spine model of the set (its files, its folder, its clip data)");
                        return;
                    }
                    Drop(at, "not a write a cosmetic plugin makes");
                }

                for (int n = 0; n < list.Count; n++)
                {
                    if (n >= OPS_LIMIT)
                    {
                        Drop(null, "more than " + GameLogicShared.JsNum(OPS_LIMIT) + " writes");
                        break;
                    }
                    int before = ops.Count;
                    PrepareOne(list[n]);
                    prev = ops.Count > before ? ops[ops.Count - 1] : null;
                }
            }
            return set;
        }

        /// <summary>文档里的一条 Spine 写 → manifest 的 Spine 对象（URL 用模型的哈希，clip 数据按锁的形状重建）。</summary>
        static Dictionary<string, object> SpineValue(Dictionary<string, object> sp,
            Dictionary<string, object> files, Func<object, List<object>, string, string> fileUrl)
        {
            var skel = Get(sp, "skel");
            if (!(skel is string skelS) || !Manifests.IsPackPath(skelS) || Manifests.ExtOf(skelS) != ".skel") return null;
            int slash = skelS.LastIndexOf('/');
            var dir = slash < 0 ? "" : skelS.Substring(0, slash + 1);
            var name = skelS.Substring(dir.Length, skelS.Length - dir.Length - ".skel".Length);
            var atlas = Get(sp, "atlas");
            if (!(atlas is string atlasS) || atlasS != dir + name + ".atlas") return null;
            if (!(Get(sp, "textures") is List<object> texturesRaw) || texturesRaw.Count == 0 || texturesRaw.Count > 64)
                return null;
            if (!texturesRaw.All(t => t is string ts2 && ts2.StartsWith(dir, StringComparison.Ordinal))) return null;
            var textures = new List<object>();
            foreach (var t in texturesRaw) if (!textures.Contains(t)) textures.Add(t);
            var model = new List<object> { skelS, atlasS };
            model.AddRange(textures);
            if (!model.All(rel => files.ContainsKey((string)rel) && IsHex64(files[(string)rel]))) return null;
            var m = ModelHashOf(model.Select(rel => JsString(files[(string)rel])));
            var skelU = fileUrl(skelS, Exts(".skel"), m);
            var atlasU = fileUrl(atlasS, Exts(".atlas"), m);
            var texturesU = textures.Select(rel => (object)fileUrl(rel, IMAGE, m)).ToList();
            if (skelU == null || atlasU == null || !texturesU.All(x => x != null)) return null;
            Dictionary<string, object> meta = null;
            if (Get(sp, "meta") is Dictionary<string, object> md)
            {
                var copy = new Dictionary<string, object>(md, StringComparer.Ordinal);
                copy["sha256"] = files[skelS];
                meta = ReadLockSpine(copy);
            }
            if (meta == null) return null;
            return KitShared.M("skel", skelU, "atlas", atlasU, "textures", texturesU,
                "pma", Equals(Get(sp, "pma"), true),
                "anims", Get(meta, "anims"), "animations", Get(meta, "animations"),
                "events", Get(meta, "events"), "hits", Get(meta, "hits"), "bounds", Get(meta, "bounds"));
        }

        /// <summary>
        /// 把准备好的集按顺序铺到 manifest 上（房间的集，然后玩家的插件）：引用从 base 本身拷出（base 没有的条目丢掉），
        /// URL 加载失败的写（failed：public/js/assets.js）也略过，让它的条目显示下面的画。
        /// </summary>
        public static Dictionary<string, object> LayVisualOps(object baseManifest, List<PreparedSet> sets,
            HashSet<string> failed = null)
        {
            var ops = new List<object>();
            var dropped = new List<string>();
            var missing = new HashSet<PreparedOp>(RefEq.Instance);
            foreach (var set in sets)
            {
                foreach (var op in set.ops)
                {
                    if (op.isFrom)
                    {
                        var v = GetPath(baseManifest, op.from.Select(PathKey));
                        if (ReferenceEquals(v, Undefined))
                        {
                            missing.Add(op);
                            if (dropped.Count < DROPPED_KEPT)
                                dropped.Add(PathText(op.at) + ": this page's manifest has no "
                                            + string.Join(".", op.from.Select(PathKey)));
                            continue;
                        }
                        ops.Add(KitShared.M("at", op.at, "value", v));
                        continue;
                    }
                    if (op.after != null && missing.Contains(op.after)) continue;
                    if (failed != null && failed.Count > 0 && op.urls.Any(u => failed.Contains((string)u))) continue;
                    ops.Add(KitShared.M("at", op.at, "value", op.value));
                }
            }
            return KitShared.M("manifest", ApplyOps(baseManifest, ops),
                "dropped", dropped.Cast<object>().ToList());
        }

        /// <summary>
        /// 把解析好的写铺到 manifest 上：每个值整块写到它的路径，路上的对象复制 —— manifest 和 op 的值都不原地改。
        /// 经过 Object.prototype 名字的路径跳过。value 是 undefined 表示删掉（JSON 写出来就是不存在）。
        /// </summary>
        public static object ApplyOps(object manifest, List<object> ops)
        {
            var root = manifest is Dictionary<string, object> md
                ? new Dictionary<string, object>(md, StringComparer.Ordinal)
                : new Dictionary<string, object>(StringComparer.Ordinal);
            var fresh = new HashSet<object>(RefEq.Instance) { root };
            foreach (var opRaw in ops ?? new List<object>())
            {
                if (!(opRaw is Dictionary<string, object> op)) continue;
                if (!(Get(op, "at") is List<object> at) || at.Count == 0) continue;
                bool bad = false;
                foreach (var k in at)
                    if (!(k is string s) || FORBIDDEN.Contains(s)) { bad = true; break; }
                if (bad) continue;
                var node = root;
                for (int i = 0; i < at.Count - 1; i++)
                {
                    var key = (string)at[i];
                    var cur = node.TryGetValue(key, out var cv) ? cv : null;
                    Dictionary<string, object> next;
                    if (cur is Dictionary<string, object> cd && fresh.Contains(cur)) next = cd;
                    else if (cur is Dictionary<string, object> cd2) next = new Dictionary<string, object>(cd2, StringComparer.Ordinal);
                    else next = new Dictionary<string, object>(StringComparer.Ordinal);
                    fresh.Add(next);
                    node[key] = next;
                    node = next;
                }
                var last = (string)at[at.Count - 1];
                var value = Get(op, "value");
                if (ReferenceEquals(value, Undefined)) node.Remove(last);
                else node[last] = value;
            }
            return root;
        }

        /// <summary>
        /// 一个集里各插件的写在装载顺序下的合并（一张表），并在后一个插件改了前一个插件在此生效的写时给一条覆盖警告
        /// （同一路径，或一者在另一者里面；至多 VISUAL_LIMITS.warnings 条，每个路径与插件对各一条）。
        /// </summary>
        public static Dictionary<string, object> MergePluginOps(List<object> plugins)
        {
            string Key(List<object> at) => string.Join("\u0001", at.Select(PathKey));
            var owner = new Dictionary<string, string>(StringComparer.Ordinal);
            var below = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            var ops = new List<object>();
            var warnings = new List<object>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            void Warn(List<object> at, string earlier, string later)
            {
                var k = Key(at) + "\u0002" + earlier + "\u0002" + later;
                if (seen.Contains(k) || warnings.Count >= WARNINGS_LIMIT) return;
                seen.Add(k);
                warnings.Add(KitShared.M("code", "override", "params",
                    KitShared.M("path", string.Join(".", at.Select(PathKey)),
                        "plugins", new List<object> { earlier, later })));
            }
            foreach (var pRaw in plugins)
            {
                var p = (Dictionary<string, object>)pRaw;
                var id = (string)Get(p, "id");
                var list = Get(p, "ops") as List<object> ?? new List<object>();
                foreach (var opRaw in list)
                {
                    var op = (Dictionary<string, object>)opRaw;
                    if (Json.Truthy(Get(op, "implied"))) { ops.Add(op); continue; }
                    var at = Get(op, "at") as List<object>;
                    if (at == null) continue;
                    for (int n = 1; n <= at.Count; n++)
                    {
                        var o = owner.TryGetValue(Key(at.Take(n).ToList()), out var ov) ? ov : null;
                        if (o != null && o != id) Warn(at, o, id);
                    }
                    if (below.TryGetValue(Key(at), out var ds))
                        foreach (var d in ds)
                        {
                            var o = owner.TryGetValue(d, out var ov) ? ov : null;
                            if (o != null && o != id) Warn(at, o, id);
                        }
                    ops.Add(op);
                }
                foreach (var opRaw in list)
                {
                    var op = (Dictionary<string, object>)opRaw;
                    if (Json.Truthy(Get(op, "implied"))) continue;
                    var at = Get(op, "at") as List<object>;
                    if (at == null) continue;
                    var k0 = Key(at);
                    owner[k0] = id;
                    for (int n = 1; n < at.Count; n++)
                    {
                        var k = Key(at.Take(n).ToList());
                        if (!below.TryGetValue(k, out var set2)) { set2 = new List<string>(); below[k] = set2; }
                        if (!set2.Contains(k0)) set2.Add(k0);
                    }
                }
            }
            return KitShared.M("ops", ops, "warnings", warnings);
        }

        /// <summary>一个插件在 vs 里的 writes：它 ops 的规范 JSON 的 SHA-256（就服务器保存与服务的形状，没有 URL）。</summary>
        public static string WritesHashOf(object ops)
            => Sha256.Sha256Hex(Identity.CanonicalJson(ops is List<object> l ? l : new List<object>()));

        static Dictionary<string, object> Spread(object v)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (v is Dictionary<string, object> d)
                foreach (var kv in d) outp[kv.Key] = kv.Value;
            else if (v is List<object> l)
                for (int i = 0; i < l.Count; i++) outp[i.ToString(CultureInfo.InvariantCulture)] = l[i];
            else if (v is string s)
                for (int i = 0; i < s.Length; i++) outp[i.ToString(CultureInfo.InvariantCulture)] = s[i].ToString();
            return outp;
        }

        /// <summary>视觉哈希的输入（见文件头），规范形状。</summary>
        public static Dictionary<string, object> VisualHashInput(Dictionary<string, object> parts)
        {
            parts = parts ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var overlays = Get(parts, "overlays") as List<object> ?? new List<object>();
            var list = new List<object>();
            foreach (var o in overlays)
            {
                if (o == null) throw new InvalidOperationException("not plain data");
                var files = Prop(o, "files");
                var writes = Prop(o, "writes");
                list.Add(KitShared.M(
                    "id", JsString(Prop(o, "id")),
                    "version", JsString(Prop(o, "version")),
                    "files", Spread(files),
                    "writes", writes is string ws ? ws : ""));
            }
            return KitShared.M("v", VISUAL_HASH_VERSION, "assets", JsString(Prop(parts, "assets")), "overlays", list);
        }

        /// <summary>一个集的视觉哈希 vs：64 位小写十六进制。</summary>
        public static string VisualHashOf(Dictionary<string, object> parts)
            => Sha256.Sha256Hex(Identity.CanonicalJson(VisualHashInput(parts)));

        /// <summary>
        /// 浏览器对集的文档做的检查：组合要哈希成它被告知的 vs，每个插件的 ops 要哈希成组合里它的 writes ——
        /// 通过返回 null，否则返回问题（绝不抛）。之后 prepareVisualDoc 用它构建 URL。
        /// </summary>
        public static string CheckVisualDoc(object doc, object vsObj)
        {
            if (!IsVisualHash(vsObj)) return "no visual hash to check against";
            var vs = (string)vsObj;
            var docObj = doc as Dictionary<string, object>;
            var v = docObj != null ? Get(docObj, "visual") : null;
            if (!(v is Dictionary<string, object> vd) || !(Get(vd, "v") is double vv && vv == VISUAL_HASH_VERSION)
                || !(Get(vd, "assets") is string) || !(Get(vd, "overlays") is List<object>))
                return "not a visual set document";
            if (!(Get(vd, "vs") is string vss && vss == vs))
                return "the document names another set (" + Slice(JsString(Get(vd, "vs")), 16) + ")";
            try
            {
                if (VisualHashOf(KitShared.M("assets", Get(vd, "assets"), "overlays", Get(vd, "overlays"))) != vs)
                    return "its composition does not hash to its vs";
            }
            catch
            {
                return "its composition is not plain data";
            }
            var writes = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var w in Get(docObj, "writes") is List<object> wl ? wl : new List<object>())
            {
                if (!(w is Dictionary<string, object> wd) || !(Get(wd, "id") is string wid) || writes.ContainsKey(wid))
                    return "its writes are not one list per plugin";
                writes[wid] = Get(wd, "ops");
            }
            try
            {
                foreach (var o in (List<object>)Get(vd, "overlays"))
                {
                    if (o == null) throw new InvalidOperationException("not plain data");
                    var oid = Prop(o, "id");
                    var oidS = oid as string;
                    object wops = oidS != null && writes.TryGetValue(oidS, out var raw)
                        ? (raw ?? new List<object>()) : new List<object>();
                    if (WritesHashOf(wops) != (Prop(o, "writes") as string))
                        return "the writes of " + Slice(JsString(oid), 32) + " are not the ones its vs names";
                    if (oidS != null) writes.Remove(oidS);
                }
            }
            catch
            {
                return "its writes are not plain data";
            }
            if (writes.Count > 0) return "it has writes of a plugin its composition does not name";
            return null;
        }
    }
}
