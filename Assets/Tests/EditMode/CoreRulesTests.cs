// =============================================================
// ルールの中身のテスト（Unity の Test Runner → EditMode で実行）
// =============================================================
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Sugoroku.Core;

namespace Sugoroku.Tests
{
    public class CardShapeTests
    {
        [Test]
        public void 曲がりを90度回すと右と上をつなぐ()
        {
            var lane = CardShapes.Get(CardType.Curve, 1)[0];
            var dirs = new[] { lane.EndA[0].Dir, lane.EndB[0].Dir };
            CollectionAssert.AreEquivalent(new[] { Dir.Right, Dir.Up }, dirs);
            Assert.AreEqual(2, lane.EndA.Length);
        }

        [Test]
        public void 二本道の曲がりは奥側の出入り口から左右へ出る()
        {
            var lanes = CardShapes.Get(CardType.DoubleCurve, 0);
            Assert.AreEqual(2, lanes.Length);
            Assert.AreEqual(new Int2(0, 1), lanes[0].EndB[0].Cell);
            Assert.AreEqual(Dir.Left, lanes[0].EndB[0].Dir);
            Assert.AreEqual(new Int2(1, 1), lanes[1].EndB[0].Cell);
            Assert.AreEqual(Dir.Right, lanes[1].EndB[0].Dir);
        }

        [Test]
        public void 四回まわすと元に戻る()
        {
            foreach (var t in CardTypeUtil.All)
            {
                var a = CardShapes.Get(t, 0);
                var b = CardShapes.Get(t, 4);
                for (int i = 0; i < a.Length; i++)
                {
                    CollectionAssert.AreEqual(a[i].EndA, b[i].EndA);
                    CollectionAssert.AreEqual(a[i].EndB, b[i].EndB);
                }
            }
        }
    }

    public class ConnectionTests
    {
        // スタート (0,0)、ゴールはずっと上
        private static Board NewBoard() => new Board(new Int2(0, 40), new List<Int2> { new Int2(0, 0) });

        private static EndRef TopEnd(Board b, PlacedCard c) => new EndRef(c.NodeIds[0], 1);

        [Test]
        public void 一本道から二本道をずらさずにつなぐと分岐になる()
        {
            var b = NewBoard();
            var straight = b.Place(CardType.Straight, 0, new Int2(0, 2), 0);
            b.Place(CardType.DoubleStraight, 0, new Int2(0, 4), 0);
            Assert.AreEqual(2, b.GetLinks(TopEnd(b, straight)).Count);
        }

        [Test]
        public void 一本道から二本道を半マスずらすと片方だけつながる()
        {
            var b = NewBoard();
            var straight = b.Place(CardType.Straight, 0, new Int2(0, 2), 0);
            b.Place(CardType.DoubleStraight, 0, new Int2(1, 4), 0);
            Assert.AreEqual(1, b.GetLinks(TopEnd(b, straight)).Count);
        }

        [Test]
        public void スタートから引き返さずにたどれる道が自分の道になる()
        {
            var b = NewBoard();
            b.Place(CardType.Straight, 0, new Int2(0, 2), 1); // 他の人が置いたカードでも使える
            var exits = BuildRules.ReachableExits(b, 0, out _);
            Assert.IsTrue(exits.Contains(new EndRef(b.Cards[0].NodeIds[0], 1)));
            Assert.IsFalse(exits.Contains(new EndRef(b.Cards[0].NodeIds[0], 0)));
        }

        [Test]
        public void 重なる位置には置けない()
        {
            var b = NewBoard();
            Assert.AreEqual(PlaceResult.Overlap, BuildRules.Check(b, 0, CardType.Straight, 0, new Int2(1, 1), false));
        }

        [Test]
        public void 自分の道につながらない位置には置けない()
        {
            var b = NewBoard();
            Assert.AreEqual(PlaceResult.NotConnected, BuildRules.Check(b, 0, CardType.Straight, 0, new Int2(0, 10), false));
            Assert.AreEqual(PlaceResult.Ok, BuildRules.Check(b, 0, CardType.Straight, 0, new Int2(0, 2), false));
        }

        [Test]
        public void 一本道どうしを半マスずらすのは原則禁止()
        {
            var b = NewBoard();
            b.Place(CardType.Straight, 0, new Int2(0, 2), 0);
            // 2本道を持っている
            Assert.AreEqual(PlaceResult.ShiftedWideConnection, BuildRules.Check(b, 0, CardType.Straight, 0, new Int2(1, 4), true));
            // 2本道はないが、まっすぐ前が空いている
            Assert.AreEqual(PlaceResult.ShiftedWideConnection, BuildRules.Check(b, 0, CardType.Straight, 0, new Int2(1, 4), false));
        }

