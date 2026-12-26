// Stronghold.Sim / Render/VfxRng.cs
//
// 逐行移植自 public/js/render/vfx/rng.js：官方战斗特效的随机数（纯客户端表现，不是 sim 的 RNG）。
// 每个粒子系统一个 mulberry32 种子发生器（dev viewer / 测试可逐位复现），以及按「粒子种子 + 字段 id」
// 派生的每粒子随机数（Unity 里一个粒子每个字段存一个随机数，这里用 hash 现算）。
using System;

namespace Stronghold.Sim
{
    /// <summary>种子发生器：Next() → [0, 1)。</summary>
    public sealed class VfxRng
    {
        uint _s;

        public VfxRng(uint seed = 1) { _s = seed != 0 ? seed : 0x9e3779b9u; }

        /// <summary>重设种子（0 回落 0x9e3779b9，与构造函数一致）。</summary>
        public void ResetSeed(uint seed) { _s = seed != 0 ? seed : 0x9e3779b9u; }

        /// <summary>mulberry32（与 JS 的 Math.imul 链逐位一致）。</summary>
        public double Next()
        {
            _s = unchecked(_s + 0x6d2b79f5u);
            uint t = _s;
            t = unchecked((t ^ (t >> 15)) * (t | 1u));
            t = unchecked(t ^ (t + unchecked((t ^ (t >> 7)) * (t | 61u))));
            return (double)(t ^ (t >> 14)) / 4294967296.0;
        }

        /// <summary>给新粒子的 32 位种子。</summary>
        public uint Seed() => unchecked((uint)(Next() * 4294967296.0));

        public double Range(double a, double b) => a + (b - a) * Next();
    }

    /// <summary>每粒子的字段随机数（hashRand）与字段 id 表（RF）。</summary>
    public static class VfxRand
    {
        /// <summary>粒子种子 s 的第 f 个字段随机数：[0, 1)。</summary>
        public static double HashRand(uint s, int f)
        {
            uint h = unchecked((s ^ (unchecked((uint)(f + 1)) * 0x9e3779b1u)) * 0x85ebca6bu);
            h ^= h >> 13;
            h = unchecked(h * 0xc2b2ae35u);
            h ^= h >> 16;
            return (double)h / 4294967296.0;
        }

        /// <summary>字段 id（每个保留随机数的粒子属性一个）。</summary>
        public static class RF
        {
            public const int LIFETIME = 0, SPEED = 1, SIZE = 2, SIZE_Y = 3, SIZE_Z = 4, ROT = 5, ROT_X = 6, ROT_Y = 7,
                COLOR = 8, GRAVITY = 9, SIZE_OL = 10, ROT_OL = 11, COLOR_OL = 12, VEL_X = 13, VEL_Y = 14, VEL_Z = 15,
                ORB_X = 16, ORB_Y = 17, ORB_Z = 18, RADIAL = 19, SPEED_MOD = 20, LIMIT = 21, DRAG = 22, FORCE_X = 23,
                FORCE_Y = 24, FORCE_Z = 25, FRAME = 26, START_FRAME = 27, ROW = 28, FLIP_U = 29, FLIP_V = 30,
                FLIP_X = 31, FLIP_Y = 32, FLIP_Z = 33, ROT_DIR = 34, NOISE = 35, TRAIL = 36, TRAIL_LIFE = 37,
                CUSTOM = 38, MESH = 39, INHERIT = 40, ROT_OL_X = 41, ROT_OL_Y = 42, SIZE_OL_Y = 43, SIZE_OL_Z = 44,
                COLOR_SPEED = 45, SIZE_SPEED = 46, ROT_SPEED = 47, LIFE_SPEED = 48, SUB = 49, TRAIL_W = 50,
                TRAIL_C = 51, OFFSET_X = 52;
        }
    }
}
