// =============================================================
// ゲーム全体の進行（作成フェーズ → すごろくフェーズ → 終了）
//
// 画面側はこのクラスに「命令」を渡すだけにする（企画書 11章・12.3）。
//   作成フェーズ：PlaceCard / Pass
//   すごろくフェーズ：RollDice / ChooseBranch
// 将来オンラインにするときは、この命令をネットで送ればよい。
// =============================================================
using System;
using System.Collections.Generic;

namespace Sugoroku.Core
{
    public enum Phase
    {
        Build,
        Sugoroku,
        Finished,
    }

    public sealed class PlayerState
    {
        public int Index { get; internal set; }
        public List<CardType> Hand { get; } = new List<CardType>();
        /// <summary>作成フェーズで道が完成したか。</summary>
        public bool RoadCompleted { get; internal set; }
        /// <summary>すごろくでゴールしたか。</summary>
        public bool Goaled { get; internal set; }
        /// <summary>駒がいる道（またはスタート）。</summary>
        public int PieceNode { get; internal set; }
        /// <summary>駒が入ってきた端。スタートにいるときは -1。</summary>
        public int PieceEnteredEnd { get; internal set; } = -1;

        public bool HasDoubleInHand()
        {
            foreach (var c in Hand)
                if (c.IsDouble()) return true;
            return false;
        }
    }

    /// <summary>すごろくで次に進める先。</summary>
    public readonly struct MoveOption
    {
        public readonly bool IsGoal;
        public readonly int Node;
        public readonly int EnteredEnd;

        public MoveOption(bool isGoal, int node, int enteredEnd) { IsGoal = isGoal; Node = node; EnteredEnd = enteredEnd; }

        public static MoveOption Goal => new MoveOption(true, -1, -1);
        public override string ToString() => IsGoal ? "Goal" : $"N{Node}(from E{EnteredEnd})";
    }

    public sealed class Game
    {
        public GameConfig Config { get; }
        public Board Board { get; }
        public IReadOnlyList<PlayerState> Players => _players;
        public Phase Phase { get; private set; } = Phase.Build;

        /// <summary>今の手番のプレイヤー。</summary>
        public int CurrentPlayer => _turnOrder[_turnPos];
        /// <summary>今のフェーズの手番の順番。</summary>
        public IReadOnlyList<int> TurnOrder => _turnOrder;
        /// <summary>作成フェーズで道が完成した順。</summary>
        public IReadOnlyList<int> CompletionOrder => _completionOrder;
        /// <summary>すごろくの順位（ゴールした順）。</summary>
        public IReadOnlyList<int> Ranking => _ranking;

        /// <summary>最後に振ったサイコロの目。</summary>
        public int LastDice { get; private set; }
        /// <summary>このターンにまだ進めるマス数。</summary>
        public int RemainingSteps { get; private set; }
        /// <summary>分岐で選ぶのを待っているときの選択肢。空なら待っていない。</summary>
        public IReadOnlyList<MoveOption> PendingChoices => _pendingChoices;

        // ---------- 画面側に知らせるイベント ----------
        public event Action<PlacedCard> CardPlaced;
        public event Action<int, CardType> CardDrawn;
        public event Action<int, Int2> StarTaken;
        public event Action<int> RoadCompleted;
        public event Action<Phase> PhaseChanged;
        public event Action<int> TurnStarted;
        public event Action<int, int> DiceRolled;
        public event Action<int, MoveOption> PieceMoved;
        public event Action<int> PlayerGoaled;

        private readonly List<PlayerState> _players = new List<PlayerState>();
        private readonly List<int> _turnOrder = new List<int>();
        private readonly List<int> _completionOrder = new List<int>();
        private readonly List<int> _ranking = new List<int>();
        private readonly List<MoveOption> _pendingChoices = new List<MoveOption>();
        private readonly Random _rng;
        private int _turnPos;
        private HashSet<EndRef> _goodExits;

        public Game(GameConfig config, int playerCount, int seed)
        {
            if (playerCount < 2 || playerCount > 4) throw new ArgumentOutOfRangeException(nameof(playerCount), "2〜4人");
            Config = config;
            _rng = new Random(seed);

            var stars = new List<Int2>();
            foreach (var s in config.Stars) stars.Add(s);
            Board = new Board(Int2.Zero, config.StartOrigins(playerCount), stars);

            for (int i = 0; i < playerCount; i++)
            {
                var p = new PlayerState { Index = i, PieceNode = Board.StartNodeIds[i] };
                p.Hand.AddRange(config.InitialHand);
                _players.Add(p);
            }

            // 手番：ゴールまでの最短距離が遠い人から。同じならランダム（企画書 6.2）
            var order = new List<int>();
            var tieBreak = new Dictionary<int, double>();
            for (int i = 0; i < playerCount; i++) { order.Add(i); tieBreak[i] = _rng.NextDouble(); }
            order.Sort((a, b) =>
            {
                int da = Int2.Manhattan(Board.StartOrigins[a], Board.GoalOrigin);
                int db = Int2.Manhattan(Board.StartOrigins[b], Board.GoalOrigin);
                if (da != db) return db.CompareTo(da);
                return tieBreak[a].CompareTo(tieBreak[b]);
            });
            _turnOrder.AddRange(order);
            _turnPos = 0;
        }

