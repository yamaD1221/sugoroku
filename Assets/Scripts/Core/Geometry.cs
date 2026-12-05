// =============================================================
// 盤面の座標と向き
//
// 盤面は「半マス」を1単位とした整数座標で扱う。
//   ・カード1枚 = 2×2 半マス（= 1マス）
//   ・カードの位置 = 左下の半マスの座標（Origin）
//   ・x は右向きが正、y は上向きが正
//
// マスの各辺には出入り口が2か所（辺の1/4と3/4）ある。
// 半マス座標では「半マス1つ分の辺」がちょうど出入り口1か所に対応する。
// =============================================================
using System;

namespace Sugoroku.Core
{
    /// <summary>整数の2次元座標（UnityEngine に依存しないため自前で持つ）。</summary>
    [Serializable]
    public readonly struct Int2 : IEquatable<Int2>
    {
        public readonly int X;
        public readonly int Y;

        public Int2(int x, int y) { X = x; Y = y; }

        public static readonly Int2 Zero = new Int2(0, 0);

        public static Int2 operator +(Int2 a, Int2 b) => new Int2(a.X + b.X, a.Y + b.Y);
        public static Int2 operator -(Int2 a, Int2 b) => new Int2(a.X - b.X, a.Y - b.Y);
        public static Int2 operator *(Int2 a, int k) => new Int2(a.X * k, a.Y * k);
        public static bool operator ==(Int2 a, Int2 b) => a.X == b.X && a.Y == b.Y;
        public static bool operator !=(Int2 a, Int2 b) => !(a == b);

        public bool Equals(Int2 other) => this == other;
        public override bool Equals(object obj) => obj is Int2 o && this == o;
        public override int GetHashCode() => unchecked(X * 73856093 ^ Y * 19349663);
        public override string ToString() => $"({X},{Y})";

        /// <summary>マンハッタン距離。</summary>
        public static int Manhattan(Int2 a, Int2 b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);
    }

    /// <summary>上下左右の向き。数値は反時計回りの順。</summary>
    public enum Dir
    {
        Right = 0,
        Up = 1,
        Left = 2,
        Down = 3,
    }

    public static class DirUtil
    {
        public static readonly Dir[] All = { Dir.Right, Dir.Up, Dir.Left, Dir.Down };

        public static Int2 ToVec(this Dir d)
        {
            switch (d)
            {
                case Dir.Right: return new Int2(1, 0);
                case Dir.Up: return new Int2(0, 1);
                case Dir.Left: return new Int2(-1, 0);
                default: return new Int2(0, -1);
            }
        }

        public static Dir Opposite(this Dir d) => (Dir)(((int)d + 2) % 4);

        /// <summary>反時計回りに 90°×times 回す。</summary>
        public static Dir RotateCcw(this Dir d, int times) => (Dir)((((int)d + times) % 4 + 4) % 4);

        /// <summary>向き d に対して横方向（左手側）のベクトル。</summary>
        public static Int2 Perp(this Dir d) => d.RotateCcw(1).ToVec();
    }

    /// <summary>
    /// 道の出入り口1か所。カードの内側の半マス Cell から、Dir の向きへ出ていく辺を表す。
    /// 1本道の端は Segment 2つ、2本道の1本の道の端は Segment 1つでできている。
    /// </summary>
    public readonly struct Segment : IEquatable<Segment>
    {
        public readonly Int2 Cell;
        public readonly Dir Dir;

        public Segment(Int2 cell, Dir dir) { Cell = cell; Dir = dir; }

        /// <summary>この出入り口の外側にある半マス。</summary>
        public Int2 Outside => Cell + Dir.ToVec();

        /// <summary>辺そのものを表すキー。向かい合った2つの出入り口は同じキーになる。</summary>
        public EdgeKey Key => EdgeKey.Of(Cell, Dir);

        public bool Equals(Segment o) => Cell == o.Cell && Dir == o.Dir;
        public override bool Equals(object obj) => obj is Segment o && Equals(o);
        public override int GetHashCode() => Cell.GetHashCode() * 4 + (int)Dir;
        public override string ToString() => $"{Cell}->{Dir}";
    }

    /// <summary>半マスどうしの境目の辺。どちら側から見ても同じ値になる。</summary>
    public readonly struct EdgeKey : IEquatable<EdgeKey>
    {
        /// <summary>辺の左側または下側の半マス。</summary>
        public readonly Int2 Cell;
        /// <summary>true なら Cell の右の辺、false なら Cell の上の辺。</summary>
        public readonly bool IsRightEdge;

        private EdgeKey(Int2 cell, bool isRightEdge) { Cell = cell; IsRightEdge = isRightEdge; }

        public static EdgeKey Of(Int2 cell, Dir dir)
        {
            switch (dir)
            {
                case Dir.Right: return new EdgeKey(cell, true);
                case Dir.Left: return new EdgeKey(cell + new Int2(-1, 0), true);
                case Dir.Up: return new EdgeKey(cell, false);
                default: return new EdgeKey(cell + new Int2(0, -1), false);
            }
        }

        public bool Equals(EdgeKey o) => Cell == o.Cell && IsRightEdge == o.IsRightEdge;
        public override bool Equals(object obj) => obj is EdgeKey o && Equals(o);
        public override int GetHashCode() => Cell.GetHashCode() * 2 + (IsRightEdge ? 1 : 0);
    }
}