        [Test]
        public void まっすぐ前がふさがれていて二本道もなければずらして置ける()
        {
            var b = NewBoard();
            b.Place(CardType.Straight, 0, new Int2(0, 2), 0);
            b.Place(CardType.Straight, 1, new Int2(-1, 4), 1); // 横向きのカードで正面の半分をふさぐ
            Assert.AreEqual(PlaceResult.Ok, BuildRules.Check(b, 0, CardType.Straight, 0, new Int2(1, 4), false));
            Assert.AreEqual(PlaceResult.ShiftedWideConnection, BuildRules.Check(b, 0, CardType.Straight, 0, new Int2(1, 4), true));
        }

        [Test]
        public void 判定は盤面を変えない()
        {
            var b = NewBoard();
            BuildRules.Check(b, 0, CardType.Curve, 0, new Int2(0, 2), false);
            Assert.AreEqual(0, b.Cards.Count);
            Assert.AreEqual(1, b.Nodes.Count);
            Assert.IsTrue(b.CanFit(new Int2(0, 2)));
        }
    }

    public class GoalTests
    {
        private static Board NewBoard() => new Board(Int2.Zero, new List<Int2> { new Int2(0, -20) });

        [Test]
        public void ゴールに接すればつながる()
        {
            var b = NewBoard();
            var c = b.Place(CardType.Straight, 0, new Int2(0, -2), 0);
            Assert.IsTrue(b.GetNode(c.NodeIds[0]).Ends[1].LinksGoal);
            Assert.AreEqual(0, c.StretchCells.Count);
        }

        [Test]
        public void 半マスのすき間は自動で伸ばしてつなぐ()
        {
            var b = NewBoard();
            var c = b.Place(CardType.Straight, 0, new Int2(0, -3), 0);
            Assert.IsTrue(b.GetNode(c.NodeIds[0]).Ends[1].LinksGoal);
            Assert.AreEqual(2, c.StretchCells.Count);
            Assert.AreEqual(Dir.Up, c.StretchDir);
            Assert.IsFalse(b.IsFree(new Int2(0, -1)));
        }

        [Test]
        public void 横に半マスずれてもゴールにつながる()
        {
            var b = NewBoard();
            var c = b.Place(CardType.Straight, 0, new Int2(1, -2), 0);
            Assert.IsTrue(b.GetNode(c.NodeIds[0]).Ends[1].LinksGoal);
        }

        [Test]
        public void 取り除くと伸ばした分も消える()
        {
            var b = NewBoard();
            b.Place(CardType.Straight, 0, new Int2(0, -3), 0);
            b.RemoveLast();
            Assert.IsTrue(b.IsFree(new Int2(0, -1)));
            Assert.IsTrue(b.IsFree(new Int2(0, -3)));
        }
    }

    public class StuckTests
    {
        [Test]
        public void 周りに空きがあれば詰んでいない()
        {
            var b = new Board(new Int2(0, 30), new List<Int2> { Int2.Zero });
            Assert.IsFalse(BuildRules.IsStuck(b, 0));
        }

        [Test]
        public void スタートの四方を道のないカードでふさがれると詰み()
        {
            var b = new Board(new Int2(0, 30), new List<Int2> { Int2.Zero });
            // スタートの方を向いた端がない向きで並べる（横向き・縦向きの直進）
            b.Place(CardType.Straight, 1, new Int2(0, 2), 1);
            b.Place(CardType.Straight, 1, new Int2(0, -2), 1);
            b.Place(CardType.Straight, 0, new Int2(-2, 0), 1);
            Assert.IsFalse(BuildRules.IsStuck(b, 0), "右側がまだ空いている");
            b.Place(CardType.Straight, 0, new Int2(2, 0), 1);
            Assert.IsTrue(BuildRules.IsStuck(b, 0));
            b.RemoveLast();
            Assert.IsFalse(BuildRules.IsStuck(b, 0));
        }

