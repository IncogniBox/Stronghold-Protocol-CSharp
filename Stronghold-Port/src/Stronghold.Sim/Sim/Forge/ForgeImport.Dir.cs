// Stronghold.Sim / Forge/ForgeImport.Dir.cs
//
// 逐行移植自原工程 server/plugins/forgeImport.js 的 `readUntrustedDir(dir)`（第 668 批，forge 第二批之一）：
//   * 根目录先 lstat：不存在 / 不是目录 → PLUGIN_FORGE_INPUT "not a directory"；是符号链接 → PLUGIN_FORGE_ZIP；
//   * 递归走查：符号链接、非常规文件、硬链接（nlink > 1）、目录层数 > 32、条数 > PLUGIN_LIMITS.files、
//     单文件 / 合计 > PLUGIN_MAX_BYTES、名字规则（unsafeZipName）都按原版报错；
//   * 打开后再核一次大小与链接数（原版 fstat 对 lstat：ino / size / nlink），读到的字节数必须与大小一致；
//   * 最后 assertNoPrefixClash + stripWrapper。
// Windows 上硬链接数与文件身份走 GetFileInformationByHandle；其它平台只核大小（[ASSUMED] 原版有的字段这里没有）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace Stronghold.Sim
{
    public static partial class ForgeImport
    {
        /// <summary>`readUntrustedDir(dir)`：一个不受信任目录 → 有序文件表（不跟随符号链接）。</summary>
        public static ForgeFiles ReadUntrustedDir(string dir)
        {
            FileAttributes rootAttrs;
            try { rootAttrs = File.GetAttributes(dir); }
            catch { throw Fail("PLUGIN_FORGE_INPUT", "not a directory"); }
            if ((rootAttrs & FileAttributes.ReparsePoint) != 0)
                throw Fail("PLUGIN_FORGE_ZIP", "the pack directory is a symbolic link");
            if ((rootAttrs & FileAttributes.Directory) == 0)
                throw Fail("PLUGIN_FORGE_INPUT", "not a directory");
            string root = Path.GetFullPath(dir);

            var files = new ForgeFiles();
            var caseNames = new Dictionary<string, string>(StringComparer.Ordinal);
            double fileLimit = Limit("files");
            double byteLimit = Manifests.PLUGIN_MAX_BYTES;
            long count = 0;
            long total = 0;

            void Walk(string abs, string rel)
            {
                FileAttributes cur;
                try { cur = File.GetAttributes(abs); }
                catch { throw Fail("PLUGIN_FORGE_ZIP", (rel.Length > 0 ? rel : ".") + ": not a regular file"); }
                if ((cur & FileAttributes.ReparsePoint) != 0)
                    throw Fail("PLUGIN_FORGE_ZIP", (rel.Length > 0 ? rel : ".") + ": symbolic link");
                if ((cur & FileAttributes.Directory) != 0)
                {
                    if (rel.Length > 0)
                    {
                        NoteCase(caseNames, rel);
                        count += 1;
                        if (count > fileLimit) throw Fail("PLUGIN_FORGE_ZIP", "more than " + JsStr(fileLimit) + " files");
                        if (rel.Split('/').Length > 32) throw Fail("PLUGIN_FORGE_ZIP", rel + ": nested too deep");
                    }
                    foreach (var entry in Directory.EnumerateFileSystemEntries(abs))
                    {
                        string name = Path.GetFileName(entry);
                        if (name == "." || name == "..") continue;
                        Walk(entry, rel.Length > 0 ? rel + "/" + name : name);
                    }
                    return;
                }
                long nlink = LinkCountOf(abs);
                if (nlink > 1) throw Fail("PLUGIN_FORGE_ZIP", rel + ": hard link");
                NoteCase(caseNames, rel);
                count += 1;
                if (count > fileLimit) throw Fail("PLUGIN_FORGE_ZIP", "more than " + JsStr(fileLimit) + " files");
                long size;
                try { size = new FileInfo(abs).Length; }
                catch { throw Fail("PLUGIN_FORGE_ZIP", rel + ": not a regular file"); }
                if (size > byteLimit || total + size > byteLimit)
                    throw Fail("PLUGIN_FORGE_ZIP", rel + ": larger than " + JsStr(byteLimit) + " bytes");
                string why = UnsafeZipName(rel);
                if (why != null) throw Fail("PLUGIN_FORGE_ZIP", rel + ": " + why);

                byte[] data;
                FileStream fs;
                try { fs = new FileStream(abs, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); }
                catch { throw Fail("PLUGIN_FORGE_ZIP", rel + ": not a regular file"); }
                try
                {
                    var info = HandleInfo.Of(fs);
                    if (info != null)
                    {
                        if (info.isDirectory || info.size != size || info.links != nlink || info.links > 1)
                            throw Fail("PLUGIN_FORGE_ZIP", rel + ": the file changed while it was read");
                    }
                    using (var ms = new MemoryStream())
                    {
                        fs.CopyTo(ms);
                        data = ms.ToArray();
                    }
                    if (info != null && data.LongLength != info.size)
                        throw Fail("PLUGIN_FORGE_ZIP", rel + ": the file changed while it was read");
                }
                finally { fs.Dispose(); }
                if (data.LongLength != size) throw Fail("PLUGIN_FORGE_ZIP", rel + ": the file changed while it was read");
                files.Set(rel, data);
                total += data.LongLength;
            }

            Walk(root, "");
            AssertNoPrefixClash(files.Keys());
            return StripWrapper(files);
        }

        // ---- 文件身份（Windows） ----------------------------------------------------------------------

        sealed class HandleInfo
        {
            public bool isDirectory;
            public long size;
            public long links;

            [StructLayout(LayoutKind.Sequential)]
            struct BY_HANDLE_FILE_INFORMATION
            {
                public uint dwFileAttributes;
                public uint ftCreationTimeLow, ftCreationTimeHigh;
                public uint ftLastAccessTimeLow, ftLastAccessTimeHigh;
                public uint ftLastWriteTimeLow, ftLastWriteTimeHigh;
                public uint dwVolumeSerialNumber;
                public uint nFileSizeHigh, nFileSizeLow;
                public uint nNumberOfLinks;
                public uint nFileIndexHigh, nFileIndexLow;
            }

            [DllImport("kernel32.dll", SetLastError = true)]
            static extern bool GetFileInformationByHandle(IntPtr hFile, out BY_HANDLE_FILE_INFORMATION info);

            public static HandleInfo Of(FileStream fs)
            {
                if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return null;
                try
                {
                    if (!GetFileInformationByHandle(fs.SafeFileHandle.DangerousGetHandle(), out var info)) return null;
                    return new HandleInfo
                    {
                        isDirectory = (info.dwFileAttributes & (uint)FileAttributes.Directory) != 0,
                        size = ((long)info.nFileSizeHigh << 32) | info.nFileSizeLow,
                        links = info.nNumberOfLinks,
                    };
                }
                catch { return null; }
            }
        }

        static long LinkCountOf(string abs)
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return 1;
            try
            {
                using (var fs = new FileStream(abs, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    var info = HandleInfo.Of(fs);
                    return info != null ? info.links : 1;
                }
            }
            catch { return 1; }
        }
    }
}
