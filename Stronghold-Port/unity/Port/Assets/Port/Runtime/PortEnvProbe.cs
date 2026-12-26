using System;
using UnityEngine;

namespace Stronghold.Port
{
    /// <summary>
    /// `materials.js environmentMap` 的 PMREM：256×128 的解析 equirect（垂直渐变 + 头顶 6 块灯板）预过滤成
    /// mip 链环境贴图。JS 用 `PMREMGenerator.fromEquirectangular` 得到预过滤纹理，作为 `scene.environment`
    /// （`environmentIntensity = LIGHTING.env = 1`）：`roughness` 越高，采样到的 mip 越糊。
    ///
    /// 这里在 CPU 上按同一口径生成：第 0 级是原图，第 m 级用 GGX 重要性采样（Hammersley，确定性）预过滤，
    /// 粗糙度 = m / (级数 − 1)，着色器按粗糙度取 lod。存储用 sRGB 编码的 RGBA32（工程是 Gamma 空间，
    /// 着色器里与其它贴图一样 `pow(2.2)` 线性化）。
    /// </summary>
    public static class PortEnvProbe
    {
        public const int Width = 256;
        public const int Height = 128;
        /// <summary>256×128 → 1×1 共 9 级（`PMREMGenerator` 的 mip 链口径）。</summary>
        public const int LevelCount = 9;
        /// <summary>每个 texel 的 GGX 重要性采样数（固定集合 ⇒ 结果确定）。</summary>
        const int Samples = 64;

        static Texture2D _tex;
        static Texture2D _irr;

        /// <summary>irradiance 探针（余弦加权的平均环境色，`getIBLIrradiance` 的 `textureCubeUV(..., 1.0)`）。</summary>
        public const int IrrWidth = 32;
        public const int IrrHeight = 16;

        /// <summary>预过滤的环境贴图（首次访问时构建，进程内复用）。</summary>
        public static Texture2D Texture
        {
            get
            {
                if (_tex == null) _tex = Build();
                return _tex;
            }
        }

        /// <summary>环境漫射用的 irradiance 探针（32×16，单级，方向相关：天顶比天底亮）。</summary>
        public static Texture2D Irradiance
        {
            get
            {
                if (_irr == null) _irr = BuildIrradiance();
                return _irr;
            }
        }

        /// <summary>canvas 渐变的 stop（`createLinearGradient(0,0,0,H)`，颜色是 sRGB）。</summary>
        static readonly float[] StopV = { 0f, 0.32f, 0.5f, 0.56f, 1f };
        static readonly Vector3[] StopC =
        {
            new Vector3(0.8745f, 0.9059f, 0.9373f),   // #dfe7ef
            new Vector3(0.7255f, 0.7647f, 0.8000f),   // #b9c3cc
            new Vector3(0.4275f, 0.4588f, 0.4902f),   // #6d757d
            new Vector3(0.1490f, 0.1686f, 0.1882f),   // #262b30
            new Vector3(0.0471f, 0.0549f, 0.0627f),   // #0c0e10
        };

        /// <summary>
        /// equirect 的线性颜色。`u` 是方位（0…1，与 JS `atan2(x, z)` 同一约定无关，只决定灯板的方位），
        /// `v` 是仰角（0 = 天顶，1 = 天底）。灯板：`fillRect(8 + i·42, 14 + (i%2)·8, 26, 7)`、`rgba(255,255,255,0.85)`。
        /// </summary>
        public static Vector3 Sample(float u, float v)
        {
            v = Mathf.Clamp01(v);
            Vector3 c;
            if (v <= StopV[1])
                c = Vector3.Lerp(StopC[0], StopC[1], v / StopV[1]);
            else if (v <= StopV[2])
                c = Vector3.Lerp(StopC[1], StopC[2], (v - StopV[1]) / (StopV[2] - StopV[1]));
            else if (v <= StopV[3])
                c = Vector3.Lerp(StopC[2], StopC[3], (v - StopV[2]) / (StopV[3] - StopV[2]));
            else
                c = Vector3.Lerp(StopC[3], StopC[4], (v - StopV[3]) / (StopV[4] - StopV[3]));

            float x = u * Width;
            float y = v * Height;
            for (int i = 0; i < 6; i++)
            {
                float x0 = 8f + i * 42f;
                float y0 = 14f + (i % 2) * 8f;
                if (x >= x0 && x < x0 + 26f && y >= y0 && y < y0 + 7f)
                    c = Vector3.Lerp(c, Vector3.one, 0.85f);
            }
            return Linear(c);
        }

