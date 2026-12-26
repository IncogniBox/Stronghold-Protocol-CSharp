// unity/Port/Assets/Port/Runtime/PortStatusIcons.cs
//
// 状态图标的程序化贴图（逐条移植 public/js/render/textures.js `drawStatusIcon`）：
// 每个键一张 64×64 的 RGBA 贴图（JS 是 32px 单元，这里 2× 超采样），中心为原点、y 向下（JS 画布约定）。
// 官方图集里没有这些 HUD 图标（客户端是 canvas 现画的），所以这里按同样的圆盘 / 颜色 / 图形重画。
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Stronghold.Port
{
    public static class PortStatusIcons
    {
        /// <summary>`textures.js` STATUS_KEYS：有图标的全部键。</summary>
        public static readonly string[] KEYS =
        {
            "stun", "freeze", "cold", "stealth", "shield", "fragile", "sleep", "invuln", "silence",
            "slow", "bind", "fear", "weaken", "levitate", "taunt", "burn", "neural", "necrosis",
            "blocked", "skill", "doll", "healFree", "refraction",
        };

        static readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>();

        /// <summary>图标键 → 贴图（未知键返回 null）。</summary>
        public static Sprite Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (_cache.TryGetValue(key, out var hit) && hit != null) return hit;
            if (Array.IndexOf(KEYS, key) < 0) return null;
            var buf = new Buf();
            Draw(buf, key);
            var sprite = Sprite.Create(buf.ToTexture(), new UnityEngine.Rect(0, 0, Buf.N, Buf.N),
                new Vector2(0.5f, 0.5f), Buf.N);
            _cache[key] = sprite;
            return sprite;
        }

        static Color C(int rgb, float a = 1f)
            => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, a);

        static void Disc(Buf b, Color fill, Color stroke)
        {
            const float R = 14.5f;
            b.Paint((x, y) => x * x + y * y <= R * R, fill);
            b.Paint((x, y) => Math.Abs(Mathf.Sqrt(x * x + y * y) - R) <= 0.8f, stroke);
        }

        static void Draw(Buf b, string key)
        {
            switch (key)
            {
                case "stun":
                    Disc(b, C(0x282008, 0.92f), C(0xFFD84A));
                    for (int k = 0; k < 3; k++)
                    {
                        float a = k * Mathf.PI * 2f / 3f - Mathf.PI / 2f;
                        b.Star(Mathf.Cos(a) * 7f, Mathf.Sin(a) * 7f, 5f, 2.2f, C(0xFFD84A));
                    }
                    break;
                case "freeze":
                case "cold":
                    Disc(b, key == "freeze" ? C(0x0A2846, 0.95f) : C(0x0A1E32, 0.9f), C(0x9FD4FF));
                    for (int k = 0; k < 3; k++)
                    {
                        float a = k * Mathf.PI / 3f;
                        b.Seg(-Mathf.Cos(a) * 10f, -Mathf.Sin(a) * 10f, Mathf.Cos(a) * 10f, Mathf.Sin(a) * 10f,
                            2f, key == "freeze" ? C(0xE8F6FF) : C(0x9FD4FF));
                    }
                    if (key == "freeze") b.RectOutline(-4f, -4f, 8f, 8f, 2f, C(0x9FD4FF));
                    break;
                case "stealth":
                    Disc(b, C(0x191923, 0.9f), C(0xB9B3D6));
                    b.EllipseRing(0f, 0f, 10f, 6f, 2f, C(0xD8D2F5));
                    b.Seg(-10f, 9f, 10f, -9f, 2f, C(0xD8D2F5));
                    break;
                case "shield":
                case "invuln":
                {
                    bool inv = key == "invuln";
                    Disc(b, inv ? C(0x3C2D05, 0.92f) : C(0x142332, 0.92f), inv ? C(0xFFD84A) : C(0xDFE8FF));
                    var col = inv ? C(0xFFD84A) : C(0xDFE8FF);
                    b.PolyFill(new[]
                    {
                        new Vector2(0f, -10f), new Vector2(9f, -6f), new Vector2(8f, 3f),
                        new Vector2(0f, 10f), new Vector2(-8f, 3f), new Vector2(-9f, -6f),
                    }, col);
                    break;
                }
                case "fragile":
                case "weaken":
                    Disc(b, C(0x3C0F14, 0.92f), C(0xFF7B8A));
                    b.Seg(-3f, -11f, 2f, -3f, 2.2f, C(0xFF9AA6));
                    b.Seg(2f, -3f, -3f, 2f, 2.2f, C(0xFF9AA6));
                    b.Seg(-3f, 2f, 3f, 11f, 2.2f, C(0xFF9AA6));
                    if (key == "weaken")
                    {
                        b.Seg(6f, -6f, 6f, 6f, 2.2f, C(0xFF9AA6));
                        b.Seg(3f, 3f, 6f, 7f, 2.2f, C(0xFF9AA6));
                        b.Seg(6f, 7f, 9f, 3f, 2.2f, C(0xFF9AA6));
                    }
                    break;
                case "sleep":
                    Disc(b, C(0x141932, 0.92f), C(0xA8B6FF));
                    // 大 Z + 小 z（JS 用 14px 粗体文字，这里按笔画画）
                    b.Seg(-7f, -6f, 1f, -6f, 2f, C(0xD8E0FF));
                    b.Seg(1f, -6f, -7f, 4f, 2f, C(0xD8E0FF));
                    b.Seg(-7f, 4f, 1f, 4f, 2f, C(0xD8E0FF));
                    b.Seg(1f, 1f, 7f, 1f, 1.6f, C(0xD8E0FF));
                    b.Seg(7f, 1f, 1f, 8f, 1.6f, C(0xD8E0FF));
                    b.Seg(1f, 8f, 7f, 8f, 1.6f, C(0xD8E0FF));
                    break;
                case "refraction":
                    Disc(b, C(0x0C2430, 0.92f), C(0x7EE0FF));
                    b.Seg(-8f, 6f, -1f, -8f, 2f, C(0xD8F7FF));
                    b.Seg(-1f, -8f, 8f, 6f, 2f, C(0xD8F7FF));
                    b.Seg(2f, -2f, 9f, -8f, 2f, C(0xD8F7FF));
                    break;
                case "silence":
                    Disc(b, C(0x2D1437, 0.92f), C(0xE08BFF));
                    b.Ring(0f, 0f, 8f, 2.2f, C(0xF0C4FF));
                    b.Seg(-6f, 6f, 6f, -6f, 2.2f, C(0xF0C4FF));
                    break;
                case "slow":
                case "bind":
                    Disc(b, C(0x0F2823, 0.92f), C(0x6FE0C0));
                    if (key == "slow")
                    {
                        b.Seg(6f, -7f, -2f, 0f, 2.2f, C(0xA8FFE6));
                        b.Seg(-2f, 0f, 6f, 7f, 2.2f, C(0xA8FFE6));
                        b.Seg(0f, -7f, -8f, 0f, 2.2f, C(0xA8FFE6));
                        b.Seg(-8f, 0f, 0f, 7f, 2.2f, C(0xA8FFE6));
                    }
                    else
                    {
                        b.Ring(-4f, 0f, 5f, 2.2f, C(0xA8FFE6));
                        b.Ring(4f, 0f, 5f, 2.2f, C(0xA8FFE6));
                    }
                    break;
                case "fear":
                    Disc(b, C(0x320A28, 0.92f), C(0xFF6AD5));
                    b.RectFill(-1.5f, -9f, 3f, 10f, C(0xFFB3EC));
                    b.RectFill(-1.5f, 4f, 3f, 3f, C(0xFFB3EC));
                    break;
                case "levitate":
                    Disc(b, C(0x141E37, 0.92f), C(0x8FB8FF));
                    b.Seg(0f, 9f, 0f, -8f, 2.2f, C(0xCFE0FF));
                    b.Seg(-6f, -2f, 0f, -9f, 2.2f, C(0xCFE0FF));
                    b.Seg(0f, -9f, 6f, -2f, 2.2f, C(0xCFE0FF));
                    break;
                case "taunt":
                    Disc(b, C(0x371E0A, 0.92f), C(0xFFB347));
                    b.PolyFill(new[] { new Vector2(0f, -10f), new Vector2(9f, 8f), new Vector2(-9f, 8f) },
                        C(0xFFD08A));
                    break;
                case "burn":
                case "neural":
                case "necrosis":
                {
                    var col = key == "burn" ? C(0xFF7B3A) : key == "neural" ? C(0xFF5AD0) : C(0x9DFF6A);
                    Disc(b, C(0x1E1414, 0.92f), col);
                    // 火焰（JS 的两段二次曲线按多边形近似）
                    b.PolyFill(new[]
                    {
                        new Vector2(0f, -11f), new Vector2(4f, -6f), new Vector2(10f, 0f), new Vector2(7f, 5f),
                        new Vector2(5f, 8f), new Vector2(0f, 12f), new Vector2(-5f, 8f), new Vector2(-10f, 0f),
                        new Vector2(-4f, -6f),
                    }, col);
                    break;
                }
                case "blocked":
                    b.PolyFill(new[]
                    {
                        new Vector2(-12f, -9f), new Vector2(-4f, -9f), new Vector2(5f, 0f),
                        new Vector2(-4f, 9f), new Vector2(-12f, 9f), new Vector2(-3f, 0f),
                    }, C(0xFF9C33));
                    break;
                case "skill":
                    Disc(b, C(0x3C2805, 0.92f), C(0xFFE066));
                    b.Star(0f, 0f, 10f, 4.5f, C(0xFFE066));
                    break;
                case "doll":
                    Disc(b, C(0x281937, 0.92f), C(0xD8B0FF));
                    b.Seg(-6f, -12f, -6f, -1f, 1.2f, C(0xF0DCFF));
                    b.Seg(6f, -12f, 6f, -1f, 1.2f, C(0xF0DCFF));
                    b.FillCircle(0f, -5f, 3.2f, C(0xF0DCFF));
                    b.PolyFill(new[]
                    {
                        new Vector2(-6f, -1f), new Vector2(6f, -1f), new Vector2(3f, 5f), new Vector2(5f, 11f),
                        new Vector2(1.5f, 11f), new Vector2(0f, 6f), new Vector2(-1.5f, 11f), new Vector2(-5f, 11f),
                        new Vector2(-3f, 5f),
                    }, C(0xF0DCFF));
                    break;
                case "healFree":
                    Disc(b, C(0x0F2814, 0.92f), C(0x7EE08A));
                    b.RectFill(-2.5f, -9f, 5f, 18f, C(0x9DFFA8));
                    b.RectFill(-9f, -2.5f, 18f, 5f, C(0x9DFFA8));
                    b.Seg(-10f, 10f, 10f, -10f, 3f, C(0xFF5A5A));
                    break;
                default:
                    Disc(b, C(0x1E1E1E, 0.9f), C(0xCCCCCC));
                    break;
            }
        }

        /// <summary>64×64 的绘制缓冲（坐标 = JS 画布坐标：中心原点、y 向下；2× 超采样求覆盖）。</summary>
        sealed class Buf
        {
            public const int N = 64;
            const float SCALE = N / 32f;
            public readonly Color[] px = new Color[N * N];

            public Buf()
            {
                for (int i = 0; i < px.Length; i++) px[i] = new Color(0f, 0f, 0f, 0f);
            }

            public void Paint(Func<float, float, bool> inside, Color c)
            {
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        int hits = 0;
                        for (int sy = 0; sy < 2; sy++)
                            for (int sx = 0; sx < 2; sx++)
                            {
                                float jx = (x + 0.25f + sx * 0.5f - N * 0.5f) / SCALE;
                                float jy = -(y + 0.25f + sy * 0.5f - N * 0.5f) / SCALE;
                                if (inside(jx, jy)) hits++;
                            }
                        if (hits == 0) continue;
                        float a = c.a * hits * 0.25f;
                        int i = y * N + x;
                        px[i] = Color.Lerp(px[i], new Color(c.r, c.g, c.b, a), a);
                    }
            }

            public void FillCircle(float cx, float cy, float r, Color c)
                => Paint((x, y) =>
                {
                    float dx = x - cx, dy = y - cy;
                    return dx * dx + dy * dy <= r * r;
                }, c);

            public void Ring(float cx, float cy, float r, float w, Color c)
                => Paint((x, y) =>
                {
                    float dx = x - cx, dy = y - cy;
                    return Math.Abs(Mathf.Sqrt(dx * dx + dy * dy) - r) <= w * 0.5f;
                }, c);

            public void EllipseRing(float cx, float cy, float rx, float ry, float w, Color c)
                => Paint((x, y) =>
                {
                    float nx = (x - cx) / rx, ny = (y - cy) / ry;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    return Math.Abs(d - 1f) <= w * 0.5f / Mathf.Min(rx, ry);
                }, c);

            public void RectFill(float x, float y, float w, float h, Color c)
                => Paint((px0, py0) => px0 >= x && px0 <= x + w && py0 >= y && py0 <= y + h, c);

            public void RectOutline(float x, float y, float w, float h, float lw, Color c)
                => Paint((px0, py0) =>
                {
                    bool inOuter = px0 >= x - lw * 0.5f && px0 <= x + w + lw * 0.5f
                        && py0 >= y - lw * 0.5f && py0 <= y + h + lw * 0.5f;
                    bool inInner = px0 > x + lw * 0.5f && px0 < x + w - lw * 0.5f
                        && py0 > y + lw * 0.5f && py0 < y + h - lw * 0.5f;
                    return inOuter && !inInner;
                }, c);

            public void Seg(float x0, float y0, float x1, float y1, float w, Color c)
            {
                float dx = x1 - x0, dy = y1 - y0;
                float len2 = dx * dx + dy * dy;
                if (len2 <= 1e-6f) { FillCircle(x0, y0, w * 0.5f, c); return; }
                float hw = w * 0.5f;
                Paint((x, y) =>
                {
                    float t = ((x - x0) * dx + (y - y0) * dy) / len2;
                    t = t < 0f ? 0f : t > 1f ? 1f : t;
                    float px0 = x - (x0 + dx * t), py0 = y - (y0 + dy * t);
                    return px0 * px0 + py0 * py0 <= hw * hw;
                }, c);
            }

            public void PolyFill(Vector2[] poly, Color c)
                => Paint((x, y) =>
                {
                    bool inside = false;
                    for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                    {
                        if (((poly[i].y > y) != (poly[j].y > y))
                            && (x < (poly[j].x - poly[i].x) * (y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x))
                            inside = !inside;
                    }
                    return inside;
                }, c);

            public void Star(float cx, float cy, float R, float r, Color c)
            {
                var pts = new Vector2[10];
                for (int k = 0; k < 10; k++)
                {
                    float a = -Mathf.PI / 2f + k * Mathf.PI / 5f;
                    float rad = (k % 2) == 0 ? R : r;
                    pts[k] = new Vector2(cx + Mathf.Cos(a) * rad, cy + Mathf.Sin(a) * rad);
                }
                PolyFill(pts, c);
            }

            public Texture2D ToTexture()
            {
                var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
                var data = new Color32[px.Length];
                for (int i = 0; i < px.Length; i++) data[i] = px[i];
                tex.SetPixels32(data);
                tex.Apply();
                return tex;
            }
        }
    }
}
