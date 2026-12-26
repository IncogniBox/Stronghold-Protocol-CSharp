using System.Security.Cryptography;
using System.Text;

namespace Stronghold.Server
{
    /// <summary>
    /// `node:crypto` 的 `scrypt` 移植（RFC 7914）：PBKDF2-HMAC-SHA256 → ROMix（Salsa20/8 内核）→ PBKDF2-HMAC-SHA256。
    ///
    /// 账号服务与工坊账号包共用同一组参数（`N=2^15, r=8, p=1`，一次派生约 32 MiB）；.NET 没有内置 scrypt，
    /// 所以这里按规范实现，字节序一律小端（与参考实现逐位一致）。
    /// </summary>
    internal static class Scrypt
    {
        public static byte[] Hash(byte[] password, byte[] salt, int n, int r, int p, int dkLen)
        {
            if (n < 2 || (n & (n - 1)) != 0) throw new ArgumentException("N must be a power of 2 greater than 1", nameof(n));
            if (r <= 0 || p <= 0 || dkLen <= 0) throw new ArgumentException("invalid scrypt parameters");

            int blockSize = 128 * r;
            byte[] blocks = Rfc2898DeriveBytes.Pbkdf2(password, salt, 1, HashAlgorithmName.SHA256, p * blockSize);
            byte[] x = new byte[blockSize];
            for (int i = 0; i < p; i++)
            {
                Array.Copy(blocks, i * blockSize, x, 0, blockSize);
                Romix(x, n, r);
                Array.Copy(x, 0, blocks, i * blockSize, blockSize);
            }
            return Rfc2898DeriveBytes.Pbkdf2(password, blocks, 1, HashAlgorithmName.SHA256, dkLen);
        }

        public static byte[] HashUtf8(string password, byte[] salt, int n, int r, int p, int dkLen)
            => Hash(Encoding.UTF8.GetBytes(password ?? string.Empty), salt, n, r, p, dkLen);

        static void Romix(byte[] block, int n, int r)
        {
            int words = 32 * r;
            uint[] x = new uint[words];
            for (int i = 0; i < words; i++) x[i] = ReadUInt32(block, i * 4);

            uint[][] v = new uint[n][];
            for (int i = 0; i < n; i++)
            {
                v[i] = (uint[])x.Clone();
                BlockMix(x, r);
            }
            for (int i = 0; i < n; i++)
            {
                int j = (int)(x[(2 * r - 1) * 16] & (uint)(n - 1));
                uint[] vj = v[j];
                for (int k = 0; k < words; k++) x[k] ^= vj[k];
                BlockMix(x, r);
            }
            for (int i = 0; i < words; i++) WriteUInt32(block, i * 4, x[i]);
        }

        static void BlockMix(uint[] b, int r)
        {
            uint[] x = new uint[16];
            Array.Copy(b, (2 * r - 1) * 16, x, 0, 16);
            uint[] y = new uint[32 * r];
            for (int i = 0; i < 2 * r; i++)
            {
                for (int k = 0; k < 16; k++) x[k] ^= b[i * 16 + k];
                Salsa208(x);
                Array.Copy(x, 0, y, i * 16, 16);
            }
            for (int i = 0; i < r; i++) Array.Copy(y, 32 * i, b, 16 * i, 16);
            for (int i = 0; i < r; i++) Array.Copy(y, 32 * i + 16, b, 16 * (r + i), 16);
        }

        static void Salsa208(uint[] b)
        {
            uint x0 = b[0], x1 = b[1], x2 = b[2], x3 = b[3];
            uint x4 = b[4], x5 = b[5], x6 = b[6], x7 = b[7];
            uint x8 = b[8], x9 = b[9], x10 = b[10], x11 = b[11];
            uint x12 = b[12], x13 = b[13], x14 = b[14], x15 = b[15];

            for (int i = 0; i < 8; i += 2)
            {
                x4 ^= Rotl(x0 + x12, 7); x8 ^= Rotl(x4 + x0, 9); x12 ^= Rotl(x8 + x4, 13); x0 ^= Rotl(x12 + x8, 18);
                x9 ^= Rotl(x5 + x1, 7); x13 ^= Rotl(x9 + x5, 9); x1 ^= Rotl(x13 + x9, 13); x5 ^= Rotl(x1 + x13, 18);
                x14 ^= Rotl(x10 + x6, 7); x2 ^= Rotl(x14 + x10, 9); x6 ^= Rotl(x2 + x14, 13); x10 ^= Rotl(x6 + x2, 18);
                x3 ^= Rotl(x15 + x11, 7); x7 ^= Rotl(x3 + x15, 9); x11 ^= Rotl(x7 + x3, 13); x15 ^= Rotl(x11 + x7, 18);

                x1 ^= Rotl(x0 + x3, 7); x2 ^= Rotl(x1 + x0, 9); x3 ^= Rotl(x2 + x1, 13); x0 ^= Rotl(x3 + x2, 18);
                x6 ^= Rotl(x5 + x4, 7); x7 ^= Rotl(x6 + x5, 9); x4 ^= Rotl(x7 + x6, 13); x5 ^= Rotl(x4 + x7, 18);
                x11 ^= Rotl(x10 + x9, 7); x8 ^= Rotl(x11 + x10, 9); x9 ^= Rotl(x8 + x11, 13); x10 ^= Rotl(x9 + x8, 18);
                x12 ^= Rotl(x15 + x14, 7); x13 ^= Rotl(x12 + x15, 9); x14 ^= Rotl(x13 + x12, 13); x15 ^= Rotl(x14 + x13, 18);
            }

            b[0] = x0 + b[0]; b[1] = x1 + b[1]; b[2] = x2 + b[2]; b[3] = x3 + b[3];
            b[4] = x4 + b[4]; b[5] = x5 + b[5]; b[6] = x6 + b[6]; b[7] = x7 + b[7];
            b[8] = x8 + b[8]; b[9] = x9 + b[9]; b[10] = x10 + b[10]; b[11] = x11 + b[11];
            b[12] = x12 + b[12]; b[13] = x13 + b[13]; b[14] = x14 + b[14]; b[15] = x15 + b[15];
        }

        static uint Rotl(uint value, int bits) => (value << bits) | (value >> (32 - bits));

        static uint ReadUInt32(byte[] buf, int offset)
            => (uint)(buf[offset] | (buf[offset + 1] << 8) | (buf[offset + 2] << 16) | (buf[offset + 3] << 24));

        static void WriteUInt32(byte[] buf, int offset, uint value)
        {
            buf[offset] = (byte)value;
            buf[offset + 1] = (byte)(value >> 8);
            buf[offset + 2] = (byte)(value >> 16);
            buf[offset + 3] = (byte)(value >> 24);
        }
    }
}
