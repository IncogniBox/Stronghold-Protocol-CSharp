// Stronghold.Sim / GameComponents.cs
//
// 逐行移植自 ui/gameComponents.js 的纯逻辑：数据查询助手、金卡判定、缩略图取数、齿轮路径、
// HUD 字形表与 LP 的显示值。图片解析链 / Preact 渲染由表现层负责。
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Stronghold.Sim
{
    public static class GameComponents
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Truthy(object v) => Json.Truthy(v);
        static bool IsObj(object v) => v is Dictionary<string, object>;

        static double JsRound(double v) => Math.Floor(v + 0.5);

        /// <summary>`自选干员的召唤物`：`backups.tokens[id]`（own key）或 null。</summary>
        public static object DiyToken(object backups, object id)
        {
            if (!(id is string)) return null;
            object tokens = Get(backups, "tokens");
            if (!IsObj(tokens)) return null;
            return ((Dictionary<string, object>)tokens).TryGetValue((string)id, out var v) ? v : null;
        }

        /// <summary>精英（金卡）判定：棋子标了 golden、棋谱是金卡，或 id 以 `_b` 结尾且不是装备。</summary>
        public static bool IsGoldenPiece(object piece, object chess)
            => Truthy(Get(piece, "golden")) || Truthy(Get(chess, "isGolden"))
               || (Get(piece, "id") is string id && id.EndsWith("_b", StringComparison.Ordinal)
                   && !Equals(Get(piece, "kind"), "item"));

        /// <summary>JS 的 `[...(name || '?')][0]`：按 Unicode 码点取首字（代理对算一个）。</summary>
        public static string FirstGlyph(object name)
        {
            string text = Truthy(name) ? DataUtils.JsString(name) : "?";
            if (text.Length == 0) return "?";
            return char.IsHighSurrogate(text[0]) && text.Length > 1 && char.IsLowSurrogate(text[1])
                ? text.Substring(0, 2) : text.Substring(0, 1);
        }

        /// <summary>
        /// 缩略图要画的东西：名字、层级、金框、层级角标类名、占位字、召唤 / 替补标记、标题。
        /// `rec` 是棋子的替代记录（自选 / 补位），其余记录由调用方先查好。
        /// </summary>
        public static Dictionary<string, object> ThumbFacts(string kind, string id,
            Dictionary<string, object> chessRec, Dictionary<string, object> itemRec,
            Dictionary<string, object> tokenRec, Dictionary<string, object> enemyRec,
            object goldenProp, object tierProp, bool showTier, object titleProp)
        {
            string name = "";
            object t = tierProp;
            object golden = goldenProp;
            object si = null;
            if (kind == "chess")
            {
                var c = chessRec;
                si = c != null && Get(c, "standInFor") is string standIn && standIn.Length > 0 ? c : null;
                name = Get(c, "name") is string n && n.Length > 0 ? n : "";
                if (t == null) t = Get(c, "tier");
                if (golden == null) golden = Truthy(Get(c, "isGolden"));
            }
            else if (kind == "item")
            {
                var it = itemRec;
                name = Get(it, "name") is string n && n.Length > 0 ? n : "";
                if (t == null) t = Get(it, "tier");
                if (golden == null) golden = Truthy(Get(it, "isGolden"));
            }
            else if (kind == "token")
            {
                var tk = tokenRec;
                name = Get(tk, "name") is string n && n.Length > 0 ? n : "";
            }
            else if (kind == "enemy")
            {
                var e = enemyRec;
                name = Get(e, "name") is string n && n.Length > 0 ? n : "";
            }

            string glyph = FirstGlyph(name.Length > 0 ? name : null);
            bool showTierChip = showTier && Truthy(t) && kind != "enemy" && kind != "token";
            string tierClass = null;
            if (Truthy(t))
            {
                double td = t is double dd ? dd : (t is string ts ? GameLogicShared.JsNumberText(ts) : 0);
                if (double.IsNaN(td) || double.IsInfinity(td)) td = 0;   // JS 的 `| 0` 把非数当 0
                double clamped = Math.Max(1, Math.Min(6, Math.Truncate(td)));
                tierClass = "uthumb--t" + GameLogicShared.JsNum(clamped);
            }
            return KitShared.M(
                "name", name,
                "tier", t,
                "golden", Truthy(golden),
                "showTierChip", showTierChip,
                "tierClass", tierClass,
                "glyph", glyph,
                "tokenTag", kind == "token",
                "standInTag", si != null,
                "standInFor", si != null ? Get(si, "standInFor") : null,
                "title", titleProp != null ? titleProp : name);
        }

        // ---- 齿轮 ----

        static string F(double v) => GameLogicShared.JsNum(JsRound(v * 100) / 100 + 0);

        static string P(double a, double r, double c) => F(c + r * Math.Cos(a)) + " " + F(c + r * Math.Sin(a));

        /// <summary>设置的齿轮路径（24×24，偶奇填充）：`teeth` 个梯形齿 + 两段圆弧 + 圆孔。</summary>
        public static string GearPath(int teeth = 8, double rTip = 10, double rRoot = 7.4,
            double tipW = 3.2, double rootW = 4.4, double rHole = 3.3)
        {
            double c = 12;
            double at = Math.Asin(tipW / 2 / rTip);
            double ar = Math.Asin(rootW / 2 / rRoot);
            double step = 2 * Math.PI / teeth;
            string d = "M" + P(-Math.PI / 2 - ar, rRoot, c);
            for (int i = 0; i < teeth; i++)
            {
                double t = -Math.PI / 2 + i * step;
                d += "L" + P(t - at, rTip, c)
                    + "A" + F(rTip) + " " + F(rTip) + " 0 0 1 " + P(t + at, rTip, c)
                    + "L" + P(t + ar, rRoot, c)
                    + "A" + F(rRoot) + " " + F(rRoot) + " 0 0 1 " + P(t + step - ar, rRoot, c);
            }
            return d + "ZM" + F(c) + " " + F(c - rHole)
                + "A" + F(rHole) + " " + F(rHole) + " 0 1 0 " + F(c) + " " + F(c + rHole)
                + "A" + F(rHole) + " " + F(rHole) + " 0 1 0 " + F(c) + " " + F(c - rHole) + "Z";
        }

        /// <summary>HUD 用的额外 24×24 字形（`gear` 是默认参数的齿轮）。</summary>
        public static readonly Dictionary<string, object> GLYPHS = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["gear"] = GearPath(),
            ["eye"] = "M12 5c5 0 9 4.5 10 7-1 2.5-5 7-10 7S3 14.5 2 12c1-2.5 5-7 10-7zm0 3a4 4 0 1 0 0 8 4 4 0 0 0 0-8zm0 2a2 2 0 1 1 0 4 2 2 0 0 1 0-4z",
            ["emote"] = "M8.2 2h7.6L22 8.2v7.6L15.8 22H8.2L2 15.8V8.2zM8.5 8.5v3h2v-3zm5 0v3h2v-3zM7.8 14.2a5.5 5.5 0 0 0 8.4 0l-1.5-1.3a3.5 3.5 0 0 1-5.4 0z",
            ["dp"] = "M13 2 4 13.5h6.2L9 22l11-12.5h-6.4z",
            ["skull"] = "M12 2a8.5 8.5 0 0 0-5 15.4V21h3v-2h1v2h2v-2h1v2h3v-3.6A8.5 8.5 0 0 0 12 2zM8.5 10a2 2 0 1 1 0 4 2 2 0 0 1 0-4zm7 0a2 2 0 1 1 0 4 2 2 0 0 1 0-4z",
            ["bolt"] = "M13 2 4 14h7l-1 8 9-12h-7z",
            ["sell"] = "M12 2 3 7v10l9 5 9-5V7zm-1 5h2v2.1c1.3.3 2.3 1.2 2.4 2.4h-2c-.1-.4-.6-.7-1.4-.7-.9 0-1.3.3-1.3.7 0 .4.3.6 1.6.9 1.9.4 3.2 1 3.2 2.6 0 1.2-1 2.1-2.5 2.4V19h-2v-1.6c-1.4-.3-2.5-1.2-2.6-2.6h2c.1.5.7.9 1.6.9 1 0 1.5-.3 1.5-.8 0-.4-.4-.6-1.8-.9-1.8-.4-3-1-3-2.5 0-1.2 1-2 2.3-2.3z",
            ["trash"] = "M9 2h6l1 2h4v2H4V4h4zM5 7h14l-1.2 15H6.2zm4 3v9h2v-9zm4 0v9h2v-9z",
            ["back"] = "M10 5 3 12l7 7 1.4-1.4L6.8 13H21v-2H6.8l4.6-4.6z",
            ["flag"] = "M5 2h2v20H5zm3 1h11l-2.5 4.5L19 12H8z",
            ["target"] = "M11 2h2v3.1A7 7 0 0 1 18.9 11H22v2h-3.1A7 7 0 0 1 13 18.9V22h-2v-3.1A7 7 0 0 1 5.1 13H2v-2h3.1A7 7 0 0 1 11 5.1zm1 5a5 5 0 1 0 0 10 5 5 0 0 0 0-10zm0 3a2 2 0 1 1 0 4 2 2 0 0 1 0-4z",
        };

        /// <summary>
        /// LP 塔的显示值：`Number.isFinite(value)` 才算数（否则 `--`）；`pending > 0` 时取
        /// `min(value, trunc(pending))` 作为「结算时扣除」，负值不算。
        /// </summary>
        public static Dictionary<string, object> LpDisplay(object value, object pending, object note = null, object tip = null)
        {
            bool ok = value is double vd && !double.IsNaN(vd) && !double.IsInfinity(vd);
            double val = ok ? (double)value : 0;
            double pend = pending is double pd ? pd : (pending is string ps ? GameLogicShared.JsNumberText(ps) : (pending == null ? 0 : double.NaN));
            double p = ok && pend > 0 ? Math.Min(val, Math.Truncate(pend)) : 0;
            return KitShared.M(
                "ok", ok,
                "value", ok ? Math.Max(0, val) : "--",
                "pending", p,
                "isPending", p > 0,
                "pendingText", p > 0 ? "−" + GameLogicShared.JsNum(p) : null,
                "note", Truthy(note) ? note : null,
                "title", Truthy(tip) ? tip : "目标生命值");
        }

        /// <summary>徽章 / 图标的首字（`b?.name || '?'` 的码点）。</summary>
        public static string BondGlyphText(object bond) => FirstGlyph(Get(bond, "name"));
    }
}
