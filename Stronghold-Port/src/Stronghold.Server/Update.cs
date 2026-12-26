using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/update.js`：把**解压到安装目录上**的更新包收尾（docs/DEPLOY.md §1.5 / §7）。
    ///
    ///   1. `UPDATE.json` 读不出 / 格式不对（未知 format、路径跑出安装目录…）⇒ 记一条警告、原样留着、什么都不删，
    ///      服务器按现有文件启动。
    ///   2. 用 `MANIFEST.json`（以及更新包带来的素材文件）核对安装：**服务器或浏览器会运行**的文件缺失 / 字节不对 ⇒
    ///      双语「这个更新包只能覆盖在 v… 上」消息，什么都不删、`UPDATE.json` 留着（下次启动再查）、**服务器不启动**
    ///      —— 两个版本混在一起会表现出像游戏 bug 的故障。只有 docs / 许可证 / scripts/ / tools/ 不同 ⇒ 点名，
    ///      更新照常算应用。
    ///   3. `removed` 里的文件只有在**仍然是某个基线版本的字节**时才删（这台电脑上改过的、玩家装的包、符号链接、
    ///      文件夹、安装目录外的路径、按机器不同的名字（.env、.venv*、日志、缓存、服务设置）一律不碰），随后删掉
    ///      因此空掉的文件夹。
    ///   4. `UPDATE.json` 改名为 `.update-applied.json`；下次启动没事可做。
    ///
    /// 没有网络、不自动更新：更新包是玩家从 GitHub Releases 手动下载的，信任级别与完整包相同。
    /// </summary>
    internal static class Update
    {
        public const string ManifestFile = "MANIFEST.json";
        public const string UpdateFile = "UPDATE.json";
        public const string AppliedFile = ".update-applied.json";
        /// <summary>本代码写 / 读的 `MANIFEST.json` / `UPDATE.json` 格式号。</summary>
        public const int Format = 1;

        static readonly HashSet<string> Meta = new HashSet<string>(StringComparer.Ordinal)
        { ManifestFile, UpdateFile, AppliedFile };

        /// <summary>`isSetupArt`：素材安装步骤下载 / 解压的东西（lite 包没有）：从不进 MANIFEST，也从不致命。</summary>
        public static bool IsSetupArt(string rel)
            => rel.StartsWith("public/assets/", StringComparison.Ordinal) || rel.StartsWith("public/fonts/", StringComparison.Ordinal)
               || rel == "data/assets.json" || rel == "data/local-assets.json" || rel == "data/local-fx.json";

        static readonly Regex DocRe = new Regex(
            @"(?:^|/)(?:LICEN[CS]E|COPYING|NOTICE|AUTHORS|CHANGELOG|CHANGES|HISTORY|README)(?:[.-][^/]*)?$|\.(?:md|markdown|txt|map|d\.[cm]?ts)$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        static readonly Regex CodeRe = new Regex(@"\.(?:[cm]?js|json|wasm|node|css|html?)$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <summary>`affectsRuntime`：服务器或浏览器会运行（或服务）的文件 —— 它缺失 / 不同就挡住更新。</summary>
        public static bool AffectsRuntime(string rel)
        {
            if (rel.StartsWith("scripts/", StringComparison.Ordinal) || rel.StartsWith("tools/", StringComparison.Ordinal)) return false;
            if (rel == "package-lock.json" || rel == "node_modules/.package-lock.json") return false;
            return CodeRe.IsMatch(rel) || !DocRe.IsMatch(rel);
        }

        public sealed class Digest
        {
            public long Size;
            public string Sha256;
        }

        /// <summary>`digestFile`：常规文件的 size 与 sha256（hex），读不了 ⇒ null。</summary>
        public static Digest DigestFile(string abs)
        {
            byte[] bytes;
            try { bytes = File.ReadAllBytes(abs); } catch { return null; }
            return new Digest { Size = bytes.LongLength, Sha256 = Hex(bytes) };
        }

        public static string Hex(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

        /// <summary>`listedArtFiles`：清单里的 `/assets/…` / `/fonts/…` URL 作为 `public/…` 路径。</summary>
        public static HashSet<string> ListedArtFiles(object manifest)
        {
            var output = new HashSet<string>(StringComparer.Ordinal);
            void Walk(object v)
            {
                if (v is string text)
                {
                    if (text.StartsWith("/assets/", StringComparison.Ordinal) || text.StartsWith("/fonts/", StringComparison.Ordinal))
                    {
                        var parts = text.Split('/').Where(s => s.Length > 0).Select(Decode).ToList();
                        output.Add("public/" + string.Join("/", parts));
                    }
                }
                else if (v is Dictionary<string, object> dict)
                {
                    foreach (var kv in dict) Walk(kv.Value);
                }
                else if (v is List<object> list)
                {
                    foreach (var item in list) Walk(item);
                }
            }
            Walk(manifest);
            return output;
        }

        static string Decode(string s)
        {
            try { return Uri.UnescapeDataString(s); } catch { return s; }
        }

        /// <summary>按机器不同的位置：更新从不从这里删除。</summary>
        static readonly string[] KeepFolders = { ".git", ".cache", ".claude", "logs", "handoff", "node_modules/.cache", "scripts/service.env.cmd" };

        static readonly Regex BadPathRe = new Regex("[\\x00-\\x1F\\\\:*?\"<>|]", RegexOptions.Compiled);

        /// <summary>`pathProblem`：这条路径为什么不能用（能用 ⇒ null）。</summary>
        public static string PathProblem(string rel)
        {
            if (string.IsNullOrEmpty(rel)) return "not a path";
            if (rel.Length > 1024) return "too long";
            if (BadPathRe.IsMatch(rel)) return "not a plain relative path";
            if (rel.StartsWith("/", StringComparison.Ordinal)) return "an absolute path";
            if (rel.Split('/').Any(s => s.Length == 0 || s == "." || s == ".." || (s.Length > 0 && (s[s.Length - 1] == '.' || s[s.Length - 1] == ' '))))
                return "outside the install (an empty, . or .. part)";
            return null;
        }

        /// <summary>`removalProblem`：为什么这个路径不能被更新删除（能删 ⇒ null）。</summary>
        public static string RemovalProblem(string rel)
        {
            string bad = PathProblem(rel);
            if (bad != null) return bad;
            if (Meta.Contains(rel)) return "an update file";
            var parts = rel.Split('/');
            string baseName = parts[parts.Length - 1];
            if (baseName == ".env" || baseName.StartsWith(".env.", StringComparison.Ordinal) || parts.Any(s => s.StartsWith(".venv", StringComparison.Ordinal)))
                return "a per-machine file";
            if (KeepFolders.Any(k => rel == k || rel.StartsWith(k + "/", StringComparison.Ordinal))) return "in a per-machine folder";
            return null;
        }

        static readonly Regex Hex64 = new Regex("^[0-9a-f]{64}$", RegexOptions.Compiled);
        static readonly Regex VersionRe = new Regex(@"^\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?$", RegexOptions.Compiled);

        public sealed class ManifestInfo
        {
            public string App;
            public Dictionary<string, Digest> Files;
        }

        public sealed class RemovedEntry
        {
            public string Path;
            public List<string> Sha256;
        }

        public sealed class UpdateInfo
        {
            public string App;
            public List<string> From;
            public long Count;
            public long Bytes;
            public Dictionary<string, Digest> Files;
            public List<RemovedEntry> Removed;
        }

        /// <summary>`parseFiles`：`{路径: {size, sha256}}` ⇒ 字典，否则抛（消息与 JS 逐字相同）。</summary>
        static Dictionary<string, Digest> ParseFiles(object value, string what)
        {
            if (!(value is Dictionary<string, object> obj)) throw new InvalidDataException(what + " is not an object");
            var output = new Dictionary<string, Digest>(StringComparer.Ordinal);
            foreach (var kv in obj)
            {
                string bad = PathProblem(kv.Key);
                if (bad != null) throw new InvalidDataException($"{what}: {kv.Key} is {bad}");
                if (!(kv.Value is Dictionary<string, object> d)
                    || !(d.TryGetValue("size", out var rawSize) && rawSize is double size && IsCount(size))
                    || !(d.TryGetValue("sha256", out var rawSha) && rawSha is string sha && Hex64.IsMatch(sha)))
                    throw new InvalidDataException($"{what}: {kv.Key} has no size / sha256");
                output[kv.Key] = new Digest { Size = (long)size, Sha256 = sha };
            }
            return output;
        }

        static bool IsCount(double v) => v >= 0 && v <= 9007199254740991 && Math.Floor(v) == v;

        static Dictionary<string, object> ParseHead(string text, string what)
        {
            object parsed;
            try { parsed = Stronghold.Sim.Json.Parse(text); }
            catch (Exception e) { throw new InvalidDataException(e.Message); }
            if (!(parsed is Dictionary<string, object> head)) throw new InvalidDataException(what + " is not an object");
            if (!(head.TryGetValue("format", out var rawFormat) && rawFormat is double format && format == Format))
                throw new InvalidDataException($"{what} has format {JsStringify(head.TryGetValue("format", out var raw) ? raw : null, head.ContainsKey("format"))}, this server reads {Format}");
            if (!(head.TryGetValue("app", out var rawApp) && rawApp is string app && VersionRe.IsMatch(app)))
                throw new InvalidDataException(what + " names no version");
            return head;
        }

        /// <summary>`JSON.stringify` 的数值 / 缺失那一面（只用于错误消息里的 format 值）。</summary>
        static string JsStringify(object value, bool present)
        {
            if (!present) return "undefined";
            if (value == null) return "null";
            if (value is double d) return d == Math.Floor(d) ? ((long)d).ToString(System.Globalization.CultureInfo.InvariantCulture) : d.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (value is string s) return "\"" + s + "\"";
            if (value is bool b) return b ? "true" : "false";
            return "null";
        }

        /// <summary>`parseManifest`：`MANIFEST.json` 文本 ⇒ `{app, files}`，否则抛。</summary>
        public static ManifestInfo ParseManifest(string text)
        {
            var head = ParseHead(text, ManifestFile);
            return new ManifestInfo
            {
                App = (string)head["app"],
                Files = ParseFiles(head.TryGetValue("files", out var raw) ? raw : null, "files"),
            };
        }

        /// <summary>`parseUpdate`：`UPDATE.json` 文本 ⇒ 更新包，否则抛（消息逐字相同）。</summary>
        public static UpdateInfo ParseUpdate(string text)
        {
            var head = ParseHead(text, UpdateFile);
            if (!(head.TryGetValue("from", out var rawFrom) && rawFrom is List<object> from
                  && from.Count > 0 && from.All(v => v is string s && VersionRe.IsMatch(s))))
                throw new InvalidDataException("from names no base version");
            if (!(head.TryGetValue("count", out var rawCount) && rawCount is double count && IsCount(count))
                || !(head.TryGetValue("bytes", out var rawBytes) && rawBytes is double bytes && IsCount(bytes)))
                throw new InvalidDataException("count / bytes missing");
            var files = ParseFiles(head.TryGetValue("files", out var rawFiles) ? rawFiles : null, "files");
            if (!(head.TryGetValue("removed", out var rawRemoved) && rawRemoved is List<object> removedList))
                throw new InvalidDataException("removed is not a list");
            var removed = new List<RemovedEntry>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var r in removedList)
            {
                string rel = r is Dictionary<string, object> ro && ro.TryGetValue("path", out var rawPath) ? rawPath as string : null;
                string bad = RemovalProblem(rel);
                if (bad != null)
                    throw new InvalidDataException($"removed: {(rel != null ? rel : JsStringifyValue(r))} is {bad}");
                if (seen.Contains(rel) || files.ContainsKey(rel))
                    throw new InvalidDataException($"removed: {rel} is listed twice or also shipped");
                if (!(r is Dictionary<string, object> entry && entry.TryGetValue("sha256", out var rawSha) && rawSha is List<object> shaList
                      && shaList.Count > 0 && shaList.All(h => h is string s && Hex64.IsMatch(s))))
                    throw new InvalidDataException($"removed: {rel} has no sha256");
                seen.Add(rel);
                removed.Add(new RemovedEntry { Path = rel, Sha256 = shaList.OfType<string>().ToList() });
            }
            return new UpdateInfo
            {
                App = (string)head["app"],
                From = from.OfType<string>().ToList(),
                Count = (long)count,
                Bytes = (long)bytes,
                Files = files,
                Removed = removed,
            };
        }

        static string JsStringifyValue(object value)
        {
            if (value == null) return "null";
            var sb = new StringBuilder();
            void Write(object v)
            {
                if (v == null) { sb.Append("null"); return; }
                if (v is string s) { sb.Append('"').Append(s).Append('"'); return; }
                if (v is bool b) { sb.Append(b ? "true" : "false"); return; }
                if (v is double d) { sb.Append(d == Math.Floor(d) ? ((long)d).ToString(System.Globalization.CultureInfo.InvariantCulture) : d.ToString(System.Globalization.CultureInfo.InvariantCulture)); return; }
                if (v is List<object> list)
                {
                    sb.Append('[');
                    for (int i = 0; i < list.Count; i++) { if (i > 0) sb.Append(','); Write(list[i]); }
                    sb.Append(']');
                    return;
                }
                if (v is Dictionary<string, object> dict)
                {
                    sb.Append('{');
                    bool first = true;
                    foreach (var kv in dict)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        sb.Append('"').Append(kv.Key).Append("\":");
                        Write(kv.Value);
                    }
                    sb.Append('}');
                    return;
                }
                sb.Append("null");
            }
            Write(value);
            return sb.ToString();
        }

        static string Abs(string root, string rel) => Path.Combine(new[] { root }.Concat(rel.Split('/')).ToArray());

        /// <summary>`verifyFiles`：与一份 `{size, sha256}` 表比对 —— 缺的（或不是常规文件）与字节不同的。</summary>
        public static (int Checked, List<string> Missing, List<string> Mismatched) VerifyFiles(string root, IReadOnlyDictionary<string, Digest> files)
        {
            var missing = new List<string>();
            var mismatched = new List<string>();
            foreach (var kv in files)
            {
                string p = Abs(root, kv.Key);
                FileInfo info;
                try { info = new FileInfo(p); if (!info.Exists) { missing.Add(kv.Key); continue; } }
                catch { missing.Add(kv.Key); continue; }
                if (info.Length != kv.Value.Size) { mismatched.Add(kv.Key); continue; }
                var got = DigestFile(p);
                if (got == null || got.Sha256 != kv.Value.Sha256) mismatched.Add(kv.Key);
            }
            return (files.Count, missing, mismatched);
        }

        static bool Inside(string root, string p)
        {
            string rel;
            try { rel = Path.GetRelativePath(root, p); } catch { return false; }
            return rel.Length > 0 && rel != "." && !rel.StartsWith("..", StringComparison.Ordinal) && !Path.IsPathRooted(rel);
        }

        /// <summary>
        /// `deleteRemoved`：删掉仍然带着某个基线版本的字节的 `removed` 文件，再删因此空掉的文件夹。
        /// `keep` 是新版本的**小写**路径 —— 只差大小写的同名文件在 Windows / macOS 上是同一个文件。
        /// </summary>
        public static (List<string> Deleted, List<string> Kept, List<string> Skipped, int Absent) DeleteRemoved(
            string root, List<RemovedEntry> removed, HashSet<string> keep)
        {
            string baseDir = Path.GetFullPath(root);
            string real = RealPath(baseDir) ?? baseDir;
            var deleted = new List<string>();
            var kept = new List<string>();
            var skipped = new List<string>();
            int absent = 0;

            foreach (var entry in removed)
            {
                string bad = RemovalProblem(entry.Path);
                if (bad != null) { skipped.Add($"{entry.Path} ({bad})"); continue; }
                if (keep.Contains(entry.Path.ToLowerInvariant())) { skipped.Add($"{entry.Path} (a file of the new version)"); continue; }
                string p = Abs(baseDir, entry.Path);
                FileAttributes attrs;
                try { attrs = File.GetAttributes(p); }
                catch { absent++; continue; }
                if ((attrs & FileAttributes.Directory) != 0 || (attrs & FileAttributes.ReparsePoint) != 0)
                {
                    skipped.Add($"{entry.Path} (not a regular file)");
                    continue;
                }
                string dir = RealPath(Path.GetDirectoryName(p));
                if (dir == null || (dir != real && !Inside(real, dir)))
                {
                    skipped.Add($"{entry.Path} (outside the install)");
                    continue;
                }
                var got = DigestFile(p);
                if (got == null || !entry.Sha256.Contains(got.Sha256)) { kept.Add(entry.Path); continue; }
                try { File.Delete(p); }
                catch (Exception e) { skipped.Add($"{entry.Path} ({e.GetType().Name})"); continue; }
                deleted.Add(entry.Path);
                for (string d = Path.GetDirectoryName(p); Inside(baseDir, d); d = Path.GetDirectoryName(d))
                {
                    try { Directory.Delete(d); }
                    catch { break; }
                }
            }
            return (deleted, kept, skipped, absent);
        }

        static string RealPath(string path)
        {
            try
            {
                if (Directory.Exists(path))
                    return new DirectoryInfo(path).ResolveLinkTarget(true)?.FullName ?? Path.GetFullPath(path);
                if (File.Exists(path))
                    return new FileInfo(path).ResolveLinkTarget(true)?.FullName ?? Path.GetFullPath(path);
            }
            catch { }
            return null;
        }

        /// <summary>`localArtGaps`：`data/local-assets.json` 列出但不在磁盘上的文件（没有这份清单 ⇒ 空）。</summary>
        public static List<string> LocalArtGaps(string root)
        {
            object listed;
            try { listed = Stronghold.Sim.Json.Parse(File.ReadAllText(Path.Combine(root, "data", "local-assets.json"))); }
            catch { return new List<string>(); }
            var gaps = new List<string>();
            foreach (var rel in ListedArtFiles(listed))
            {
                try
                {
                    var info = new FileInfo(Abs(root, rel));
                    if (!info.Exists) gaps.Add(rel);
                }
                catch { gaps.Add(rel); }
            }
            gaps.Sort(StringComparer.Ordinal);
            return gaps;
        }

        const int Named = 5;
        static string Join(List<string> list, string sep)
            => string.Join(sep, list.Take(Named)) + (list.Count > Named ? " …" : "");

        public sealed class Result
        {
            public string State; // none / malformed / failed / applied
            public bool Renamed;
            public int Checked;
            public List<string> Missing = new List<string>();
            public List<string> Mismatched = new List<string>();
            public List<string> Fatal;
            public List<string> Notes;
            public List<string> Art;
            public List<string> Deleted = new List<string>();
            public List<string> Kept = new List<string>();
            public List<string> Skipped = new List<string>();
            public List<string> LocalGaps = new List<string>();
            public string Reason;
            public string Error;
        }

        /// <summary>`applyPendingUpdate`：给 `root` 上的安装收尾一个解压好的更新包（头部步骤 1–4）。从不抛。</summary>
        public static Result ApplyPendingUpdate(string root)
        {
            try { return Apply(Path.GetFullPath(root)); }
            catch (Exception e)
            {
                // 这里的 bug 不该让服务器起不来：报出来，按原样启动。
                Console.Error.WriteLine($"[update] 更新检查出错，已跳过 · the update check failed and was skipped: {e}");
                return new Result { State = "malformed", Error = e.Message };
            }
        }

        static Result Apply(string baseDir)
        {
            string file = Path.Combine(baseDir, UpdateFile);
            string text;
            try { text = File.ReadAllText(file); }
            catch (FileNotFoundException)
            {
                return new Result { State = "none" };
            }
            catch (DirectoryNotFoundException)
            {
                return new Result { State = "none" };
            }
            catch (Exception e)
            {
                Console.Error.WriteLine($"[update] {UpdateFile} 无法读取，已跳过，服务器按现有文件启动（{e.GetType().Name}）· could not read {UpdateFile}: skipped, the server starts with the files as they are");
                return new Result { State = "malformed", Error = e.GetType().Name };
            }

            UpdateInfo u;
            try { u = ParseUpdate(text); }
            catch (Exception e)
            {
                Console.Error.WriteLine($"[update] {UpdateFile} 格式不对，已跳过，服务器按现有文件启动（{e.Message}）· {UpdateFile} is malformed: skipped, the server starts with the files as they are");
                return new Result { State = "malformed", Error = e.Message };
            }

            string app = "v" + u.App;
            string fromZh = string.Join("、", u.From.Select(v => "v" + v));
            string fromEn = string.Join(" / ", u.From.Select(v => "v" + v));
            Console.WriteLine($"[update] 正在应用更新包 {app}（适用于 {fromZh}），校验文件… · applying the {app} update package (for {fromEn}): verifying the install…");

            ManifestInfo manifest = null;
            string reason = null;
            try { manifest = ParseManifest(File.ReadAllText(Path.Combine(baseDir, ManifestFile))); }
            catch (Exception e)
            {
                reason = e is FileNotFoundException || e is DirectoryNotFoundException ? ManifestFile + " is missing" : e.Message;
            }
            if (manifest != null && manifest.App != u.App) reason = $"{ManifestFile} belongs to v{manifest.App}";
            if (reason != null)
            {
                Console.Error.WriteLine($"[update] 更新包 {app} 没有完整解压（{reason}）。服务器没有启动：请把更新包重新完整解压到安装文件夹，或下载 {app} 的完整包。");
                Console.Error.WriteLine($"[update] The {app} update package is incomplete ({reason}). The server did not start: extract the whole update package over the install again, or download the full {app} package.");
                return new Result { State = "failed", Reason = reason };
            }

            // 清单（新版本的每个非素材文件）与更新包带来的素材文件
            var want = new Dictionary<string, Digest>(manifest.Files, StringComparer.Ordinal);
            foreach (var kv in u.Files)
                if (!want.ContainsKey(kv.Key) && IsSetupArt(kv.Key)) want[kv.Key] = kv.Value;

            var (checkedCount, missing, mismatched) = VerifyFiles(baseDir, want);
            var bad = missing.Concat(mismatched).OrderBy(f => f, StringComparer.Ordinal).ToList();
            var fatal = bad.Where(f => !IsSetupArt(f) && AffectsRuntime(f)).ToList();
            var notes = bad.Where(f => !IsSetupArt(f) && !AffectsRuntime(f)).ToList();
            var art = bad.Where(IsSetupArt).ToList();

            var result = new Result { Checked = checkedCount, Missing = missing, Mismatched = mismatched, Fatal = fatal, Notes = notes, Art = art };

            if (fatal.Count > 0)
            {
                Console.Error.WriteLine($"[update] 这个更新包只能覆盖在 {fromZh} 的整合包安装上（检测到 {fatal.Count} 个文件与 {app} 不一致或缺失，例：{Join(fatal, "、")}）。服务器没有启动：请下载 {app} 的完整包重新安装，或确认更新包已完整解压。");
                Console.Error.WriteLine($"[update] This update package only applies over a {fromEn} install ({fatal.Count} files differ from {app} or are missing, e.g. {Join(fatal, ", ")}). The server did not start: download the full {app} package, or extract the update package again.");
                result.State = "failed";
                return result;
            }

            var keep = new HashSet<string>(want.Keys.Select(f => f.ToLowerInvariant()), StringComparer.Ordinal);
            var (deleted, kept, skipped, _) = DeleteRemoved(baseDir, u.Removed, keep);
            result.Deleted = deleted;
            result.Kept = kept;
            result.Skipped = skipped;
            bool renamed = true;
            try { File.Move(file, Path.Combine(baseDir, AppliedFile)); }
            catch (Exception e)
            {
                renamed = false;
                Console.Error.WriteLine($"[update] {UpdateFile} 无法改名为 {AppliedFile}（{e.GetType().Name}），下次启动会再检查一遍 · could not rename {UpdateFile}: the next start checks again");
            }
            result.Renamed = renamed;
            Console.WriteLine($"[update] 已更新到 {app}：{checkedCount} 个文件校验通过，删除 {deleted.Count} 个旧文件 · updated to {app}: {checkedCount} files verified, {deleted.Count} old files deleted");
            if (notes.Count > 0)
                Console.Error.WriteLine($"[update] {notes.Count} 个说明 / 脚本文件与 {app} 不一致（不影响运行，例：{Join(notes, "、")}）· {notes.Count} doc / script files differ from {app} (the server is not affected)");
            if (art.Count > 0)
                Console.Error.WriteLine($"[update] {art.Count} 个素材文件没有完整解压（例：{Join(art, "、")}），画面会缺图：重新解压更新包即可 · {art.Count} art files of the update are missing or damaged: extract the update package again");
            if (kept.Count > 0)
                Console.Error.WriteLine($"[update] 保留了 {kept.Count} 个在这台电脑上改过的旧文件（新版本已不再使用，可以手动删除）：{Join(kept, "、")} · kept {kept.Count} old files changed on this machine (no longer used)");
            if (skipped.Count > 0)
                Console.Error.WriteLine($"[update] {skipped.Count} 个旧文件没有删除：{Join(skipped, "、")} · {skipped.Count} old files were not deleted");
            var gaps = u.Files.ContainsKey("data/local-assets.json") ? LocalArtGaps(baseDir) : new List<string>();
            result.LocalGaps = gaps;
            if (gaps.Count > 0)
                Console.Error.WriteLine($"[update] 本地客户端素材不完整：data/local-assets.json 列出的 {gaps.Count} 个文件不在这台电脑上（这个安装原来没有本地素材？例：{Join(gaps, "、")}）。从 {app} 的完整包复制 public/assets/local 和 data/local-assets.json，或运行 node tools/setup.mjs --local 重新提取；不需要时删除 data/local-assets.json 即可 · the local-client art is incomplete ({gaps.Count} files data/local-assets.json lists are missing): copy public/assets/local and data/local-assets.json from the full {app} package, re-extract with node tools/setup.mjs --local, or delete data/local-assets.json");
            result.State = "applied";
            return result;
        }
    }
}
