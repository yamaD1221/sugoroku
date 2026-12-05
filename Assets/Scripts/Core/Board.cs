// =============================================================
// 盤面：置かれたカード、スタート、ゴール、★、道のつながり
//
// このクラスはルールの判定をしない（置けるかどうかは BuildRules が判定する）。
// 「何がどこにあって、どの道とどの道がつながっているか」だけを管理する。
//
// 道のつながり方
//   各カードは道（Lane）を1本または2本持ち、各道は端（RoadEnd）を2つ持つ。
//   2つの端が同じ辺（出入り口）を1か所でも共有していれば、その2本の道はつながっている。
//   ・1本道 → 2本道（ずらさない）：1本道の端が2本の道の両方とつながる＝分岐
//   ・1本道 → 2本道（半マスずらす）：片方の道だけとつながる
//   この性質は、出入り口を半マス単位で持つことで自然に表せる（企画書 5.3）。
// =============================================================
using System;
using System.Collections.Generic;

namespace Sugoroku.Core
{
    public enum NodeKind
    {
        /// <summary>カードの上の道1本</summary>
        Lane,
        /// <summary>プレイヤーのスタート（四方に太い出入り口がある）</summary>
        Start,
    }

    /// <summary>道の端。1本道なら出入り口2か所、2本道の各道なら1か所。</summary>
    public sealed class RoadEnd
    {
        public readonly Segment[] Segments;

        /// <summary>この端がゴールにつながっているか（すき間を伸ばしてつながった場合も含む）。</summary>
        public bool LinksGoal { get; internal set; }

        public bool IsWide => Segments.Length == 2;

        public RoadEnd(Segment[] segments) { Segments = segments; }

        public Dir Dir => Segments[0].Dir;
    }

    /// <summary>道（カード上の1本）またはスタート。すごろくでは道1本を通るごとに1マス進む。</summary>
    public sealed class Node
    {
        public int Id { get; internal set; }
        public NodeKind Kind { get; internal set; }
        /// <summary>道が乗っているカードのID。スタートは -1。</summary>
        public int CardId { get; internal set; } = -1;
        /// <summary>カード内の何本目の道か。</summary>
        public int LaneIndex { get; internal set; }
        /// <summary>スタートの持ち主。道は -1。</summary>
        public int StartOwner { get; internal set; } = -1;
        public RoadEnd[] Ends { get; internal set; }
    }

    /// <summary>「どの道の、どちらの端か」を表す。</summary>
    public readonly struct EndRef : IEquatable<EndRef>
    {
        public readonly int Node;
        public readonly int End;

        public EndRef(int node, int end) { Node = node; End = end; }

        public bool Equals(EndRef o) => Node == o.Node && End == o.End;
        public override bool Equals(object obj) => obj is EndRef o && Equals(o);
        public override int GetHashCode() => Node * 8 + End;
        public override string ToString() => $"N{Node}E{End}";
    }

    /// <summary>盤面に置かれたカード。</summary>
    public sealed class PlacedCard
    {
        public int Id { get; internal set; }
        public CardType Type { get; internal set; }
        /// <summary>反時計回りに 90°×Rotation。</summary>
        public int Rotation { get; internal set; }
        public Int2 Origin { get; internal set; }
        /// <summary>置いたプレイヤー。</summary>
        public int Owner { get; internal set; }
        public List<int> NodeIds { get; } = new List<int>();

        /// <summary>
        /// ゴール前の長さ調節で伸ばした半マス（企画書 4章）。
        /// 見た目側はこれを使ってカードを伸ばして描く。
        /// </summary>
        public List<Int2> StretchCells { get; } = new List<Int2>();
        /// <summary>伸ばした向き。伸ばしていなければ null。</summary>
        public Dir? StretchDir { get; internal set; }
    }

    public sealed class Board
    {
        private const int GoalOccupant = -1;
        private static int StartOccupant(int player) => -2 - player;

        // 半マス → そこを占めているもの（カードID、またはゴール・スタートの印）
        private readonly Dictionary<Int2, int> _occupant = new Dictionary<Int2, int>();
        // 辺 → その辺を出入り口にしている道の端
        private readonly Dictionary<EdgeKey, List<EndRef>> _edgeIndex = new Dictionary<EdgeKey, List<EndRef>>();
        private readonly List<Node> _nodes = new List<Node>();
        private readonly List<PlacedCard> _cards = new List<PlacedCard>();
        private readonly HashSet<Int2> _goalCells = new HashSet<Int2>();
        private readonly List<int> _startNodeIds = new List<int>();
        private readonly List<Int2> _startOrigins = new List<Int2>();

