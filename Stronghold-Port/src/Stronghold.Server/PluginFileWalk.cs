using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/plugins/registry.js listPluginFiles`：一个插件文件夹里的文件（`rel` 相对它），点文件跳过、符号链接按链接
    /// 列出（不跟随）；到 `PLUGIN_LIMITS.files` + 1 或遍历上限就停（`truncated` 说停在哪一条）。
    /// </summary>
    internal static class PluginFileWalk
    {
        public const int WalkDirs = 2000, WalkDepth = 12, WalkEntries = 50000;
        /// <summary>`PLUGIN_LIMITS.files`：一个插件的文件数上限（遍历到它 + 1 就停）。</summary>
        public const int PluginFilesLimit = 5000;

        public static List<object> List(string dir, out string truncated)
        {
            var outp = new List<object>();
            string stop = null;
            int dirs = 0, entriesLeft = WalkEntries;
            void Walk(string abs, string rel, int depth)
            {
                if (stop != null) return;
                FileSystemInfo[] items;
                try { items = new DirectoryInfo(abs).GetFileSystemInfos(); }
                catch { return; }
                Array.Sort(items, (a, b) => string.CompareOrdinal(a.Name, b.Name));
                foreach (var item in items)
                {
                    if (entriesLeft-- <= 0) { stop = "entries"; return; }
                    if (outp.Count > PluginFilesLimit) return;
                    if (item.Name.StartsWith(".", StringComparison.Ordinal)) continue;
                    string childRel = rel.Length == 0 ? item.Name : rel + "/" + item.Name;
                    if ((item.Attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        outp.Add(KitShared.M("rel", childRel, "bytes", 0.0, "link", true));
                        continue;
                    }
                    if (item is DirectoryInfo childDir)
                    {
                        if (depth >= WalkDepth) { stop = "depth"; return; }
                        if (++dirs > WalkDirs) { stop = "dirs"; return; }
                        Walk(childDir.FullName, childRel, depth + 1);
                        if (stop != null) return;
                        continue;
                    }
                    if (item is FileInfo file)
                        outp.Add(KitShared.M("rel", childRel, "bytes", (double)file.Length));
                }
            }
            Walk(dir, "", 0);
            truncated = stop;
            return outp;
        }

        /// <summary>`walkProblem` 的 `where`：不带括号说明的短句。</summary>
        public static string WhereText(string truncated) => truncated == "dirs"
            ? "more than " + WalkDirs + " folders"
            : truncated == "depth"
                ? "folders deeper than " + WalkDepth + " levels"
                : "more than " + WalkEntries + " entries in its folders";

        /// <summary>`walkProblem`：遍历停在上限时的那句话。</summary>
        public static string ProblemText(string truncated) => truncated == "dirs"
            ? "more than " + WalkDirs + " folders (the folder is not read further)"
            : truncated == "depth"
                ? "folders deeper than " + WalkDepth + " levels (the folder is not read further)"
                : "more than " + WalkEntries + " entries in its folders (the folder is not read further)";
    }
}
