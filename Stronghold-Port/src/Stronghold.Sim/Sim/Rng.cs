// Stronghold.Sim / Rng.cs
//
// 逐行移植自原工程 server/sim/rng.js（mulberry32）。仿真的**唯一**随机源。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>createRng 的返回值：调用即取 [0,1) 的下一个数，附带同名的辅助方法。</summary>
    public sealed class Rng
    {
        uint _s;

        Rng(uint s) { _s = s; }

        public static Rng Create(double seed = 1)
        {
            uint s = unchecked((uint)(long)seed);
            if (s == 0) s = 0x9e3779b9;
            return new Rng(s);
        }

        static Rng FromState(uint s) => new Rng(s);

        /// <summary>下一个 [0,1) 浮点数。</summary>
        public double Next()
        {
            unchecked
            {
                _s = _s + 0x6d2b79f5u;
                uint t = _s;
                t = (uint)((t ^ (t >> 15)) * (t | 1u));
                t ^= t + (uint)((t ^ (t >> 7)) * (t | 61u));
                return ((t ^ (t >> 14))) / 4294967296.0;
            }
        }

        /// <summary>整数 [0, n)。</summary>
        public int Int(double n) => (int)Math.Floor(Next() * Math.Max(0, n));

        /// <summary>浮点 [a, b)。</summary>
        public double Range(double a, double b) => a + Next() * (b - a);

        /// <summary>以概率 p 为真。</summary>
        public bool Chance(double p) => Next() < p;

        /// <summary>随机取一个元素（空数组返回 default）。</summary>
        public T Pick<T>(IReadOnlyList<T> arr) => arr != null && arr.Count > 0 ? arr[(int)Math.Floor(Next() * arr.Count)] : default;

        /// <summary>原地 Fisher–Yates，返回同一数组。</summary>
        public List<T> Shuffle<T>(List<T> arr)
        {
            if (arr == null) return null;
            for (int i = arr.Count - 1; i > 0; i--)
            {
                int j = (int)Math.Floor(Next() * (i + 1));
                var tmp = arr[i]; arr[i] = arr[j]; arr[j] = tmp;
            }
            return arr;
        }

        /// <summary>按权重取（weightFn 的负值按 0 算；总权重 0 返回 default）。</summary>
        public T Weighted<T>(IReadOnlyList<T> arr, Func<T, double> weightFn)
        {
            if (arr == null || arr.Count == 0) return default;
            double total = 0;
            foreach (var x in arr) total += Math.Max(0, weightFn(x));
            if (total <= 0) return default;
            double r = Next() * total;
            foreach (var x in arr) { r -= Math.Max(0, weightFn(x)); if (r < 0) return x; }
            return arr[arr.Count - 1];
        }

        /// <summary>当前内部状态（调试 / 哈希用）。</summary>
        public uint State() => _s;

        /// <summary>同一位置的独立流（含状态 0）。</summary>
        public Rng Clone() => FromState(_s);

        /// <summary>
        /// 子种子派生（原 rng.js 的 deriveSeed）：seed XOR 常量后逐字符混入 salt。
        /// salt 用 string 的 UTF-16 charCode，与原实现的 String(salt) 一致（调用方负责把数字转成同样的文本）。
        /// </summary>
        public static uint DeriveSeed(double seed, string salt)
        {
            unchecked
            {
                uint h = ((uint)(long)seed) ^ 0x85ebca6bu;
                string str = salt ?? "undefined";
                for (int i = 0; i < str.Length; i++)
                {
                    h = (uint)((h ^ str[i]) * 0x9e3779b1u);
                    h ^= h >> 13;
                }
                return h;
            }
        }
    }
}