        public IReadOnlyList<Node> Nodes => _nodes;
        public IReadOnlyList<PlacedCard> Cards => _cards;
        public IReadOnlyList<int> StartNodeIds => _startNodeIds;
        public IReadOnlyList<Int2> StartOrigins => _startOrigins;
        public Int2 GoalOrigin { get; }
        /// <summary>★の位置（半マス）。取られたら消える。</summary>
        public HashSet<Int2> Stars { get; } = new HashSet<Int2>();

        public Board(Int2 goalOrigin, IList<Int2> startOrigins, IEnumerable<Int2> stars = null)
        {
            GoalOrigin = goalOrigin;
            foreach (var c in CardShapes.Cells(goalOrigin))
            {
                _goalCells.Add(c);
                _occupant[c] = GoalOccupant;
            }

            for (int p = 0; p < startOrigins.Count; p++)
            {
                var o = startOrigins[p];
                _startOrigins.Add(o);
                foreach (var c in CardShapes.Cells(o))
                    _occupant[c] = StartOccupant(p);

                // スタートは四方すべてに太い出入り口を持つ
                var ends = new[]
                {
                    Wide(o, new Int2(0, 0), new Int2(1, 0), Dir.Down),
                    Wide(o, new Int2(0, 1), new Int2(1, 1), Dir.Up),
                    Wide(o, new Int2(0, 0), new Int2(0, 1), Dir.Left),
                    Wide(o, new Int2(1, 0), new Int2(1, 1), Dir.Right),
                };
                var node = AddNode(NodeKind.Start, -1, 0, ends);
                node.StartOwner = p;
                _startNodeIds.Add(node.Id);
            }

            if (stars != null)
                foreach (var s in stars) Stars.Add(s);
        }

        private static RoadEnd Wide(Int2 origin, Int2 a, Int2 b, Dir d) =>
            new RoadEnd(new[] { new Segment(origin + a, d), new Segment(origin + b, d) });

        // ---------- 問い合わせ ----------

        public bool IsGoalCell(Int2 cell) => _goalCells.Contains(cell);
        public bool IsFree(Int2 cell) => !_occupant.ContainsKey(cell);

        /// <summary>その半マスを占めているカードのID。カード以外（空き・スタート・ゴール）なら -1。</summary>
        public int CardAt(Int2 cell) => _occupant.TryGetValue(cell, out var v) && v >= 0 ? v : -1;

        /// <summary>2×2 のカードがその位置に収まるか（何とも重ならないか）。</summary>
        public bool CanFit(Int2 origin)
        {
            foreach (var c in CardShapes.Cells(origin))
                if (!IsFree(c)) return false;
            return true;
        }

        public Node GetNode(int id) => _nodes[id];
        public RoadEnd GetEnd(EndRef e) => _nodes[e.Node].Ends[e.End];

        /// <summary>この端とつながっている、他の道・スタートの端の一覧。</summary>
        public List<EndRef> GetLinks(EndRef e)
        {
            var result = new List<EndRef>();
            foreach (var seg in GetEnd(e).Segments)
            {
                if (!_edgeIndex.TryGetValue(seg.Key, out var list)) continue;
                foreach (var other in list)
                    if (other.Node != e.Node && !result.Contains(other))
                        result.Add(other);
            }
            return result;
        }

        /// <summary>2つの端が共有している出入り口の数。</summary>
        public static int SharedSegments(RoadEnd a, RoadEnd b)
        {
            int n = 0;
            foreach (var sa in a.Segments)
                foreach (var sb in b.Segments)
                    if (sa.Key.Equals(sb.Key)) n++;
            return n;
        }

        /// <summary>何かが置かれている範囲（ゴール・スタートを含む）。</summary>
        public void GetBounds(out Int2 min, out Int2 max)
        {
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            foreach (var c in _occupant.Keys)
            {
                if (c.X < minX) minX = c.X;
                if (c.Y < minY) minY = c.Y;
                if (c.X > maxX) maxX = c.X;
                if (c.Y > maxY) maxY = c.Y;
            }
            min = new Int2(minX, minY);
            max = new Int2(maxX, maxY);
        }

