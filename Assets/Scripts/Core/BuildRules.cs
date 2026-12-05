// =============================================================
// 作成フェーズのルール判定（企画書 6章）
//
//   ・自分の道：自分のスタートから、来た道を引き返さずにたどれる道すべて（誰が置いたかは問わない）
//   ・置ける場所：重ならない／自分の道の先に向いた端につながる
//   ・1本道どうしを半マスずらしてつなぐのは原則禁止（例外あり、企画書 5.3）
//   ・誰かが詰む置き方は禁止（企画書 6.6）
//       詰み = 伸ばせる先端から、カードを置ける空きを通ってゴールまで行けない状態
// =============================================================
using System.Collections.Generic;

namespace Sugoroku.Core
{
    public enum PlaceResult
    {
        Ok,
        /// <summary>今は作成フェーズではない、または手番ではない。</summary>
        WrongPhase,
        /// <summary>手札の番号が正しくない。</summary>
        BadHandIndex,
        /// <summary>他のカード・スタート・ゴールと重なる。</summary>
        Overlap,
        /// <summary>自分の道の先端につながっていない。</summary>
        NotConnected,
        /// <summary>1本道どうしを半マスずらしてつないでいる（例外に当てはまらない）。</summary>
        ShiftedWideConnection,
        /// <summary>この置き方をすると、誰かがゴールまで道を作れなくなる。</summary>
        WouldTrapSomeone,
    }

    public static class BuildRules
    {
        /// <summary>詰み判定で、盤面の外側に足して調べる余白（半マス）。</summary>
        public static int SearchMargin = 6;

        // ---------- 自分の道 ----------

        /// <summary>
        /// プレイヤーのスタートから引き返さずにたどれる「出口側の端」すべて。
        /// complete には、その途中でゴールに着けるかどうかが入る。
        /// </summary>
        public static HashSet<EndRef> ReachableExits(Board board, int player, out bool complete)
        {
            complete = false;
            var visited = new HashSet<EndRef>();
            var queue = new Queue<EndRef>();
            var start = board.GetNode(board.StartNodeIds[player]);
            for (int e = 0; e < start.Ends.Length; e++)
            {
                var r = new EndRef(start.Id, e);
                visited.Add(r);
                queue.Enqueue(r);
            }

            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                if (board.GetEnd(cur).LinksGoal) complete = true;
                foreach (var link in board.GetLinks(cur))
                {
                    var node = board.GetNode(link.Node);
                    if (node.Kind != NodeKind.Lane) continue; // 他の人のスタートは通り抜けられない
                    var exit = new EndRef(link.Node, 1 - link.End);
                    if (visited.Add(exit)) queue.Enqueue(exit);
                }
            }
            return visited;
        }

        public static bool IsComplete(Board board, int player)
        {
            ReachableExits(board, player, out bool complete);
            return complete;
        }

        /// <summary>伸ばせる先端（自分の道の出口側で、まだ何ともつながっていない端）。</summary>
        public static List<EndRef> Tips(Board board, int player)
        {
            var result = new List<EndRef>();
            foreach (var e in ReachableExits(board, player, out _))
                if (!board.GetEnd(e).LinksGoal && board.GetLinks(e).Count == 0)
                    result.Add(e);
            return result;
        }

        // ---------- 詰み判定 ----------

