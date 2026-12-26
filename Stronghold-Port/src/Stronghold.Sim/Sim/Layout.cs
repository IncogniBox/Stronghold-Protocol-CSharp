// Stronghold.Sim / Geo.cs
//
// 0.4 官方棋盘几何（shared/constants.js GEO）与一个小矩形类型。0.3.1 的 shared/layout.js
// （一张图自己的尺寸 / 部署矩形 / boss 分区）在 0.4 已不存在，端口随之删除。
using System;

namespace Stronghold.Sim
{
    public sealed class Geo
    {
        public const int ROWS = 19, COLS = 21;
        public static readonly Rect FIELD = new Rect(9, 12, 2, 10);
        public static readonly Rect NORMAL_RECT = new Rect(9, 12, 0, 10);
        public static readonly Rect UNITE_RECT = new Rect(9, 12, 0, 20);
        public static readonly Rect BOSS_RECT = new Rect(0, 5, 0, 20);
        public const int HAND_ROW = 7, HAND_SIZE = 10;
        public const int TEMP_ROW = 8, TEMP_C0 = 4, TEMP_SIZE = 5;
    }

    public sealed class Rect
    {
        public int r0, r1, c0, c1;
        public Rect() { }
        public Rect(int r0, int r1, int c0, int c1) { this.r0 = r0; this.r1 = r1; this.c0 = c0; this.c1 = c1; }
        public Rect Clone() => new Rect(r0, r1, c0, c1);
        public int[] Arr() => new[] { r0, r1, c0, c1 };
        public int Rows => r1 - r0 + 1;
        public int Cols => c1 - c0 + 1;
        public override string ToString() => "[" + r0 + "," + r1 + "," + c0 + "," + c1 + "]";
    }
}
