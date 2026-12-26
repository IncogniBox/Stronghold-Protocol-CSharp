// unity/Port/Assets/Port/Runtime/PortDmgText.cs
//
// 伤害数字的字体层（render/fx/numbers.js 的 `PIXI.BitmapText`）：JS 用 `BitmapFont.from` 把
// `DMG_STYLE` 的 fill 渐变 / 7px 描边 / 2px 阴影直接烘进位图字形，再按 24px 字号居中排一行。
// 这里用工程里导入的 Bender 字体（Resources/fonts/bender-regular）做等价的事：
//   * 顶点色按字形上下做 fill 渐变（fill[0] → fill[1]）；
//   * 8 向偏移的深色副本当作描边（`strokeThickness` 7px 的一半为半径）；
//   * 再压一层右下 (2,2)px 的黑色 0.45 阴影。
// 尺寸口径与 `FxNumbers` 的行盒一致：光栅 44px → JS 24px 字号（×24/44），行高 `24 × 0.95`。
using System;
using System.Collections.Generic;
using Stronghold.Sim;
using Stronghold.Sim.Render;
using UnityEngine;

namespace Stronghold.Port
{
    public sealed class PortDmgText
    {
        public const int FONT_SIZE = 44;
        const double LINE_EM = 24 * 0.95;
        const double STROKE_THICKNESS = 7;
        const float SHADOW_DISTANCE = 2;
        const float SHADOW_ALPHA = 0.45f;
        /// <summary>描边副本的 8 个方向（x, y 成对；单位半径，y 向上）。</summary>
        static readonly float[] DIRS = { -1, 0, 1, 0, 0, -1, 0, 1, -1, -1, -1, 1, 1, -1, 1, 1 };

        static Font _font;

        /// <summary>`Resources.Load` 的 Bender 字体（没有字体资源时为 null，调用方回退到 3×5 字形）。</summary>
        public static Font Font { get { EnsureFont(); return _font; } }

        public static void EnsureFont()
        {
            if (_font != null) return;
            _font = Resources.Load<Font>("fonts/bender-regular");
            // 一次把用到的字符全部请求进图集，避免播放中重建贴图导致已建网格的 UV 失效
            if (_font != null) _font.RequestCharactersInTexture("0123456789+-×!MISS", FONT_SIZE, FontStyle.Normal);
        }

        public static void Reset()
        {
            _font = null;
        }

        readonly GameObject _root;
        readonly Mesh _fill, _stroke, _shadow;
        readonly MeshFilter _fillMf, _strokeMf, _shadowMf;
        readonly MeshRenderer _fillR, _strokeR, _shadowR;

        /// <summary>最近一次 `Apply` 画出的字形数 / 描边副本数（冒烟断言用）。</summary>
        public int Glyphs { get; private set; }
        public int StrokeCopies { get; private set; }
        public bool Visible => _root != null && _root.activeSelf;

        public PortDmgText(Transform parent, string name)
        {
            _root = new GameObject(name);
            _root.transform.SetParent(parent, false);
            _fill = new Mesh { name = name + "_fill" };
            _stroke = new Mesh { name = name + "_stroke" };
            _shadow = new Mesh { name = name + "_shadow" };
            _fillMf = Child("fill", _fill, out _fillR);
            _strokeMf = Child("stroke", _stroke, out _strokeR);
            _shadowMf = Child("shadow", _shadow, out _shadowR);
            _root.SetActive(false);
        }

