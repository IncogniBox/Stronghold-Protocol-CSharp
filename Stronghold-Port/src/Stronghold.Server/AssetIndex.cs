using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/http/assetIndex.js`：被服务的美术文件的**内容哈希**（DESIGN 的 host bandwidth 那一层）。
    ///
    ///   * 后台构建（开服 1 秒后）：`public/assets/` 与 `public/fonts/` 下的每个文件（点开头跳过、链接目录只走一次），
    ///     取其字节 SHA-256 的**前 16 位十六进制**；
    ///   * 记在 `.cache/asset-hashes.json`（路径 + size + mtime）：重启只 stat，未变的文件不再读一遍；
    ///   * 从不超出它核对过的范围：`HashOf(rel, size, mtime)` 只在这份文件仍带着当时的 size / mtime 时给哈希，
    ///     否则回 null（调用方按普通路径服务，并请求一次重扫 —— 最多每 10 秒一次）；
    ///   * Spine 模型：一组文件共用一个 URL 哈希（骨架 / 图集 / 贴图），模型哈希 = 成员哈希按 `\n` 拼接后的 sha256 前 16 位。
    ///
    /// 消费方是 `AssetViews`（清单里的 URL 改写）与 `StaticSite`（`/assets/~&lt;hash&gt;/…` 的校验与 ETag）。
    /// </summary>
    internal sealed class AssetIndex
    {
        public const int HashHex = 16;
        const int CacheVersion = 1;
        const double RescanGapMs = 10_000;
        static readonly string[] Roots = { "assets", "fonts" };
        static readonly Regex LowerHexRe = new Regex("^[0-9a-f]{16}$", RegexOptions.Compiled);

        sealed class Record
        {
            public long Size;
            public double MtimeMs;
            public string Hash;
        }

        /// <summary>`last`：上一次构建的一行统计（`/healthz?traffic=1` 的 `assetHashes.last`）。</summary>
        sealed class LastBuild
        {
            public long Files;
            public long Bytes;
            public long Hashed;
            public long Reused;
            public double Ms;
            public string At;
            public string Error;
        }

        readonly string _publicDir;
        readonly string _cacheFile;
        readonly object _gate = new object();
        Dictionary<string, Record> _records = new Dictionary<string, Record>(StringComparer.Ordinal);
        Dictionary<string, string> _lower = new Dictionary<string, string>(StringComparer.Ordinal);
        List<string[]> _modelLists = new List<string[]>();
        Dictionary<string, HashSet<string>> _modelOf = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        bool _ready;
        bool _building;
        bool _rescanScheduled;
        double _lastBuildAt = double.NegativeInfinity;
        int _generation;
        readonly LastBuild _last = new LastBuild();

        public AssetIndex(string appDir)
        {
            _publicDir = Path.Combine(appDir, "public");
            _cacheFile = Path.Combine(appDir, ".cache", "asset-hashes.json");
        }

        public bool Ready { get { lock (_gate) return _ready; } }
        public int Generation { get { lock (_gate) return _generation; } }
        public int Size { get { lock (_gate) return _records.Count; } }

        Action _onChange;

        /// <summary>`onChange(fn)`：一次构建让 records / 代次变了之后回调（不在锁里调）。</summary>
        public void OnChange(Action fn) { lock (_gate) _onChange = fn; }

        /// <summary>`stats()`：`/healthz?traffic=1` 的 `assetHashes`（`last` 是上一次构建的快照，构建失败时带 `error`）。</summary>
        public Dictionary<string, object> Stats()
        {
            lock (_gate)
            {
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["ready"] = _ready,
                    ["building"] = _building,
                    ["generation"] = (double)_generation,
                    ["files"] = (double)_records.Count,
                    ["models"] = (double)_modelLists.Count,
                    ["last"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["files"] = (double)_last.Files,
                        ["bytes"] = (double)_last.Bytes,
                        ["hashed"] = (double)_last.Hashed,
                        ["reused"] = (double)_last.Reused,
                        ["ms"] = _last.Ms,
                        ["at"] = _last.At,
                        ["error"] = _last.Error,
                    },
                };
            }
        }

        /// <summary>`start()`：开服 1 秒后在后台构建（只 start 过一次；与 JS 的 `delayMs` 同义）。</summary>
        public void Start(int delayMs = 1000)
        {
            _ = System.Threading.Tasks.Task.Run(async () =>
            {
                await System.Threading.Tasks.Task.Delay(Math.Max(0, delayMs));
                try { Build(); }
                catch (Exception e)
                {
                    lock (_gate) _last.Error = e.Message;
                    Console.Error.WriteLine("[assets] content hash index failed: " + e.Message);
                }
            });
        }

        /// <summary>`hashOf(rel, size, mtime)`：文件仍带着当时的 size / mtime 才给哈希。</summary>
        public string HashOf(string rel, long size, double mtimeMs)
        {
            lock (_gate)
            {
                var rec = RecordOf(rel);
                if (rec == null) return null;
                if (rec.Size != size || Math.Abs(rec.MtimeMs - mtimeMs) > 0.5) return null;
                return rec.Hash;
            }
        }

        /// <summary>`hashOf(rel)`（不带 stat）：上一次构建的哈希（清单改写读这一条）。</summary>
        public string HashOfAny(string rel)
        {
            lock (_gate) return RecordOf(rel)?.Hash;
        }

        /// <summary>`urlHashOk(rel, stat, urlHash)`：URL 里的哈希是这份文件自己的，或它所属模型的。</summary>
        public bool UrlHashOk(string rel, long size, double mtimeMs, string urlHash)
        {
            if (urlHash == null) return false;
            lock (_gate)
            {
                var canon = Canonical(rel);
                var rec = canon != null ? RecordOf(canon) : null;
                if (rec == null) return false;
                if (rec.Size != size || Math.Abs(rec.MtimeMs - mtimeMs) > 0.5) return false;
                if (rec.Hash == urlHash) return true;
                return canon != null && _modelOf.TryGetValue(canon, out var hashes) && hashes.Contains(urlHash);
            }
        }

        /// <summary>模型哈希：成员哈希按 `\n` 拼接后的 sha256 前 16 位；有成员未知 ⇒ null。</summary>
        public string ModelHash(IEnumerable<string> list)
        {
            lock (_gate) return ModelHashLocked(list);
        }

        string ModelHashLocked(IEnumerable<string> list)
        {
            var parts = new List<string>();
            foreach (var rel in list)
            {
                var rec = RecordOf(rel);
                if (rec == null) return null;
                parts.Add(rec.Hash);
            }
            return parts.Count == 0 ? null : Hash16(Encoding.UTF8.GetBytes(string.Join("\n", parts)));
        }

        /// <summary>`setModels`：清单（`AssetViews`）把模型成员列表交进来。</summary>
        public void SetModels(List<string[]> lists)
        {
            lock (_gate)
            {
                _modelLists = lists ?? new List<string[]>();
                ComputeModelsLocked();
            }
        }

        /// <summary>`noteMiss()`：索引不认识这份文件（或已过期）⇒ 10 秒间隙后重扫一次。</summary>
        public void NoteMiss()
        {
            lock (_gate)
            {
                if (!_ready || _rescanScheduled || _building) return;
                _rescanScheduled = true;
                double wait = Math.Max(0, _lastBuildAt + RescanGapMs - NowMs());
                _ = System.Threading.Tasks.Task.Run(async () =>
                {
                    await System.Threading.Tasks.Task.Delay((int)Math.Min(int.MaxValue, wait));
                    lock (_gate) { _rescanScheduled = false; }
                    try { Build(); }
                    catch (Exception e)
                    {
                        lock (_gate) _last.Error = e.Message;
                        Console.Error.WriteLine("[assets] rescan failed: " + e.Message);
                    }
                });
            }
        }

        /// <summary>`hash16`：字节的 sha256 前 16 位十六进制（模型哈希 / 清单复用同一份）。</summary>
        public static string Hash16(byte[] bytes)
            => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant().Substring(0, HashHex);

        // ---- 构建 ---------------------------------------------------------------------------------

        void Build()
        {
            lock (_gate) { if (_building) return; _building = true; }
            var watch = Stopwatch.StartNew();
            try
            {
                var known = _records.Count > 0 ? _records : LoadCache();
                var next = new Dictionary<string, Record>(StringComparer.Ordinal);
                int hashed = 0, reused = 0;
                long bytes = 0;
                foreach (var (rel, abs) in ListFiles())
                {
                    FileInfo info;
                    try { info = new FileInfo(abs); if (!info.Exists) continue; }
                    catch { continue; }
                    double mtime = info.LastWriteTimeUtc.Subtract(DateTime.UnixEpoch).TotalMilliseconds;
                    bytes += info.Length;
                    if (known.TryGetValue(rel, out var hit) && hit.Size == info.Length && Math.Abs(hit.MtimeMs - mtime) <= 0.5)
                    {
                        next[rel] = hit;
                        reused++;
                        continue;
                    }
                    try
                    {
                        byte[] content = File.ReadAllBytes(abs);
                        var after = new FileInfo(abs);
                        double afterMtime = after.LastWriteTimeUtc.Subtract(DateTime.UnixEpoch).TotalMilliseconds;
                        // 读的过程中变过：下一轮再算（与 JS 同一条）。
                        if (!after.Exists || after.Length != info.Length || Math.Abs(afterMtime - mtime) > 0.5 || content.LongLength != info.Length) continue;
                        next[rel] = new Record { Size = info.Length, MtimeMs = mtime, Hash = Hash16(content) };
                        hashed++;
                    }
                    catch { /* 消失 / 读不了：不进索引 */ }
                }

                bool changed;
                int generation;
                lock (_gate)
                {
                    changed = next.Count != _records.Count;
                    if (!changed)
                    {
                        foreach (var kv in next)
                        {
                            if (!_records.TryGetValue(kv.Key, out var old) || old.Hash != kv.Value.Hash
                                || old.Size != kv.Value.Size || Math.Abs(old.MtimeMs - kv.Value.MtimeMs) > 0.5)
                            { changed = true; break; }
                        }
                    }
                    _records = next;
                    _lower = new Dictionary<string, string>(StringComparer.Ordinal);
                    foreach (var rel in next.Keys)
                    {
                        string key = rel.ToLowerInvariant();
                        _lower[key] = _lower.ContainsKey(key) ? null : rel;
                    }
                    if (changed) { _generation++; ComputeModelsLocked(); }
                    generation = _generation;
                    _ready = true;
                    _lastBuildAt = NowMs();
                    // `Object.assign(last, …)`：与 records / 代次同一个同步步骤。
                    _last.Files = next.Count;
                    _last.Bytes = bytes;
                    _last.Hashed = hashed;
                    _last.Reused = reused;
                    _last.Ms = watch.Elapsed.TotalMilliseconds;
                    _last.At = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", System.Globalization.CultureInfo.InvariantCulture);
                    _last.Error = null;
                }
                if (hashed > 0 || next.Count != known.Count) SaveCache(next);
                if (hashed > 0)
                    Console.WriteLine($"[assets] content hashes: {next.Count} files, {hashed} hashed, {reused} unchanged ({watch.ElapsedMilliseconds} ms)");
                // `notify()`：代次真的变了才回调（assetViews 借它重建三张视图）。
                if (changed) _onChange?.Invoke();
            }
            finally
            {
                lock (_gate) { _building = false; _ready = true; }
            }
        }

        IEnumerable<(string Rel, string Abs)> ListFiles()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var output = new List<(string, string)>();
            foreach (var root in Roots) Walk(Path.Combine(_publicDir, root), root, seen, output);
            return output;
        }

        void Walk(string abs, string rel, HashSet<string> seen, List<(string, string)> into)
        {
            string real;
            try { real = new DirectoryInfo(abs).ResolveLinkTarget(true)?.FullName ?? Path.GetFullPath(abs); }
            catch { return; }
            if (!seen.Add(real)) return;
            FileSystemInfo[] entries;
            try { entries = new DirectoryInfo(abs).GetFileSystemInfos(); }
            catch { return; }
            foreach (var entry in entries)
            {
                if (entry.Name.StartsWith(".", StringComparison.Ordinal)) continue;
                string childRel = rel + "/" + entry.Name;
                if (entry is DirectoryInfo) { Walk(entry.FullName, childRel, seen, into); continue; }
                if (entry is FileInfo) { into.Add((childRel, entry.FullName)); continue; }
                if (entry.LinkTarget != null)
                {
                    FileSystemInfo target = null;
                    try { target = entry.ResolveLinkTarget(true); } catch { }
                    if (target is DirectoryInfo) Walk(target.FullName, childRel, seen, into);
                    else if (target is FileInfo) into.Add((childRel, target.FullName));
                }
            }
        }

        Record RecordOf(string rel)
        {
            var canon = Canonical(rel);
            return canon != null && _records.TryGetValue(canon, out var rec) ? rec : null;
        }

        string Canonical(string rel)
        {
            if (rel == null) return null;
            if (_records.ContainsKey(rel)) return rel;
            return _lower.TryGetValue(rel.ToLowerInvariant(), out var hit) ? hit : null;
        }

        void ComputeModelsLocked()
        {
            var next = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            foreach (var list in _modelLists)
            {
                string h = ModelHashLocked(list);
                if (h == null) continue;
                foreach (var rel in list)
                {
                    var canon = Canonical(rel);
                    if (canon == null) continue;
                    if (!next.TryGetValue(canon, out var set)) next[canon] = set = new HashSet<string>(StringComparer.Ordinal);
                    set.Add(h);
                }
            }
            _modelOf = next;
        }

        // ---- 缓存 ---------------------------------------------------------------------------------

        Dictionary<string, Record> LoadCache()
        {
            var output = new Dictionary<string, Record>(StringComparer.Ordinal);
            if (!File.Exists(_cacheFile)) return output;
            try
            {
                var doc = Stronghold.Sim.Json.Parse(File.ReadAllText(_cacheFile)) as Dictionary<string, object>;
                if (doc == null || !(doc.TryGetValue("version", out var rawVersion) && rawVersion is double version && version == CacheVersion)) return output;
                if (!(doc.TryGetValue("files", out var rawFiles) && rawFiles is Dictionary<string, object> files)) return output;
                foreach (var kv in files)
                {
                    if (!(kv.Value is List<object> row) || row.Count < 3) continue;
                    double size = row[0] is double s ? s : double.NaN;
                    double mtime = row[1] is double m ? m : double.NaN;
                    string hash = row[2] as string;
                    if (double.IsNaN(size) || double.IsNaN(mtime) || hash == null || !LowerHexRe.IsMatch(hash)) continue;
                    output[kv.Key] = new Record { Size = (long)size, MtimeMs = mtime, Hash = hash };
                }
            }
            catch { /* 坏缓存当空：整棵重算 */ }
            return output;
        }

        void SaveCache(Dictionary<string, Record> records)
        {
            try
            {
                var files = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var rel in records.Keys.OrderBy(k => k, StringComparer.Ordinal))
                {
                    var rec = records[rel];
                    files[rel] = new List<object> { (double)rec.Size, rec.MtimeMs, rec.Hash };
                }
                var doc = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["version"] = (double)CacheVersion,
                    ["algo"] = "sha256/16",
                    ["files"] = files,
                };
                Directory.CreateDirectory(Path.GetDirectoryName(_cacheFile));
                string tmp = _cacheFile + "." + Environment.ProcessId + ".tmp";
                File.WriteAllText(tmp, Wire.Stringify(doc));
                File.Move(tmp, _cacheFile, true);
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("[assets] hash cache not saved: " + e.Message);
            }
        }

        static double NowMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    }
}
