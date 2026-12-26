// unity/Port/Assets/Port/Runtime/PortShopBar.cs
//
// 准备阶段的商店栏（web `ui/shopBar.js` 的视觉近似，第一版）：
//   左：等级卡（升级价 / 满级）→ 资金卡 → 3 张干员卡（头像 / 阶级 / 名字 / 价格，点一下购买）→ 刷新按钮。
// 全部用 IMGUI 画（与 PortHud 一致），不引入 UGUI 预制体。点击落在栏内时由 `Blocks` 拦住棋盘落子。
using System;
using System.Collections.Generic;
using Stronghold.Sim;
using UnityEngine;

namespace Stronghold.Port
{
    public static class PortShopBar
    {
        static readonly string[] TIER_LABELS = { "I", "II", "III", "IV", "V", "VI" };
        static readonly Dictionary<string, Texture2D> TexCache = new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        /// <summary>栏高（设计像素 @1080p）。</summary>
        const float BAR_H = 196f;
        const float CARD_W = 118f;
        const float CARD_H = 168f;

        static float Scale => Mathf.Clamp(Screen.height / 1080f, 0.62f, 1.5f);

        /// <summary>整条商店栏的屏幕矩形（IMGUI 坐标：原点左上）。</summary>
        public static UnityEngine.Rect BarRect()
        {
            float s = Scale;
            float margin = 12f * s;
            return new UnityEngine.Rect(margin, Screen.height - (BAR_H * s + margin),
                Math.Max(320f, Screen.width - 2f * margin), BAR_H * s);
        }

        /// <summary>指针是否落在商店栏上（`Input.mousePosition` 原点左下；拦掉棋盘的点击 / 落子）。</summary>
        public static bool Blocks(Vector2 inputMouse, bool prepActive)
        {
            if (!prepActive) return false;
            var p = new Vector2(inputMouse.x, Screen.height - inputMouse.y);
            return BarRect().Contains(p);
        }

        public static void Draw(PortBattleHost host)
        {
            if (host == null || !host.PrepActive) return;
            float s = Scale;
            int fs = Mathf.RoundToInt(15f * s);
            var bar = BarRect();

            GUI.Box(bar, GUIContent.none, Panel(Fill.Bar, Line.Bar, 16, 1.5f));

            float pad = 14f * s;
            float innerH = bar.height - 2f * pad;
            var levelCard = new UnityEngine.Rect(bar.x + pad, bar.y + pad, 116f * s, innerH);
            var goldCard = new UnityEngine.Rect(levelCard.xMax + 10f * s, levelCard.y, 148f * s, innerH);
            var refreshBtn = new UnityEngine.Rect(bar.xMax - pad - 132f * s, bar.yMax - pad - 48f * s, 132f * s, 48f * s);

            DrawLevelCard(host, levelCard, s, fs);
            DrawGoldCard(host, goldCard, s, fs);

            // 刷新 + 操作提示（右下角）
            var hint = Label(Mathf.RoundToInt(12f * s), new Color(0.74f, 0.80f, 0.88f), TextAnchor.MiddleRight);
            GUI.Label(new UnityEngine.Rect(refreshBtn.x, refreshBtn.y - 20f * s, refreshBtn.width, 18f * s),
                "R 刷新  ·  U 升级", hint);
            bool canRefresh = host.gold >= host.shopRefreshCost;
            if (GUI.Button(refreshBtn, "刷新  " + host.shopRefreshCost, Button(canRefresh, fs)))
                host.RefreshShop();

            // 货架：按商店等级的干员货位（1 级 3 张，2–3 级 4 张，4 级起 5 张）
            float gap = 10f * s;
            float areaX = goldCard.xMax + 14f * s;
            float areaW = Math.Max(CARD_W * s, refreshBtn.x - 14f * s - areaX);
            int shown = Mathf.Max(host.ShopSlotCount, host.ShopOffers.Count);
            float cardW = Mathf.Min(CARD_W * s, (areaW - (shown - 1) * gap) / Mathf.Max(1, shown));
            float cardH = Mathf.Min(CARD_H * s, innerH);
            float cardY = bar.y + (bar.height - cardH) * 0.5f;
            float totalW = shown * cardW + (shown - 1) * gap;
            float x = areaX + Mathf.Max(0f, (areaW - totalW) * 0.5f);
            for (int i = 0; i < shown; i++)
            {
                var r = new UnityEngine.Rect(x, cardY, cardW, cardH);
                if (i < host.ShopOffers.Count) DrawOfferCard(host, i, r, s, fs);
                else GUI.Box(r, GUIContent.none, Panel(Fill.CardEmpty, Line.CardEmpty, 14, 1f));
                x += cardW + gap;
            }
        }

