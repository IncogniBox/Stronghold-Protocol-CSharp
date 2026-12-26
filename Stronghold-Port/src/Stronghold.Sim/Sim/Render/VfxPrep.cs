// Stronghold.Sim / Sim/Render/VfxPrep.cs
//
// 逐行移植自 public/js/render/promote.js 与 boardArt.js 的纯逻辑：精锐晋升判定（merge 替换了哪些普通复制品）、
// 棋盘贴图的本地清单 URL。画布/资源加载留在渲染层。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class VfxPrep
    {
        /// <summary>棋盘贴图（及裁剪表）的资源清单组。</summary>
        public const string BOARD_GROUP = "map/autochess";

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;

        static List<object> Arr(object v) => v as List<object>;

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is string s) return s.Length > 0;
            return true;
        }

        /// <summary>一次 merge 里新出现的精锐 uid → 被它消耗掉的普通复制品（上一状态条目）。</summary>
        public static List<KeyValuePair<object, List<object>>> PromotionsOf(object prevRaw, object nextRaw,
            Func<object, object> chessOf)
        {
            var outp = new List<KeyValuePair<object, List<object>>>();
            var prev = Arr(prevRaw);
            var next = Arr(nextRaw);
            if (prev == null || prev.Count == 0 || next == null) return outp;
            object BaseOf(object id)
            {
                var rec = chessOf != null ? Obj(chessOf(id)) : null;
                return Truthy(Get(rec, "baseId")) ? Get(rec, "baseId") : id;
            }
            bool IsElite(Dictionary<string, object> piece)
                => Truthy(Get(piece, "golden")) || Truthy(Get(chessOf != null ? Obj(chessOf(Get(piece, "id"))) : null, "isGolden"));
            var before = new HashSet<object>();
            foreach (var e in prev) before.Add(Get(Obj(e), "uid"));
            var now = new HashSet<object>();
            foreach (var e in next) now.Add(Get(Obj(e), "uid"));
            var gone = new List<Dictionary<string, object>>();
            foreach (var e in prev)
            {
                var it = Obj(e);
                var piece = Obj(Get(it, "piece"));
                if (Equals(Get(piece, "kind"), "chess") && !now.Contains(Get(it, "uid")) && !IsElite(piece)) gone.Add(it);
            }
            if (gone.Count == 0) return outp;
            var used = new HashSet<object>();
            foreach (var eRaw in next)
            {
                var e = Obj(eRaw);
                var piece = Obj(Get(e, "piece"));
                if (!Equals(Get(piece, "kind"), "chess") || before.Contains(Get(e, "uid")) || !IsElite(piece)) continue;
                object baseId = BaseOf(Get(piece, "id"));
                var copies = new List<object>();
                foreach (var g in gone)
                {
                    var gp = Obj(Get(g, "piece"));
                    object guid = Get(g, "uid");
                    if (used.Contains(guid) || !Equals(BaseOf(Get(gp, "id")), baseId)) continue;
                    copies.Add(g);
                }
                if (copies.Count == 0) continue;
                foreach (var g in copies) used.Add(Get(Obj(g), "uid"));
                outp.Add(new KeyValuePair<object, List<object>>(Get(e, "uid"), copies));
            }
            return outp;
        }

        /// <summary>素材仓库的本地 URL 查询面（assets.localUrl）。</summary>
        public interface IBoardAssets
        {
            string LocalUrl(string group, string name);
        }

        /// <summary>裁剪表图片的 URL：本地清单有同名贴图就用它，否则回退表里的 path。</summary>
        public static string SourceUrl(IBoardAssets assets, string path)
        {
            string name = path ?? "";
            int slash = name.LastIndexOf('/');
            if (slash >= 0) name = name.Substring(slash + 1);
            int dot = name.LastIndexOf('.');
            if (dot >= 0) name = name.Substring(0, dot);
            string listed = assets != null && name.Length > 0 ? assets.LocalUrl(BOARD_GROUP, name) : null;
            return !string.IsNullOrEmpty(listed) ? listed : path;
        }
    }
}
