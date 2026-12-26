namespace Stronghold.Server
{
    /// <summary>`server/studio/edit.js` 的读取那一半：一个值 / 一层覆盖层点到名的插件文件。</summary>
    internal static class StudioEdit
    {
        static bool IsObj(object v) => v is Dictionary<string, object>;

        /// <summary>`filesOfValue`：值里点名的插件文件（带 2–6 个字符扩展名的字符串；`ref` 那一支跳过）。</summary>
        public static void FilesOfValue(object v, List<object> outp)
        {
            if (v is string s)
            {
                int dot = s.LastIndexOf('.');
                if (dot >= 0)
                {
                    string ext = s.Substring(dot + 1);
                    if (ext.Length >= 2 && ext.Length <= 6 && ext.All(c => char.IsLetterOrDigit(c))) outp.Add(s);
                }
                return;
            }
            if (v is List<object> list)
            {
                foreach (var x in list) FilesOfValue(x, outp);
                return;
            }
            if (IsObj(v))
                foreach (var kv in (Dictionary<string, object>)v)
                    if (kv.Key != "ref") FilesOfValue(kv.Value, outp);
        }

        /// <summary>`filesOfOverlay`：覆盖层点名的每一个文件。</summary>
        public static HashSet<string> FilesOfOverlay(object overlay)
        {
            var list = new List<object>();
            FilesOfValue(overlay, list);
            return new HashSet<string>(list.Cast<string>(), StringComparer.Ordinal);
        }

        /// <summary>`getIn`：路径上的值（缺了给 null，等同 JS 的 undefined）。</summary>
        public static object GetIn(object obj, IReadOnlyList<object> path)
        {
            object cur = obj;
            foreach (var key in path)
            {
                if (cur is Dictionary<string, object> d && key is string ks)
                {
                    if (!d.TryGetValue(ks, out var next)) return null;
                    cur = next;
                }
                else if (cur is List<object> list && key is double di)
                {
                    int i = (int)di;
                    if (i < 0 || i >= list.Count) return null;
                    cur = list[i];
                }
                else return null;
            }
            return cur;
        }

        /// <summary>`getIn`（字符串键的路径）。</summary>
        public static object GetIn(object obj, IReadOnlyList<string> path)
            => GetIn(obj, path.Select(x => (object)x).ToList());

        static readonly HashSet<string> Forbidden = new(StringComparer.Ordinal) { "__proto__", "constructor", "prototype" };

        /// <summary>`edit.js okPath`：1–12 个非空字符串键，不许原型那几个。</summary>
        public static bool OkPath(IReadOnlyList<string> p)
            => p != null && p.Count > 0 && p.Count <= 12
               && p.All(k => !string.IsNullOrEmpty(k) && k.Length <= 128 && !Forbidden.Contains(k));

        /// <summary>`edit.js setIn`：沿路把对象建出来，写最后一段。</summary>
        public static void SetIn(Dictionary<string, object> obj, IReadOnlyList<string> p, object value)
        {
            if (!OkPath(p)) throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = "not a path" });
            var node = obj;
            for (int i = 0; i < p.Count - 1; i++)
            {
                if (!(node.TryGetValue(p[i], out var next) && next is Dictionary<string, object> d))
                {
                    d = new Dictionary<string, object>(StringComparer.Ordinal);
                    node[p[i]] = d;
                }
                node = d;
            }
            node[p[p.Count - 1]] = value;
        }

        /// <summary>`edit.js deleteIn`：删掉路径上的值，留下空的对象（从第 keep 层起）也一起删。</summary>
        public static bool DeleteIn(Dictionary<string, object> obj, IReadOnlyList<string> p, int keep = 1)
        {
            if (!OkPath(p)) return false;
            var chain = new List<Dictionary<string, object>> { obj };
            for (int i = 0; i < p.Count - 1; i++)
            {
                var n = chain[chain.Count - 1];
                if (!(n.TryGetValue(p[i], out var next) && next is Dictionary<string, object> d)) return false;
                chain.Add(d);
            }
            var last = chain[chain.Count - 1];
            if (!last.Remove(p[p.Count - 1])) return false;
            for (int i = chain.Count - 1; i >= keep; i--)
            {
                if (chain[i].Count > 0) break;
                chain[i - 1].Remove(p[i - 1]);
            }
            return true;
        }
    }
}
