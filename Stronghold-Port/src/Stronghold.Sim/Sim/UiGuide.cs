// Stronghold.Sim / UiGuide.cs
//
// 逐行移植自 public/js/ui/guide.js 的纯逻辑：19 张官方玩法说明页的目录、扁平页表、当前页的显示阶段、
// 预载的下一页、打开时的页号归一，以及查看器打开时的按键处理（data.js 的 artUrls / nextArtUrl 由宿主注入）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed class GuidePageDef
    {
        public readonly string key;
        public readonly string title;
        public GuidePageDef(string key, string title) { this.key = key; this.title = title; }
    }

    public sealed class GuideChapterDef
    {
        public readonly string id;
        public readonly string name;
        public readonly string micro;
        public readonly List<GuidePageDef> pages;
        public GuideChapterDef(string id, string name, string micro, params GuidePageDef[] pages)
        {
            this.id = id; this.name = name; this.micro = micro; this.pages = pages.ToList();
        }
    }

    public static class UiGuide
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Truthy(object v) => Json.Truthy(v);
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);

        static GuideChapterDef Ch(string id, string name, string micro, params GuidePageDef[] pages)
            => new GuideChapterDef(id, name, micro, pages);
        static GuidePageDef P(string key, string title) => new GuidePageDef(key, title);

        /// <summary>按阅读顺序的页目录（标题照页面上抄）。</summary>
        public static readonly List<GuideChapterDef> GUIDE_CHAPTERS = new List<GuideChapterDef>
        {
            Ch("home", "基础规则", "BASICS",
                P("autochess_home_1", "卫戍协议已运行"), P("autochess_home_2", "攻防战"),
                P("autochess_home_3", "休整期 · 区域"), P("autochess_home_4", "休整期 · 资金与调度"),
                P("autochess_home_5", "机变阶段"), P("autochess_home_6", "限时战斗"),
                P("autochess_home_7", "作战期"), P("autochess_home_8", "协同战斗"),
                P("autochess_home_9", "盟约")),
            Ch("shop", "调度手册", "HANDBOOK",
                P("autochess_shop_1", "调度手册"), P("autochess_shop_2", "干员晋级"),
                P("autochess_shop_3", "加成情况"), P("autochess_shop_4", "卫戍能力"),
                P("autochess_shop_5", "盟约"), P("autochess_shop_6", "助战及自选编队")),
            Ch("handbook", "进阶图鉴", "ADVANCED",
                P("autochess_handbook_1", "敌人类型"), P("autochess_handbook_2", "盟约激活与叠加"),
                P("autochess_handbook_3", "追加盟约"), P("autochess_handbook_4", "策略与轮选")),
        };

        /// <summary>
        /// 扁平页表（只收清单里列出的页）：`urls` 本地在前、镜像在后，`url` 取第一张，`chapter` 是章序号。
        /// </summary>
        public static List<object> GuidePages(Func<string, string, List<string>> artUrls)
        {
            var outp = new List<object>();
            for (int ci = 0; ci < GUIDE_CHAPTERS.Count; ci++)
            {
                foreach (var p in GUIDE_CHAPTERS[ci].pages)
                {
                    var urls = artUrls != null ? artUrls("guide", p.key) : null;
                    if (urls == null || urls.Count == 0) continue;
                    outp.Add(M("key", p.key, "title", p.title, "chapter", (double)ci,
                        "url", urls[0], "urls", urls.Cast<object>().ToList()));
                }
            }
            return outp;
        }

        /// <summary>
        /// 查看器当前页显示什么：`{kind:'image', src}`（第一张没失败过的 URL），否则 `{kind:'tips'}`（官方要点）。
        /// </summary>
        public static Dictionary<string, object> GuideStage(object page, ICollection<string> failed,
            Func<List<string>, ICollection<string>, string> nextArtUrl)
        {
            string src = page != null
                ? nextArtUrl?.Invoke((Get(page, "urls") as List<object>)?.Cast<string>().ToList(), failed)
                : null;
            return src != null ? M("kind", "image", "src", src) : M("kind", "tips");
        }

        /// <summary>打开查看器时预载的那一页（下一页、循环）；页数不足两页返回 null。</summary>
        public static string GuidePreloadUrl(object pages, double i, ICollection<string> failed,
            Func<List<string>, ICollection<string>, string> nextArtUrl)
        {
            int n = pages is List<object> list ? list.Count : 0;
            if (n == 0 || n < 2) return null;
            double idx = ((i + 1) % n + n) % n;
            if (idx != Math.Floor(idx)) return null;      // JS 数组的非整数下标 = 属性不存在
            var page = ((List<object>)pages)[(int)idx];
            return nextArtUrl?.Invoke((Get(page, "urls") as List<object>)?.Cast<string>().ToList(), failed);
        }

        /// <summary>`openGuide(page)` 的页号归一：`Math.max(0, page | 0)`。</summary>
        public static double OpenPage(object page)
        {
            double n = TestDock.JsNumber(page);
            if (double.IsNaN(n) || double.IsInfinity(n)) return 0;
            return Math.Max(0, Math.Truncate(n));
        }

        /// <summary>查看器里显示的下标：`n ? min(max(0, page), n-1) : 0`。</summary>
        public static double GuideIndex(object page, int n)
        {
            if (n <= 0) return 0;
            double p = TestDock.JsNumber(page);
            if (double.IsNaN(p)) p = 0;
            return Math.Min(Math.Max(0, p), n - 1);
        }

        /// <summary>
        /// 打开时的按键：Esc 关闭；→/d/D/PageDown 下一页，←/a/A/PageUp 上一页，Home/End 首末页；
        /// 带 Ctrl/Meta/Alt 一律不接管；其余单字符与空格吞掉（防止触发对局快捷键）。
        /// 返回 `{handled, action, page}`（action 为 null 时 page 也是 null）。
        /// </summary>
        public static Dictionary<string, object> GuideKey(object keyObj, bool ctrl, bool meta, bool alt, int n, int page)
        {
            if (ctrl || meta || alt) return M("handled", false, "action", null, "page", null);
            bool handled = true;
            string action = null;
            double target = 0;
            string key = keyObj as string;
            if (key == "Escape") action = "close";
            else if (key == "ArrowRight" || key == "d" || key == "D" || key == "PageDown") { action = "go"; target = page + 1; }
            else if (key == "ArrowLeft" || key == "a" || key == "A" || key == "PageUp") { action = "go"; target = page - 1; }
            else if (key == "Home") { action = "go"; target = 0; }
            else if (key == "End") { action = "go"; target = n - 1; }
            else handled = (!string.IsNullOrEmpty(key) && key.Length == 1) || key == " ";

            if (action == "go")
            {
                if (n == 0) return M("handled", handled, "action", "go", "page", null);
                double wrapped = ((target % n) + n) % n;
                return M("handled", handled, "action", "go", "page", wrapped);
            }
            return M("handled", handled, "action", action, "page", (object)null);
        }
    }
}
