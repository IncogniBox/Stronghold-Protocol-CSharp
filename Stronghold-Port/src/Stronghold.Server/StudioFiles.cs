using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/studio/files.js` 的读取那一半（`createPluginFiles` 的 root / resolve / stat / list）：工坊碰到的每个文件
    /// 都在 `plugins/&lt;id&gt;/` 里 —— 一段路都不许穿过符号链接，解析后的真实路径不许离开插件根。
    /// </summary>
    internal sealed class StudioFiles
    {
        /// <summary>`visual.js LOCK_FILE`。</summary>
        public const string LockFile = "plugin.lock.json";

        /// <summary>`files.js WRITABLE`：工坊写的文件类型（素材扩展名 + `.json` / `.md` / `.txt`）。</summary>
        public static readonly string[] Writable =
            Manifests.ASSET_EXT.Cast<string>().Concat(new[] { ".json", ".md", ".txt" }).ToArray();

        readonly string _base;

        public StudioFiles(string pluginsDir) { _base = Path.GetFullPath(pluginsDir); }

        static Dictionary<string, object> D(params object[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        static StudioError Bad(string detail, int status = 400)
            => new StudioError("PLUGIN_STUDIO_PATH", status, D("detail", detail), detail);

        /// <summary>`fs.realpathSync.native` 的近似：路径末段是链接就换成它的目标绝对路径。</summary>
        static string Real(string path)
        {
            string full = Path.GetFullPath(path);
            try
            {
                FileSystemInfo info = Directory.Exists(full) ? new DirectoryInfo(full) : new FileInfo(full);
                string target = info.LinkTarget;
                if (target == null) return full;
                string resolved = Path.IsPathRooted(target) ? target : Path.Combine(Path.GetDirectoryName(full) ?? "", target);
                return Path.GetFullPath(resolved);
            }
            catch (Exception) { return full; }
        }

        /// <summary>`lstat`：存在？是目录？是链接？（链接就算它的目标不在也算存在。）</summary>
        static void Lstat(string abs, out bool exists, out bool isDir, out bool isLink)
        {
            exists = false; isDir = false; isLink = false;
            try
            {
                FileSystemInfo info;
                if (Directory.Exists(abs)) { info = new DirectoryInfo(abs); isDir = true; exists = true; }
                else { info = new FileInfo(abs); exists = info.Exists; }
                isLink = info.LinkTarget != null;
                if (isLink) exists = true;
            }
            catch (Exception) { exists = false; isDir = false; isLink = false; }
        }

        /// <summary>`realBase(create)`：`plugins/` 的真实路径（缺了会抛，与 JS 的 realpathSync 同一条）。</summary>
        string RealBase(bool create = false)
        {
            if (create) Directory.CreateDirectory(_base);
            return Real(_base);
        }

        /// <summary>`files.root(id)`：插件的真实路径；不是插件 id / 不在 / 是链接 / 指到外面都抛 StudioError。</summary>
        public string Root(string id)
        {
            if (!Manifests.IsPluginId(id))
                throw new StudioError("PLUGIN_ID", 400, D("id", TextOf(id, 40)), TextOf(id, 40) + " is not a plugin id");
            string top = RealBase();
            string dir = Path.Combine(top, id);
            Lstat(dir, out bool exists, out bool isDir, out bool isLink);
            if (!exists) throw new StudioError("PLUGIN_UNKNOWN", 404, D("id", id), id + " is not a plugin folder");
            if (isLink)
                throw new StudioError("PLUGIN_STUDIO_PATH", 403, D("detail", "plugins/" + id + " is a symbolic link"),
                    "plugins/" + id + " is a symbolic link");
            if (!isDir) throw new StudioError("PLUGIN_UNKNOWN", 404, D("id", id), id + " is not a plugin folder");
            string real = Real(dir);
            if (!string.Equals(Path.GetDirectoryName(real), top, StringComparison.Ordinal))
                throw new StudioError("PLUGIN_STUDIO_PATH", 403, D("detail", "plugins/" + id + " is a symbolic link"),
                    "plugins/" + id + " is a symbolic link");
            return real;
        }

        /// <summary>`files.ids()`：plugins/ 里**真文件夹**的插件 id（点 / 下划线模板不算），按序数排序。</summary>
        public List<string> Ids()
        {
            var outp = new List<string>();
            string top;
            try { top = RealBase(); } catch (Exception) { return outp; }
            IEnumerable<string> names;
            try { names = Directory.EnumerateFileSystemEntries(top).Select(Path.GetFileName); }
            catch (Exception) { return outp; }
            foreach (var name in names)
            {
                if (!Manifests.IsPluginId(name)) continue;
                Lstat(Path.Combine(top, name), out bool exists, out bool isDir, out bool isLink);
                if (exists && !isLink && isDir) outp.Add(name);
            }
            outp.Sort(StringComparer.Ordinal);
            return outp;
        }

        /// <summary>`files.resolve(id, rel)`：每一步都不许是链接，最后不许离开插件根。</summary>
        public string Resolve(string id, string rel)
        {
            if (!Manifests.IsPackPath(rel)) throw Bad(TextOf(rel, 80) + " is not a plain path inside the plugin folder");
            string top = Root(id);
            string cur = top;
            var parts = rel.Split('/');
            for (int i = 0; i < parts.Length; i++)
            {
                cur = Path.Combine(cur, parts[i]);
                Lstat(cur, out bool exists, out bool isDir, out bool isLink);
                if (!exists)
                    throw new StudioError("PLUGIN_FILE_MISSING", 404, D("file", rel), rel + " is missing");
                if (isLink)
                    throw Bad(string.Join("/", parts.Take(i + 1)) + " is a symbolic link", 403);
                if (i < parts.Length - 1 && !isDir)
                    throw Bad(string.Join("/", parts.Take(i + 1)) + " is not a folder");
            }
            string real = Real(cur);
            if (!string.Equals(real, top, StringComparison.Ordinal)
                && !real.StartsWith(top + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                throw Bad(rel + " leads out of the plugin folder", 403);
            return real;
        }

        /// <summary>`files.stat(id, rel)`：解析后的那个文件（不是文件 ⇒ 404）。</summary>
        public string Stat(string id, string rel)
        {
            string abs = Resolve(id, rel);
            Lstat(abs, out bool exists, out bool isDir, out _);
            if (!exists || isDir) throw new StudioError("PLUGIN_FILE_MISSING", 404, D("file", rel), rel + " is not a file");
            return abs;
        }

        /// <summary>`files.readSidecar(id, name)`：工坊自己的点文件（`.studio.json`），读不出来给 null。</summary>
        public string ReadSidecar(string id, string name)
        {
            if (name != ".studio.json") throw Bad(TextOf(name, 40) + " is not a file of the studio");
            string abs = Path.Combine(Root(id), name);
            try
            {
                var info = new FileInfo(abs);
                if (!info.Exists || info.Length > 8L * 1024 * 1024) return null;
                return File.ReadAllText(abs);
            }
            catch (Exception) { return null; }
        }

        /// <summary>`files.list(id)`：`listPluginFiles(root(id))`（rel / bytes / link）。</summary>
        public List<object> List(string id)
            => PluginFileWalk.List(Root(id), out _);

        /// <summary>`files.resolve(id, rel, { forWrite: true })`：缺的段留着（写的时候再建），已有的段照样查链接。</summary>
        public string ResolveForWrite(string id, string rel)
        {
            if (!Manifests.IsPackPath(rel)) throw Bad(TextOf(rel, 80) + " is not a plain path inside the plugin folder");
            string top = Root(id);
            var parts = rel.Split('/');
            for (int i = 0; i < parts.Length; i++)
            {
                string cur = Path.Combine(new[] { top }.Concat(parts.Take(i + 1)).ToArray());
                Lstat(cur, out bool exists, out bool isDir, out bool isLink);
                if (!exists) return Path.Combine(new[] { top }.Concat(parts).ToArray());
                if (isLink) throw Bad(string.Join("/", parts.Take(i + 1)) + " is a symbolic link", 403);
                if (i < parts.Length - 1 && !isDir)
                    throw Bad(string.Join("/", parts.Take(i + 1)) + " is not a folder");
            }
            return Path.Combine(new[] { top }.Concat(parts).ToArray());
        }

        /// <summary>`files.js writable`。</summary>
        static bool IsWritable(string rel)
            => Array.IndexOf(Writable, Manifests.ExtOf(rel)) >= 0 && rel != LockFile;

        /// <summary>`files.root(id, { create: true })`：新插件文件夹（同名的另一个大小写也算已存在）。</summary>
        public string RootCreate(string id)
        {
            if (!Manifests.IsPluginId(id))
                throw new StudioError("PLUGIN_ID", 400, D("id", TextOf(id, 40)), TextOf(id, 40) + " is not a plugin id");
            string top = RealBase(create: true);
            string dir = Path.Combine(top, id);
            Lstat(dir, out bool exists, out _, out _);
            if (exists)
                throw new StudioError("PLUGIN_STUDIO_EXISTS", 409, D("id", id), id + " exists");
            string clash = null;
            try
            {
                clash = Directory.EnumerateFileSystemEntries(top)
                    .Select(Path.GetFileName)
                    .FirstOrDefault(n => string.Equals(n, id, StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception) { /* 空目录 */ }
            if (clash != null)
                throw new StudioError("PLUGIN_STUDIO_EXISTS", 409, D("id", clash), clash + " exists");
            Directory.CreateDirectory(dir);
            return Real(dir);
        }

        const long FileBytes = 64L * 1024 * 1024, ManifestBytes = 1024L * 1024, JsonBytes = 8L * 1024 * 1024;
        const long PluginFiles = 5000;

        /// <summary>
        /// `studioByteLimit(dir, incoming)`：清单里 class 对应的字节上限（cosmetic 512 MiB，其余 200 MiB）；
        /// 缺清单用 `PLUGIN_MAX_BYTES`，清单解析失败用默认类上限。
        /// </summary>
        public static double StudioByteLimit(string dir, byte[] incoming = null)
        {
            byte[] bytes = incoming;
            if (bytes == null)
            {
                string file = Path.Combine(dir, Manifests.PLUGIN_MANIFEST);
                Lstat(file, out bool exists, out bool isDir, out bool isLink);
                if (!exists) return Manifests.PLUGIN_MAX_BYTES;
                if (isDir || isLink) throw Bad(Manifests.PLUGIN_MANIFEST + " is not a plain file", 403);
                if (new FileInfo(file).Length > ManifestBytes) throw new StudioError("PLUGIN_STUDIO_SIZE", 413);
                bytes = File.ReadAllBytes(file);
            }
            object manifest;
            try { manifest = Json.Parse(System.Text.Encoding.UTF8.GetString(bytes)); }
            catch (Exception) { return Manifests.PluginByteLimit(null); }
            return Manifests.PluginByteLimit(
                manifest is Dictionary<string, object> md && md.TryGetValue("class", out var c) ? c : null);
        }

        /// <summary>`files.write(id, rel, data, { generated, aggregate })`：限额 / 类型 / 目录总量，临时文件改名覆盖。</summary>
        public void Write(string id, string rel, byte[] data, bool generated = false, bool aggregate = true)
        {
            string ext = Manifests.ExtOf(rel);
            if (!IsWritable(rel) && !(generated && (rel == LockFile || ext == ".js" || ext == ".html" || ext == ".css")))
                throw new StudioError("PLUGIN_FILE_TYPE", 400,
                    D("file", rel, "ext", ext.Length > 0 ? ext : "-", "class", "cosmetic"),
                    rel + ": not a file type the studio writes");
            long limit = rel == "plugin.json" ? ManifestBytes : ext == ".json" ? JsonBytes : FileBytes;
            if (data.LongLength > limit)
                throw new StudioError("PLUGIN_STUDIO_SIZE", 413,
                    D("max", System.Math.Round((double)limit / 1048576) + " MB", "file", rel),
                    rel + ": larger than " + limit + " bytes");
            string top = Root(id);
            string abs = ResolveForWrite(id, rel);
            if (aggregate)
            {
                var files = PluginFileWalk.List(top, out string truncated);
                if (truncated != null)
                    throw new StudioError("PLUGIN_FILE_SIZE", 413, D("where", "a folder over the walk limits"),
                        "the plugin folder is over its walk limits");
                double old = 0, total = 0;
                bool had = false;
                foreach (var fRaw in files)
                {
                    var f = fRaw as Dictionary<string, object>;
                    string r = Wire.Str(f != null && f.TryGetValue("rel", out var rv) ? rv : null);
                    double b = f != null && f.TryGetValue("bytes", out var bv) && bv is double bd ? bd : 0;
                    total += b;
                    if (r == rel) { old = b; had = true; }
                }
                double bytes = total - old + data.LongLength;
                double byteLimit = StudioByteLimit(top, rel == Manifests.PLUGIN_MANIFEST ? data : null);
                if (bytes > byteLimit)
                    throw new StudioError("PLUGIN_STUDIO_SIZE", 413,
                        D("max", GameLogicShared.JsNum(byteLimit / 1048576.0) + " MB"),
                        "the plugin would be over its size limit");
                if (!had && files.Count + 1 > PluginFiles)
                    throw new StudioError("PLUGIN_FILE_SIZE", 413, D("where", (files.Count + 1) + " files"), "too many files");
            }
            string dir = Path.GetDirectoryName(abs) ?? top;
            Directory.CreateDirectory(dir);
            string cur = top;
            foreach (var part in Path.GetRelativePath(top, dir)
                .Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries))
            {
                cur = Path.Combine(cur, part);
                Lstat(cur, out bool exists, out bool isDir, out bool isLink);
                if (!exists) continue;
                if (isLink || !isDir)
                    throw Bad(Path.GetRelativePath(top, cur).Replace('\\', '/') + " is not a plain folder", 403);
            }
            string realDir = Real(dir);
            if (!string.Equals(realDir, top, StringComparison.Ordinal)
                && !realDir.StartsWith(top + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                throw Bad(rel + " leads out of the plugin folder", 403);
            string tmp = Path.Combine(dir, ".studio-" + Guid.NewGuid().ToString("N").Substring(0, 12) + ".tmp");
            using (var fs = new FileStream(tmp, FileMode.CreateNew))
                fs.Write(data, 0, data.Length);
            try
            {
                Lstat(abs, out bool exists, out bool isDir, out _);
                if (exists && isDir) throw Bad(rel + " is not a file");
                File.Move(tmp, abs, true);
            }
            catch (Exception)
            {
                try { File.Delete(tmp); } catch (Exception) { /* 已没了 */ }
                throw;
            }
        }

        /// <summary>`files.remove(id, rel)`：删一个普通文件（绝不是 plugin.json），然后把空下来的文件夹删掉。</summary>
        public void Remove(string id, string rel)
        {
            if (rel == "plugin.json") throw Bad("plugin.json is never removed by the studio");
            string abs = Stat(id, rel);
            File.Delete(abs);
            string top = Root(id);
            for (string dir = Path.GetDirectoryName(abs) ?? "";
                dir != top && dir.StartsWith(top + Path.DirectorySeparatorChar, StringComparison.Ordinal);
                dir = Path.GetDirectoryName(dir) ?? "")
            {
                try { Directory.Delete(dir); } catch (Exception) { break; }
            }
        }

        /// <summary>`files.writeSidecar(id, name, data)`：工坊自己的点文件（临时文件改名覆盖；链接被替换，不跟随）。</summary>
        public void WriteSidecar(string id, string name, byte[] data)
        {
            if (name != ".studio.json") throw Bad(TextOf(name, 40) + " is not a file of the studio");
            if (data.LongLength > 8L * 1024 * 1024)
                throw new StudioError("PLUGIN_STUDIO_SIZE", 413, D("max", "8 MB", "file", name));
            string top = Root(id);
            string abs = Path.Combine(top, name);
            string tmp = Path.Combine(top, ".studio-" + Guid.NewGuid().ToString("N").Substring(0, 12) + ".tmp");
            using (var fs = new FileStream(tmp, FileMode.CreateNew))
                fs.Write(data, 0, data.Length);
            try
            {
                Lstat(abs, out bool exists, out bool isDir, out bool isLink);
                if (exists && !isLink && isDir) throw Bad(name + " is not a file");
                File.Move(tmp, abs, true);
            }
            catch (Exception)
            {
                try { File.Delete(tmp); } catch (Exception) { /* 已没了 */ }
                throw;
            }
        }

        /// <summary>`files.moveOut(id, rel)`：把一个文件挪进 `_moved/&lt;id&gt;/…`（重名依次 `.2`…`.999`），返回相对路径。</summary>
        public string MoveOut(string id, string rel)
        {
            string abs = Stat(id, rel);
            string top = RealBase();
            string cur = top;
            var parts = rel.Split('/');
            var folders = new List<string> { "_moved", id };
            folders.AddRange(parts.Take(parts.Length - 1));
            foreach (var part in folders)
            {
                cur = Path.Combine(cur, part);
                Lstat(cur, out bool exists, out bool isDir, out bool isLink);
                if (!exists) Directory.CreateDirectory(cur);
                else if (isLink || !isDir)
                    throw Bad(Path.GetRelativePath(top, cur).Replace('\\', '/') + " is not a plain folder", 403);
            }
            string name = parts[parts.Length - 1];
            string dest = Path.Combine(cur, name);
            for (int n = 2; ExistsNoFollow(dest); n++)
            {
                if (n > 999) throw Bad(rel + ": too many moved copies", 409);
                dest = Path.Combine(cur, name + "." + n);
            }
            File.Move(abs, dest);
            return Path.GetRelativePath(top, dest).Replace('\\', '/');
        }

        static bool ExistsNoFollow(string abs)
        {
            try
            {
                if (Directory.Exists(abs) || File.Exists(abs)) return true;
                return new FileInfo(abs).LinkTarget != null;
            }
            catch (Exception) { return false; }
        }

        /// <summary>`index.js text`：字符串截前 max 个字符。</summary>
        static string TextOf(string v, int max)
        {
            string s = v ?? "";
            return s.Length > max ? s.Substring(0, max) : s;
        }
    }
}