        /// <summary>仰角 / 方位 → 单位方向（y 向上）。</summary>
        public static Vector3 Direction(float u, float v)
        {
            float theta = Mathf.Clamp01(v) * Mathf.PI;
            float phi = (u - 0.5f) * 2f * Mathf.PI;
            float s = Mathf.Sin(theta);
            return new Vector3(s * Mathf.Sin(phi), Mathf.Cos(theta), s * Mathf.Cos(phi));
        }

        /// <summary>单位方向 → equirect 的 (`u`, `v`)：v = acos(y)/π，u = atan2(x, z)/2π + 0.5。</summary>
        public static void UvOf(Vector3 d, out float u, out float v)
        {
            v = Mathf.Acos(Mathf.Clamp(d.y, -1f, 1f)) * (1f / Mathf.PI);
            u = Mathf.Atan2(d.x, d.z) * (1f / (2f * Mathf.PI)) + 0.5f;
            u -= Mathf.Floor(u);
        }

        static Vector3 Linear(Vector3 srgb)
        {
            return new Vector3(Mathf.Pow(Mathf.Clamp01(srgb.x), 2.2f),
                Mathf.Pow(Mathf.Clamp01(srgb.y), 2.2f),
                Mathf.Pow(Mathf.Clamp01(srgb.z), 2.2f));
        }

        /// <summary>构建预过滤的 mip 链贴图（第 0 级原图，其余 GGX 预过滤）。</summary>
        public static Texture2D Build()
        {
            var tex = new Texture2D(Width, Height, TextureFormat.RGBA32, true, false);
            tex.name = "PortEnvProbe";
            tex.wrapModeU = TextureWrapMode.Repeat;
            tex.wrapModeV = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 1;
            for (int m = 0; m < LevelCount; m++)
            {
                int w = Mathf.Max(1, Width >> m);
                int h = Mathf.Max(1, Height >> m);
                float rough = m / (float)(LevelCount - 1);
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                {
                    // 贴图行 y = 0 是底部 ⇒ 仰角 v = 1 − (y + 0.5)/h（v = 0 在天顶）
                    float v = 1f - (y + 0.5f) / h;
                    for (int x = 0; x < w; x++)
                    {
                        float u = (x + 0.5f) / w;
                        Vector3 lin = m == 0 ? Sample(u, v) : Prefilter(Direction(u, v), rough);
                        px[y * w + x] = Encode(lin);
                    }
                }
                tex.SetPixels32(px, m);
            }
            tex.Apply(false);
            return tex;
        }