        static void DrawLevelCard(PortBattleHost host, UnityEngine.Rect r, float s, int fs)
        {
            GUI.Box(r, GUIContent.none, Panel(Fill.Level, Line.Level, 14, 1.6f));
            var cap = Label(Mathf.RoundToInt(12f * s), new Color(0.78f, 0.72f, 0.55f), TextAnchor.MiddleCenter);
            GUI.Label(new UnityEngine.Rect(r.x, r.y + 8f * s, r.width, 18f * s), "等级", cap);
            var num = Label(Mathf.RoundToInt(44f * s), new Color(0.98f, 0.85f, 0.55f), TextAnchor.MiddleCenter, FontStyle.Bold);
            GUI.Label(new UnityEngine.Rect(r.x, r.y + 24f * s, r.width, 52f * s), host.shopLevel.ToString(), num);

            bool maxed = host.shopLevel >= PortBattleHost.SHOP_MAX_LEVEL;
            int price = host.UpgradeShopPrice;
            var btn = new UnityEngine.Rect(r.x + 8f * s, r.yMax - 46f * s, r.width - 16f * s, 36f * s);
            bool can = !maxed && host.gold >= price;
            string label = maxed ? "满级" : "升级 " + price;
            if (GUI.Button(btn, label, maxed ? Button(false, fs) : Button(can, fs, gold: true)))
                host.LevelUpShop();
        }

        static void DrawGoldCard(PortBattleHost host, UnityEngine.Rect r, float s, int fs)
        {
            GUI.Box(r, GUIContent.none, Panel(Fill.Gold, Line.Gold, 14, 1.2f));
            var cap = Label(Mathf.RoundToInt(12f * s), new Color(0.70f, 0.76f, 0.85f), TextAnchor.MiddleCenter);
            GUI.Label(new UnityEngine.Rect(r.x, r.y + 8f * s, r.width, 18f * s), "资金", cap);
            float coin = 26f * s;
            float cx = r.x + r.width * 0.5f - (coin + 8f * s + 22f * s) * 0.5f;
            float cy = r.y + r.height * 0.5f - coin * 0.5f - 4f * s;
            GUI.DrawTexture(new UnityEngine.Rect(cx, cy, coin, coin), CoinTex());
            var amount = Label(Mathf.RoundToInt(30f * s), new Color(0.98f, 0.84f, 0.48f), TextAnchor.MiddleLeft, FontStyle.Bold);
            GUI.Label(new UnityEngine.Rect(cx + coin + 8f * s, cy - 4f * s, r.width - (coin + 16f * s), coin + 8f * s),
                host.gold.ToString(), amount);
        }

