using System.Security.Cryptography;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/voiceCdn.js` 的移植：**作者自备 CDN 的语音素材** —— 装载期按作者写下的 `https://` 地址取回字节，
    /// 核对 `pack.json` 声明的 sha256，落本地缓存 `<状态目录>/voice-cdn/<sha256>`，再由**既有**的
    /// `/workshop-assets/<包>/…` 路由送出去（不新增下载路由）。
    ///
    /// 四条性质（与 JS 逐字相同）：
    ///   * 内容哈希是唯一判据：字节对不上就**不落盘、不进覆盖表**；
    ///   * 缓存键就是 sha256：同一份字节只有一份，第二次不联网；
    ///   * 失败要响亮：每条失败回一条 `{pack,file,url,code,reason}` 并打 `[voiceCdn] CODE …` 日志；那条台词从语音表里摘掉；
    ///   * 一条 CDN 素材失败**不**让包或服务器失败。
    /// </summary>
    internal static class VoiceCdn
    {
        public const string CacheDirName = "voice-cdn";
        public const int TimeoutMs = 20000;
        public const int MaxBytes = 24 * 1024 * 1024;

        /// <summary>`"<包 id>/<assets 内的相对路径>"` → 缓存文件的绝对路径（`/workshop-assets/` 在拼包目录**之前**查它）。</summary>
        public static readonly Dictionary<string, string> Overrides = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>`"<包 id>\u0000<file>"`：取不到的台词（装载器据此把它从语音表里摘掉）。</summary>
        static readonly HashSet<string> Failed = new HashSet<string>(StringComparer.Ordinal);

        static readonly object Gate = new object();
        static readonly HttpClient Http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true })
        {
            Timeout = TimeSpan.FromMilliseconds(TimeoutMs),
        };
        static readonly System.Text.RegularExpressions.Regex ShaRe =
            new System.Text.RegularExpressions.Regex("^[0-9a-f]{64}$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        public static bool IsFailed(string packId, string file) => Failed.Contains(packId + "\0" + file);

        /// <summary>
        /// 把每个包声明的 CDN 语音素材取到本地缓存。必须在合并语音表**之前**跑（与 `server/index.js` 同一顺序）。
        /// </summary>
        public static void Materialize(string appDir, string stateRoot)
        {
            lock (Gate)
            {
                var packs = new List<(string Id, List<object> Entries)>();
                foreach (var pack in WorkshopSet.LoadedPacks(appDir))
                {
                    if (pack.Manifest.TryGetValue("voiceCdn", out var raw) && raw is List<object> entries && entries.Count > 0)
                        packs.Add((pack.Id, entries));
                }
                if (packs.Count == 0) return;
                packs.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));

                if (string.IsNullOrEmpty(stateRoot))
                {
                    foreach (var (id, entries) in packs)
                        foreach (var raw in entries)
                        {
                            var entry = AccountUtil.D(raw);
                            string file = AccountUtil.S(entry, "file") ?? "";
                            string url = AccountUtil.S(entry, "url") ?? "";
                            Failed.Add(id + "\0" + file);
                            Warn(new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["pack"] = id, ["file"] = file, ["url"] = url,
                                ["code"] = "VOICE_CDN_NO_STATE_DIR",
                                ["reason"] = "this server has no state directory, so there is nowhere to cache a CDN voice line",
                            });
                        }
                    return;
                }

                string root = Path.GetFullPath(stateRoot);
                string cacheDir = Path.Combine(root, CacheDirName);
                try { Directory.CreateDirectory(cacheDir); }
                catch { /* 每一条写盘失败会各自点名 */ }

                foreach (var (id, entries) in packs)
                {
                    foreach (var raw in entries)
                    {
                        var entry = AccountUtil.D(raw);
                        if (entry == null) continue;
                        string file = AccountUtil.S(entry, "file") ?? "";
                        string url = AccountUtil.S(entry, "url") ?? "";
                        string sha = AccountUtil.S(entry, "sha256") ?? "";
                        string at = id + "\0" + file;
                        if (!ShaRe.IsMatch(sha))
                        {
                            Failed.Add(at);
                            Warn(Error(id, file, url, "VOICE_CDN_BAD_DIGEST",
                                "sha256 \"" + sha + "\" is not a 64-character lowercase hex digest"));
                            continue;
                        }
                        string cached = Path.Combine(cacheDir, sha);
                        // 缓存命中：不联网，也不重新算摘要（文件名就是摘要，且只有装载器自己会写它）。
                        if (File.Exists(cached))
                        {
                            Overrides[id + "/" + file] = cached;
                            continue;
                        }
                        byte[] bytes;
                        try
                        {
                            using var cts = new CancellationTokenSource(TimeoutMs);
                            using var res = Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cts.Token)
                                .GetAwaiter().GetResult();
                            if (!res.IsSuccessStatusCode)
                            {
                                Failed.Add(at);
                                Warn(Error(id, file, url, "VOICE_CDN_FETCH_FAILED",
                                    "the author's URL answered " + ((int)res.StatusCode).ToString()
                                    + (string.IsNullOrEmpty(res.ReasonPhrase) ? "" : " " + res.ReasonPhrase)));
                                continue;
                            }
                            using var stream = res.Content.ReadAsStream(cts.Token);
                            using var buffer = new MemoryStream();
                            stream.CopyTo(buffer);
                            bytes = buffer.ToArray();
                        }
                        catch (Exception e)
                        {
                            Failed.Add(at);
                            Warn(Error(id, file, url, "VOICE_CDN_FETCH_FAILED",
                                "could not fetch the author's URL: " + e.Message));
                            continue;
                        }
                        if (bytes.Length > MaxBytes)
                        {
                            Failed.Add(at);
                            Warn(Error(id, file, url, "VOICE_CDN_TOO_LARGE",
                                "the bytes are " + bytes.Length.ToString() + " bytes (at most " + MaxBytes.ToString() + ")"));
                            continue;
                        }
                        string digest = AccountUtil.Hex(SHA256.HashData(bytes));
                        if (digest != sha)
                        {
                            Failed.Add(at);
                            Warn(Error(id, file, url, "VOICE_CDN_DIGEST_MISMATCH",
                                "the bytes hash to " + digest + ", but pack.json declares " + sha
                                + " — nothing was cached and nothing will be served"));
                            continue;
                        }
                        try
                        {
                            // 先写临时名再 rename：半截下载不该在缓存里留下一个「看起来命中」的文件。
                            string tmp = cached + ".part-" + Environment.ProcessId.ToString();
                            File.WriteAllBytes(tmp, bytes);
                            File.Move(tmp, cached, true);
                        }
                        catch (Exception e)
                        {
                            Failed.Add(at);
                            Warn(Error(id, file, url, "VOICE_CDN_CACHE_FAILED",
                                "could not write the cache file: " + e.Message));
                            continue;
                        }
                        Overrides[id + "/" + file] = cached;
                    }
                }
                if (Overrides.Count > 0)
                    Console.WriteLine("[voiceCdn] " + Overrides.Count.ToString()
                        + " CDN voice file(s) materialised into <state>/" + CacheDirName
                        + "/ (served through the existing /workshop-assets route; the engine ships no voice asset address and no download route of its own)");
            }
        }

        /// <summary>
        /// `dropFailedVoiceCdnFiles` 的表那一半：把取不到的台词从任意槽位里摘掉；空的槽位 / 干员 / 语种整格删除。
        /// 这个包没有失败条目时**原样返回**（不复制）。
        /// </summary>
        public static Dictionary<string, object> FilterVoices(string packId, Dictionary<string, object> table)
        {
            if (table == null || Failed.Count == 0) return table;
            var drop = new HashSet<string>(StringComparer.Ordinal);
            foreach (var key in Failed)
            {
                int at = key.IndexOf('\0');
                if (at < 0) continue;
                if (key.Substring(0, at) == packId) drop.Add(key.Substring(at + 1));
            }
            if (drop.Count == 0) return table;
            var output = FilterTable(table, drop);
            return output;
        }

        /// <summary>`voiceLangs` 那一层：每种语种各过一遍 `FilterTable`，空的语种整格删除。</summary>
        public static Dictionary<string, object> FilterVoiceLangs(string packId, Dictionary<string, object> langs)
        {
            if (langs == null || Failed.Count == 0) return langs;
            var output = new Dictionary<string, object>(StringComparer.Ordinal);
            bool changed = false;
            foreach (var kv in langs)
            {
                var filtered = FilterVoices(packId, kv.Value as Dictionary<string, object>);
                if (filtered == null || filtered.Count == 0) { changed = true; continue; }
                if (!ReferenceEquals(filtered, kv.Value)) changed = true;
                output[kv.Key] = filtered;
            }
            return changed ? output : langs;
        }

        static Dictionary<string, object> FilterTable(Dictionary<string, object> table, HashSet<string> drop)
        {
            var output = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in table)
            {
                if (!(kv.Value is Dictionary<string, object> slots)) continue;
                var kept = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var slotKv in slots)
                {
                    var next = new List<object>();
                    if (slotKv.Value is List<object> list)
                        foreach (var item in list)
                            if (!(item is string file) || !drop.Contains(file)) next.Add(item);
                    if (next.Count > 0) kept[slotKv.Key] = next;
                }
                if (kept.Count > 0) output[kv.Key] = kept;
            }
            return output;
        }

        static Dictionary<string, object> Error(string pack, string file, string url, string code, string reason)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["pack"] = pack, ["file"] = file, ["url"] = url, ["code"] = code, ["reason"] = reason,
            };

        static void Warn(Dictionary<string, object> e)
            => Console.Error.WriteLine("[voiceCdn] " + e["code"] + " " + e["pack"] + " " + e["file"]
                + " (" + e["url"] + "): " + e["reason"]);
    }
}
