using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/studio/key.js`：工坊的钥匙（DESIGN §34.9）—— 每次**改动**都要带它（`X-SP-Studio`）。地址分不清
    /// 「这台机器」与「这台机器上的裸 TCP 隧道」，钥匙能：只有看过服务端窗口或文件的人才有。
    /// 128 位随机（base64url），存在 `plugins/.studio-key`（点文件：不列出、不服务、不检查、不打包），
    /// 第一次启动时创建；写不进去时每次启动换一把。
    /// </summary>
    internal static class StudioKey
    {
        /// <summary>钥匙文件（在 `plugins/` 里）。</summary>
        public const string FileName = ".studio-key";

        /// <summary>一把钥匙长什么样（读回文件时也按它验）。</summary>
        static readonly Regex Pattern = new("^[A-Za-z0-9_-]{22,64}$", RegexOptions.Compiled);

        internal sealed class Loaded
        {
            public string Key;
            public string File;
            public bool Saved;
        }

        /// <summary>`loadStudioKey`：`plugins/.studio-key` 里那把；没有就造一把存进去（存不进去就只活这一次启动）。</summary>
        public static Loaded Load(string pluginsDir, Action<string> warn = null)
        {
            string file = Path.Combine(Path.GetFullPath(pluginsDir), FileName);
            try
            {
                // `fs.lstatSync` + `st.isFile()`：符号链接不算（lstat 不跟随），目录也不算。
                var info = new FileInfo(file);
                if (info.Exists && (info.Attributes & FileAttributes.ReparsePoint) == 0 && info.Length < 256)
                {
                    string existing = File.ReadAllText(file, Encoding.UTF8).Trim();
                    if (Pattern.IsMatch(existing)) return new Loaded { Key = existing, File = file, Saved = true };
                }
            }
            catch { /* 还没有 */ }

            string key = NewKey();
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                string tmp = file + "-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(4)).ToLowerInvariant() + ".tmp";
                try
                {
                    using (var stream = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write))
                    using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                        writer.Write(key + "\n");
                    File.Move(tmp, file, overwrite: true);
                }
                catch
                {
                    try { File.Delete(tmp); } catch { /* 已经没了 */ }
                    throw;
                }
                return new Loaded { Key = key, File = file, Saved = true };
            }
            catch (Exception e)
            {
                warn?.Invoke($"[studio] cannot keep the studio's key in {file} ({e.GetType().Name}): a new one each start");
                return new Loaded { Key = key, File = file, Saved = false };
            }
        }

        /// <summary>128 位随机 → base64url（无填充，22 个字符）。</summary>
        static string NewKey()
            => Convert.ToBase64String(RandomNumberGenerator.GetBytes(16))
                .Replace('+', '-').Replace('/', '_').TrimEnd('=');

        /// <summary>`sameKey`：常数时间比较（长度不同直接 false）。</summary>
        public static bool SameKey(string given, string key)
        {
            if (string.IsNullOrEmpty(given) || string.IsNullOrEmpty(key)) return false;
            byte[] a = Encoding.UTF8.GetBytes(given);
            byte[] b = Encoding.UTF8.GetBytes(key);
            return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
        }
    }
}