        [Test]
        public void 袋小路に閉じ込める置き方も詰みと判定する()
        {
            // スタートの右だけが空いていて、その先が1マス分の袋小路になっている
            var b = new Board(new Int2(0, 30), new List<Int2> { Int2.Zero });
            b.Place(CardType.Straight, 1, new Int2(0, 2), 1);
            b.Place(CardType.Straight, 1, new Int2(0, -2), 1);
            b.Place(CardType.Straight, 0, new Int2(-2, 0), 1);
            b.Place(CardType.Straight, 1, new Int2(2, 2), 1);
            b.Place(CardType.Straight, 1, new Int2(2, -2), 1);
            Assert.IsFalse(BuildRules.IsStuck(b, 0), "右へ抜けられる");
            b.Place(CardType.Straight, 0, new Int2(4, 0), 1);
            // (2,0) には1枚置けるが、その先がない
            Assert.IsTrue(b.CanFit(new Int2(2, 0)));
            Assert.IsTrue(BuildRules.IsStuck(b, 0));
        }
    }

    public class DrawTableTests
    {
        [Test]
        public void 曲がりを置いたあとの確率()
        {
            var p = new DrawTable().Probabilities(CardType.Curve);
            Assert.AreEqual(0.5625, p[CardType.Curve], 1e-6);
            Assert.AreEqual(0.1875, p[CardType.DoubleCurve], 1e-6);
            Assert.AreEqual(0.15, p[CardType.Straight], 1e-6);
            Assert.AreEqual(0.05, p[CardType.DoubleStraight], 1e-6);
            Assert.AreEqual(0.05, p[CardType.Cross], 1e-6);
        }

        [Test]
        public void 二本道の直進を置いたあとは直進系が75パーセント()
        {
            var p = new DrawTable().Probabilities(CardType.DoubleStraight);
            Assert.AreEqual(0.5625, p[CardType.Straight], 1e-6);
            Assert.AreEqual(0.1875, p[CardType.DoubleStraight], 1e-6);
        }

        [Test]
        public void X字を置いたあとは通常4種類に均等()
        {
            var p = new DrawTable().Probabilities(CardType.Cross);
            foreach (var t in new[] { CardType.Straight, CardType.Curve, CardType.DoubleStraight, CardType.DoubleCurve })
                Assert.AreEqual(0.2375, p[t], 1e-6);
            Assert.AreEqual(0.05, p[CardType.Cross], 1e-6);
        }

        [Test]
        public void 実際に引いた割合もおおむね合う()
        {
            var table = new DrawTable();
            var rng = new System.Random(1);
            int n = 20000, curve = 0;
            for (int i = 0; i < n; i++)
                if (table.Draw(CardType.Curve, rng) == CardType.Curve) curve++;
            Assert.AreEqual(0.5625, curve / (double)n, 0.02);
        }
    }

    public class GameFlowTests
    {
        [Test]
        public void 手番はゴールから遠い人から()
        {
            var config = new GameConfig();
            var g = new Game(config, 4, 1);
            var d = g.TurnOrder.Select(i => Int2.Manhattan(g.Board.StartOrigins[i], g.Board.GoalOrigin)).ToList();
            for (int i = 1; i < d.Count; i++) Assert.GreaterOrEqual(d[i - 1], d[i]);
        }

        [Test]
        public void 全員の距離が同じになる配置()
        {
            var config = new GameConfig();
            for (int n = 2; n <= 4; n++)
            {
                var starts = config.StartOrigins(n);
                var d0 = Int2.Manhattan(starts[0], Int2.Zero);
                foreach (var s in starts) Assert.AreEqual(d0, Int2.Manhattan(s, Int2.Zero));
            }
        }

        [Test]
        public void 置くと手札が3枚のまま次の人の手番になる()
        {
            var g = new Game(new GameConfig(), 2, 3);
            int first = g.CurrentPlayer;
            var origin = BuildRules.CandidateOrigins(g.Board, first).First();
            PlaceResult r = PlaceResult.NotConnected;
            for (int rot = 0; rot < 4 && r != PlaceResult.Ok; rot++)
                for (int h = 0; h < 3 && r != PlaceResult.Ok; h++)
                    r = g.PlaceCard(h, rot, origin);
            Assert.AreEqual(PlaceResult.Ok, r);
            Assert.AreEqual(3, g.Players[first].Hand.Count);
            Assert.AreNotEqual(first, g.CurrentPlayer);
        }

