using System.Security.Cryptography;
using System.Text;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/http/buildTag.js`：这台服务器**此刻正在送出**的浏览器运行时的短指纹（`/healthz.build`）。
    /// 已打开的页面在加载时把 ES 模块放进 module map，部署后的修复到不了它 —— 客户端 `ui/buildGuard.js` 拿这个
    /// 指纹判断「我的页面旧了」，因此它必须覆盖浏览器真的会读的全部文件：`public/index.html`、`public/js`、
    /// `public/css`、`server/sim`、`shared`、`data`。
    ///
    /// 口径：每个文件一行 `&lt;相对路径&gt;\0&lt;字节数&gt;\0&lt;mtime 毫秒&gt;\n`（按路径排序）的 sha1 前 12 位；
    /// 进程内只算一次（磁盘在运行中变化不冒充新构建）。
    /// </summary>
    internal static class BuildTag
    {
        static readonly string[] Inputs = { "public/index.html", "public/js", "public/css", "server/sim", "shared", "data" };
        static readonly object Gate = new object();
        static string _tag;
        static bool _computed;

        public static string Of(string appDir)
        {
            lock (Gate)
            {
                if (!_computed)
                {
                    _computed = true;
                    try { _tag = Compute(appDir); }
                    catch (Exception e) { Console.Error.WriteLine("[build] tag failed: " + e.Message); }
                }
                return _tag;
            }
        }

        static string Compute(string root)
        {
            var entries = new List<(string Rel, long Size, long Mtime)>();
            foreach (var rel in Inputs) Collect(Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar)), rel, entries);
            if (entries.Count == 0) return null;
            entries.Sort((a, b) => string.CompareOrdinal(a.Rel, b.Rel));
            var builder = new StringBuilder();
            foreach (var entry in entries)
                builder.Append(entry.Rel).Append('\0').Append(entry.Size).Append('\0').Append(entry.Mtime).Append('\n');
            string hash = AccountUtil.Hex(SHA1.HashData(Encoding.UTF8.GetBytes(builder.ToString())));
            return hash.Substring(0, 12);
        }

        static void Collect(string abs, string rel, List<(string, long, long)> into)
        {
            if (File.Exists(abs))
            {
                var info = new FileInfo(abs);
                into.Add((rel, info.Length, new DateTimeOffset(info.LastWriteTimeUtc).ToUnixTimeMilliseconds()));
                return;
            }
            if (!Directory.Exists(abs)) return;
            var entries = new DirectoryInfo(abs).EnumerateFileSystemInfos().ToList();
            entries.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            foreach (var entry in entries)
            {
                // 静态服务器从不送出的名字：点文件与编辑器备份（`main.js~`）。
                if (entry.Name.StartsWith(".", StringComparison.Ordinal) || entry.Name.EndsWith("~", StringComparison.Ordinal)) continue;
                string childRel = rel + "/" + entry.Name;
                if (entry is DirectoryInfo) Collect(entry.FullName, childRel, into);
                else if (entry is FileInfo file)
                {
                    try { into.Add((childRel, file.Length, new DateTimeOffset(file.LastWriteTimeUtc).ToUnixTimeMilliseconds())); }
                    catch { /* 读不到就当它不在 */ }
                }
            }
        }
    }
}