        // =========================================================
        // 作成フェーズ
        // =========================================================

        /// <summary>置けるかどうかだけを調べる（画面のプレビュー用）。</summary>
        public PlaceResult CheckPlacement(int handIndex, int rotation, Int2 origin)
        {
            if (Phase != Phase.Build) return PlaceResult.WrongPhase;
            var p = _players[CurrentPlayer];
            if (handIndex < 0 || handIndex >= p.Hand.Count) return PlaceResult.BadHandIndex;
            return BuildRules.Check(Board, p.Index, p.Hand[handIndex], rotation, origin, p.HasDoubleInHand());
        }

        /// <summary>手札の handIndex 番目のカードを置く。置けたら1枚引いて、次の人の手番になる。</summary>
        public PlaceResult PlaceCard(int handIndex, int rotation, Int2 origin)
        {
            var result = CheckPlacement(handIndex, rotation, origin);
            if (result != PlaceResult.Ok) return result;

            var p = _players[CurrentPlayer];
            var type = p.Hand[handIndex];
            p.Hand.RemoveAt(handIndex);
            var card = Board.Place(type, rotation, origin, p.Index);
            CardPlaced?.Invoke(card);

            // ★を取る（[仮] 決まったカードがもらえる）
            foreach (var cell in CardShapes.Cells(origin))
            {
                if (!Board.Stars.Remove(cell)) continue;
                p.Hand.Add(Config.StarReward);
                StarTaken?.Invoke(p.Index, cell);
            }

            var drawn = Config.Draw.Draw(type, _rng);
            p.Hand.Add(drawn);
            CardDrawn?.Invoke(p.Index, drawn);

            EndBuildTurn();
            return PlaceResult.Ok;
        }

        /// <summary>今の手番の人が、手札のどれかをどこかに置けるか。</summary>
        public bool HasAnyLegalPlacement()
        {
            if (Phase != Phase.Build) return false;
            var p = _players[CurrentPlayer];
            var tried = new HashSet<CardType>();
            var origins = BuildRules.CandidateOrigins(Board, p.Index);
            for (int h = 0; h < p.Hand.Count; h++)
            {
                if (!tried.Add(p.Hand[h])) continue;
                foreach (var o in origins)
                    for (int r = 0; r < 4; r++)
                        if (CheckPlacement(h, r, o) == PlaceResult.Ok) return true;
            }
            return false;
        }

        /// <summary>置けるカードがないときだけパスできる。パスしたら1枚引く（企画書 6.8）。</summary>
        public bool Pass()
        {
            if (Phase != Phase.Build || HasAnyLegalPlacement()) return false;
            var p = _players[CurrentPlayer];
            var drawn = Config.Draw.Draw(null, _rng);
            p.Hand.Add(drawn);
            CardDrawn?.Invoke(p.Index, drawn);
            EndBuildTurn();
            return true;
        }

        private void EndBuildTurn()
        {
            // 他の人のカードで完成することもあるので、全員を調べる
            foreach (var idx in _turnOrder)
            {
                var pl = _players[idx];
                if (pl.RoadCompleted || !BuildRules.IsComplete(Board, idx)) continue;
                pl.RoadCompleted = true;
                _completionOrder.Add(idx);
                RoadCompleted?.Invoke(idx);
            }

            if (_completionOrder.Count == _players.Count)
            {
                StartSugoroku();
                return;
            }

            do
            {
                _turnPos = (_turnPos + 1) % _turnOrder.Count;
            } while (Config.SkipCompletedPlayers && _players[CurrentPlayer].RoadCompleted);
            TurnStarted?.Invoke(CurrentPlayer);
        }

        // =========================================================
        // すごろくフェーズ
        // =========================================================

        private void StartSugoroku()
        {
            Phase = Phase.Sugoroku;
            // 手番：道の完成が遅かった人から（企画書 7.1）
            _turnOrder.Clear();
            for (int i = _completionOrder.Count - 1; i >= 0; i--) _turnOrder.Add(_completionOrder[i]);
            _turnPos = 0;
            _goodExits = ComputeGoodExits();
            PhaseChanged?.Invoke(Phase);
            TurnStarted?.Invoke(CurrentPlayer);
        }