        MeshFilter Child(string n, Mesh mesh, out MeshRenderer mr)
        {
            var go = new GameObject(n);
            go.transform.SetParent(_root.transform, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            mr = go.AddComponent<MeshRenderer>();
            var font = Font;
            mr.sharedMaterial = font != null ? font.material : null;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mf;
        }

        public void SetActive(bool on)
        {
            if (_root != null && _root.activeSelf != on) _root.SetActive(on);
        }

        public void Destroy()
        {
            if (_root != null) UnityEngine.Object.DestroyImmediate(_root);
            if (_fill != null) UnityEngine.Object.DestroyImmediate(_fill);
            if (_stroke != null) UnityEngine.Object.DestroyImmediate(_stroke);
            if (_shadow != null) UnityEngine.Object.DestroyImmediate(_shadow);
        }

        /// <summary>
        /// 排一行字：`hPx` 是行盒高度（em = hPx / 0.95），`s` 是每格多少像素；
        /// `pos` / `rot` 是 billboard 的世界位置与朝向，`order` 是填充层的 sortingOrder。
        /// `style` 取 `FxNumbers` 的样式键（miss 用 phys 的字体与配色，与 JS 一致）。
        /// `tint` 是 PIXI `BitmapText.tint` 的语义：整条字形（填充 / 描边 / 阴影）一起乘色；
        /// `anchorX` 0 = 左端对齐（弹出的标签）、0.5 = 居中（伤害数字）。
        /// </summary>
        public void Apply(string text, string style, double hPx, double s, Vector3 pos, Quaternion rot, int order,
            float alpha = 1f, Color? tint = null, float anchorX = 0.5f)
        {
            EnsureFont();
            if (_font == null || string.IsNullOrEmpty(text) || !(s > 1e-6) || hPx < 1 || alpha <= 0.004f)
            {
                SetActive(false);
                return;
            }
            var st = Lookup(style);
            _root.transform.SetPositionAndRotation(pos, rot);
            _root.transform.localScale = new Vector3((float)(1.0 / s), (float)(1.0 / s), 1f);
            _fillR.sortingOrder = order;
            _strokeR.sortingOrder = order - 1;
            _shadowR.sortingOrder = order - 2;

            // 44px 光栅 → 24px 字号，再换算到这次的行盒（24 × 0.95 = 22.8）
            float k = (float)((24.0 / FONT_SIZE) * (hPx / LINE_EM));
            float strokeR = (float)(STROKE_THICKNESS * 0.5 * k);
            float shX = SHADOW_DISTANCE * k, shY = -SHADOW_DISTANCE * k;   // PIXI 的 y 向下，这里向下即 −y

            var fillV = new List<Vector3>();
            var fillUv = new List<Vector2>();
            var fillC = new List<Color>();
            var fillI = new List<int>();
            var strokeV = new List<Vector3>();
            var strokeC = new List<Color>();
            var strokeI = new List<int>();
            var shadowV = new List<Vector3>();
            var shadowC = new List<Color>();
            var shadowI = new List<int>();

            float pen = 0f;
            int glyphs = 0;
            var infos = new List<CharacterInfo>(text.Length);
            foreach (var ch in text)
            {
                if (!_font.GetCharacterInfo(ch, out var ci, FONT_SIZE, FontStyle.Normal))
                {
                    infos.Add(default);
                    continue;
                }
                infos.Add(ci);
            }
            float total = 0f;
            foreach (var ci in infos) total += ci.advance;
            float left = -total * k * anchorX;
            Color top = st.top, bottom = st.bottom;
            var tintRgb = tint ?? Color.white;
            tintRgb = new Color(tintRgb.r, tintRgb.g, tintRgb.b, 1f);
            top *= tintRgb; bottom *= tintRgb;
            top.a *= alpha; bottom.a *= alpha;
            var strokeCol = st.stroke * tintRgb; strokeCol.a *= alpha;
            // 阴影是黑色：BitmapText 的 tint 乘上去仍是黑，只有透明度
            var shadowCol = new Color(0f, 0f, 0f, SHADOW_ALPHA * alpha);

            for (int i = 0; i < text.Length; i++)
            {
                var ci = infos[i];
                if (ci.advance <= 0f && ci.glyphWidth <= 0f) { pen += ci.advance; continue; }
                float w = ci.glyphWidth * k, h = ci.glyphHeight * k;
                float x0 = left + pen * k + (ci.advance * k - w) * 0.5f;
                float x1 = x0 + w, y0 = -h * 0.5f, y1 = +h * 0.5f;
                int b = fillV.Count;
                fillV.Add(new Vector3(x0, y0, 0f)); fillV.Add(new Vector3(x1, y0, 0f));
                fillV.Add(new Vector3(x1, y1, 0f)); fillV.Add(new Vector3(x0, y1, 0f));
                fillUv.Add(ci.uvBottomLeft); fillUv.Add(ci.uvBottomRight);
                fillUv.Add(ci.uvTopRight); fillUv.Add(ci.uvTopLeft);
                fillC.Add(bottom); fillC.Add(bottom); fillC.Add(top); fillC.Add(top);
                fillI.Add(b + 0); fillI.Add(b + 1); fillI.Add(b + 2);
                fillI.Add(b + 0); fillI.Add(b + 2); fillI.Add(b + 3);

                // 描边：8 向副本（与 PIXI 的居中描边同半径）
                for (int d = 0; d < 8; d++)
                {
                    float ox = DIRS[d * 2] * strokeR, oy = DIRS[d * 2 + 1] * strokeR;
                    int sb = strokeV.Count;
                    strokeV.Add(new Vector3(x0 + ox, y0 + oy, 0f)); strokeV.Add(new Vector3(x1 + ox, y0 + oy, 0f));
                    strokeV.Add(new Vector3(x1 + ox, y1 + oy, 0f)); strokeV.Add(new Vector3(x0 + ox, y1 + oy, 0f));
                    for (int c = 0; c < 4; c++) strokeC.Add(strokeCol);
                    strokeI.Add(sb + 0); strokeI.Add(sb + 1); strokeI.Add(sb + 2);
                    strokeI.Add(sb + 0); strokeI.Add(sb + 2); strokeI.Add(sb + 3);
                }
                int hb = shadowV.Count;
                shadowV.Add(new Vector3(x0 + shX, y0 + shY, 0f)); shadowV.Add(new Vector3(x1 + shX, y0 + shY, 0f));
                shadowV.Add(new Vector3(x1 + shX, y1 + shY, 0f)); shadowV.Add(new Vector3(x0 + shX, y1 + shY, 0f));
                for (int c = 0; c < 4; c++) shadowC.Add(shadowCol);
                shadowI.Add(hb + 0); shadowI.Add(hb + 1); shadowI.Add(hb + 2);
                shadowI.Add(hb + 0); shadowI.Add(hb + 2); shadowI.Add(hb + 3);

                pen += ci.advance;
                glyphs++;
            }
            Glyphs = glyphs;
            StrokeCopies = glyphs * 8;
            if (glyphs == 0)
            {
                SetActive(false);
                return;
            }
            SetMesh(_fill, _fillMf, fillV, fillUv, fillC, fillI, true);
            SetMesh(_stroke, _strokeMf, strokeV, null, strokeC, strokeI, false);
            SetMesh(_shadow, _shadowMf, shadowV, null, shadowC, shadowI, false);
            SetActive(true);
        }

        static void SetMesh(Mesh mesh, MeshFilter mf, List<Vector3> v, List<Vector2> uv, List<Color> c, List<int> i,
            bool withUv)
        {
            mesh.Clear();
            mesh.SetVertices(v);
            if (withUv && uv != null) mesh.SetUVs(0, uv);
            mesh.SetColors(c);
            mesh.SetTriangles(i, 0);
            mesh.RecalculateBounds();
            mf.sharedMesh = mesh;
        }

        struct Look
        {
            public Color top, bottom, stroke;
        }

        static Look Lookup(string style)
        {
            if (string.IsNullOrEmpty(style) || !Style.DMG_STYLE.TryGetValue(style, out var st))
                Style.DMG_STYLE.TryGetValue("phys", out st);
            if (st == null) return new Look { top = Color.white, bottom = Color.white, stroke = Color.black };
            var fill = st.fill ?? new List<object>();
            var top = fill.Count > 0 ? Hex(fill[0] as string, Color.white) : Color.white;
            var bottom = fill.Count > 1 ? Hex(fill[1] as string, top) : top;
            return new Look { top = top, bottom = bottom, stroke = Hex(st.stroke, Color.black) };
        }

        static Color Hex(string s, Color dflt)
        {
            if (string.IsNullOrEmpty(s) || s[0] != '#' || (s.Length != 7 && s.Length != 4)) return dflt;
            int r, g, b;
            if (s.Length == 7)
            {
                if (!int.TryParse(s.Substring(1, 2), System.Globalization.NumberStyles.HexNumber, null, out r))
                    return dflt;
                if (!int.TryParse(s.Substring(3, 2), System.Globalization.NumberStyles.HexNumber, null, out g))
                    return dflt;
                if (!int.TryParse(s.Substring(5, 2), System.Globalization.NumberStyles.HexNumber, null, out b))
                    return dflt;
            }
            else
            {
                if (!int.TryParse(s.Substring(1, 1), System.Globalization.NumberStyles.HexNumber, null, out r))
                    return dflt;
                if (!int.TryParse(s.Substring(2, 1), System.Globalization.NumberStyles.HexNumber, null, out g))
                    return dflt;
                if (!int.TryParse(s.Substring(3, 1), System.Globalization.NumberStyles.HexNumber, null, out b))
                    return dflt;
                r *= 17; g *= 17; b *= 17;
            }
            return new Color(r / 255f, g / 255f, b / 255f, 1f);
        }
    }
}
