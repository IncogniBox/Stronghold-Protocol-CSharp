// Stronghold.Server / OfficialTables.cs
//
// 逐行移植自原工程 tools/assets/official-tables.mjs 的 `ensureOfficialTables`（forge 导入用）：
//   * 发现名册外的官方干员时补齐六张官方表；已有的文件只读并做形状校验（等同 cachedJson 的 offline 分支）；
//   * 缺失且允许联网时按 direct → jsDelivr 的顺序下载，带 3 次尝试与 500 ms×次数退避，落盘用临时文件 + rename；
//   * 返回 { lines, failures }：lines 进导入报告的 officialTables，failures 追加到 skipped 的 en 文案。
// 已知差异：原版还能按 SP_ASSET_SOURCE=mirror 走 GitHub 前缀代理；这里只走 direct + jsDelivr（缺省值）。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Stronghold.Sim;

namespace Stronghold.Server
{
    internal static class OfficialTables
    {
        const string GamedataBase = "https://raw.githubusercontent.com/Kengxxiao/ArknightsGameData/master/zh_CN/gamedata/";
        static readonly Regex RawGithub = new Regex(
            "^https://raw\\.githubusercontent\\.com/([^/]+)/([^/]+)/([^/]+)/(.+)$", RegexOptions.CultureInvariant);
        static readonly HttpClient Http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true })
        {
            Timeout = TimeSpan.FromSeconds(180),
        };
        static readonly Dictionary<string, object> RootLocks = new Dictionary<string, object>(StringComparer.Ordinal);

        sealed class Table
        {
            public string Name;
            public double Mb;
            public double CapMb;
            public Func<object, bool> Shape;
        }

        static bool IsObj(object v) => v is Dictionary<string, object>;
        static bool Rows(object v, string field)
            => v is Dictionary<string, object> d && d.Count > 0
               && d.Values.All(row => row is Dictionary<string, object> rd && rd.TryGetValue(field, out var f) && f is List<object>);

        static readonly Table[] TABLES =
        {
            new Table { Name = "character_table", Mb = 15.1, CapMb = 32, Shape = v => Rows(v, "phases") },
            new Table { Name = "skill_table", Mb = 11.6, CapMb = 32, Shape = v => Rows(v, "levels") },
            new Table { Name = "range_table", Mb = 0.1, CapMb = 2, Shape = v => Rows(v, "grids") },
            new Table { Name = "uniequip_table", Mb = 3.4, CapMb = 16,
                Shape = v => v is Dictionary<string, object> d && IsObj(Get(d, "equipDict")) && IsObj(Get(d, "charEquip")) },
            new Table { Name = "battle_equip_table", Mb = 5.8, CapMb = 16, Shape = v => Rows(v, "phases") },
            new Table { Name = "activity_table", Mb = 14.1, CapMb = 32,
                Shape = v => v is Dictionary<string, object> d && IsObj(Get(d, "autoChessData")) },
        };

        static object Get(object o, string k) => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;

        static object LockFor(string root)
        {
            string key = Path.GetFullPath(root);
            lock (RootLocks)
            {
                if (!RootLocks.TryGetValue(key, out var gate)) RootLocks[key] = gate = new object();
                return gate;
            }
        }

        /// <summary>`ensureOfficialTables(root, reason, { offline }, charIds)`。</summary>
        public static (List<string> lines, List<string> failures) Ensure(string root, string reason, bool offline, List<string> charIds)
        {
            lock (LockFor(root)) return EnsureLocked(root, reason, offline, charIds);
        }

        static (List<string> lines, List<string> failures) EnsureLocked(string root, string reason, bool offline, List<string> charIds)
        {
            var lines = new List<string>();
            var failures = new List<string>();
            void Log(string line) => lines.Add(line);
            string dir = Path.Combine(root, ".cache", "gamedata", "excel");
            var needed = TABLES.Where(t => !File.Exists(Path.Combine(dir, t.Name + ".json"))).ToList();
            if (needed.Count > 0)
                Log("[official tables] " + (offline ? "Download refused (offline/no-network)" : "Downloading as needed") + ": "
                    + string.Join(", ", needed.Select(t => t.Name + ".json"))
                    + " (up to ~" + needed.Sum(t => t.Mb).ToString("F1", CultureInfo.InvariantCulture) + " MB); " + reason + ".");

            foreach (var table in TABLES)
            {
                string cacheFile = Path.Combine(dir, table.Name + ".json");
                bool present = File.Exists(cacheFile);
                try
                {
                    // 原版 cachedJson 的 offline 位：显式离线，或文件已在（不 refresh 就只读）。
                    object json;
                    if (offline || present)
                    {
                        if (!present) throw new Exception(MissingMessage(cacheFile));
                        try
                        {
                            long maxBytes = (long)(table.CapMb * 1024 * 1024);
                            byte[] buf = File.ReadAllBytes(cacheFile);
                            if (buf.Length > maxBytes) throw new Exception("JSON exceeds " + maxBytes.ToString(CultureInfo.InvariantCulture) + " bytes");
                            json = Json.Parse(Encoding.UTF8.GetString(buf));
                            if (!table.Shape(json)) throw new Exception(table.Name + ".json: invalid table shape");
                        }
                        catch (Exception e)
                        {
                            // 原版 cachedJson 在 offline 位（文件已在就只读）下把读/解析/形状错误都包成这一句。
                            throw new Exception(OfflineCorruptMessage(cacheFile, e.Message));
                        }
                    }
                    else
                    {
                        json = Download(table, cacheFile);
                    }
                    if (table.Name == "character_table" && charIds != null
                        && !charIds.Any(id => json is Dictionary<string, object> d && d.ContainsKey(id)))
                    {
                        Log("[official tables] No referenced operator is in character_table.json; remaining tables not requested.");
                        break;
                    }
                }
                catch (Exception e)
                {
                    failures.Add(table.Name + ".json: " + e.Message
                        + (present && !offline ? "; existing table kept; use --refresh-index to replace it online" : ""));
                }
            }
            if (failures.Count > 0) Log("[official tables] Unavailable; keeping local fallback: " + string.Join("; ", failures));
            return (lines, failures);
        }

        /// <summary>离线读缓存失败时 Node `cachedJson` 的文案（缺失一项的 fs 错误固定是 ENOENT）。</summary>
        static string MissingMessage(string cacheFile)
            => OfflineCorruptMessage(cacheFile,
                "ENOENT: no such file or directory, open '" + cacheFile + "'");

        static string OfflineCorruptMessage(string cacheFile, string message)
            => "--offline: cached index " + cacheFile + " is missing or corrupt (" + message + "); run once online";

        /// <summary>缺失表的下载：direct → jsDelivr，每个地址最多 3 次（404/410 不重试），校验形状后原子落盘。</summary>
        static object Download(Table table, string cacheFile)
        {
            string url = GamedataBase + "excel/" + table.Name + ".json";
            var urls = new List<string> { url };
            var m = RawGithub.Match(url);
            if (m.Success) urls.Add("https://cdn.jsdelivr.net/gh/" + m.Groups[1].Value + "/" + m.Groups[2].Value + "@"
                + m.Groups[3].Value + "/" + m.Groups[4].Value);
            long maxBytes = (long)(table.CapMb * 1024 * 1024);
            string lastErr = null;
            foreach (var src in urls)
            {
                for (int attempt = 1; attempt <= 3; attempt++)
                {
                    try
                    {
                        using var res = Http.GetAsync(src, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult();
                        if (!res.IsSuccessStatusCode)
                        {
                            int status = (int)res.StatusCode;
                            lastErr = "HTTP " + status.ToString(CultureInfo.InvariantCulture);
                            if (status == 404 || status == 410) break;
                            throw new Exception(lastErr);
                        }
                        if (res.Content.Headers.ContentLength is long len && len > maxBytes)
                            throw new Exception("JSON exceeds " + maxBytes.ToString(CultureInfo.InvariantCulture) + " bytes");
                        byte[] buf = res.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
                        if (buf.Length > maxBytes) throw new Exception("JSON exceeds " + maxBytes.ToString(CultureInfo.InvariantCulture) + " bytes");
                        object json = Json.Parse(Encoding.UTF8.GetString(buf));
                        if (!table.Shape(json)) throw new Exception(table.Name + ".json: invalid table shape");
                        Directory.CreateDirectory(Path.GetDirectoryName(cacheFile));
                        string temp = cacheFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
                        try
                        {
                            File.WriteAllBytes(temp, buf);
                            File.Move(temp, cacheFile, overwrite: true);
                        }
                        finally
                        {
                            try { if (File.Exists(temp)) File.Delete(temp); } catch { /* 已 rename */ }
                        }
                        return json;
                    }
                    catch (Exception e)
                    {
                        lastErr = e.Message;
                        if (attempt < 3) Thread.Sleep(500 * attempt);
                    }
                }
            }
            throw new Exception("cannot fetch " + url + ": " + (lastErr ?? "fetch failed"));
        }
    }
}
