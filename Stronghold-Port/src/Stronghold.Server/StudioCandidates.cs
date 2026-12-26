using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/studio/candidate.js`：改插件前先做一份暂存副本（`plugins/.sp-studio-*/&lt;id&gt;/`，文件复制过去），
    /// 改完再整体提交 —— 提交前版本（目录指纹）对不上就给 409，写失败按备份回滚。副本目录是点名字：注册表、
    /// 校验、打包都不看它。
    /// </summary>
    internal sealed class StudioCandidates
    {
        internal sealed class Entry
        {
            public string Rel;
            public string Abs;
            public double Bytes;
            public double Mtime;
            public double Ino;
        }

        internal sealed class Candidate
        {
            public string Id;
            public string Tmp;
            public string Dir;
            public string Revision;
            public List<Entry> Entries = new();
            /// <summary>`changes`（有序）与集合：写过的文件。</summary>
            public List<string> Changes = new();
            public HashSet<string> ChangeSet = new(StringComparer.Ordinal);
            public List<string> Removed = new();
            /// <summary>暂存根上的 `createPluginFiles`。</summary>
            public StudioFiles Files;

            /// <summary>`staged.write`：写进副本，记一笔（生成文件用 `generated`）。</summary>
            public void Write(string id, string rel, byte[] data, bool generated = false)
            {
                Files.Write(id, rel, data, generated: generated, aggregate: false);
                if (ChangeSet.Add(rel)) Changes.Add(rel);
                Removed.Remove(rel);
            }

            /// <summary>`staged.remove`：从副本删掉，记一笔。</summary>
            public void Remove(string id, string rel)
            {
                Files.Remove(id, rel);
                if (ChangeSet.Remove(rel)) Changes.Remove(rel);
                if (!Removed.Contains(rel)) Removed.Add(rel);
            }

            public void Cleanup()
            {
                try { Directory.Delete(Tmp, true); } catch (Exception) { /* 已经没了 */ }
            }
        }

        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);

        /// <summary>`inventory(dir)`：目录里每个普通文件（链接 / 特殊文件直接拒绝，遍历超限 413）。</summary>
        public static List<Entry> Inventory(string dir)
        {
            var entries = new List<Entry>();
            int dirs = 0, visited = 0;
            void Walk(string folder, string prefix, int depth)
            {
                if (depth > PluginFileWalk.WalkDepth || ++dirs > PluginFileWalk.WalkDirs)
                    throw new StudioError("PLUGIN_FILE_SIZE", 413);
                foreach (var item in new DirectoryInfo(folder).EnumerateFileSystemInfos())
                {
                    if (++visited > PluginFileWalk.WalkEntries)
                        throw new StudioError("PLUGIN_FILE_SIZE", 413);
                    string rel = prefix + item.Name;
                    bool isLink = item.LinkTarget != null;
                    bool isDir = Directory.Exists(item.FullName) && !isLink;
                    bool isFile = File.Exists(item.FullName) && !isLink;
                    if (isLink || (!isDir && !isFile))
                        throw new StudioError("PLUGIN_STUDIO_PATH", 403, M("detail", rel));
                    if (isDir) { Walk(item.FullName, rel + "/", depth + 1); continue; }
                    entries.Add(new Entry
                    {
                        Rel = rel,
                        Abs = item.FullName,
                        Bytes = new FileInfo(item.FullName).Length,
                        Mtime = File.GetLastWriteTimeUtc(item.FullName).Ticks,
                        Ino = 0,
                    });
                }
            }
            Walk(dir, "", 0);
            return entries;
        }

        static bool IsTextRel(string rel)
            => rel.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
               || rel.EndsWith(".html", StringComparison.OrdinalIgnoreCase);

        /// <summary>`folderRevision(entries)`：点文件跳过；文本（.json/.html）散列字节，其余散列大小 / 时间 / inode。</summary>
        public static string FolderRevision(List<Entry> entries)
        {
            using var hash = System.Security.Cryptography.IncrementalHash.CreateHash(
                System.Security.Cryptography.HashAlgorithmName.SHA256);
            foreach (var f in entries.OrderBy(e => e.Rel, StringComparer.OrdinalIgnoreCase))
            {
                if (f.Rel.Split('/').Any(p => p.StartsWith(".", StringComparison.Ordinal))) continue;
                hash.AppendData(System.Text.Encoding.UTF8.GetBytes(f.Rel));
                hash.AppendData(new byte[] { 0 });
                if (IsTextRel(f.Rel))
                {
                    try { hash.AppendData(File.ReadAllBytes(f.Abs)); }
                    catch (Exception) { hash.AppendData(System.Text.Encoding.UTF8.GetBytes("unreadable")); }
                }
                else
                {
                    // `st.mtimeMs`（毫秒，带小数）与 `st.ino`；.NET 的 mtime 换成自 Unix 纪元起的毫秒。
                    double mtimeMs = (f.Mtime - DateTime.UnixEpoch.Ticks) / (double)TimeSpan.TicksPerMillisecond;
                    hash.AppendData(System.Text.Encoding.UTF8.GetBytes(
                        GameLogicShared.JsNum(f.Bytes) + ":" + GameLogicShared.JsNum(mtimeMs) + ":"
                        + GameLogicShared.JsNum(f.Ino)));
                }
            }
            return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
        }

        static string NewTmp(string parent)
        {
            for (int i = 0; i < 64; i++)
            {
                string tmp = Path.Combine(parent, ".sp-studio-" + Guid.NewGuid().ToString("N").Substring(0, 8));
                if (!Directory.Exists(tmp) && !File.Exists(tmp))
                {
                    Directory.CreateDirectory(tmp);
                    return tmp;
                }
            }
            throw new StudioError("PLUGIN_STUDIO_REQUEST", 500, M("detail", "no temporary folder"));
        }

        /// <summary>
        /// `createCandidate(files, id)`：副本目录里放上插件的每个文件（复制；JS 用硬链接，语义等价），
        /// 暂存根上的 `createPluginFiles` 用来改。失败时把副本删掉再抛。
        /// </summary>
        public Candidate Create(StudioFiles files, string id)
        {
            string live = files.Root(id);
            var entries = Inventory(live);
            string revision = FolderRevision(entries);
            string tmp = NewTmp(Path.GetDirectoryName(live) ?? ".");
            try
            {
                Directory.CreateDirectory(Path.Combine(tmp, id));
                foreach (var f in entries)
                {
                    string dest = Path.Combine(new[] { tmp, id }.Concat(f.Rel.Split('/')).ToArray());
                    Directory.CreateDirectory(Path.GetDirectoryName(dest) ?? tmp);
                    try { File.Copy(f.Abs, dest, false); }
                    catch (Exception)
                    {
                        // 同一个卷上不复制不出来时，至少给一个可读的拒绝（JS 的 linkFile 也一样会抛）。
                        throw new StudioError("PLUGIN_STUDIO_CHANGED", 409);
                    }
                }
                return new Candidate
                {
                    Id = id, Tmp = tmp, Dir = Path.Combine(tmp, id), Revision = revision, Entries = entries,
                    Files = new StudioFiles(tmp),
                };
            }
            catch (Exception)
            {
                try { Directory.Delete(tmp, true); } catch (Exception) { /* 已经没了 */ }
                throw;
            }
        }

        /// <summary>`createCandidateAsync`：先建副本，再把文件铺进暂存目录（JS 让子进程铺，结果相同）。</summary>
        public Candidate CreateAsync(StudioFiles files, string id) => Create(files, id);

        /// <summary>`candidateLimits(candidate)`：非点文件的数量 / 总字节超过插件上限就 413。</summary>
        public static void Limits(Candidate c)
        {
            var entries = Inventory(c.Dir)
                .Where(f => !f.Rel.Split('/').Any(p => p.StartsWith(".", StringComparison.Ordinal))).ToList();
            if (entries.Count > (double)Manifests.PLUGIN_LIMITS["files"])
                throw new StudioError("PLUGIN_FILE_SIZE", 413);
            double bytes = entries.Sum(f => f.Bytes);
            double byteLimit = StudioFiles.StudioByteLimit(c.Dir);
            if (bytes > byteLimit)
                throw new StudioError("PLUGIN_STUDIO_SIZE", 413,
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    { ["max"] = GameLogicShared.JsNum(byteLimit / 1048576.0) + " MB" });
        }

        static int WriteOrder(string rel)
            => rel == "plugin.json" ? 2
             : rel.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
               || rel.EndsWith(".html", StringComparison.OrdinalIgnoreCase)
               || rel.EndsWith(".css", StringComparison.OrdinalIgnoreCase)
               || rel.EndsWith(".js", StringComparison.OrdinalIgnoreCase)
               || rel.EndsWith(".md", StringComparison.OrdinalIgnoreCase)
               || rel.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) ? 1 : 0;

        /// <summary>
        /// `commitCandidate(files, id, candidate)`：版本对不上 409；先给要动的文件留备份，媒体先写、清单最后，
        /// 写 / 删失败按备份回滚。
        /// </summary>
        public void Commit(StudioFiles files, string id, Candidate c, byte[] sidecar = null)
        {
            if (FolderRevision(Inventory(files.Root(id))) != c.Revision)
                throw new StudioError("PLUGIN_STUDIO_CHANGED", 409);
            var previous = new Dictionary<string, Entry>(StringComparer.Ordinal);
            foreach (var e in c.Entries) previous[e.Rel] = e;
            string backup = Path.Combine(c.Tmp, ".rollback");
            Directory.CreateDirectory(backup);
            var paths = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var rel in c.Changes.Concat(c.Removed).Concat(sidecar != null ? new[] { ".studio.json" } : new string[0]))
                if (seen.Add(rel)) paths.Add(rel);
            foreach (var rel in paths)
                if (previous.TryGetValue(rel, out var old))
                {
                    string dest = Path.Combine(backup, rel);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest) ?? backup);
                    File.Copy(old.Abs, dest, true);
                }
            string top = files.Root(id);
            var written = new List<string>();
            try
            {
                foreach (var rel in c.Changes.Select((rel, i) => (rel, i))
                    .OrderBy(x => WriteOrder(x.rel)).ThenBy(x => x.i).Select(x => x.rel))
                {
                    files.Write(id, rel, File.ReadAllBytes(Path.Combine(new[] { c.Dir }.Concat(rel.Split('/')).ToArray())),
                        generated: true, aggregate: false);
                    written.Add(rel);
                }
                foreach (var rel in c.Removed)
                {
                    files.Remove(id, rel);
                    written.Add(rel);
                }
                if (sidecar != null)
                {
                    files.WriteSidecar(id, ".studio.json", sidecar);
                    written.Add(".studio.json");
                }
            }
            catch (Exception)
            {
                for (int i = written.Count - 1; i >= 0; i--)
                {
                    string rel = written[i];
                    string dest = Path.Combine(new[] { top }.Concat(rel.Split('/')).ToArray());
                    string old = Path.Combine(backup, rel);
                    try
                    {
                        if (previous.ContainsKey(rel))
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(dest) ?? top);
                            File.Move(old, dest, true);
                        }
                        else File.Delete(dest);
                    }
                    catch (Exception) { /* 尽力回滚 */ }
                }
                throw;
            }
        }

        /// <summary>`captureLockChange(candidate)`：严格检查可能写了一份新的 `plugin.lock.json`；内容变了才算一处改动。</summary>
        public static void CaptureLockChange(Candidate c)
        {
            c.Changes.Remove("plugin.lock.json");
            c.ChangeSet.Remove("plugin.lock.json");
            string lockAbs = Path.Combine(c.Dir, "plugin.lock.json");
            if (!File.Exists(lockAbs)) return;
            var before = c.Entries.FirstOrDefault(e => e.Rel == "plugin.lock.json");
            byte[] now = File.ReadAllBytes(lockAbs);
            bool changed = before == null || !now.AsSpan().SequenceEqual(File.ReadAllBytes(before.Abs));
            if (!changed) return;
            c.Changes.Add("plugin.lock.json");
            c.ChangeSet.Add("plugin.lock.json");
        }
    }

    /// <summary>写文件的那一面：直接写插件目录，或写进候选副本（`writeSlot` / `PUT files` 共用）。</summary>
    internal sealed class DraftFiles
    {
        readonly StudioFiles _live;
        readonly StudioCandidates.Candidate _cand;

        public DraftFiles(StudioFiles live, StudioCandidates.Candidate cand) { _live = live; _cand = cand; }

        public string Root(string id) => _cand != null ? _cand.Files.Root(_cand.Id) : _live.Root(id);
        public string Resolve(string id, string rel) => _cand != null ? _cand.Files.Resolve(_cand.Id, rel) : _live.Resolve(id, rel);
        public string Stat(string id, string rel) => _cand != null ? _cand.Files.Stat(_cand.Id, rel) : _live.Stat(id, rel);
        public List<object> List(string id) => _cand != null ? _cand.Files.List(_cand.Id) : _live.List(id);

        public void Write(string id, string rel, byte[] data)
        {
            if (_cand != null) _cand.Write(_cand.Id, rel, data);
            else _live.Write(id, rel, data);
        }

        public void Remove(string id, string rel)
        {
            if (_cand != null) _cand.Remove(_cand.Id, rel);
            else _live.Remove(id, rel);
        }
    }
}
