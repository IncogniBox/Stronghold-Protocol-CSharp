using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/http/routes.js` 的**服务器音乐库**（`GET /api/music`）：官方 BGM（`public/assets/audio/bgm`）
    /// 与各工坊包 `assets/bgm` 的只读清单。id 的折叠规则逐字照抄（折过的文件名再挂 6 位 sha1，撞车才加 `-2`），
    /// 因为客户端把选中的 id 存进偏好、房间把它广播给所有人 —— 同一首歌的 id 必须永远不变。
    /// </summary>
    internal sealed class MusicLibrary
    {
        const int MusicIdMax = 64;
        const double CacheMs = 15_000;
        static readonly Regex AudioExt = new Regex(@"\.(mp3|ogg|wav|m4a)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        readonly string _publicDir;
        readonly string _appDir;
        readonly string _workshopDir;
        readonly object _gate = new object();
        List<object> _tracks;
        double _at;

        public MusicLibrary(string appDir)
        {
            _publicDir = Path.Combine(appDir, "public");
            _appDir = appDir;
            _workshopDir = WorkshopSet.DirFor(appDir);
        }

        /// <summary>`musicLibrary(publicDir, workshopAssets, packNames)`：官方在前、工坊按包名与曲名排序。</summary>
        public List<object> Tracks()
        {
            lock (_gate)
            {
                double now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                if (_tracks != null && now - _at <= CacheMs) return _tracks;
                _tracks = Build();
                _at = now;
                return _tracks;
            }
        }

        List<object> Build()
        {
            var tracks = new List<Dictionary<string, object>>();
            Collect(Path.Combine(_publicDir, "assets", "audio", "bgm"), "official", null, null, tracks);

            if (Directory.Exists(_workshopDir))
            {
                foreach (var dir in Directory.EnumerateDirectories(_workshopDir).OrderBy(d => d, StringComparer.Ordinal))
                {
                    string manifest = Path.Combine(dir, "pack.json");
                    if (!System.IO.File.Exists(manifest)) continue;
                    string id = Path.GetFileName(dir);
                    string name = id;
                    try
                    {
                        var parsed = Stronghold.Sim.Json.Parse(System.IO.File.ReadAllText(manifest)) as Dictionary<string, object>;
                        if (parsed == null) continue; // 只列真正装载得起来的包（`workshopLoaded.packs`）
                        id = AccountUtil.S(parsed, "id") ?? id;
                        name = AccountUtil.S(parsed, "name") ?? id;
                    }
                    catch { continue; }
                    // 装载期依赖裁决：被拒绝的包不该出现在 `/api/music`（`packNames` 同样只来自装载集合）。
                    if (!WorkshopSet.IsKept(_appDir, id)) continue;
                    Collect(Path.Combine(dir, "assets", "bgm"), "workshop", id, name, tracks);
                }
            }

            // 撞车才加 `-2` / `-3`（按目录里的固定顺序），并保证整条 id 仍在 64 字符以内。
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var track in tracks)
            {
                string id = (string)track["id"];
                seen.TryGetValue(id, out var n);
                n++;
                seen[id] = n;
                if (n > 1)
                {
                    string suffix = "-" + n.ToString(CultureInfo.InvariantCulture);
                    int room = Math.Max(0, MusicIdMax - suffix.Length);
                    track["id"] = (id.Length > room ? id.Substring(0, room) : id) + suffix;
                }
            }

            // 原实现用 `localeCompare`（进程的默认 locale）排：中文环境按拼音、汉字排在拉丁字母前。
            // `CurrentCulture` 就是同一个「进程 locale」，用不变文化排出来的顺序会与线上不同。
            var collation = StringComparer.Create(CultureInfo.CurrentCulture, false);
            var sorted = tracks
                .OrderBy(t => (string)t["kind"] == "official" ? 0 : 1)
                .ThenBy(t => t.TryGetValue("pack", out var pack) ? (string)pack : string.Empty, collation)
                .ThenBy(t => (string)t["name"], collation)
                .Cast<object>()
                .ToList();
            return sorted;
        }

        /// <summary>`collectMusic`：只认 mp3 / ogg / wav / m4a，跳过点文件；`bytes` 是文件大小。</summary>
        static void Collect(string dir, string kind, string pack, string packName, List<Dictionary<string, object>> into)
        {
            string[] names;
            try { names = Directory.GetFiles(dir); }
            catch { return; }
            string prefix = kind == "official" ? "official:" : "pack:" + IdPart(pack, 24) + ":";
            int stemRoom = Math.Max(8, MusicIdMax - prefix.Length);
            foreach (var abs in names.Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal))
            {
                if (abs.StartsWith(".", StringComparison.Ordinal) || !AudioExt.IsMatch(abs)) continue;
                string full = Path.Combine(dir, abs);
                long bytes;
                try { bytes = new FileInfo(full).Length; }
                catch { continue; }
                string stem = Regex.Replace(abs, @"\.[^.]+$", string.Empty);
                string plain = IdPart(stem, stemRoom);
                string hash = plain == stem ? string.Empty : "-" + Sha1Hex(stem).Substring(0, 6);
                var track = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = prefix + IdPart(stem, Math.Max(0, stemRoom - hash.Length)) + hash,
                    ["kind"] = kind,
                };
                if (pack != null)
                {
                    track["pack"] = pack;
                    if (!string.IsNullOrEmpty(packName)) track["packName"] = packName;
                }
                track["name"] = stem;
                track["url"] = kind == "official"
                    ? "/assets/audio/bgm/" + Uri.EscapeDataString(abs)
                    : "/workshop-assets/" + Uri.EscapeDataString(pack) + "/bgm/" + Uri.EscapeDataString(abs);
                track["bytes"] = (double)bytes;
                into.Add(track);
            }
        }

        /// <summary>`musicIdPart`：只留 `[A-Za-z0-9_.-]`，其它字符折成 `_`，再截到 `max`。</summary>
        static string IdPart(string text, int max)
        {
            var builder = new StringBuilder(Math.Min(text.Length, Math.Max(0, max)));
            foreach (char c in text)
            {
                if (builder.Length >= max) break;
                bool ok = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '.' || c == '-';
                builder.Append(ok ? c : '_');
            }
            return builder.ToString();
        }

        static string Sha1Hex(string text)
            => Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
    }
}