        // ---------- 変更 ----------

        /// <summary>
        /// カードを置く。ルールの判定はしないので、呼ぶ前に BuildRules で確認すること。
        /// ゴールの手前に半マスのすき間ができる道は、自動で伸ばしてゴールにつなげる。
        /// </summary>
        public PlacedCard Place(CardType type, int rotation, Int2 origin, int owner)
        {
            if (!CanFit(origin)) throw new InvalidOperationException($"{origin} には置けません（重なっています）");

            var card = new PlacedCard
            {
                Id = _cards.Count,
                Type = type,
                Rotation = ((rotation % 4) + 4) % 4,
                Origin = origin,
                Owner = owner,
            };
            _cards.Add(card);
            foreach (var c in CardShapes.Cells(origin)) _occupant[c] = card.Id;

            var lanes = CardShapes.Get(type, card.Rotation);
            for (int i = 0; i < lanes.Length; i++)
            {
                var ends = new[] { ToGlobal(lanes[i].EndA, origin), ToGlobal(lanes[i].EndB, origin) };
                var node = AddNode(NodeKind.Lane, card.Id, i, ends);
                card.NodeIds.Add(node.Id);
            }

            // ゴールとのつながり（すき間があれば伸ばす）
            foreach (var id in card.NodeIds)
                foreach (var end in _nodes[id].Ends)
                    LinkToGoal(card, end);

            return card;
        }

        /// <summary>最後に置いたカードを取り除く（置けるかどうかの試し置きに使う）。</summary>
        public void RemoveLast()
        {
            if (_cards.Count == 0) return;
            var card = _cards[_cards.Count - 1];

            for (int k = card.NodeIds.Count - 1; k >= 0; k--)
            {
                var node = _nodes[card.NodeIds[k]];
                for (int e = 0; e < node.Ends.Length; e++)
                    foreach (var seg in node.Ends[e].Segments)
                        _edgeIndex[seg.Key].Remove(new EndRef(node.Id, e));
                _nodes.RemoveAt(_nodes.Count - 1);
            }

            foreach (var c in CardShapes.Cells(card.Origin)) _occupant.Remove(c);
            foreach (var c in card.StretchCells) _occupant.Remove(c);
            _cards.RemoveAt(_cards.Count - 1);
        }

        private static RoadEnd ToGlobal(Segment[] local, Int2 origin)
        {
            var segs = new Segment[local.Length];
            for (int i = 0; i < local.Length; i++)
                segs[i] = new Segment(local[i].Cell + origin, local[i].Dir);
            return new RoadEnd(segs);
        }

        private Node AddNode(NodeKind kind, int cardId, int laneIndex, RoadEnd[] ends)
        {
            var node = new Node { Id = _nodes.Count, Kind = kind, CardId = cardId, LaneIndex = laneIndex, Ends = ends };
            _nodes.Add(node);
            for (int e = 0; e < ends.Length; e++)
            {
                foreach (var seg in ends[e].Segments)
                {
                    if (!_edgeIndex.TryGetValue(seg.Key, out var list))
                        _edgeIndex[seg.Key] = list = new List<EndRef>();
                    list.Add(new EndRef(node.Id, e));
                }
            }
            return node;
        }

        /// <summary>
        /// 端がゴールに接していればつなぐ。
        /// 半マスのすき間を挟んでゴールがあれば、すき間の分だけカードを伸ばしてつなぐ。
        /// 横に半マスずれていても、出入り口のどれか1か所がゴールに向いていればつながる。
        /// </summary>
        private void LinkToGoal(PlacedCard card, RoadEnd end)
        {
            foreach (var seg in end.Segments)
            {
                if (IsGoalCell(seg.Outside))
                {
                    end.LinksGoal = true;
                    return;
                }
            }

            var dir = end.Dir.ToVec();
            bool gapToGoal = false;
            foreach (var seg in end.Segments)
                if (IsFree(seg.Outside) && IsGoalCell(seg.Outside + dir))
                    gapToGoal = true;
            if (!gapToGoal) return;

            end.LinksGoal = true;
            card.StretchDir = end.Dir;
            foreach (var seg in end.Segments)
            {
                if (!IsFree(seg.Outside)) continue;
                card.StretchCells.Add(seg.Outside);
                _occupant[seg.Outside] = card.Id;
            }
        }
    }
}