        /// <summary>
        /// このプレイヤーが詰んでいるか。
        /// 手札に関係なく、伸ばせる先端から空きスペースを通ってゴールまでカードを並べられるかを調べる。
        /// カードは2×2なので、「2×2が収まる位置」どうしを、つながる並び方（隣に置く・半マスずらす）でたどる。
        /// </summary>
        public static bool IsStuck(Board board, int player)
        {
            var exits = ReachableExits(board, player, out bool complete);
            if (complete) return false;

            board.GetBounds(out var min, out var max);
            min = min - new Int2(SearchMargin, SearchMargin);
            max = max + new Int2(SearchMargin, SearchMargin);

            var visited = new HashSet<Int2>();
            var queue = new Queue<Int2>();

            foreach (var seg in OpenSegments(board, exits))
                foreach (var p in PositionsTouching(seg))
                    if (InBox(p, min, max) && board.CanFit(p) && visited.Add(p))
                        queue.Enqueue(p);

            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                if (TouchesGoal(board, p)) return false;
                foreach (var d in DirUtil.All)
                {
                    for (int k = -1; k <= 1; k++)
                    {
                        var q = p + d.ToVec() * 2 + d.Perp() * k;
                        if (InBox(q, min, max) && board.CanFit(q) && visited.Add(q))
                            queue.Enqueue(q);
                    }
                }
            }
            return true;
        }

        /// <summary>その出入り口に接する（出入り口の外側の半マスを含み、その辺に面した）カードの位置。</summary>
        public static IEnumerable<Int2> PositionsTouching(Segment seg)
        {
            var n = seg.Outside;
            for (int ox = 0; ox <= 1; ox++)
            {
                for (int oy = 0; oy <= 1; oy++)
                {
                    var p = n - new Int2(ox, oy);
                    bool facing;
                    switch (seg.Dir)
                    {
                        case Dir.Up: facing = n.Y == p.Y; break;
                        case Dir.Down: facing = n.Y == p.Y + 1; break;
                        case Dir.Right: facing = n.X == p.X; break;
                        default: facing = n.X == p.X + 1; break;
                    }
                    if (facing) yield return p;
                }
            }
        }

        private static bool InBox(Int2 p, Int2 min, Int2 max) =>
            p.X >= min.X && p.Y >= min.Y && p.X + 1 <= max.X && p.Y + 1 <= max.Y;

        /// <summary>その位置に置いたカードから、ゴールへ道を出せるか（すき間の自動調節を含む）。</summary>
        private static bool TouchesGoal(Board board, Int2 origin)
        {
            foreach (var cell in CardShapes.Cells(origin))
            {
                foreach (var d in DirUtil.All)
                {
                    var o = cell + d.ToVec();
                    if (o.X >= origin.X && o.X <= origin.X + 1 && o.Y >= origin.Y && o.Y <= origin.Y + 1) continue;
                    if (board.IsGoalCell(o)) return true;
                    if (board.IsFree(o) && board.IsGoalCell(o + d.ToVec())) return true;
                }
            }
            return false;
        }

        // ---------- 置けるかどうか ----------

        /// <summary>
        /// カードを置けるかを判定する。盤面は変更しない（中で試し置きして元に戻す）。
        /// </summary>
        /// <param name="hasDoubleInHand">手札に2本道を持っているか（1本道ずらしの例外判定に使う）。</param>
        public static PlaceResult Check(Board board, int player, CardType type, int rotation, Int2 origin, bool hasDoubleInHand)
        {
            if (!board.CanFit(origin)) return PlaceResult.Overlap;

            var reachable = ReachableExits(board, player, out _);
            var card = board.Place(type, rotation, origin, player);
            try
            {
                bool connected = false;
                foreach (var nodeId in card.NodeIds)
                {
                    var node = board.GetNode(nodeId);
                    for (int e = 0; e < node.Ends.Length; e++)
                    {
                        var mine = new EndRef(nodeId, e);
                        foreach (var link in board.GetLinks(mine))
                        {
                            if (board.GetNode(link.Node).CardId == card.Id) continue;
                            if (reachable.Contains(link)) connected = true;

                            if (IsForbiddenShift(board, card, node.Ends[e], link, hasDoubleInHand))
                                return PlaceResult.ShiftedWideConnection;
                        }
                    }
                }
                if (!connected) return PlaceResult.NotConnected;

                var stuckAfter = new List<int>();
                for (int q = 0; q < board.StartNodeIds.Count; q++)
                    if (IsStuck(board, q)) stuckAfter.Add(q);
                if (stuckAfter.Count == 0) return PlaceResult.Ok;

                // 置く前から詰んでいた人は、この置き方のせいではないので数えない
                board.RemoveLast();
                card = null;
                foreach (var q in stuckAfter)
                    if (!IsStuck(board, q)) return PlaceResult.WouldTrapSomeone;
                return PlaceResult.Ok;
            }
            finally
            {
                if (card != null) board.RemoveLast();
            }
        }

        /// <summary>
        /// 1本道どうしを半マスずらしてつないでいるか。
        /// 例外：手札に2本道がなく、相手の端の正面（ずらさない位置）がふさがっているときは許す。
        /// </summary>
        private static bool IsForbiddenShift(Board board, PlacedCard newCard, RoadEnd mine, EndRef other, bool hasDoubleInHand)
        {
            var otherNode = board.GetNode(other.Node);
            if (otherNode.Kind != NodeKind.Lane) return false; // スタートにはどう付けてもよい
            var otherEnd = otherNode.Ends[other.End];
            if (!mine.IsWide || !otherEnd.IsWide) return false;
            if (Board.SharedSegments(mine, otherEnd) != 1) return false;

            if (hasDoubleInHand) return true;
            return !IsAlignedSpotBlocked(board, otherEnd, newCard.Id);
        }

        /// <summary>太い端の真正面（ずらさずにつなぐ位置）が、新しいカード以外でふさがっているか。</summary>
        private static bool IsAlignedSpotBlocked(Board board, RoadEnd end, int ignoreCardId)
        {
            var o1 = end.Segments[0].Outside;
            var o2 = end.Segments[1].Outside;
            int minX = System.Math.Min(o1.X, o2.X);
            int minY = System.Math.Min(o1.Y, o2.Y);
            Int2 origin;
            switch (end.Dir)
            {
                case Dir.Up: origin = new Int2(minX, o1.Y); break;
                case Dir.Down: origin = new Int2(minX, o1.Y - 1); break;
                case Dir.Right: origin = new Int2(o1.X, minY); break;
                default: origin = new Int2(o1.X - 1, minY); break;
            }
            foreach (var c in CardShapes.Cells(origin))
                if (!board.IsFree(c) && board.CardAt(c) != ignoreCardId) return true;
            return false;
        }

        /// <summary>
        /// 先端に付けられるカードの位置の候補（パスできるかの判定や、画面での候補表示に使う）。
        /// </summary>
        public static HashSet<Int2> CandidateOrigins(Board board, int player)
        {
            var result = new HashSet<Int2>();
            foreach (var seg in OpenSegments(board, ReachableExits(board, player, out _)))
                foreach (var p in PositionsTouching(seg))
                    if (board.CanFit(p)) result.Add(p);
            return result;
        }

        /// <summary>
        /// 自分の道の出口側の端のうち、外側が空いている出入り口。
        /// 太い端の片側だけがつながっている場合、空いている側からも伸ばせる。
        /// </summary>
        private static IEnumerable<Segment> OpenSegments(Board board, HashSet<EndRef> exits)
        {
            foreach (var e in exits)
            {
                var end = board.GetEnd(e);
                if (end.LinksGoal) continue;
                foreach (var seg in end.Segments)
                    if (board.IsFree(seg.Outside)) yield return seg;
            }
        }
    }
}
