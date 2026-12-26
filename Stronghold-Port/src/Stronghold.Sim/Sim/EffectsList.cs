// Stronghold.Sim / EffectsList.cs
//
// 逐行移植自 public/js/ui/effectsList.js 的纯助手：`bountyCounterText`（悬赏的「还剩 N 场作战」）、
// `effectDesc`（效果条目按 id / iconId 回查数据里的中文原文，命中则换成当前语言的文本）与它用到的
// `ui/lang.js` 的 `sentText`（服务端发来的中文与记录原文一致才换本地化文本）。列表本体留在宿主。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class EffectsList
    {
        /// <summary>效果条目的名字 / 描述可能抄自这些表（按条目的 id 或 iconId 查）。</summary>
        public static readonly string[] SOURCES = { "effects", "bands", "items", "garrisons" };

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>
        /// 服务端发来的文本在当前语言里的写法：只有「原文就是它、且本地化文本存在」才换，否则保持原样。
        /// </summary>
        public static object SentText(object sent, object raw, object local)
        {
            if (!(sent is string s) || s.Length == 0) return sent;
            return raw is string r && r == s && local is string l && l.Length > 0 ? local : sent;
        }

        /// <summary>悬赏的计数行：没有计数（多回合卡）用「之后的每场作战」。</summary>
        public static string BountyCounterText(Dictionary<string, object> e)
        {
            object counter = Get(e, "counter");
            return counter == null
                ? I18n.T("之后的每场作战")
                : I18n.T("还剩 {left} 场作战", new Dictionary<string, object>(StringComparer.Ordinal) { ["left"] = counter });
        }

        /// <summary>
        /// 效果条目的描述：按 SOURCES × [id, iconId] 找记录原文，`descRaw` / `desc` 里与发来文本一致的那份换成
        /// 当前语言；找不到或不一致就原样返回。
        /// </summary>
        public static string EffectDesc(Dictionary<string, object> e, Func<string, object, object> lookupRaw,
            Func<string, object, object> lookup)
        {
            var desc = Get(e, "desc") as string;
            if (string.IsNullOrEmpty(desc)) return desc ?? "";
            foreach (var file in SOURCES)
            {
                foreach (var key in new[] { "id", "iconId" })
                {
                    object id = Get(e, key);
                    object raw = id is string sid && sid.Length > 0 && lookupRaw != null ? lookupRaw(file, sid) : null;
                    if (!Truthy(raw)) continue;
                    object loc = (lookup == null ? null : lookup(file, id)) ?? raw;
                    var rawD = raw as Dictionary<string, object>;
                    var locD = loc as Dictionary<string, object>;
                    foreach (var k in new[] { "descRaw", "desc" })
                    {
                        object v = SentText(desc, Get(rawD, k), Get(locD, k));
                        if (!(v is string vs) || vs != desc) return v as string;
                    }
                }
            }
            return desc;
        }
    }
}
