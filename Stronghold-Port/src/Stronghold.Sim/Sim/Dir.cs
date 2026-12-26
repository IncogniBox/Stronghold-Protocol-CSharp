// Stronghold.Sim / Dir.cs
//
// 逐行移植自原工程 server/sim/dir.js（4 个部署朝向与偏移旋转）。
// 原实现用 `[row, col]` 数组；这里用只读结构 Cell（可下标访问），语义与逐项结果完全一致。
using System;

namespace Stronghold.Sim
{
    /// <summary>[row, col]；索引 0 = row、1 = col（与原 JS 数组同序）。</summary>
    public readonly struct Cell : IEquatable<Cell>
    {
        public readonly int r;
        public readonly int c;
        public Cell(int r, int c) { this.r = r; this.c = c; }
        public int this[int i] => i == 0 ? r : c;
        public bool Equals(Cell o) => r == o.r && c == o.c;
        public override bool Equals(object o) => o is Cell x && Equals(x);
        public override int GetHashCode() => unchecked(r * 397 ^ c);
        public override string ToString() => "[" + r + "," + c + "]";
    }

    public static class Dir
    {
        public static readonly string[] DIRS = { "UP", "RIGHT", "DOWN", "LEFT" };
        public const string DEFAULT = "RIGHT";

        public static bool IsDir(string d) => d == "UP" || d == "RIGHT" || d == "DOWN" || d == "LEFT";

        /// <summary>方向名（大小写无关）→ 规范名；非法返回 fallback（fallback 也非法则 RIGHT）。</summary>
        public static string Norm(string d, string fallback = DEFAULT)
        {
            if (IsDir(d)) return d;
            if (d != null)
            {
                string u = d.Trim().ToUpperInvariant();
                if (IsDir(u)) return u;
            }
            return IsDir(fallback) ? fallback : DEFAULT;
        }

        /// <summary>旧版标量朝向（−1 ⇒ LEFT、+1 ⇒ RIGHT、0/非有限 ⇒ fallback）。</summary>
        public static string Norm(double d, string fallback = DEFAULT)
        {
            bool finite = !double.IsNaN(d) && !double.IsInfinity(d);
            if (finite && d != 0) return d < 0 ? "LEFT" : "RIGHT";
            return IsDir(fallback) ? fallback : DEFAULT;
        }

        /// <summary>前方向量。</summary>
        public static Cell Vec(string d)
        {
            switch (Norm(d))
            {
                case "UP": return new Cell(1, 0);
                case "DOWN": return new Cell(-1, 0);
                case "LEFT": return new Cell(0, -1);
                default: return new Cell(0, 1);
            }
        }

        /// <summary>把「朝右」坐标系下的偏移 [dr, dc] 旋转到朝向 d 的绝对 [dRow, dCol]。</summary>
        public static Cell RotateOffset(int dr, int dc, string d)
        {
            switch (Norm(d))
            {
                case "UP": return new Cell(dc, 0 - dr);
                case "LEFT": return new Cell(0 - dr, 0 - dc);
                case "DOWN": return new Cell(0 - dc, dr);
                default: return new Cell(dr, dc);
            }
        }

        /// <summary>rotateOffset 的逆：绝对增量在朝向 d 的「朝右」坐标系里的表示。</summary>
        public static Cell ToLocal(int ar, int ac, string d)
        {
            switch (Norm(d))
            {
                case "UP": return new Cell(0 - ac, ar);
                case "LEFT": return new Cell(0 - ar, 0 - ac);
                case "DOWN": return new Cell(ac, 0 - ar);
                default: return new Cell(ar, ac);
            }
        }

        /// <summary>精灵翻转用的水平符号（LEFT ⇒ −1，其余 +1）。</summary>
        public static int HSign(string d) => Norm(d) == "LEFT" ? -1 : 1;

        /// <summary>RIGHT ↔ LEFT（终局右侧镜像）；UP / DOWN 不变。</summary>
        public static string Mirror(string d)
        {
            switch (Norm(d))
            {
                case "UP": return "UP";
                case "DOWN": return "DOWN";
                case "RIGHT": return "LEFT";
                default: return "RIGHT";
            }
        }

        public static string Opposite(string d)
        {
            switch (Norm(d))
            {
                case "UP": return "DOWN";
                case "DOWN": return "UP";
                case "RIGHT": return "LEFT";
                default: return "RIGHT";
            }
        }

        /// <summary>两个方向是否垂直。</summary>
        public static bool Perpendicular(string a, string b)
        {
            var va = Vec(a); var vb = Vec(b);
            return va.r * vb.r + va.c * vb.c == 0;
        }

        /// <summary>(r, c) 增量的方向：主轴优先，平局取水平；零增量返回 fallback。</summary>
        public static string FromDelta(double dRow, double dCol, string fallback = DEFAULT)
        {
            double r = double.IsNaN(dRow) ? 0 : dRow, c = double.IsNaN(dCol) ? 0 : dCol;
            if (r == 0 && c == 0) return Norm(fallback);
            if (Math.Abs(c) >= Math.Abs(r)) return c > 0 ? "RIGHT" : "LEFT";
            return r > 0 ? "UP" : "DOWN";
        }

        /// <summary>从 (r, c) 出发、按朝向 d 的「朝右」偏移 [dr, dc] 到达的格。</summary>
        public static Cell OffsetTile(int r, int c, int dr, int dc, string d)
        {
            var v = RotateOffset(dr, dc, d);
            return new Cell(r + v.r, c + v.c);
        }

        /// <summary>(r, c) 前方 k 格的格（k &lt; 0 为身后）。</summary>
        public static Cell FrontOf(int r, int c, string d, int k = 1)
        {
            var v = Vec(d);
            return new Cell(r + v.r * k, c + v.c * k);
        }

        /// <summary>格相对单位的局部序（朝向 d 的「朝右」坐标系），用于并列时的稳定选择。</summary>
        public static Cell LocalOrder(int dRow, int dCol, string d) => ToLocal(dRow, dCol, d);

        /// <summary>两个局部序的字典序比较：a &lt; b（b 为 null 视为 +∞）。</summary>
        public static bool LocalBefore(Cell a, Cell? b)
            => b == null || a.r < b.Value.r || (a.r == b.Value.r && a.c < b.Value.c);
    }
}
