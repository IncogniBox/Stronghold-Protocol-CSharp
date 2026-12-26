using System.Security.Cryptography;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/plugins/install.js` 的安装那一半：`installPluginBytes` / `installFromUrl` / `normalizeLayout` /
    /// `chooseId` / `writeTree` / `movePluginAside`。**从不运行**包里的代码；先写进 `plugins/_incoming/`，
    /// 通过 `checkPluginFolder` 再改名成 `plugins/&lt;id&gt;/`（强制安装时旧目录挪到 `_replaced`）。
    /// </summary>
    internal static class PluginInstall
    {
        const string ManifestFile = "plugin.json";
        static readonly long InstallMaxBytes = (long)Manifests.PLUGIN_MAX_BYTES;
        const int MaxFiles = 5000;

        static InstallError Zip(string message, Dictionary<string, object> parms = null)
            => new InstallError("PLUGIN_INSTALL_ZIP", message, parms);

        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);

        static bool IsRealDir(string dir)
        {
            FileAttributes attrs;
            try { attrs = File.GetAttributes(dir); }
            catch (Exception) { return false; }
            return (attrs & FileAttributes.Directory) != 0 && (attrs & FileAttributes.ReparsePoint) == 0;
        }

        static bool LinkOrMissingReason(string path, out bool exists)
        {
            try
            {
                var attrs = File.GetAttributes(path);
                exists = true;
                return (attrs & FileAttributes.ReparsePoint) != 0;
            }
            catch (Exception)
            {
                exists = false;
                return false;
            }
        }

        static void AssertRealDir(string dir)
        {
            if (!IsRealDir(dir)) throw Zip("refusing to write through a symbolic link");
        }

        static string MkdirChild(string parent, string name)
        {
            if (!IsRealDir(parent)) throw Zip("refusing to write through a symbolic link");
            if (string.IsNullOrEmpty(name) || name == "." || name == ".." || name.Contains('/') || name.Contains('\\'))
                throw Zip("a path escapes the plugin folder");
            string dir = Path.Combine(parent, name);
            Directory.CreateDirectory(dir);
            if (!IsRealDir(dir)) throw Zip("refusing to write through a symbolic link");
            return dir;
        }

        static string Stamp()
            => DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>`movePluginAside(pluginsDir, id, '_replaced')`。</summary>
        public static string MovePluginAside(string pluginsDir, string id, string into = "_replaced")
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(into ?? "", "^_[a-z0-9-]+$"))
            {
                string shown = into ?? "";
                if (shown.Length > 40) shown = shown.Substring(0, 40);
                throw Zip(shown + " is not a folder for moved plugins");
            }
            string src = Path.Combine(pluginsDir, id);
            string root = Path.Combine(pluginsDir, into);
            Directory.CreateDirectory(root);
            if (!IsRealDir(root)) throw Zip("plugins/" + into + " is not a real folder");
            string baseName = id + "-" + Stamp();
            string dest = Path.Combine(root, baseName);
            for (int n = 2; File.Exists(dest) || Directory.Exists(dest); n++)
            {
                if (n > 50) throw new InstallError("PLUGIN_INSTALL_EXISTS", id + " could not be moved aside", M("id", id));
                dest = Path.Combine(root, baseName + "-" + n);
            }
            Directory.Move(src, dest);
            return dest;
        }

        sealed class ZEntry
        {
            public string name;
            public byte[] data;
        }

        static (string hint, List<ZEntry> files) NormalizeLayout(List<ZipRead.Entry> entries)
        {
            var files = entries.Where(e => !e.name.EndsWith("/", StringComparison.Ordinal))
                .Select(e => new ZEntry { name = e.name, data = e.data }).ToList();
            if (files.Count == 0) throw Zip("the zip has no files");
            if (files.Any(f => f.name == ManifestFile)) return (null, files);
            var tops = files.Select(f => f.name.Split('/')[0]).Distinct(StringComparer.Ordinal).ToList();
            if (tops.Count != 1) throw Zip("the zip must contain plugin.json, or one folder that contains it");
            string top = tops[0];
            if (!Manifests.IsPluginId(top) || !files.Any(f => f.name == top + "/" + ManifestFile))
                throw Zip("the wrapping folder must be a plugin id and contain plugin.json");
            return (top, files.Select(f => new ZEntry { name = f.name.Substring(top.Length + 1), data = f.data }).ToList());
        }

        static string ChooseId(List<ZEntry> files, string hint)
        {
            var man = files.FirstOrDefault(f => f.name == ManifestFile);
            if (man == null) throw Zip("no plugin.json");
            Dictionary<string, object> json;
            try { json = Json.Parse(System.Text.Encoding.UTF8.GetString(man.data)) as Dictionary<string, object>; }
            catch (Exception) { throw Zip("plugin.json is not JSON"); }
            string fromFile = json != null && json.TryGetValue("id", out var idv) && idv is string istr ? istr : "";
            string id = Manifests.IsPluginId(hint) ? hint : Manifests.IsPluginId(fromFile) ? fromFile : "";
            if (!Manifests.IsPluginId(id))
                throw Zip("the zip has no plugin id (name the folder with the id, or set id in plugin.json)");
            return id;
        }

        static void WriteTree(string dir, List<ZEntry> files)
        {
            if (!IsRealDir(dir)) throw Zip("refusing to write through a symbolic link");
            foreach (var f in files)
            {
                var parts = f.name.Split('/');
                if (parts.Length == 0 || parts.Any(s => s.Length == 0 || s == "." || s == ".."))
                    throw Zip("a path escapes the plugin folder");
                string cur = dir;
                for (int i = 0; i < parts.Length - 1; i++)
                {
                    string next = Path.Combine(cur, parts[i]);
                    bool exists;
                    bool link = LinkOrMissingReason(next, out exists);
                    if (exists && link) throw Zip("refusing to write through a symbolic link");
                    if (!exists) cur = MkdirChild(cur, parts[i]);
                    else if (!Directory.Exists(next)) throw Zip("a path is not a folder");
                    else cur = next;
                }
                string abs = Path.Combine(cur, parts[parts.Length - 1]);
                if (File.Exists(abs) || Directory.Exists(abs)) throw Zip("a file in the zip is not a plain new file");
                using var h = new FileStream(abs, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                h.Write(f.data, 0, f.data.Length);
            }
        }

        static string Hex(byte[] b)
        {
            var sb = new System.Text.StringBuilder(b.Length * 2);
            foreach (var x in b) sb.Append(x.ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        static bool HashEqual(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length || a.Length == 0) return false;
            return CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.ASCII.GetBytes(a), System.Text.Encoding.ASCII.GetBytes(b));
        }

        /// <summary>`installPluginBytes(bytes, {pluginsDir, force, expectedId, maxBytes})`。</summary>
        public static (string id, string dir, string replaced) InstallPluginBytes(
            byte[] bytes, string pluginsDir, bool force, string expectedId, long maxBytes,
            Func<string, string, List<object>> problemsOf)
        {
            if (string.IsNullOrEmpty(pluginsDir)) throw Zip("no plugins directory");
            if (bytes.LongLength > maxBytes)
                throw new InstallError("PLUGIN_INSTALL_SIZE", bytes.LongLength + " bytes is over the limit", M("max", (double)maxBytes));
            if (!IsRealDir(pluginsDir))
                throw Zip(Directory.Exists(pluginsDir) ? "the plugins directory is not a real directory" : "the plugins directory cannot be read");

            List<ZipRead.Entry> entries;
            try { entries = ZipRead.Read(bytes, MaxFiles, maxBytes); }
            catch (InstallError) { throw; }
            catch (Exception e) { throw Zip(e.Message.Length > 300 ? e.Message.Substring(0, 300) : e.Message); }

            var (hint, files) = NormalizeLayout(entries);
            string id = ChooseId(files, hint);
            if (!string.IsNullOrEmpty(expectedId) && id != expectedId)
                throw Zip("the zip is " + id + ", not " + expectedId, M("id", id, "expected", expectedId));

            string incomingRoot = Path.Combine(pluginsDir, "_incoming");
            bool incomingExists = Directory.Exists(incomingRoot);
            if (incomingExists && !IsRealDir(incomingRoot)) throw Zip("plugins/_incoming is not a real folder");
            if (!incomingExists) Directory.CreateDirectory(incomingRoot);
            AssertRealDir(incomingRoot);

            string incoming = null, tempPlugin = null, replaced = null;
            try
            {
                var rnd = new byte[8];
                RandomNumberGenerator.Fill(rnd);
                incoming = MkdirChild(incomingRoot, Hex(rnd));
                tempPlugin = MkdirChild(incoming, id);
                WriteTree(tempPlugin, files);
                var problems = problemsOf(tempPlugin, "plugins/" + id + "/");
                if (problems.Count > 0)
                    throw new InstallError("PLUGIN_INSTALL_CHECK",
                        problems[0] as string ?? Convert.ToString(problems[0]) ?? "[object Object]", M("id", id));

                string finalDir = Path.Combine(pluginsDir, id);
                if (Directory.Exists(finalDir) || File.Exists(finalDir))
                {
                    if (!force) throw new InstallError("PLUGIN_INSTALL_EXISTS", id + " is already installed", M("id", id));
                    replaced = MovePluginAside(pluginsDir, id);
                }
                try
                {
                    Directory.Move(tempPlugin, finalDir);
                }
                catch (Exception e)
                {
                    if (replaced != null)
                    {
                        try { Directory.Move(replaced, finalDir); }
                        catch (Exception) { /* 旧目录留在 plugins/_replaced */ }
                    }
                    throw Zip(e.GetType().Name);
                }
                return (id, finalDir, replaced);
            }
            finally
            {
                if (incoming != null)
                {
                    try { Directory.Delete(incoming, true); } catch (Exception) { /* 已挪走 / 已清理 */ }
                }
            }
        }

        /// <summary>`installFromUrl(url, {pluginsDir, sha256, force, expectedId, expectedBytes})`。</summary>
        public static async Task<(string id, string dir, string replaced)> InstallFromUrl(
            string url, string pluginsDir, string sha256, bool force, string expectedId, long? expectedBytes,
            Func<string, string, List<object>> problemsOf)
        {
            if (!Catalog.IsCatalogUrl(url))
                throw new InstallError("PLUGIN_INSTALL_URL", FetchHttps.PublicRefusal);
            if (!Identity.IsContentHash(sha256))
                throw new InstallError("PLUGIN_INSTALL_HASH", "an https install needs a sha256",
                    new Dictionary<string, object>(StringComparer.Ordinal), 400);
            byte[] buf = await FetchHttps.GetAsync(url, "zip", InstallMaxBytes, pluginsDir);
            if (expectedBytes.HasValue && buf.LongLength != expectedBytes.Value)
                throw new InstallError("PLUGIN_INSTALL_SIZE",
                    "the zip is " + buf.LongLength + " bytes, the catalogue says " + expectedBytes.Value,
                    M("bytes", (double)buf.LongLength, "expected", (double)expectedBytes.Value));
            string got = Hex(SHA256.HashData(buf));
            if (!HashEqual(got, sha256))
                throw new InstallError("PLUGIN_INSTALL_HASH", "the zip sha256 does not match", M("sha256", got));
            return InstallPluginBytes(buf, pluginsDir, force, expectedId, InstallMaxBytes, problemsOf);
        }
    }
}
