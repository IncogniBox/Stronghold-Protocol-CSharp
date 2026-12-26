using System.Text;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/plugins/fxAssets.js` 的 `readFxAssets`：把 `assets.fx` 声明的编译效果读成预览 / 内容集要的那一份值
    /// （`config` / `index` / `prefabs` / `textures` / `images` / `owners`），并把用到的文件按顺序收集起来。
    /// 任何形状问题都抛异常，调用方把它记成一条 `PLUGIN_PART_SHAPE`（`fx: …`）。
    /// </summary>
    internal static class StudioFxAssets
    {
        internal sealed class ReadResult
        {
            public readonly List<string> Files = new();
            public Dictionary<string, object> Value;
        }

        static object Get(Dictionary<string, object> o, string k)
            => o != null && o.TryGetValue(k, out var v) ? v : null;
        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;
        static List<object> Arr(object v) => v as List<object>;
        static string Str(object v) => Wire.Str(v);
        static bool IsObj(object v) => v is Dictionary<string, object>;
        static double Num(object v, double d = 0) => v is double n && !double.IsNaN(n) && !double.IsInfinity(n) ? n : d;

        static void Check(bool ok, string message)
        {
            if (!ok) throw new Exception(message);
        }

        static bool Allowed(object v, params string[] names)
            => v is Dictionary<string, object> d && d.Keys.All(k => Array.IndexOf(names, k) >= 0);

        static bool Table(object v, double cap)
            => v is Dictionary<string, object> d && d.Count <= cap && d.Keys.All(VfxPluginFormat.FxId);

        public static ReadResult Read(string dir, Dictionary<string, object> config, IReadOnlyList<string> owners,
            List<object> listed)
        {
            var errors = VfxPluginFormat.PluginFxProblems(config, owners.ToList());
            if (errors.Count > 0) throw new Exception(string.Join("; ", errors));

            var sizes = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var fRaw in listed)
            {
                var f = Obj(fRaw);
                if (f == null || Equals(Get(f, "link"), true)) continue;
                string rel = Str(Get(f, "rel"));
                if (rel != null) sizes[rel] = Num(Get(f, "bytes"));
            }

            var used = new HashSet<string>(StringComparer.Ordinal);
            var order = new List<string>();
            double bytes = 0, jsonBytes = 0;

            byte[] ReadFile(string rel)
            {
                Check(VfxPluginFormat.FxPath(rel) && sizes.ContainsKey(rel), "missing or unsafe effect file " + rel);
                string abs = dir;
                foreach (var component in rel.Split('/'))
                {
                    abs = Path.Combine(abs, component);
                    Check(!IsLink(abs), "effect symlink refused");
                }
                if (!used.Contains(rel))
                {
                    used.Add(rel);
                    order.Add(rel);
                    bytes += sizes[rel];
                }
                Check(used.Count <= VfxPluginFormat.PLUGIN_FX_LIMITS["files"]
                      && bytes <= VfxPluginFormat.PLUGIN_FX_LIMITS["bytes"]
                      && (!rel.EndsWith(".json", StringComparison.Ordinal)
                          || sizes[rel] <= VfxPluginFormat.PLUGIN_FX_LIMITS["jsonBytes"]),
                    "effect file/byte limit");
                return File.ReadAllBytes(abs);
            }

            object ReadJson(string rel)
            {
                var b = ReadFile(rel);
                jsonBytes += b.Length;
                Check(jsonBytes <= 4 * 1024 * 1024, "compiled effect JSON exceeds 4 MB");
                var doc = Json.Parse(Encoding.UTF8.GetString(b));
                VfxPluginValidate.BoundedFxJson(doc);
                return doc;
            }

            var images = new Dictionary<string, object>(StringComparer.Ordinal);
            Dictionary<string, object> Image(string rel)
            {
                if (images.TryGetValue(rel, out var hit)) return Obj(hit);
                var b = ReadFile(rel);
                Check(rel.EndsWith(".png", StringComparison.Ordinal) && b.Length >= 33
                      && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47
                      && b[4] == 0x0D && b[5] == 0x0A && b[6] == 0x1A && b[7] == 0x0A
                      && Encoding.ASCII.GetString(b, 12, 4) == "IHDR",
                    "effect texture must be PNG");
                uint w = (uint)(b[16] << 24 | b[17] << 16 | b[18] << 8 | b[19]);
                uint h = (uint)(b[20] << 24 | b[21] << 16 | b[22] << 8 | b[23]);
                double max = VfxPluginFormat.PLUGIN_FX_LIMITS["textureSize"];
                Check(w > 0 && h > 0 && w <= max && h <= max && b[24] == 8 && (b[25] == 2 || b[25] == 6),
                    "effect texture: 8-bit RGB/RGBA PNG, at most 2048 square");
                var entry = KitShared.M("w", (double)w, "h", (double)h);
                images[rel] = entry;
                return entry;
            }

            var flipbooks = Obj(Get(config, "flipbooks")) ?? new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var bRaw in flipbooks.Values)
            {
                var b = Obj(bRaw) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var im = Image(Str(Get(b, "image")));
                double w = Num(Get(im, "w")), h = Num(Get(im, "h"));
                double cols = Num(Get(b, "cols")), frames = Num(Get(b, "frames"));
                Check(cols > 0 && w % cols == 0 && h % Math.Ceiling(frames / cols) == 0,
                    "flipbook cells must divide the image");
            }

            var prefabs = new Dictionary<string, object>(StringComparer.Ordinal);
            var textures = new Dictionary<string, object>(StringComparer.Ordinal);
            object index = null;
            string indexRel = Str(Get(config, "index"));
            if (indexRel != null)
            {
                index = ReadJson(indexRel);
                var idx = Obj(index);
                Check(Allowed(index, "format", "version", "units", "skills", "prefabs", "textures", "projectiles")
                      && Str(Get(idx, "format")) == "fx-index" && Num(Get(idx, "version")) == 3,
                    "fx-index version 3 required");
                foreach (var pair in new[] { ("units", "units"), ("skills", "effects"), ("prefabs", "effects"), ("textures", "effects") })
                    Check(Table(Get(idx, pair.Item1), VfxPluginFormat.PLUGIN_FX_LIMITS[pair.Item2]),
                        "invalid index " + pair.Item1);
                var projectiles = Get(idx, "projectiles");
                Check(projectiles == null || (IsObj(projectiles) && Obj(projectiles).Count == 0),
                    "use fx.bind.projectile for plugin projectiles");
                foreach (var id in (Obj(Get(idx, "units")) ?? new Dictionary<string, object>(StringComparer.Ordinal)).Keys)
                    Check(VfxPluginFormat.OwnsFxUnit(id, owners),
                        "compiled units must belong to the plugin or a declared dependency");
                foreach (var kv in Obj(Get(idx, "textures")) ?? new Dictionary<string, object>(StringComparer.Ordinal))
                {
                    Check(Allowed(kv.Value, "file") && VfxPluginFormat.FxPath(Get(Obj(kv.Value), "file")),
                        "invalid texture entry");
                    string file = Str(Get(Obj(kv.Value), "file"));
                    var im = Image(file);
                    textures[kv.Key] = KitShared.M("path", file, "w", Get(im, "w"), "h", Get(im, "h"));
                }
                foreach (var kv in Obj(Get(idx, "prefabs")) ?? new Dictionary<string, object>(StringComparer.Ordinal))
                {
                    var p = Obj(kv.Value);
                    Check(Allowed(p, "file", "looping", "spawn", "follow")
                          && VfxPluginFormat.FxPath(Get(p, "file"))
                          && (Str(Get(p, "file")) ?? "").EndsWith(".json", StringComparison.Ordinal),
                        "invalid prefab entry");
                    Check(!flipbooks.ContainsKey(kv.Key), "prefab and flipbook ids must differ");
                    var d = VfxPluginValidate.ValidateFxPrefab(ReadJson(Str(Get(p, "file"))), textures);
                    Check(Str(Get(Obj(d), "key")) == kv.Key, "prefab key differs from index");
                    prefabs[kv.Key] = d;
                }
                bool UseOk(Dictionary<string, object> u)
                    => Allowed(u, "keys", "role", "from", "ability", "oneshot")
                       && Arr(Get(u, "keys")) is List<object> keys && keys.Count <= 16
                       && keys.All(k => prefabs.ContainsKey(Str(k)))
                       && new[] { "start", "loop", "end", "hit", "cast" }.Contains(Str(Get(u, "role")));
                foreach (var sRaw in (Obj(Get(idx, "skills")) ?? new Dictionary<string, object>(StringComparer.Ordinal)).Values)
                {
                    var s = Obj(sRaw);
                    Check(Allowed(s, "uses", "mode", "rootClass") && Arr(Get(s, "uses")) is List<object> uses
                          && uses.Count <= 128 && uses.All(u => UseOk(Obj(u))),
                        "invalid skill uses");
                }
                foreach (var uRaw in (Obj(Get(idx, "units")) ?? new Dictionary<string, object>(StringComparer.Ordinal)).Values)
                {
                    var u = Obj(uRaw);
                    var umodes = Arr(Get(u, "modes"));
                    Check(Allowed(u, "kind", "skills", "modes", "startEffect", "deadEffect")
                          && Str(Get(u, "kind")) == "char"
                          && IsObj(Get(u, "skills")) && Obj(Get(u, "skills")).Count <= 10
                          && umodes != null && umodes.Count <= 10,
                        "invalid unit");
                    var skills = Obj(Get(u, "skills"));
                    var idxSkills = Obj(Get(idx, "skills")) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var kv in skills)
                        Check(idxSkills.ContainsKey(kv.Key)
                              && Wire.Stringify(kv.Value) == Wire.Stringify(idxSkills[kv.Key]),
                            "unit skills must match index skills");
                    foreach (var mRaw in umodes)
                    {
                        var m = Obj(mRaw);
                        Check(Allowed(m, "name", "attack") && Str(Get(m, "name")) != null
                              && Allowed(Get(m, "attack"), "cast", "hit"),
                            "invalid attack mode");
                        foreach (var k in new[] { "cast", "hit" })
                        {
                            var rows = Arr(Get(Obj(Get(m, "attack")), k));
                            Check(rows != null && rows.Count <= 32 && rows.All(row =>
                                Allowed(row, "effects", "oneshot", "startEvent", "endEvent")
                                && Arr(Get(Obj(row), "effects")) is List<object> effects && effects.Count <= 16
                                && effects.All(id => prefabs.ContainsKey(Str(id)))),
                                "invalid attack effect uses");
                        }
                    }
                    foreach (var k in new[] { "startEffect", "deadEffect" })
                    {
                        object v = Get(u, k);
                        Check(v == null || prefabs.ContainsKey(Str(v)), "invalid unit effect");
                    }
                }
            }

            foreach (var phases in (Obj(Get(config, "bind")) ?? new Dictionary<string, object>(StringComparer.Ordinal)).Values)
                foreach (var phase in (Obj(phases) ?? new Dictionary<string, object>(StringComparer.Ordinal)).Values)
                    foreach (var id in (Obj(phase) ?? new Dictionary<string, object>(StringComparer.Ordinal)).Values)
                        Check(prefabs.ContainsKey(Str(id)) || flipbooks.ContainsKey(Str(id)),
                            "missing bound effect " + Str(id));

            var value = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["config"] = config, ["index"] = index, ["prefabs"] = prefabs, ["textures"] = textures,
                ["images"] = images, ["owners"] = owners.Select(x => (object)x).ToList(),
            };
            var result = new ReadResult { Value = value };
            result.Files.AddRange(order);
            return result;
        }

        static bool IsLink(string abs)
        {
            try
            {
                FileSystemInfo info = Directory.Exists(abs) ? new DirectoryInfo(abs) : new FileInfo(abs);
                return info.LinkTarget != null;
            }
            catch (Exception) { return false; }
        }
    }
}
