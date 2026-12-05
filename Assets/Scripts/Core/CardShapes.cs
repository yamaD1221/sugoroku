// =============================================================
// マスカードの種類と形
//
// 形はすべて「回転0 = 下の辺から入る向き」で定義し、回転はプログラムで行う。
// 半マス座標でのカード内の位置:
//     (0,1) (1,1)    ← 上の段
//     (0,0) (1,0)    ← 下の段
// 例えば「下の辺の左の出入り口」は (0,0) から Down へ出る辺。
//
// 形を変えたいときは、このファイルの Define() の中だけを直せばよい。
// =============================================================
using System.Collections.Generic;

namespace Sugoroku.Core
{
    public enum CardType
    {
        /// <summary>1本道の直進</summary>
        Straight = 0,
        /// <summary>1本道の曲がり</summary>
        Curve = 1,
        /// <summary>2本道の直進</summary>
        DoubleStraight = 2,
        /// <summary>2本道の曲がり（2本がそれぞれ外側へ曲がる）</summary>
        DoubleCurve = 3,
        /// <summary>2本道のクロス（X字、交わりマス）</summary>
        Cross = 4,
    }

    /// <summary>引くカードの確率を決めるためのグループ（企画書 5.4）。</summary>
    public enum CardGroup
    {
        Curve,
        Straight,
        /// <summary>X字はどちらのグループにも入らない。</summary>
        None,
    }

    public static class CardTypeUtil
    {
        public static readonly CardType[] All =
        {
            CardType.Straight, CardType.Curve, CardType.DoubleStraight, CardType.DoubleCurve, CardType.Cross,
        };

        /// <summary>2本道かどうか（X字も2本道）。</summary>
        public static bool IsDouble(this CardType t) => t == CardType.DoubleStraight || t == CardType.DoubleCurve || t == CardType.Cross;

        public static CardGroup Group(this CardType t)
        {
            switch (t)
            {
                case CardType.Curve:
                case CardType.DoubleCurve: return CardGroup.Curve;
                case CardType.Straight:
                case CardType.DoubleStraight: return CardGroup.Straight;
                default: return CardGroup.None;
            }
        }

        public static string DisplayName(this CardType t)
        {
            switch (t)
            {
                case CardType.Straight: return "直進";
                case CardType.Curve: return "曲がり";
                case CardType.DoubleStraight: return "2本道の直進";
                case CardType.DoubleCurve: return "2本道の曲がり";
                default: return "2本道のクロス";
            }
        }
    }

    /// <summary>道1本ぶんの形。端（End）を2つ持つ。</summary>
    public sealed class LaneShape
    {
        public readonly Segment[] EndA;
        public readonly Segment[] EndB;

        public LaneShape(Segment[] endA, Segment[] endB) { EndA = endA; EndB = endB; }
    }

    public static class CardShapes
    {
        private static readonly Dictionary<CardType, LaneShape[]> Base = Define();

        private static Segment S(int x, int y, Dir d) => new Segment(new Int2(x, y), d);

        private static Dictionary<CardType, LaneShape[]> Define()
        {
            // 1本道の端（太い道）は出入り口2か所をまとめて使う
            var bottomWide = new[] { S(0, 0, Dir.Down), S(1, 0, Dir.Down) };
            var topWide = new[] { S(0, 1, Dir.Up), S(1, 1, Dir.Up) };
            var rightWide = new[] { S(1, 0, Dir.Right), S(1, 1, Dir.Right) };

            return new Dictionary<CardType, LaneShape[]>
            {
                // 下 → 上
                [CardType.Straight] = new[] { new LaneShape(bottomWide, topWide) },
                // 下 → 右（回転で全方向の曲がりを作れる）
                [CardType.Curve] = new[] { new LaneShape(bottomWide, rightWide) },
                // 左の道：下左 → 上左、右の道：下右 → 上右
                [CardType.DoubleStraight] = new[]
                {
                    new LaneShape(new[] { S(0, 0, Dir.Down) }, new[] { S(0, 1, Dir.Up) }),
                    new LaneShape(new[] { S(1, 0, Dir.Down) }, new[] { S(1, 1, Dir.Up) }),
                },
                // 2本がまっすぐ上がり、上のほうで外側へ曲がる。
                // 左右の辺では奥側（上側）の出入り口から出る。
                [CardType.DoubleCurve] = new[]
                {
                    new LaneShape(new[] { S(0, 0, Dir.Down) }, new[] { S(0, 1, Dir.Left) }),
                    new LaneShape(new[] { S(1, 0, Dir.Down) }, new[] { S(1, 1, Dir.Right) }),
                },
                // X字：下左 → 上右、下右 → 上左。交差点での乗り換えはできない。
                [CardType.Cross] = new[]
                {
                    new LaneShape(new[] { S(0, 0, Dir.Down) }, new[] { S(1, 1, Dir.Up) }),
                    new LaneShape(new[] { S(1, 0, Dir.Down) }, new[] { S(0, 1, Dir.Up) }),
                },
            };
        }

        /// <summary>回転（反時計回りに 90°×rotation）を当てたカード内の形を返す。</summary>
        public static LaneShape[] Get(CardType type, int rotation)
        {
            var lanes = Base[type];
            var result = new LaneShape[lanes.Length];
            for (int i = 0; i < lanes.Length; i++)
                result[i] = new LaneShape(Rotate(lanes[i].EndA, rotation), Rotate(lanes[i].EndB, rotation));
            return result;
        }

        private static Segment[] Rotate(Segment[] segs, int rotation)
        {
            var r = new Segment[segs.Length];
            for (int i = 0; i < segs.Length; i++)
            {
                var cell = segs[i].Cell;
                var dir = segs[i].Dir;
                int times = ((rotation % 4) + 4) % 4;
                for (int t = 0; t < times; t++)
                {
                    // 2×2 の中で反時計回りに 90° 回す: (x, y) → (1 - y, x)
                    cell = new Int2(1 - cell.Y, cell.X);
                    dir = dir.RotateCcw(1);
                }
                r[i] = new Segment(cell, dir);
            }
            return r;
        }

        /// <summary>カードが占める4つの半マス。</summary>
        public static IEnumerable<Int2> Cells(Int2 origin)
        {
            yield return origin;
            yield return origin + new Int2(1, 0);
            yield return origin + new Int2(0, 1);
            yield return origin + new Int2(1, 1);
        }
    }
}