        /// <summary>
        /// 引き返さずにゴールまで行ける「出口側の端」の一覧。
        /// 分岐で行き止まりを選べないようにするために使う（企画書 7.2）。
        /// </summary>
        private HashSet<EndRef> ComputeGoodExits()
        {
            var good = new HashSet<EndRef>();
            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (var node in Board.Nodes)
                {
                    for (int e = 0; e < node.Ends.Length; e++)
                    {
                        var r = new EndRef(node.Id, e);
                        if (good.Contains(r)) continue;
                        bool ok = node.Ends[e].LinksGoal;
                        if (!ok)
                        {
                            foreach (var link in Board.GetLinks(r))
                            {
                                if (Board.GetNode(link.Node).Kind != NodeKind.Lane) continue;
                                if (good.Contains(new EndRef(link.Node, 1 - link.End))) { ok = true; break; }
                            }
                        }
                        if (ok) { good.Add(r); changed = true; }
                    }
                }
            }
            return good;
        }

        /// <summary>今の手番の駒が次に進める先。</summary>
        public List<MoveOption> GetMoveOptions() => GetMoveOptions(_players[CurrentPlayer]);

        private List<MoveOption> GetMoveOptions(PlayerState p)
        {
            var result = new List<MoveOption>();
            var node = Board.GetNode(p.PieceNode);
            var exits = new List<int>();
            if (node.Kind == NodeKind.Start)
                for (int e = 0; e < node.Ends.Length; e++) exits.Add(e);
            else
                exits.Add(1 - p.PieceEnteredEnd); // 来た道には戻れない

            foreach (var e in exits)
            {
                var r = new EndRef(node.Id, e);
                if (Board.GetEnd(r).LinksGoal && !result.Contains(MoveOption.Goal))
                    result.Add(MoveOption.Goal);
                foreach (var link in Board.GetLinks(r))
                {
                    if (Board.GetNode(link.Node).Kind != NodeKind.Lane) continue;
                    if (!_goodExits.Contains(new EndRef(link.Node, 1 - link.End))) continue; // 行き止まりは選べない
                    var opt = new MoveOption(false, link.Node, link.End);
                    if (!result.Contains(opt)) result.Add(opt);
                }
            }
            return result;
        }

        /// <summary>サイコロを振って進む。分岐に着いたら PendingChoices が入って止まる。</summary>
        public int RollDice()
        {
            if (Phase != Phase.Sugoroku || _pendingChoices.Count > 0 || RemainingSteps > 0) return 0;
            LastDice = _rng.Next(1, Config.DiceMax + 1);
            RemainingSteps = LastDice;
            DiceRolled?.Invoke(CurrentPlayer, LastDice);
            Advance();
            return LastDice;
        }

        /// <summary>分岐で進む道を選ぶ。</summary>
        public bool ChooseBranch(int index)
        {
            if (index < 0 || index >= _pendingChoices.Count) return false;
            var opt = _pendingChoices[index];
            _pendingChoices.Clear();
            Move(_players[CurrentPlayer], opt);
            Advance();
            return true;
        }

        private void Advance()
        {
            var p = _players[CurrentPlayer];
            while (RemainingSteps > 0)
            {
                var options = GetMoveOptions(p);
                if (options.Count == 0) { RemainingSteps = 0; break; }
                if (options.Count > 1)
                {
                    _pendingChoices.AddRange(options);
                    return; // 選ぶのを待つ
                }
                Move(p, options[0]);
            }
            EndSugorokuTurn();
        }

        private void Move(PlayerState p, MoveOption opt)
        {
            RemainingSteps--;
            if (opt.IsGoal)
            {
                // 出た目が余ってもゴールできる（企画書 7.3）
                p.Goaled = true;
                _ranking.Add(p.Index);
                RemainingSteps = 0;
                PieceMoved?.Invoke(p.Index, opt);
                PlayerGoaled?.Invoke(p.Index);
                return;
            }
            p.PieceNode = opt.Node;
            p.PieceEnteredEnd = opt.EnteredEnd;
            PieceMoved?.Invoke(p.Index, opt);
        }

        private void EndSugorokuTurn()
        {
            int remaining = 0;
            int last = -1;
            foreach (var pl in _players)
                if (!pl.Goaled) { remaining++; last = pl.Index; }

            if (remaining <= 1)
            {
                if (last >= 0) _ranking.Add(last);
                Phase = Phase.Finished;
                PhaseChanged?.Invoke(Phase);
                return;
            }

            do
            {
                _turnPos = (_turnPos + 1) % _turnOrder.Count;
            } while (_players[CurrentPlayer].Goaled);
            TurnStarted?.Invoke(CurrentPlayer);
        }
    }
}