        static void DrawOfferCard(PortBattleHost host, int idx, UnityEngine.Rect r, float s, int fs)
        {
            bool hover = r.Contains(Event.current.mousePosition);
            GUI.Box(r, GUIContent.none,
                Panel(hover ? Fill.CardHover : Fill.Card, hover ? Line.CardHover : Line.Card, 14, 1.2f));

            string id = host.ShopOffers[idx];
            var rec = ChessDefOf(host, id);
            int tier = Mathf.Clamp((int)KitShared.Num(KitShared.Get(rec, "tier"), 1), 1, 6);

            // 阶级角标（左上）
            var chip = new UnityEngine.Rect(r.x + 7f * s, r.y + 7f * s, 30f * s, 20f * s);
            GUI.Box(chip, GUIContent.none, Panel(TierFill(tier), TierLine(tier), 6, 1f));
            GUI.Label(chip, TIER_LABELS[tier - 1],
                Label(Mathf.RoundToInt(11f * s), Color.white, TextAnchor.MiddleCenter, FontStyle.Bold));

            // 头像
            float pad = 9f * s;
            float top = 16f * s;
            var iconRect = new UnityEngine.Rect(r.x + pad, r.y + top, r.width - 2f * pad, r.width - 2f * pad);
            var icon = IconOf(host, rec);
            if (icon != null) GUI.DrawTexture(iconRect, icon, ScaleMode.ScaleToFit, true);
            else GUI.Box(iconRect, GUIContent.none, Panel(Fill.IconEmpty, Line.IconEmpty, 8, 1f));

            // 名字
            var name = Label(fs, new Color(0.90f, 0.93f, 0.97f), TextAnchor.MiddleCenter, FontStyle.Bold);
            name.clipping = TextClipping.Clip;
            GUI.Label(new UnityEngine.Rect(r.x + 4f * s, r.yMax - 48f * s, r.width - 8f * s, 22f * s),
                host.OfferName(idx), name);

            // 价格（买不起变灰）
            int price = host.OfferPrice(idx);
            bool poor = host.gold < price;
            float pc = 16f * s;
            float priceY = r.yMax - 24f * s;
            float textW = 34f * s;
            float px = r.x + (r.width - (pc + 4f * s + textW)) * 0.5f;
            GUI.DrawTexture(new UnityEngine.Rect(px, priceY, pc, pc), CoinTex());
            GUI.Label(new UnityEngine.Rect(px + pc + 4f * s, priceY - 2f * s, textW, pc + 4f * s),
                price.ToString(), Label(Mathf.RoundToInt(14f * s),
                    poor ? new Color(0.54f, 0.58f, 0.64f) : new Color(0.98f, 0.84f, 0.48f),
                    TextAnchor.MiddleLeft, FontStyle.Bold));

            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && r.Contains(Event.current.mousePosition))
            {
                if (host.BuyOffer(idx)) Event.current.Use();
            }
        }

        // ---- 数据 / 资源 --------------------------------------------------------------------------------------------
        static Dictionary<string, object> Assets(PortBattleHost host)
            => host != null && host.Tables != null && host.Tables.TryGetValue("assets", out var a)
                ? a as Dictionary<string, object> : null;

        static Dictionary<string, object> ChessDefOf(PortBattleHost host, string id)
            => host != null && host.Tables != null && id != null
                && host.Tables.TryGetValue("chess", out var c) && c is Dictionary<string, object> chess
                && chess.TryGetValue(id, out var rec) ? rec as Dictionary<string, object> : null;

        static Texture2D IconOf(PortBattleHost host, Dictionary<string, object> rec)
        {
            var assets = Assets(host);
            if (assets == null || rec == null) return null;
            return PortAssets.Texture(AssetUrls.ChessAvatarUrl(assets, rec));
        }

        // ---- IMGUI 样式 ---------------------------------------------------------------------------------------------
        struct Fill
        {
            public static readonly Color Bar = new Color(0.045f, 0.055f, 0.078f, 0.94f);
            public static readonly Color Card = new Color(0.10f, 0.13f, 0.18f, 0.96f);
            public static readonly Color CardHover = new Color(0.15f, 0.19f, 0.26f, 0.98f);
            public static readonly Color CardEmpty = new Color(0.08f, 0.10f, 0.14f, 0.72f);
            public static readonly Color Level = new Color(0.11f, 0.115f, 0.13f, 0.96f);
            public static readonly Color Gold = new Color(0.10f, 0.12f, 0.15f, 0.96f);
            public static readonly Color IconEmpty = new Color(0.14f, 0.17f, 0.22f, 1f);
        }

        struct Line
        {
            public static readonly Color Bar = new Color(0.20f, 0.26f, 0.35f, 1f);
            public static readonly Color Card = new Color(0.25f, 0.31f, 0.40f, 1f);
            public static readonly Color CardHover = new Color(0.52f, 0.64f, 0.80f, 1f);
            public static readonly Color CardEmpty = new Color(0.16f, 0.20f, 0.26f, 1f);
            public static readonly Color Level = new Color(0.72f, 0.60f, 0.34f, 1f);
            public static readonly Color Gold = new Color(0.45f, 0.38f, 0.22f, 1f);
            public static readonly Color IconEmpty = new Color(0.20f, 0.24f, 0.30f, 1f);
        }

