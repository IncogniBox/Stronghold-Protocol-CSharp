// Stronghold.Sim / Sha256.cs
//
// 逐行移植自原工程 shared/sha256.js（纯 JS 的 SHA-256；=utf8 把孤立代理项换成 U+FFFD，与 TextEncoder 一致）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class Sha256
    {
        static readonly uint[] K =
        {
            0x428a2f98, 0x71374491, 0xb5c0fbcf, 0xe9b5dba5, 0x3956c25b, 0x59f111f1, 0x923f82a4, 0xab1c5ed5,
            0xd807aa98, 0x12835b01, 0x243185be, 0x550c7dc3, 0x72be5d74, 0x80deb1fe, 0x9bdc06a7, 0xc19bf174,
            0xe49b69c1, 0xefbe4786, 0x0fc19dc6, 0x240ca1cc, 0x2de92c6f, 0x4a7484aa, 0x5cb0a9dc, 0x76f988da,
            0x983e5152, 0xa831c66d, 0xb00327c8, 0xbf597fc7, 0xc6e00bf3, 0xd5a79147, 0x06ca6351, 0x14292967,
            0x27b70a85, 0x2e1b2138, 0x4d2c6dfc, 0x53380d13, 0x650a7354, 0x766a0abb, 0x81c2c92e, 0x92722c85,
            0xa2bfe8a1, 0xa81a664b, 0xc24b8b70, 0xc76c51a3, 0xd192e819, 0xd6990624, 0xf40e3585, 0x106aa070,
            0x19a4c116, 0x1e376c08, 0x2748774c, 0x34b0bcb5, 0x391c0cb3, 0x4ed8aa4a, 0x5b9cca4f, 0x682e6ff3,
            0x748f82ee, 0x78a5636f, 0x84c87814, 0x8cc70208, 0x90befffa, 0xa4506ceb, 0xbef9a3f7, 0xc67178f2,
        };
        static readonly uint[] H0 =
        {
            0x6a09e667, 0xbb67ae85, 0x3c6ef372, 0xa54ff53a, 0x510e527f, 0x9b05688c, 0x1f83d9ab, 0x5be0cd19,
        };
        const string HEX = "0123456789abcdef";

        static string JsString(object v)
        {
            if (v is string s) return s;
            if (v is double d) return GameLogicShared.JsNum(d);
            if (v is bool b) return b ? "true" : "false";
            return v == null ? "null" : v.ToString();
        }

        /// <summary>字符串的 UTF-8 字节（孤立代理项成为 U+FFFD）。</summary>
        public static byte[] Utf8(object text)
        {
            var s = JsString(text);
            var outp = new List<byte>(s.Length * 3);
            for (int i = 0; i < s.Length; i++)
            {
                int c = s[i];
                if (c < 0x80) outp.Add((byte)c);
                else if (c < 0x800)
                {
                    outp.Add((byte)(0xc0 | (c >> 6)));
                    outp.Add((byte)(0x80 | (c & 63)));
                }
                else if (c >= 0xd800 && c <= 0xdfff)
                {
                    int d = i + 1 < s.Length ? s[i + 1] : 0;
                    if (c <= 0xdbff && d >= 0xdc00 && d <= 0xdfff)
                    {
                        int cp = 0x10000 + ((c - 0xd800) << 10) + (d - 0xdc00);
                        i++;
                        outp.Add((byte)(0xf0 | (cp >> 18)));
                        outp.Add((byte)(0x80 | ((cp >> 12) & 63)));
                        outp.Add((byte)(0x80 | ((cp >> 6) & 63)));
                        outp.Add((byte)(0x80 | (cp & 63)));
                    }
                    else
                    {
                        outp.Add(0xef);
                        outp.Add(0xbf);
                        outp.Add(0xbd);
                    }
                }
                else
                {
                    outp.Add((byte)(0xe0 | (c >> 12)));
                    outp.Add((byte)(0x80 | ((c >> 6) & 63)));
                    outp.Add((byte)(0x80 | (c & 63)));
                }
            }
            return outp.ToArray();
        }

        static byte[] BytesOf(object input)
        {
            if (input is string) return Utf8(input);
            if (input is byte[] bytes) return bytes;
            if (input is List<object> nums)
            {
                var arr = new byte[nums.Count];
                for (int i = 0; i < nums.Count; i++) arr[i] = (byte)(int)Json.Num(nums[i], 0);
                return arr;
            }
            throw new ArgumentException("sha256: input must be a string or bytes");
        }

        static void Block(uint[] h, uint[] w, byte[] p, int o)
        {
            for (int i = 0; i < 16; i++)
            {
                int j = o + i * 4;
                w[i] = (uint)((p[j] << 24) | (p[j + 1] << 16) | (p[j + 2] << 8) | p[j + 3]);
            }
            for (int i = 16; i < 64; i++)
            {
                uint x = w[i - 15], y = w[i - 2];
                uint s0 = Rotr(x, 7) ^ Rotr(x, 18) ^ (x >> 3);
                uint s1 = Rotr(y, 17) ^ Rotr(y, 19) ^ (y >> 10);
                unchecked { w[i] = w[i - 16] + s0 + w[i - 7] + s1; }
            }
            uint a = h[0], b = h[1], c = h[2], d = h[3], e = h[4], f = h[5], g = h[6], k = h[7];
            for (int i = 0; i < 64; i++)
            {
                uint S1 = Rotr(e, 6) ^ Rotr(e, 11) ^ Rotr(e, 25);
                uint t1;
                unchecked { t1 = k + S1 + ((e & f) ^ (~e & g)) + K[i] + w[i]; }
                uint S0 = Rotr(a, 2) ^ Rotr(a, 13) ^ Rotr(a, 22);
                uint t2;
                unchecked { t2 = S0 + ((a & b) ^ (a & c) ^ (b & c)); }
                k = g; g = f; f = e;
                unchecked { e = d + t1; }
                d = c; c = b; b = a;
                unchecked { a = t1 + t2; }
            }
            unchecked
            {
                h[0] += a; h[1] += b; h[2] += c; h[3] += d;
                h[4] += e; h[5] += f; h[6] += g; h[7] += k;
            }
        }

        static uint Rotr(uint x, int n) => (x >> n) | (x << (32 - n));

        /// <summary>增量哈希。</summary>
        public sealed class Hasher
        {
            readonly uint[] h = (uint[])H0.Clone();
            readonly uint[] w = new uint[64];
            readonly byte[] buf = new byte[64];
            int fill;
            long total;
            byte[] done;

            public Hasher Update(object input)
            {
                if (done != null) throw new InvalidOperationException("sha256: update after digest");
                var p = BytesOf(input);
                total += p.Length;
                int i = 0;
                if (fill > 0)
                {
                    int take = Math.Min(64 - fill, p.Length);
                    Array.Copy(p, 0, buf, fill, take);
                    fill += take;
                    i = take;
                    if (fill < 64) return this;
                    Block(h, w, buf, 0);
                    fill = 0;
                }
                for (; i + 64 <= p.Length; i += 64) Block(h, w, p, i);
                if (i < p.Length)
                {
                    Array.Copy(p, i, buf, 0, p.Length - i);
                    fill = p.Length - i;
                }
                return this;
            }

            public byte[] Digest()
            {
                if (done != null) return (byte[])done.Clone();
                buf[fill++] = 0x80;
                if (fill > 56)
                {
                    Array.Clear(buf, fill, buf.Length - fill);
                    Block(h, w, buf, 0);
                    fill = 0;
                }
                Array.Clear(buf, fill, 56 - fill);
                long hi = total / 0x20000000L;
                uint lo = (uint)(total << 3);
                buf[56] = (byte)(hi >> 24); buf[57] = (byte)((hi >> 16) & 255);
                buf[58] = (byte)((hi >> 8) & 255); buf[59] = (byte)(hi & 255);
                buf[60] = (byte)(lo >> 24); buf[61] = (byte)((lo >> 16) & 255);
                buf[62] = (byte)((lo >> 8) & 255); buf[63] = (byte)(lo & 255);
                Block(h, w, buf, 0);
                var outp = new byte[32];
                for (int i = 0; i < 8; i++)
                {
                    outp[i * 4] = (byte)(h[i] >> 24);
                    outp[i * 4 + 1] = (byte)((h[i] >> 16) & 255);
                    outp[i * 4 + 2] = (byte)((h[i] >> 8) & 255);
                    outp[i * 4 + 3] = (byte)(h[i] & 255);
                }
                done = outp;
                return (byte[])outp.Clone();
            }

            public string Hex()
            {
                var d = Digest();
                var chars = new char[d.Length * 2];
                for (int i = 0; i < d.Length; i++)
                {
                    chars[i * 2] = HEX[d[i] >> 4];
                    chars[i * 2 + 1] = HEX[d[i] & 15];
                }
                return new string(chars);
            }
        }

        public static Hasher Create() => new Hasher();
        public static byte[] Sha256Bytes(object input) => Create().Update(input).Digest();
        public static string Sha256Hex(object input) => Create().Update(input).Hex();
    }
}