        /// <summary>
        /// 全員が「ゴールに一番近づく置き方」を機械的に選び続けて、最後まで遊び切れるか。
        /// 2〜4人、いくつかの乱数の種で試す。
        /// </summary>
        [TestCase(2, 1)]
        [TestCase(2, 7)]
        [TestCase(3, 2)]
        [TestCase(4, 5)]
        public void 機械的に遊んで最後まで終わる(int players, int seed)
        {
            var config = new GameConfig { GoalDistance = 12, StartSpacing = 4 };
            var g = new Game(config, players, seed);
            var rng = new System.Random(seed);

            PlayBuildPhaseGreedily(g);
            Assert.AreEqual(Phase.Sugoroku, g.Phase, "作成フェーズが終わらない");
            Assert.AreEqual(players, g.CompletionOrder.Count);

            // すごろく：完成が遅かった人から
            CollectionAssert.AreEqual(g.CompletionOrder.Reverse().ToList(), g.TurnOrder.ToList());

            int guard = 0;
            while (g.Phase == Phase.Sugoroku && guard++ < 2000)
            {
                if (g.PendingChoices.Count > 0) g.ChooseBranch(rng.Next(g.PendingChoices.Count));
                else g.RollDice();
            }
            Assert.AreEqual(Phase.Finished, g.Phase, "すごろくが終わらない");
            Assert.AreEqual(players, g.Ranking.Count);
            CollectionAssert.AllItemsAreUnique(g.Ranking.ToList());
        }

        /// <summary>
        /// 置ける置き方の中から、置いたあとの自分の道の先端がゴールに一番近くなるものを選ぶ。
        /// 置けなければパス。
        /// </summary>
        private static void PlayBuildPhaseGreedily(Game g)
        {
            int guard = 0;
            while (g.Phase == Phase.Build && guard++ < 400)
            {
                int me = g.CurrentPlayer;
                int bestScore = int.MaxValue, bestH = -1, bestRot = 0;
                Int2 bestO = Int2.Zero;
                foreach (var o in BuildRules.CandidateOrigins(g.Board, me))
                    for (int h = 0; h < g.Players[me].Hand.Count; h++)
                        for (int rot = 0; rot < 4; rot++)
                        {
                            if (g.CheckPlacement(h, rot, o) != PlaceResult.Ok) continue;
                            int s = TipDistanceAfter(g, me, g.Players[me].Hand[h], rot, o);
                            // 先が伸びない置き方でも、置けるなら候補に入れる（ほかに置き場がないとパスできないため）
                            if (bestH < 0 || s < bestScore) { bestScore = s; bestH = h; bestRot = rot; bestO = o; }
                        }
                if (bestH >= 0) Assert.AreEqual(PlaceResult.Ok, g.PlaceCard(bestH, bestRot, bestO));
                else Assert.IsTrue(g.Pass(), "置けないのにパスもできない");
            }
        }

        /// <summary>試しに置いて、新しいカードから伸ばせる先端とゴールの距離を測る（完成なら -1）。</summary>
        private static int TipDistanceAfter(Game g, int me, CardType type, int rot, Int2 o)
        {
            var b = g.Board;
            var card = b.Place(type, rot, o, me);
            try
            {
                var exits = BuildRules.ReachableExits(b, me, out bool done);
                if (done) return -1;
                int best = int.MaxValue;
                foreach (var id in card.NodeIds)
                    for (int e = 0; e < b.GetNode(id).Ends.Length; e++)
                    {
                        if (!exits.Contains(new EndRef(id, e))) continue;
                        foreach (var s in b.GetNode(id).Ends[e].Segments)
                            if (b.IsFree(s.Outside)) best = System.Math.Min(best, Int2.Manhattan(s.Outside, b.GoalOrigin));
                    }
                return best;
            }
            finally
            {
                b.RemoveLast();
            }
        }

        [Test]
        public void すごろくでは来た道を引き返さない()
        {
            var config = new GameConfig { GoalDistance = 12, StartSpacing = 4 };
            var g = new Game(config, 2, 11);
            PlayBuildPhaseGreedily(g);
            Assert.AreEqual(Phase.Sugoroku, g.Phase);

            // 直前の直前にいた道へ戻ったら、引き返したことになる
            var history = new Dictionary<int, List<int>>();
            g.PieceMoved += (player, opt) =>
            {
                if (opt.IsGoal) return;
                if (!history.TryGetValue(player, out var h)) history[player] = h = new List<int>();
                if (h.Count >= 2) Assert.AreNotEqual(h[h.Count - 2], opt.Node);
                h.Add(opt.Node);
            };
            int guard = 0;
            while (g.Phase == Phase.Sugoroku && guard++ < 2000)
            {
                if (g.PendingChoices.Count > 0) g.ChooseBranch(0);
                else g.RollDice();
            }
            Assert.AreEqual(Phase.Finished, g.Phase);
        }
    }
}