        static Color TierFill(int tier)
        {
            switch (tier)
            {
                case 1: return new Color(0.36f, 0.40f, 0.46f);
                case 2: return new Color(0.20f, 0.46f, 0.32f);
                case 3: return new Color(0.18f, 0.36f, 0.60f);
                case 4: return new Color(0.38f, 0.26f, 0.58f);
                case 5: return new Color(0.62f, 0.42f, 0.16f);
                default: return new Color(0.60f, 0.16f, 0.16f);
            }
        }

        static Color TierLine(int tier)
        {
            var c = TierFill(tier);
            return new Color(Mathf.Min(1f, c.r + 0.28f), Mathf.Min(1f, c.g + 0.28f), Mathf.Min(1f, c.b + 0.28f));
        }

        static GUIStyle Label(int size, Color color, TextAnchor anchor, FontStyle style = FontStyle.Normal)
        {
            var st = new GUIStyle(GUI.skin.label)
            {
                fontSize = size, alignment = anchor, fontStyle = style,
                clipping = TextClipping.Clip, padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0),
            };
            st.normal.textColor = color;
            return st;
        }

        static GUIStyle Panel(Color fill, Color line, int radius, float lineWidth)
        {
            var st = new GUIStyle(GUI.skin.box)
            {
                border = new RectOffset(radius, radius, radius, radius),
                padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0),
            };
            st.normal.background = Rounded(64, radius, fill, line, lineWidth);
            return st;
        }

        static GUIStyle Button(bool enabled, int fontSize, bool gold = false)
        {
            var st = new GUIStyle(GUI.skin.button)
            {
                fontSize = fontSize, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold,
                border = new RectOffset(14, 14, 14, 14), padding = new RectOffset(4, 4, 0, 0),
            };
            Color fill = gold ? new Color(0.46f, 0.36f, 0.14f) : new Color(0.12f, 0.16f, 0.22f);
            Color line = gold ? new Color(0.86f, 0.72f, 0.36f) : new Color(0.34f, 0.43f, 0.55f);
            Color hover = gold ? new Color(0.60f, 0.47f, 0.18f) : new Color(0.18f, 0.24f, 0.32f);
            st.normal.background = Rounded(48, 12, fill, line, 1.2f);
            st.hover.background = Rounded(48, 12, hover, line, 1.2f);
            st.active.background = Rounded(48, 12, fill * 0.85f, line, 1.2f);
            Color text = enabled ? new Color(0.94f, 0.96f, 0.99f) : new Color(0.52f, 0.56f, 0.62f);
            st.normal.textColor = text;
            st.hover.textColor = enabled ? Color.white : text;
            st.active.textColor = text;
            st.focused.textColor = text;
            return st;
        }

        static Texture2D CoinTex()
            => TexCache.TryGetValue("coin", out var hit) ? hit
                : (TexCache["coin"] = Rounded(64, 32, new Color(0.95f, 0.79f, 0.36f), new Color(1f, 0.90f, 0.55f), 2f));

        static Texture2D Rounded(int size, int radius, Color fill, Color line, float lineWidth)
        {
            string key = size + "/" + radius + "/" + ColorKey(fill) + "/" + ColorKey(line) + "/" + lineWidth;
            if (TexCache.TryGetValue(key, out var hit) && hit != null) return hit;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            float half = (size - 1) * 0.5f;
            float core = half - radius;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(Mathf.Abs(x - half) - core, 0f);
                    float dy = Mathf.Max(Mathf.Abs(y - half) - core, 0f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(radius - d + 0.5f);
                    var c = d > radius - lineWidth ? line : fill;
                    c.a *= a;
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            TexCache[key] = tex;
            return tex;
        }

        static string ColorKey(Color c)
            => Mathf.RoundToInt(c.r * 255) + "," + Mathf.RoundToInt(c.g * 255) + ","
                + Mathf.RoundToInt(c.b * 255) + "," + Mathf.RoundToInt(c.a * 255);
    }
}