        /// <summary>irradiance 探针：每 texel 用余弦加权的方向平均环境色（单级）。</summary>
        public static Texture2D BuildIrradiance()
        {
            var tex = new Texture2D(IrrWidth, IrrHeight, TextureFormat.RGBA32, false, false);
            tex.name = "PortEnvIrradiance";
            tex.wrapModeU = TextureWrapMode.Repeat;
            tex.wrapModeV = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color32[IrrWidth * IrrHeight];
            for (int y = 0; y < IrrHeight; y++)
            {
                float v = 1f - (y + 0.5f) / IrrHeight;   // 行 0 在底部 ⇒ 顶行 = 天顶
                for (int x = 0; x < IrrWidth; x++)
                {
                    float u = (x + 0.5f) / IrrWidth;
                    px[y * IrrWidth + x] = Encode(IrradianceOf(Direction(u, v)));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false);
            return tex;
        }

        /// <summary>
        /// 余弦加权的半球平均（等于 irradiance/π，断在 three 的 `getIBLIrradiance` 那一步）：
        /// 用均匀的分层采样对 cos 分布直接取方向，权重恒 1。
        /// </summary>
        public static Vector3 IrradianceOf(Vector3 n)
        {
            Vector3 up = Mathf.Abs(n.y) < 0.999f ? Vector3.up : Vector3.forward;
            Vector3 t = Vector3.Normalize(Vector3.Cross(up, n));
            Vector3 b = Vector3.Cross(n, t);
            Vector3 acc = Vector3.zero;
            for (int i = 0; i < Samples; i++)
            {
                float xi1 = (i + 0.5f) / Samples;
                float xi2 = RadicalInverse(i);
                float r = Mathf.Sqrt(xi1);
                float phi = 2f * Mathf.PI * xi2;
                Vector3 d = t * (r * Mathf.Cos(phi)) + b * (r * Mathf.Sin(phi))
                    + n * Mathf.Sqrt(Mathf.Max(0f, 1f - xi1));
                UvOf(d, out float u, out float v);
                acc += Sample(u, v);
            }
            return acc / Samples;
        }

        static Color32 Encode(Vector3 lin)
        {
            return new Color32(Srgb(lin.x), Srgb(lin.y), Srgb(lin.z), 255);
        }

        static byte Srgb(float lin)
        {
            float s = Mathf.Pow(Mathf.Clamp01(lin), 1f / 2.2f) * 255f;
            return (byte)Mathf.Clamp(Mathf.RoundToInt(s), 0, 255);
        }

        /// <summary>
        /// split-sum 的辐射项：绕 `n` 用 GGX 分布采样可见法线，`L = reflect(N, H)`，
        /// 按 `N·L` 加权平均环境色（三个 `PMREMGenerator` 的预过滤口径）。
        /// </summary>
        public static Vector3 Prefilter(Vector3 n, float rough)
        {
            if (rough <= 1e-4f)
            {
                UvOf(n, out var u0, out var v0);
                return Sample(u0, v0);
            }
            Vector3 up = Mathf.Abs(n.y) < 0.999f ? Vector3.up : Vector3.forward;
            Vector3 t = Vector3.Normalize(Vector3.Cross(up, n));
            Vector3 b = Vector3.Cross(n, t);
            float a = rough * rough;
            float a2 = a * a;
            Vector3 acc = Vector3.zero;
            float wsum = 0f;
            for (int i = 0; i < Samples; i++)
            {
                float xi1 = (i + 0.5f) / Samples;
                float xi2 = RadicalInverse(i);
                float phi = 2f * Mathf.PI * xi1;
                float cosT = Mathf.Sqrt((1f - xi2) / (1f + (a2 - 1f) * xi2));
                float sinT = Mathf.Sqrt(Mathf.Max(0f, 1f - cosT * cosT));
                Vector3 hv = t * (sinT * Mathf.Cos(phi)) + b * (sinT * Mathf.Sin(phi)) + n * cosT;
                float ndh = Vector3.Dot(n, hv);
                Vector3 l = hv * (2f * ndh) - n;
                float ndl = Vector3.Dot(n, l);
                if (ndl <= 0f) continue;
                UvOf(l, out float u, out float v);
                acc += Sample(u, v) * ndl;
                wsum += ndl;
            }
            return wsum > 0f ? acc / wsum : Vector3.zero;
        }

        /// <summary>Van der Corput（基 2）：确定性的分层采样序列。</summary>
        static float RadicalInverse(int i)
        {
            uint bits = (uint)(i + 1);
            bits = (bits << 16) | (bits >> 16);
            bits = ((bits & 0x55555555u) << 1) | ((bits & 0xAAAAAAAAu) >> 1);
            bits = ((bits & 0x33333333u) << 2) | ((bits & 0xCCCCCCCCu) >> 2);
            bits = ((bits & 0x0F0F0F0Fu) << 4) | ((bits & 0xF0F0F0F0u) >> 4);
            bits = ((bits & 0x00FF00FFu) << 8) | ((bits & 0xFF00FF00u) >> 8);
            return bits * 2.3283064365386963e-10f;
        }
    }
}
